using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Survivor
{
    /// <summary>
    /// A tiny JSON reader for the platform adapters. JsonUtility needs a C# class per message shape, and the TikTok
    /// events (TikFinity, tiktok-live-connector) change shape between versions: reading into dictionaries lets every
    /// field be guarded on its own. Objects become Dictionary&lt;string, object&gt;, arrays List&lt;object&gt;, strings
    /// string, integers long (or the literal string when too big for a long, so 20-digit ids lose nothing), other
    /// numbers double, true/false bool, null null.
    ///
    /// Pure C# (no UnityEngine): it runs on the network threads and in the out-of-editor tests.
    /// </summary>
    public static class MiniJson
    {
        /// <summary>Deeper than this is not a real event: refuse it rather than risk a stack overflow.</summary>
        const int MaxDepth = 64;

        /// <summary>Parses <paramref name="json"/>; false (and null) on any syntax error, never throws.</summary>
        public static bool TryParse(string json, out object value)
        {
            value = null;
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                var p = new Parser(json);
                value = p.ReadValue(0);
                p.SkipWhite();
                if (p.pos != json.Length) { value = null; return false; }
                return true;
            }
            catch (FormatException)
            {
                value = null;
                return false;
            }
        }

        /// <summary>Parses a JSON object, or null when the text is not one.</summary>
        public static Dictionary<string, object> ParseObject(string json) =>
            TryParse(json, out var v) ? v as Dictionary<string, object> : null;

        // ---------- Guarded readers: a missing key or a wrong type gives null, never an exception ----------

        public static object Get(Dictionary<string, object> d, string key) =>
            d != null && key != null && d.TryGetValue(key, out var v) ? v : null;

        public static Dictionary<string, object> Obj(Dictionary<string, object> d, string key) => Get(d, key) as Dictionary<string, object>;

        public static List<object> List(Dictionary<string, object> d, string key) => Get(d, key) as List<object>;

        /// <summary>A string, or a number / bool written as text (ids sometimes come as numbers).</summary>
        public static string Str(Dictionary<string, object> d, string key) => AsString(Get(d, key));

        public static long? Long(Dictionary<string, object> d, string key) => AsLong(Get(d, key));

        /// <summary>An int, clamped to the int range.</summary>
        public static int? Int(Dictionary<string, object> d, string key)
        {
            var l = AsLong(Get(d, key));
            if (!l.HasValue) return null;
            return (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, l.Value));
        }

        /// <summary>true/false, 1/0, "true"/"false"/"1"/"0".</summary>
        public static bool? Bool(Dictionary<string, object> d, string key) => AsBool(Get(d, key));

        public static string AsString(object v)
        {
            switch (v)
            {
                case null: return null;
                case string s: return s;
                case long l: return l.ToString(CultureInfo.InvariantCulture);
                case double x: return x.ToString("R", CultureInfo.InvariantCulture);
                case bool b: return b ? "true" : "false";
                default: return null;
            }
        }

        public static long? AsLong(object v)
        {
            switch (v)
            {
                case long l: return l;
                case double x when !double.IsNaN(x) && !double.IsInfinity(x):
                    if (x >= long.MaxValue) return long.MaxValue;
                    if (x <= long.MinValue) return long.MinValue;
                    return (long)x;
                case bool b: return b ? 1 : 0;
                case string s:
                    if (long.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var r)) return r;
                    if (double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var f)) return AsLong(f);
                    return null;
                default: return null;
            }
        }

        public static bool? AsBool(object v)
        {
            switch (v)
            {
                case bool b: return b;
                case long l: return l != 0;
                case double x: return x != 0;
                case string s:
                    s = s.Trim();
                    if (s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
                    if (s == "0" || s.Equals("false", StringComparison.OrdinalIgnoreCase) || s.Length == 0) return false;
                    return null;
                default: return null;
            }
        }

        /// <summary>
        /// Recursive descent over the string. A class (not a struct) so the methods share the position without ref
        /// plumbing; one per parse, so two threads can parse at once.
        /// </summary>
        sealed class Parser
        {
            readonly string s;
            public int pos;
            StringBuilder sb;

            public Parser(string s) { this.s = s; }

            static FormatException Error(string what, int at) => new FormatException($"JSON: {what} at {at}");

            public void SkipWhite()
            {
                while (pos < s.Length)
                {
                    char c = s[pos];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r') pos++;
                    else break;
                }
            }

            public object ReadValue(int depth)
            {
                if (depth > MaxDepth) throw Error("too deep", pos);
                SkipWhite();
                if (pos >= s.Length) throw Error("unexpected end", pos);
                char c = s[pos];
                switch (c)
                {
                    case '{': return ReadObject(depth);
                    case '[': return ReadArray(depth);
                    case '"': return ReadString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                        throw Error("unexpected '" + c + "'", pos);
                }
            }

            void Expect(string word)
            {
                if (string.CompareOrdinal(s, pos, word, 0, word.Length) != 0) throw Error("bad literal", pos);
                pos += word.Length;
            }

            Dictionary<string, object> ReadObject(int depth)
            {
                var d = new Dictionary<string, object>();
                pos++; // {
                SkipWhite();
                if (pos < s.Length && s[pos] == '}') { pos++; return d; }
                while (true)
                {
                    SkipWhite();
                    if (pos >= s.Length || s[pos] != '"') throw Error("key expected", pos);
                    string key = ReadString();
                    SkipWhite();
                    if (pos >= s.Length || s[pos] != ':') throw Error("':' expected", pos);
                    pos++;
                    d[key] = ReadValue(depth + 1); // a repeated key keeps the last value, like JavaScript
                    SkipWhite();
                    if (pos >= s.Length) throw Error("unexpected end", pos);
                    char c = s[pos++];
                    if (c == '}') return d;
                    if (c != ',') throw Error("',' or '}' expected", pos - 1);
                }
            }

            List<object> ReadArray(int depth)
            {
                var list = new List<object>();
                pos++; // [
                SkipWhite();
                if (pos < s.Length && s[pos] == ']') { pos++; return list; }
                while (true)
                {
                    list.Add(ReadValue(depth + 1));
                    SkipWhite();
                    if (pos >= s.Length) throw Error("unexpected end", pos);
                    char c = s[pos++];
                    if (c == ']') return list;
                    if (c != ',') throw Error("',' or ']' expected", pos - 1);
                }
            }

            string ReadString()
            {
                pos++; // opening quote
                int start = pos;
                // Fast path: no escape, one Substring.
                while (pos < s.Length)
                {
                    char c = s[pos];
                    if (c == '"') { pos++; return s.Substring(start, pos - 1 - start); }
                    if (c == '\\') break;
                    pos++;
                }
                if (pos >= s.Length) throw Error("unterminated string", start);

                sb ??= new StringBuilder();
                sb.Clear();
                sb.Append(s, start, pos - start);
                while (pos < s.Length)
                {
                    char c = s[pos++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (pos >= s.Length) break;
                    char e = s[pos++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (pos + 4 > s.Length) throw Error("bad \\u escape", pos);
                            int code = 0;
                            for (int i = 0; i < 4; i++)
                            {
                                int h = Hex(s[pos + i]);
                                if (h < 0) throw Error("bad \\u escape", pos);
                                code = code * 16 + h;
                            }
                            pos += 4;
                            sb.Append((char)code); // surrogate pairs arrive as two escapes and recombine here
                            break;
                        default: throw Error("bad escape", pos - 1);
                    }
                }
                throw Error("unterminated string", start);
            }

            static int Hex(char c)
            {
                if (c >= '0' && c <= '9') return c - '0';
                if (c >= 'a' && c <= 'f') return c - 'a' + 10;
                if (c >= 'A' && c <= 'F') return c - 'A' + 10;
                return -1;
            }

            object ReadNumber()
            {
                int start = pos;
                bool integer = true;
                if (s[pos] == '-') pos++;
                while (pos < s.Length)
                {
                    char c = s[pos];
                    if (c >= '0' && c <= '9') { pos++; continue; }
                    if (c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-') { integer = false; pos++; continue; }
                    break;
                }
                string text = s.Substring(start, pos - start);
                if (integer)
                {
                    if (long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var l)) return l;
                    if (text.Length > 1) return text; // an id bigger than a long: keep every digit
                }
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d;
                throw Error("bad number", start);
            }
        }
    }
}
