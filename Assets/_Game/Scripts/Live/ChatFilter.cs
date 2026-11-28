using System;
using System.Collections.Generic;
using System.Text;

namespace Survivor
{
    /// <summary>
    /// Moderation of what the viewers wrote, applied by the HUD at display time (Docs/ModeLive.md 5: "TikTok filtre déjà
    /// son chat, mais ce qui s'affiche dans le jeu engage le compte"). Two entry points:
    /// - <see cref="Bubble"/>: a chat message for a speech bubble, or null when it must not be shown (insults, slurs,
    ///   sexual words, links, phone numbers, e-mails, emoji only). Long messages are cut (~40 characters), shouting is
    ///   softened ("JE SUIS LÀ" -> "Je suis là"), runs of the same character are shortened ("trooooop" -> "trooop").
    /// - <see cref="Name"/>: a viewer name safe to show anywhere (an offensive one is masked: "f***"). Cached.
    /// Both turn "fancy font" letters (𝓛𝓮𝓪, ʟᴇᴀ, Ⓛⓔⓐ, 🅻🅴🅰) back into plain ones: the fonts draw them, the word check reads them.
    /// The word check folds case and accents, reads common leetspeak (0->o, 1->i, 3->e, 4->a, 5->s, @->a, $->s),
    /// Cyrillic look-alikes, stretched letters ("puuuute"), spaced letters ("p u t e") and one-star censoring ("f*ck").
    /// Words that are innocent inside others (con / contrat, pute / dispute, nique / unique) only match as whole words.
    /// Main thread only (shared scratch buffers).
    /// </summary>
    public static class ChatFilter
    {
        /// <summary>Longest bubble text, ellipsis included.</summary>
        public const int MaxLength = 40;
        const int NameMaxLength = 24;
        const int NameCacheMax = 4096;
        /// <summary>A run of at least this many digits (spaces, dots, dashes allowed between) is a phone number.</summary>
        const int PhoneDigits = 8;

        // ---------- Word lists (written naturally: they are normalized like the messages at start-up) ----------

        /// <summary>Blocked as whole words only (with -s, -x, -e, -es endings): they hide inside innocent words.</summary>
        static readonly string[] WholeWords =
        {
            // French insults and slurs
            "con", "conne", "pute", "putain", "ptn", "pd", "pede", "tg", "ftg", "fdp", "ntm", "nique", "niquer", "niquez",
            "nik", "niker", "salope", "salaud", "gouine", "tapette", "travelo", "bicot", "bamboula", "negro", "bite",
            "chatte", "cul", "teub", "zgeg", "chibre", "nichon", "nibard", "suce", "sucer", "baise", "baiser", "baisez",
            "baiseur", "viol", "violer", "violee", "inceste", "sexe", "sexy", "pedo", "kys", "stfu", "fck", "heil",
            // English insults, slurs and sexual words
            "dick", "cock", "pussy", "cunt", "tits", "boobs", "penis", "vagin", "anal", "anus", "horny", "milf", "cum",
            "jizz", "rape", "raped", "nude", "nudes", "nsfw", "porn", "sex", "fag", "retarded", "niga", "niger", "twat",
            "wank", "shag", "slag",
        };

        /// <summary>Blocked anywhere inside a word: roots that never hide in an ordinary word.</summary>
        static readonly string[] RootWords =
        {
            "fuck", "motherfuck", "bitch", "whore", "slut", "asshole", "nigg", "faggot", "bastard", "porno", "pornhub",
            "hentai", "blowjob", "handjob", "rapist", "pedophil", "pedofil", "zoophil", "encul", "connard", "connasse",
            "enfoire", "batard", "salopard", "negre", "bougnoul", "youpin", "chinetoque", "chintok", "tarlouze", "tafiole",
            "niquetamere", "niktamere", "niquetonpere", "filsdepute", "suceuse", "suceur", "branlette", "branleur",
            "masturb", "ejacul", "sodomi", "partouze", "fellation", "cunnilingus", "levrette", "hitler", "nazi",
            "whitepower", "siegheil", "onlyfans", "telegram", "whatsapp", "snapchat", "gmail", "hotmail", "wanker",
            "dumbass", "jackass", "shithead",
        };

        /// <summary>Two words that are only bad together ("sale" + a group, "va mourir", "kill yourself").</summary>
        static readonly string[] PairWords =
        {
            "sale arabe", "sale arabes", "sale noir", "sale noire", "sale noirs", "sale juif", "sale juive", "sale juifs",
            "sale negre", "sale renoi", "sale rebeu", "sale musulman", "sale race", "sale chinois", "sale gitan",
            "sale blanc", "sale pd", "ta race", "tes morts", "va mourir", "tue toi", "suicide toi", "pends toi",
            "kill yourself", "kill urself", "go die", "white power", "sieg heil", "heil hitler",
        };

        /// <summary>A name only: whole words also searched inside the name ("xXputeXx"), the ones rare in real names.</summary>
        static readonly string[] NameRootWords = { "pute", "putain", "salope", "gouine", "tapette", "negro", "sexe", "pedo", "porn" };

        /// <summary>
        /// "site.com", "discord.gg", "bit.ly": a dot glued to one of these ends a link. Endings that are common words
        /// ("de", "es", "me", "be"...) are left out: "bravo.de rien" is a typo, not a link.
        /// </summary>
        static readonly string[] Tlds =
        {
            "com", "fr", "net", "org", "io", "gg", "ly", "tv", "xyz", "app", "ru", "info", "biz", "shop", "site", "online",
            "link", "ch", "uk", "eu", "tk", "club", "store", "dev", "ai", "cc",
        };

        /// <summary>
        /// Real words whose letters, squeezed, spell a blocked one ("salle" -> "sale", "cône" -> "cone" = "conne"):
        /// for these, only the word as written is checked.
        /// </summary>
        static readonly string[] AllowWords = { "salle", "salles", "cone", "cones", "bobs" };

        static readonly HashSet<string> wholePlain = new(), wholeSqueezed = new();
        static readonly List<string> roots = new();
        static readonly List<string> nameRoots = new();
        static readonly HashSet<string> pairsPlain = new(), pairsSqueezed = new();
        static readonly HashSet<string> allow = new();
        static readonly HashSet<string> tlds = new(Tlds);
        static readonly Dictionary<string, string> nameCache = new(256);

        // Scratch (main thread only)
        static readonly StringBuilder sb = new(128), wb = new(32);
        static readonly List<string> plainWords = new(24), squeezedWords = new(24);

        static ChatFilter()
        {
            foreach (var w in WholeWords)
            {
                string p = NormalizeWord(w);
                AddWhole(wholePlain, p);
                AddWhole(wholeSqueezed, Squeeze(p));
            }
            foreach (var r in RootWords) AddRoot(roots, r);
            foreach (var r in NameRootWords) AddRoot(nameRoots, r);
            foreach (var pair in PairWords)
            {
                int space = pair.IndexOf(' ');
                string a = NormalizeWord(pair.Substring(0, space)), b = NormalizeWord(pair.Substring(space + 1));
                pairsPlain.Add(a + " " + b);
                pairsSqueezed.Add(Squeeze(a) + " " + Squeeze(b));
            }
            foreach (var w in AllowWords) allow.Add(NormalizeWord(w));
        }

        static void AddWhole(HashSet<string> set, string form)
        {
            set.Add(form);
            set.Add(form + "s");
            set.Add(form + "x");
            // Feminine endings only on longer words: "con" + "e" would be "cone", "nik" + "e" a brand.
            if (form.Length < 4) return;
            set.Add(form + "e");
            set.Add(form + "es");
        }

        static void AddRoot(List<string> list, string word)
        {
            string p = NormalizeWord(word), s = Squeeze(p);
            if (!list.Contains(p)) list.Add(p);
            // The squeezed form is searched too ("fuuuck"), unless squeezing makes it short enough to hide in ordinary
            // words ("nigg" -> "nig", in "night"): those are caught squeezed by the whole-word list instead.
            if (s.Length >= 5 && !list.Contains(s)) list.Add(s);
        }

        // ---------- Public API ----------

        /// <summary>
        /// The text of a speech bubble for this chat message, or null when nothing may be shown: an insult, a slur, a
        /// sexual word, a link, a phone number or an e-mail anywhere in it, or nothing left once the emoji are gone
        /// (the UI fonts can't draw them). Otherwise cleaned and cut to <see cref="MaxLength"/> characters.
        /// </summary>
        public static string Bubble(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string s = Clean(raw, 400);
            if (s.Length == 0) return null;
            if (HasLink(s) || HasPhone(s) || IsOffensiveClean(s)) return null;
            s = Shorten(SoftenCaps(CollapseRuns(s)), MaxLength);
            return s.Length == 0 ? null : s;
        }

        /// <summary>True when the text has an insult, a slur or a sexual word in it.</summary>
        public static bool IsOffensive(string text) => !string.IsNullOrEmpty(text) && IsOffensiveClean(Clean(text, 400));

        /// <summary>
        /// A viewer name safe to show in the HUD: invisible characters and emoji removed, "&lt;" made harmless for rich
        /// text, at most 24 characters, and an offensive name masked ("fuckboy" -> "f***"). Cached per name.
        /// </summary>
        public static string Name(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "joueur";
            if (nameCache.TryGetValue(raw, out var cached)) return cached;
            string s = Clean(raw, NameMaxLength).Replace('<', '‹').Replace('>', '›');
            if (s.Length == 0) s = "joueur";
            // A name is shown (and spoken) for hours with nobody watching: no link nor phone number either, like the bubbles.
            // TikTok's default nickname ("user" + 10-13 digits) is not a phone number: thousands of real viewers carry it.
            else if (IsOffensiveClean(s) || NameHasRoot(s) || HasLink(s) || (HasPhone(s) && !DefaultHandle(s))) s = Mask(s);
            if (nameCache.Count >= NameCacheMax) nameCache.Clear();
            nameCache[raw] = s;
            return s;
        }

        // ---------- Cleaning ----------

        /// <summary>
        /// Composed accents, no control or invisible characters, no emoji or pictographs (surrogate pairs, symbol blocks),
        /// no "Zalgo" marks, spaces collapsed and trimmed, at most <paramref name="max"/> characters.
        /// The "fancy font" letters TikTok names love (𝓛𝓮𝓪, 𝕷𝖊𝖆, Ⓛⓔⓐ, ｌｅａ, ʟᴇᴀ, 🅻🅴🅰) become plain letters again
        /// (compatibility normalization + <see cref="PlainLetter"/>): the fonts draw them, the word check reads them.
        /// </summary>
        static string Clean(string raw, int max)
        {
            string s = raw;
            try { s = s.Normalize(NormalizationForm.FormKC); }
            catch (Exception) { } // a lone surrogate (dropped below anyway), or a runtime without the tables: raw text
            sb.Clear();
            bool space = false;
            for (int i = 0; i < s.Length && sb.Length < max; i++)
            {
                char c = s[i];
                if (char.IsSurrogate(c))
                {
                    // Emoji and other astral characters go; the enclosed "🅻🅴🅰" letters come back as letters.
                    if (!char.IsHighSurrogate(c) || i + 1 >= s.Length || !char.IsLowSurrogate(s[i + 1])) continue;
                    int cp = char.ConvertToUtf32(c, s[i + 1]);
                    i++;
                    if (cp >= 0x1F130 && cp <= 0x1F189 && (cp - 0x1F130) % 32 < 26) c = (char)('A' + (cp - 0x1F130) % 32);
                    else continue;
                }
                else c = PlainLetter(c);
                if (c < ' ' || char.IsWhiteSpace(c))
                {
                    space = sb.Length > 0;
                    continue;
                }
                if (Invisible(c)) continue;
                if (space)
                {
                    sb.Append(' ');
                    space = false;
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>The "small caps" letters (ʟᴇᴀ): no compatibility mapping, and the fonts may not have them.</summary>
        static char PlainLetter(char c)
        {
            switch (c)
            {
                case 'ᴀ': return 'a';
                case 'ʙ': return 'b';
                case 'ᴄ': return 'c';
                case 'ᴅ': return 'd';
                case 'ᴇ': return 'e';
                case 'ꜰ': return 'f';
                case 'ɢ': return 'g';
                case 'ʜ': return 'h';
                case 'ɪ': return 'i';
                case 'ᴊ': return 'j';
                case 'ᴋ': return 'k';
                case 'ʟ': return 'l';
                case 'ᴍ': return 'm';
                case 'ɴ': return 'n';
                case 'ᴏ': return 'o';
                case 'ᴘ': return 'p';
                case 'ʀ': return 'r';
                case 'ꜱ': return 's';
                case 'ᴛ': return 't';
                case 'ᴜ': return 'u';
                case 'ᴠ': return 'v';
                case 'ᴡ': return 'w';
                case 'ʏ': return 'y';
                case 'ᴢ': return 'z';
                default: return c;
            }
        }

        /// <summary>Characters that draw nothing, draw a box in the UI fonts, or stack into "Zalgo" text.</summary>
        static bool Invisible(char c) =>
            (c >= '̀' && c <= 'ͯ') ||   // combining marks
            c == '­' ||                       // soft hyphen
            (c >= '​' && c <= '‏') ||   // zero width, direction marks
            (c >= '‪' && c <= '‮') ||   // direction overrides
            (c >= '⁠' && c <= '⁯') ||   // invisible operators
            (c >= '⃐' && c <= '⃿') ||   // combining marks for symbols (keycaps)
            (c >= '←' && c <= '⯿') ||   // arrows, technical, dingbats, pictographs
            c == 'ㅤ' || c == 'ᅟ' || c == 'ᅠ' || // Hangul fillers (blank names)
            (c >= '' && c <= '') ||   // private use
            (c >= '︀' && c <= '️') ||   // variation selectors (emoji style)
            c == '﻿' || c >= '￰';

        /// <summary>"trooooop !!!!!!" -> "trooop !!!": a run of the same character keeps 3.</summary>
        static string CollapseRuns(string s)
        {
            sb.Clear();
            int run = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                run = i > 0 && char.ToLowerInvariant(s[i - 1]) == char.ToLowerInvariant(c) ? run + 1 : 1;
                if (run <= 3) sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>A message mostly in capitals (6 letters or more) is written in sentence case: nobody shouts on the stream.</summary>
        static string SoftenCaps(string s)
        {
            int letters = 0, upper = 0;
            foreach (char c in s)
            {
                if (!char.IsLetter(c)) continue;
                letters++;
                if (char.IsUpper(c)) upper++;
            }
            if (letters < 6 || upper < letters * 0.7f) return s;
            var chars = s.ToLowerInvariant().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (!char.IsLetter(chars[i])) continue;
                chars[i] = char.ToUpperInvariant(chars[i]);
                break;
            }
            return new string(chars);
        }

        /// <summary>Cut to <paramref name="max"/> characters with an ellipsis, at a space when one is close.</summary>
        static string Shorten(string s, int max)
        {
            if (s.Length <= max) return s;
            int cut = max - 1;
            int space = s.LastIndexOf(' ', cut - 1, Math.Min(cut, 12));
            if (space > max / 2) cut = space;
            return s.Substring(0, cut).TrimEnd(' ', ',', '.', '-', '·') + "…";
        }

        /// <summary>First letter or digit, then stars: the viewer still finds themselves, nobody reads the word.</summary>
        static string Mask(string s)
        {
            foreach (char c in s)
                if (char.IsLetterOrDigit(c))
                    return c + "***";
            return "joueur";
        }

        // ---------- Links, phone numbers, e-mails ----------

        static bool HasLink(string s)
        {
            string t = s.ToLowerInvariant();
            if (t.Contains("http:") || t.Contains("https:") || t.Contains("://") || t.Contains("www.")) return true;
            // "site.com", "discord.gg/abc", "lea@gmail.com": a dot right between a word and a known ending.
            for (int i = 1; i < t.Length - 2; i++)
            {
                if (t[i] != '.' || !char.IsLetterOrDigit(t[i - 1])) continue;
                int j = i + 1;
                while (j < t.Length && t[j] >= 'a' && t[j] <= 'z') j++;
                int length = j - i - 1;
                if (length < 2 || length > 6) continue;
                if (j < t.Length && char.IsLetterOrDigit(t[j])) continue;
                if (tlds.Contains(t.Substring(i + 1, length))) return true;
            }
            // "site point com", "site (dot) fr"
            Words(t);
            for (int i = 1; i < plainWords.Count; i++)
            {
                string a = plainWords[i - 1];
                if ((a == "point" || a == "dot") && tlds.Contains(plainWords[i])) return true;
            }
            return false;
        }

        /// <summary>"user8273645123": the name TikTok gives an account nobody renamed.</summary>
        static bool DefaultHandle(string s)
        {
            if (s.Length < 5 || !s.StartsWith("user", StringComparison.OrdinalIgnoreCase)) return false;
            for (int i = 4; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        /// <summary>At least 8 digits in one run (spaces, dots, dashes, slashes, brackets and "+" allowed between them).</summary>
        static bool HasPhone(string s)
        {
            int digits = 0;
            foreach (char c in s)
            {
                if (c >= '0' && c <= '9')
                {
                    if (++digits >= PhoneDigits) return true;
                }
                else if (c != ' ' && c != '.' && c != '-' && c != '/' && c != '(' && c != ')' && c != '+' && c != ' ') digits = 0;
            }
            return false;
        }

        // ---------- Words ----------

        static bool IsOffensiveClean(string s)
        {
            Words(s);
            for (int i = 0; i < plainWords.Count; i++)
            {
                string plain = plainWords[i];
                if (HitWord(plain, wholePlain)) return true;
                if (!allow.Contains(plain) && HitWord(squeezedWords[i], wholeSqueezed)) return true;
            }
            for (int i = 1; i < plainWords.Count; i++)
            {
                if (pairsPlain.Contains(plainWords[i - 1] + " " + plainWords[i])) return true;
                if (allow.Contains(plainWords[i - 1]) || allow.Contains(plainWords[i])) continue;
                if (pairsSqueezed.Contains(squeezedWords[i - 1] + " " + squeezedWords[i])) return true;
            }
            return false;
        }

        /// <summary>A name glued together ("xXputeXx", "lapute92"): the rare-in-names words, searched inside.</summary>
        static bool NameHasRoot(string s)
        {
            wb.Clear();
            foreach (char c in s) AppendNormalized(wb, c);
            string compact = Letters(wb.ToString());
            string squeezed = Squeeze(compact);
            foreach (var r in nameRoots)
                if (compact.IndexOf(r, StringComparison.Ordinal) >= 0 || squeezed.IndexOf(r, StringComparison.Ordinal) >= 0) return true;
            foreach (var r in roots)
                if (compact.IndexOf(r, StringComparison.Ordinal) >= 0 || squeezed.IndexOf(r, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        static bool HitWord(string w, HashSet<string> whole)
        {
            if (w.Length == 0) return false;
            if (w.IndexOf('*') < 0) return Hit(w, whole);
            // One-star censoring ("f*ck", "b*tch"): try each vowel in the hole.
            foreach (char v in "aeiou")
                if (Hit(w.Replace('*', v), whole)) return true;
            return false;
        }

        static bool Hit(string w, HashSet<string> whole)
        {
            if (whole.Contains(w)) return true;
            for (int i = 0; i < roots.Count; i++)
                if (w.IndexOf(roots[i], StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        /// <summary>
        /// Splits a text into normalized words (<see cref="plainWords"/>) and the same words with repeated letters
        /// squeezed (<see cref="squeezedWords"/>). Pure numbers are not words. Spaced-out letters ("p u t e", "f.u.c.k")
        /// are joined into one more word.
        /// </summary>
        static void Words(string text)
        {
            plainWords.Clear();
            squeezedWords.Clear();
            int n = text.Length, i = 0;
            while (i < n)
            {
                while (i < n && !IsWordChar(text[i])) i++;
                int start = i;
                while (i < n && IsWordChar(text[i])) i++;
                if (i > start) AddWord(text, start, i);
            }

            // Spaced letters: 3 one-letter words or more in a row make a word too.
            int count = plainWords.Count, runStart = -1;
            for (int k = 0; k <= count; k++)
            {
                bool single = k < count && plainWords[k].Length == 1;
                if (single)
                {
                    if (runStart < 0) runStart = k;
                    continue;
                }
                if (runStart >= 0 && k - runStart >= 3)
                {
                    wb.Clear();
                    for (int m = runStart; m < k; m++) wb.Append(plainWords[m]);
                    string joined = wb.ToString();
                    plainWords.Add(joined);
                    squeezedWords.Add(Squeeze(joined));
                }
                runStart = -1;
            }
        }

        static void AddWord(string text, int start, int end)
        {
            // Symbols only count inside a word ("@lea" is a mention, "fuck!" ends with a bang, "f!ck" hides an i).
            while (start < end && IsSymbol(text[start])) start++;
            while (end > start && IsSymbol(text[end - 1])) end--;
            if (end <= start) return;
            bool letter = false;
            for (int k = start; k < end && !letter; k++) letter = char.IsLetter(text[k]);
            if (!letter) return;
            wb.Clear();
            for (int k = start; k < end; k++) AppendNormalized(wb, text[k]);
            string plain = wb.ToString();
            plainWords.Add(plain);
            squeezedWords.Add(Squeeze(plain));
        }

        static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || IsSymbol(c);

        static bool IsSymbol(char c) => c == '@' || c == '$' || c == '€' || c == '!' || c == '|' || c == '*';

        /// <summary>A list word, normalized like a message word.</summary>
        static string NormalizeWord(string w)
        {
            wb.Clear();
            foreach (char c in w) AppendNormalized(wb, c);
            return wb.ToString();
        }

        /// <summary>Lower case, accents folded, leetspeak and Cyrillic / full-width look-alikes read as Latin letters.</summary>
        static void AppendNormalized(StringBuilder to, char c)
        {
            if (c >= '！' && c <= '～') c = (char)(c - 0xFEE0); // full-width forms
            c = char.ToLowerInvariant(c);
            switch (c)
            {
                case 'à': case 'á': case 'â': case 'ä': case 'ã': case 'å': case 'ā': case '4': case '@': case 'а': to.Append('a'); return;
                case 'é': case 'è': case 'ê': case 'ë': case 'ē': case '3': case '€': case 'е': to.Append('e'); return;
                case 'í': case 'ì': case 'î': case 'ï': case 'ı': case '1': case '!': case '|': case 'і': to.Append('i'); return;
                case 'ó': case 'ò': case 'ô': case 'ö': case 'õ': case 'ø': case '0': case 'о': to.Append('o'); return;
                case 'ú': case 'ù': case 'û': case 'ü': to.Append('u'); return;
                case 'ý': case 'ÿ': case 'у': to.Append('y'); return;
                case 'ç': case 'с': to.Append('c'); return;
                case 'ñ': to.Append('n'); return;
                case '5': case '$': case 'ѕ': to.Append('s'); return;
                case '7': case 'т': to.Append('t'); return;
                case '8': case 'в': to.Append('b'); return;
                case 'р': to.Append('p'); return;
                case 'х': to.Append('x'); return;
                case 'к': to.Append('k'); return;
                case 'м': to.Append('m'); return;
                case 'н': to.Append('h'); return;
                case 'ј': to.Append('j'); return;
                case 'œ': to.Append("oe"); return;
                case 'æ': to.Append("ae"); return;
                case 'ß': to.Append("ss"); return;
                default: to.Append(c); return;
            }
        }

        /// <summary>"puuuute" -> "pute": every run of the same character becomes one.</summary>
        static string Squeeze(string s)
        {
            if (s.Length < 2) return s;
            bool runs = false;
            for (int i = 1; i < s.Length && !runs; i++) runs = s[i] == s[i - 1];
            if (!runs) return s;
            var chars = new char[s.Length];
            int n = 0;
            for (int i = 0; i < s.Length; i++)
                if (i == 0 || s[i] != s[i - 1]) chars[n++] = s[i];
            return new string(chars, 0, n);
        }

        static string Letters(string s)
        {
            int n = 0;
            var chars = new char[s.Length];
            foreach (char c in s)
                if (char.IsLetter(c)) chars[n++] = c;
            return new string(chars, 0, n);
        }
    }
}
