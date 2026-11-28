using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survivor
{
    /// <summary>
    /// The show's commentator (Docs/ModeLive.md 21): a voice-over, like a sports channel's, that says what matters out
    /// loud: the round, the result, the rules when they help, the big gifts and the fans by their name, the moments of
    /// the fight (the Patron arrives, it's close, everyone K.O.). It is NOT the Patron (he keeps his lines on screen) and
    /// it never reads what the chat writes (only names, moderated by ChatFilter).
    ///
    /// It is the only host of an unattended live, so it talks little and well (28/11 owner's test: 26 lines in 2 min 40,
    /// "elle s'arrête pas de parler"): one line at a time, 7-9 s of silence after each (key moments excepted), about
    /// 14 s of talking per minute, each kind of line rests after it is said (LiveCommentator.Lines.cs), thanks pooled,
    /// lines that wait too long or come over the budget are dropped, the same sentence never twice in two minutes.
    /// The rest of the air goes to calls to action: how to play, places left, the weapon nobody takes, tapping...
    /// F11 (LiveMode) cycles NORMAL → DISCRET (only the round, the result, the big gifts, everyone K.O.) → COUPÉ.
    /// Settings in survis_config.json: commentateur, voixCommentateur, volumeCommentateur, debitCommentateur.
    ///
    /// Other systems can speak through it: <see cref="Say"/> (free text) and <see cref="Rivalry"/> (LiveRivalry's news).
    /// A call to action also shows on the HUD's ticker while it is said (<see cref="Prompted"/>).
    /// </summary>
    public partial class LiveCommentator : MonoBehaviour
    {
        public enum Mode { Normal, Discret, Coupe }

        /// <summary>Low = welcome / small thanks (only in the quiet moments), Top = the result, everyone K.O., the star gift.</summary>
        public const int Low = 0, Normal = 1, High = 2, Top = 3;

        public static LiveCommentator Instance { get; private set; }

        /// <summary>A call to action the voice starts saying, in the ticker's words ("PLUS QUE 3 PLACES · ÉCRIS TON ARME").</summary>
        public static event Action<string> Prompted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            Prompted = null;
        }

        // ---------- Tuning ----------

        [Tooltip("Silence after a line before the next one (seconds), by priority of the next one: Low, Normal, High, Top.")]
        public float[] gapBefore = { 9f, 7f, 3.5f, 0.8f };
        [Tooltip("DISCRET: the silences above times this.")]
        public float discretGapScale = 1.6f;
        [Tooltip("How long a line may wait before it is dropped (seconds), by priority.")]
        public float[] lifetime = { 5f, 7f, 10f, 16f };
        [Tooltip("Talking seconds per rolling minute. Normal lines pass under it, Low ones under lowShare of it, High ones up to highOverflow over it, Top always.")]
        public float budgetNormal = 14f, budgetDiscret = 7f;
        public float lowShare = 0.6f, highOverflow = 6f;
        [Tooltip("A line said this recently (same text) is not said again (seconds).")]
        public float repeatGuard = 120f;
        [Tooltip("Lines waiting at most (the least important waiting one gives way).")]
        public int maxQueue = 4;
        [Tooltip("Rest of a kind of line with no rest of its own (seconds): no two lines of a kind closer than this.")]
        public float kindRestDefault = 60f;

        // ---------- State ----------

        public Mode CurrentMode { get; private set; } = Mode.Normal;
        /// <summary>The voice engine's problem (French, for the operator panel), or null.</summary>
        public string Problem => voice != null ? voice.Problem : "voix non démarrée";
        public bool Speaking => source && source.isPlaying;

        class Line
        {
            public string text;
            public int priority;
            public string key;
            public float born, expires;
            public bool cacheable;
            /// <summary>What it is about (thanks, streak, cta...): see Kinds in LiveCommentator.Lines.cs.</summary>
            public string kind;
            /// <summary>The ticker's words while it is said (a call to action), or null.</summary>
            public string strip;
        }

        LiveVoice voice;
        AudioSource source;
        string voiceName = "Julie";
        float rate = 1.1f, pitch = 1f;
        readonly List<Line> queue = new();
        readonly Dictionary<string, float> said = new();
        readonly List<Vector2> talked = new(); // (start time, seconds)
        readonly Dictionary<string, AudioClip> cache = new();
        const int CacheMax = 40;
        AudioClip playingClip;
        bool playingCached, synthesizing;
        float lastEnd;
        string currentText;
        readonly Dictionary<string, int> lastVariant = new();
        readonly Dictionary<string, float> kindAt = new();

        LiveRound hooked;

        // ---------- Public ----------

        /// <summary>Free text from another system (already French, names already moderated).</summary>
        public static void Say(string text, int priority = Normal, string key = null)
        {
            if (Instance) Instance.Push(text, priority, key);
        }

        public enum Note { Streak, StreakEnd, Lead, Overtake, WantsCrown, Duel, DuelWon, GoldenTicket, WeaponWar, BestStreak, TopTapper, RecordPerso }

        /// <summary>LiveRivalry's news, as structured facts (the commentator words them for the voice).</summary>
        public static void Rivalry(Note note, LiveViewer a, LiveViewer b = null, int n = 0, string what = null)
        {
            if (!Instance) return;
            try { Instance.OnRivalry(note, a, b, n, what); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>F11: NORMAL → DISCRET → COUPÉ → NORMAL. Returns the toast for the operator.</summary>
        public string CycleMode()
        {
            SetMode(CurrentMode == Mode.Normal ? Mode.Discret : CurrentMode == Mode.Discret ? Mode.Coupe : Mode.Normal);
            return CurrentMode switch
            {
                Mode.Normal => "Commentateur : NORMAL",
                Mode.Discret => "Commentateur : DISCRET (manches, résultats, gros cadeaux)",
                _ => "Commentateur : COUPÉ",
            };
        }

        public void SetMode(Mode mode)
        {
            CurrentMode = mode;
            if (mode == Mode.Coupe)
            {
                queue.Clear();
                if (source && source.isPlaying) source.Stop();
            }
            else if (mode == Mode.Discret) queue.RemoveAll(l => l.priority < High);
        }

        // ---------- Life ----------

        void Awake()
        {
            Instance = this;
            var c = LiveConfig.Current ?? new LiveConfig();
            voiceName = string.IsNullOrWhiteSpace(c.voixCommentateur) ? "Julie" : c.voixCommentateur.Trim();
            rate = Mathf.Clamp(c.debitCommentateur, 0.5f, 3f);
            CurrentMode = ParseMode(c.commentateur);

            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.volume = Mathf.Clamp01(c.volumeCommentateur);
            source.bypassEffects = source.bypassReverbZones = true;
            source.bypassListenerEffects = false; // through the master limiter (Audio/MasterBus.cs) with the game
            // The clips arrive processed and loudness-normalized (Audio/VoiceDsp.cs): this is the fader, 0.9 = -17 against the SFX mix.
            source.ignoreListenerPause = true;

            voice = new LiveVoice(); // started even when COUPÉ: F11 brings it back at once
            Debug.Log($"[SURVIS] Commentateur : {CurrentMode}, voix {voiceName}, débit {rate:0.00}, volume {source.volume:0.00}. F11 pour changer.");
        }

        static Mode ParseMode(string s)
        {
            s = (s ?? "").Trim().ToLowerInvariant();
            if (s.StartsWith("disc")) return Mode.Discret;
            if (s.StartsWith("coup") || s == "off" || s == "non" || s == "false") return Mode.Coupe;
            return Mode.Normal;
        }

        void OnEnable() => SubscribeLines();

        void OnDisable()
        {
            UnsubscribeLines();
            Unhook();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            voice?.Dispose();
            voice = null;
            foreach (var clip in cache.Values) if (clip) Destroy(clip);
            cache.Clear();
            if (playingClip && !playingCached) Destroy(playingClip);
        }

        void OnApplicationQuit()
        {
            voice?.Dispose();
            voice = null;
        }

        void Update()
        {
            float now = Time.unscaledTime;
            try
            {
                voice?.Update();
                Hook();
                if (hooked) Watch(hooked, now);
                Speak(now);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ---------- The queue ----------

        void Push(string text, int priority, string key = null, bool cacheable = false, string kind = null, string strip = null)
        {
            if (CurrentMode == Mode.Coupe) return;
            if (CurrentMode == Mode.Discret && priority < High) return;
            text = Speakable(text);
            if (text.Length == 0) return;
            float now = Time.unscaledTime;
            if (priority < Top && said.TryGetValue(text, out float at) && now - at < repeatGuard) return;
            if (priority < Top && Resting(kind, now)) return;
            // Over the budget, a small line is not even queued: it would only wait and go stale.
            if (TalkedLastMinute(now) >= BudgetFor(priority)) return;
            if (key != null)
                for (int i = queue.Count - 1; i >= 0; i--)
                    if (queue[i].key == key) queue.RemoveAt(i);
            queue.Add(new Line
            {
                text = text,
                priority = priority,
                key = key,
                born = now,
                expires = now + lifetime[Mathf.Clamp(priority, 0, lifetime.Length - 1)],
                cacheable = cacheable,
                kind = kind,
                strip = strip,
            });
            while (queue.Count > Mathf.Max(1, maxQueue))
            {
                // The least important, then the oldest, gives way.
                int drop = 0;
                for (int i = 1; i < queue.Count; i++)
                    if (queue[i].priority < queue[drop].priority || (queue[i].priority == queue[drop].priority && queue[i].born < queue[drop].born)) drop = i;
                queue.RemoveAt(drop);
            }
        }

        void Speak(float now)
        {
            if (playingClip && !source.isPlaying)
            {
                if (!playingCached) Destroy(playingClip);
                playingClip = null;
                lastEnd = now;
            }
            for (int i = queue.Count - 1; i >= 0; i--)
                if (now > queue[i].expires) queue.RemoveAt(i);
            if (CurrentMode == Mode.Coupe || voice == null || !voice.Available) return;
            if (synthesizing || source.isPlaying || queue.Count == 0) return;

            float talking = TalkedLastMinute(now);
            Line best = null;
            foreach (var l in queue)
            {
                if (talking >= BudgetFor(l.priority)) continue;
                if (now - lastEnd < Gap(l.priority)) continue;
                if (l.priority < Top && Resting(l.kind, now)) continue;
                if (best == null || l.priority > best.priority || (l.priority == best.priority && l.born < best.born)) best = l;
            }
            if (best == null) return;
            queue.Remove(best);
            said[best.text] = now;
            if (said.Count > 200) said.Clear();
            MarkKind(best.kind, now);
            RaiseSpoke(best.kind, best.strip ?? best.key); // the live's data recorder (LiveStats, LiveCommentator.Stats.cs)
            currentText = best.text;
            if (best.strip != null)
            {
                try { Prompted?.Invoke(best.strip); }
                catch (Exception e) { Debug.LogException(e); }
            }

            if (best.cacheable && cache.TryGetValue(best.text, out var cached) && cached)
            {
                Play(cached, true, now);
                return;
            }
            synthesizing = true;
            var line = best;
            float asked = now;
            voice.Speak(line.text, voiceName, rate, pitch, clip =>
            {
                synthesizing = false;
                if (!clip) return;
                if (!this || CurrentMode == Mode.Coupe || Time.unscaledTime - asked > 3f)
                {
                    Destroy(clip); // too late: the moment is gone
                    return;
                }
                bool keep = line.cacheable && cache.Count < CacheMax;
                if (keep) cache[line.text] = clip;
                Play(clip, keep, Time.unscaledTime);
            });
        }

        void Play(AudioClip clip, bool cached, float now)
        {
            if (source.isPlaying) source.Stop();
            if (playingClip && !playingCached && playingClip != clip) Destroy(playingClip);
            playingClip = clip;
            playingCached = cached;
            source.clip = clip;
            source.Play();
            talked.Add(new Vector2(now, clip.length));
            SFX.VoiceDuckUntil = now + clip.length + 0.2f;
            // Also in the exe: Player.log is the only way to check afterwards what the voice said during an unattended live.
            Debug.Log($"[SURVIS] {DateTime.Now:HH:mm:ss} commentateur : « {currentText} » ({clip.length:0.0} s)");
        }

        float TalkedLastMinute(float now)
        {
            // In the order they were said: the old ones are at the front.
            int old = 0;
            while (old < talked.Count && now - talked[old].x > 60f) old++;
            if (old > 0) talked.RemoveRange(0, old);
            float s = 0f;
            foreach (var t in talked) s += t.y;
            return s;
        }

        float Budget => CurrentMode == Mode.Discret ? budgetDiscret : budgetNormal;

        /// <summary>The talking seconds of the last minute under which a line of this priority may still be said.</summary>
        float BudgetFor(int priority) =>
            priority >= Top ? float.MaxValue : priority == High ? Budget + highOverflow : priority == Normal ? Budget : Budget * lowShare;

        /// <summary>The silence a line of this priority needs after the last one.</summary>
        float Gap(int priority) =>
            gapBefore[Mathf.Clamp(priority, 0, gapBefore.Length - 1)] * (CurrentMode == Mode.Discret ? discretGapScale : 1f);

        /// <summary>Seconds since the voice last stopped (0 while it speaks).</summary>
        float SilentFor(float now) => synthesizing || (source && source.isPlaying) ? 0f : now - lastEnd;

        /// <summary>
        /// For the polled lines (calls to action...): true when a line of this priority would be said at once (the mode lets
        /// it through, the budget has room, nothing as important waits, the silence is long enough). Else it is not made.
        /// </summary>
        bool Room(int priority, float now, bool discretOk = false)
        {
            if (CurrentMode == Mode.Coupe || (CurrentMode == Mode.Discret && priority < High && !discretOk)) return false;
            if (voice == null || !voice.Available || synthesizing || (source && source.isPlaying)) return false;
            if (now - lastEnd < Gap(priority) || TalkedLastMinute(now) >= BudgetFor(priority)) return false;
            foreach (var l in queue)
                if (l.priority >= priority) return false;
            return true;
        }

        // ---------- The round ----------

        void Hook()
        {
            var round = LiveRound.Instance;
            if (round == hooked) return;
            Unhook();
            hooked = round;
            if (!round) return;
            round.PhaseChanged += OnPhase;
            round.RoundEnded += OnRoundEnded;
            // Joined in the middle of a round (a late start): say where we are.
            OnPhase(round.Phase);
        }

        void Unhook()
        {
            if (!ReferenceEquals(hooked, null))
            {
                hooked.PhaseChanged -= OnPhase;
                hooked.RoundEnded -= OnRoundEnded;
            }
            hooked = null;
        }

        // ---------- Words (the lines themselves: LiveCommentator.Lines.cs) ----------

        static readonly StringBuilder sb = new(64);

        /// <summary>
        /// A viewer's name as the voice should say it, or null when it should not be said (masked by the filter, empty).
        /// Moderated first (ChatFilter.Name), then made sayable by LiveSpeech.Name: "yanis2k8" → "Yaniss",
        /// "ilyes_ttv" → "Iliesse", "zoe92" → "Zoé 92", "XxDARKxX" → "Darke", "user8273645" → "Youzeur".
        /// </summary>
        public static string Spoken(LiveViewer v, int max = 16)
        {
            if (v == null) return null;
            string s = ChatFilter.Name(v.name);
            if (string.IsNullOrEmpty(s) || s.IndexOf('*') >= 0 || s == "joueur") return null;
            return LiveSpeech.Name(s, max);
        }

        /// <summary>A line as the voice reads it: no "@", no emoji or symbol, "·" is a comma, "_" a space.</summary>
        static string Speakable(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            sb.Clear();
            foreach (char c in text)
            {
                if (char.IsLetterOrDigit(c) || c == ' ' || c == ',' || c == '.' || c == '!' || c == '?' || c == '\'' || c == ':' || c == '-' || c == '’') sb.Append(c);
                else if (c == '·' || c == ';') sb.Append(',');
                else if (c == '_' || c == '\n' || c == '\t') sb.Append(' ');
                else if (c == '%') sb.Append(" pour cent");
                // everything else (emoji, @, #, «», symbols) is dropped
            }
            string s = sb.ToString();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            return s.Trim(' ', ',');
        }
    }
}
