using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// LiveStats' files: the folder, the salt, the session marker (crash detection), the JSON lines and the writer thread.
    /// The main thread only builds short strings; every disk write runs on a pool thread under <see cref="fileLock"/>
    /// (at quit: on the main thread, after the one in flight).
    /// </summary>
    public partial class LiveStats
    {
        /// <summary>After this many minutes without a session, a new launch is a new live (else the same live, restarted).</summary>
        const double SameLiveGapMinutes = 20;
        const string MarkerName = ".derniere_session.txt";
        const string SaltName = ".sel";

        bool opened;
        string folder, jsonlPath, reportPath, liveId, stamp;
        bool restarted;
        readonly object pendingLock = new();
        readonly object fileLock = new();
        List<string> pending = new(256);
        int writeFailures;
        string salt;
        SHA256 sha;
        static readonly UTF8Encoding Utf8 = new(false);

        /// <summary>The folder of the live data files (Application.persistentDataPath/lives).</summary>
        public static string Folder => Path.Combine(Application.persistentDataPath, "lives");

        void OpenFiles(LiveConfig config)
        {
            folder = Folder;
            Directory.CreateDirectory(folder);
            salt = LoadSalt();
            sha = SHA256.Create();

            var now = DateTime.Now;
            stamp = now.ToString("yyyy-MM-dd_HH-mm", CultureInfo.InvariantCulture);
            string name = stamp;
            for (int i = 2; File.Exists(Path.Combine(folder, name + ".jsonl")); i++) name = stamp + "_" + i;
            stamp = name;
            jsonlPath = Path.Combine(folder, stamp + ".jsonl");
            reportPath = Path.Combine(folder, "rapport_" + stamp + ".md");

            // The last session: a launch soon after it continues the same live; one that ended without a clean quit crashed.
            liveId = stamp;
            string prevFile = null, prevLive = null;
            bool prevClean = true;
            double gapMin = -1;
            try
            {
                string marker = Path.Combine(folder, MarkerName);
                if (File.Exists(marker))
                {
                    var kv = new Dictionary<string, string>();
                    foreach (var line in File.ReadAllLines(marker, Utf8))
                    {
                        int eq = line.IndexOf('=');
                        if (eq > 0) kv[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                    }
                    kv.TryGetValue("fichier", out prevFile);
                    kv.TryGetValue("live", out prevLive);
                    prevClean = kv.TryGetValue("propre", out var p) && p == "1";
                    if (kv.TryGetValue("dernier", out var last) &&
                        DateTime.TryParseExact(last, "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var lastAt))
                        gapMin = (now - lastAt).TotalMinutes;
                }
            }
            catch (Exception e) { Debug.LogWarning($"[SURVIS] Statistiques : session précédente illisible ({e.Message})."); }
            if (gapMin >= 0 && gapMin < SameLiveGapMinutes && !string.IsNullOrEmpty(prevLive)) liveId = prevLive;
            restarted = prevFile != null && !prevClean;
            opened = true;

            string exe = "", exeDate = "";
            try
            {
                exe = Environment.GetCommandLineArgs()[0];
                if (!Application.isEditor && File.Exists(exe)) exeDate = File.GetLastWriteTime(exe).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
            }
            catch (Exception) { /* no exe path on this platform */ }

            var round = GetComponent<LiveRound>();
            var w = Rec("session");
            w.Str("live", liveId).Str("fichier", Path.GetFileName(jsonlPath)).Str("debut", Iso(now))
             .Str("version", Application.version).Str("unity", Application.unityVersion).Str("dateExe", exeDate)
             .Bool("editeur", Application.isEditor).Bool("test", Application.isEditor || !config.HasRealPlatform)
             .Str("ecran", $"{Screen.width}x{Screen.height}")
             .Bool("relanceApresArret", restarted).Str("precedent", prevFile ?? "").Bool("precedentPropre", prevClean)
             .Num("ecartMin", (float)gapMin, 1)
             .Obj("config")
                 .Bool("tiktok", config.tiktok).Str("tiktokSource", config.tiktokSource).Bool("twitch", !string.IsNullOrWhiteSpace(config.twitchChannel))
                 .Bool("simulateur", config.simulator).Bool("inscriptionParArme", config.inscriptionParArme)
                 .Str("commentateur", config.commentateur).Str("voix", config.voixCommentateur)
                 .Num("volume", config.volumeCommentateur, 2).Num("debit", config.debitCommentateur, 2).Num("windowHeight", config.windowHeight)
             .End();
            if (round)
                w.Obj("manche").Num("inscriptions", round.inscriptionsTime, 0).Num("show", round.showTime, 0)
                 .Num("patron", round.patronTime, 0).Num("coupez", round.coupezTime, 0).Num("maxCandidats", round.maxCandidates)
                 .Num("patronDurete", round.patronHardness, 2).End();
            Emit(w);
            if (restarted)
                Emit(Rec("restart").Str("precedent", prevFile).Num("ecartMin", (float)gapMin, 1)
                    .Str("info", "la session précédente s'est arrêtée sans quitter proprement (plantage, fermeture forcée ou coupure)"));
            WriteMarker(false);
            FlushNow(true);
            Debug.Log($"[SURVIS] Statistiques du live : {jsonlPath}" + (restarted ? " (relance après un arrêt inattendu)" : ""));
        }

        string LoadSalt()
        {
            string path = Path.Combine(folder, SaltName);
            try
            {
                if (File.Exists(path))
                {
                    string s = File.ReadAllText(path, Utf8).Trim();
                    if (s.Length >= 16) return s;
                }
                var bytes = new byte[16];
                using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
                string fresh = Hex(bytes, 16);
                File.WriteAllText(path, fresh, Utf8);
                return fresh;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SURVIS] Statistiques : sel introuvable ({e.Message}), comptage d'une live à l'autre impossible.");
                return Guid.NewGuid().ToString("N");
            }
        }

        /// <summary>The viewer's id, salted and hashed: 12 hex characters, the same in every live of this PC.</summary>
        string Hash(string id)
        {
            var bytes = sha.ComputeHash(Utf8.GetBytes(salt + "|" + id));
            return Hex(bytes, 6);
        }

        static string Hex(byte[] bytes, int count)
        {
            var sb = new StringBuilder(count * 2);
            for (int i = 0; i < count && i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2"));
            return sb.ToString();
        }

        static string Iso(DateTime t) => t.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);

        // ---------- Records ----------

        JsonLine Rec(string type)
        {
            var w = new JsonLine();
            w.Str("t", type).Str("ts", Iso(DateTime.Now)).Num("s", Time.unscaledTime - sessionStartT, 0);
            return w;
        }

        void Emit(JsonLine w)
        {
            if (!opened) return;
            string line = w.Done();
            lock (pendingLock)
            {
                // A disk that refuses writes for hours must not grow the memory: the oldest lines go.
                if (pending.Count > 20000) pending.RemoveRange(0, 5000);
                pending.Add(line);
            }
        }

        /// <summary>
        /// Appends the pending lines and refreshes the marker: on a pool thread, or now (<paramref name="sync"/>, at quit).
        /// The lines are taken under the file lock, so writes always land in order.
        /// </summary>
        void FlushNow(bool sync)
        {
            if (!opened) return;
            if (sync) DrainToDisk(true);
            else ThreadPool.QueueUserWorkItem(_ => DrainToDisk(false));
        }

        void DrainToDisk(bool sync)
        {
            lock (fileLock)
            {
                List<string> batch;
                lock (pendingLock)
                {
                    batch = pending;
                    pending = new List<string>(Mathf.Max(64, batch.Count));
                }
                try
                {
                    if (batch.Count > 0)
                    {
                        var sb = new StringBuilder(batch.Count * 160);
                        foreach (var l in batch) sb.Append(l).Append('\n');
                        File.AppendAllText(jsonlPath, sb.ToString(), Utf8);
                    }
                    // A late pool write must not mark a cleanly closed session as still running.
                    if (sync || !closed) File.WriteAllText(Path.Combine(folder, MarkerName), MarkerText(closed), Utf8);
                }
                catch (Exception e)
                {
                    if (Interlocked.Increment(ref writeFailures) <= 3)
                        Debug.LogWarning($"[SURVIS] Statistiques : écriture impossible ({e.Message}).");
                }
            }
        }

        string MarkerText(bool clean) =>
            $"fichier={Path.GetFileName(jsonlPath)}\nlive={liveId}\ndernier={Iso(DateTime.Now)}\npropre={(clean ? 1 : 0)}\n";

        void WriteMarker(bool clean)
        {
            string text = MarkerText(clean), dir = folder;
            lock (fileLock)
            {
                try { File.WriteAllText(Path.Combine(dir, MarkerName), text, Utf8); }
                catch (Exception) { /* next flush retries */ }
            }
        }

        /// <summary>Clean quit: the marker says so (a launch right after continues the same live, without a "restart").</summary>
        void ClearMarker() => WriteMarker(true);

        /// <summary>Writes the report (a few KB) on a pool thread, or now at quit.</summary>
        void WriteText(string path, string text, bool sync)
        {
            void Write()
            {
                lock (fileLock)
                {
                    try
                    {
                        string tmp = path + ".tmp";
                        File.WriteAllText(tmp, text, Utf8);
                        if (File.Exists(path)) File.Delete(path);
                        File.Move(tmp, path);
                    }
                    catch (Exception e)
                    {
                        if (Interlocked.Increment(ref writeFailures) <= 3)
                            Debug.LogWarning($"[SURVIS] Statistiques : rapport non écrit ({e.Message}).");
                    }
                }
            }
            if (sync) Write();
            else ThreadPool.QueueUserWorkItem(_ => Write());
        }

        // ---------- A tiny JSON writer (one object per line) ----------

        /// <summary>Builds one JSON object; keys are ours (plain ASCII), string values are escaped.</summary>
        public class JsonLine
        {
            readonly StringBuilder sb = new(256);
            readonly Stack<bool> first = new();

            public JsonLine()
            {
                sb.Append('{');
                first.Push(true);
            }

            void Key(string key)
            {
                bool f = first.Pop();
                if (!f) sb.Append(',');
                first.Push(false);
                sb.Append('"').Append(key).Append("\":");
            }

            public JsonLine Str(string key, string value)
            {
                Key(key);
                Escape(value ?? "");
                return this;
            }

            public JsonLine Num(string key, int value)
            {
                Key(key);
                sb.Append(value.ToString(CultureInfo.InvariantCulture));
                return this;
            }

            public JsonLine Num(string key, float value, int decimals)
            {
                Key(key);
                if (float.IsNaN(value) || float.IsInfinity(value)) value = 0f;
                sb.Append(Math.Round(value, decimals).ToString(CultureInfo.InvariantCulture));
                return this;
            }

            public JsonLine Bool(string key, bool value)
            {
                Key(key);
                sb.Append(value ? "true" : "false");
                return this;
            }

            public JsonLine Obj(string key)
            {
                Key(key);
                sb.Append('{');
                first.Push(true);
                return this;
            }

            public JsonLine End()
            {
                if (first.Count <= 1) return this;
                first.Pop();
                sb.Append('}');
                return this;
            }

            public JsonLine Map(string key, Dictionary<string, int> map)
            {
                Obj(key);
                if (map != null)
                    foreach (var kv in map) Num(kv.Key, kv.Value);
                return End();
            }

            public JsonLine List(string key, List<string> items)
            {
                Key(key);
                sb.Append('[');
                if (items != null)
                    for (int i = 0; i < items.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        Escape(items[i] ?? "");
                    }
                sb.Append(']');
                return this;
            }

            public string Done()
            {
                while (first.Count > 1) End();
                sb.Append('}');
                return sb.ToString();
            }

            void Escape(string s)
            {
                sb.Append('"');
                foreach (char c in s)
                {
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                            else sb.Append(c);
                            break;
                    }
                }
                sb.Append('"');
            }
        }
    }
}
