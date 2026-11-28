using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// The live's data recorder (Docs/ModeLive.md 22): after each live, what worked and what to change. LiveMode adds it.
    ///
    /// What it writes, in Application.persistentDataPath/lives/ (the exe: %USERPROFILE%/AppData/LocalLow/DefaultCompany/SURVIS/lives):
    /// - "yyyy-MM-dd_HH-mm.jsonl": one JSON object per line, append-only, flushed every minute (a crash loses one minute
    ///   at most). Record types ("t"): session, min, hour, round, say, conn, gift, viewer, restart, end. Tools/RapportLives/rapport.js
    ///   compares the lives.
    /// - "rapport_yyyy-MM-dd_HH-mm.md": a French summary for the owner, rewritten every 10 minutes and at quit.
    ///
    /// Privacy: no chat text is ever stored; a viewer is a salted hash (salt in lives/.sel, never leaves the PC), so the
    /// same viewer can be counted across lives without their id in the files. Only the .md report has a top 10 of display
    /// names (ChatFilter.Name, moderated) for the owner.
    ///
    /// Cost: counters per event, one small JSON line per minute / round / spoken line, file writes on a pool thread.
    /// Memory is bounded: per-minute counters are cleared, the per-viewer table is capped (<see cref="MaxViewers"/>).
    /// </summary>
    public partial class LiveStats : MonoBehaviour
    {
        public static LiveStats Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        const int MaxViewers = 50000;
        const int MaxMinutes = 3000;
        const int MaxRounds = 2000;
        /// <summary>Seconds after a spoken line during which the chat's messages count for it.</summary>
        const float AfterLine = 20f;
        /// <summary>Report rewrite period (seconds).</summary>
        const float ReportEvery = 600f;

        // ---------- Per viewer (bounded) ----------

        class ViewerStat
        {
            public string hash;
            public string name;
            public float firstSeen;
            public float firstMsg = -1f;
            public int msgs, likes, coins, rounds, joins;
            /// <summary>First live ever (LiveProfiles), read when first seen.</summary>
            public bool newcomer;
        }

        readonly Dictionary<string, ViewerStat> viewers = new();

        // ---------- The current minute ----------

        readonly HashSet<string> minuteActive = new();
        readonly HashSet<string> minuteChatters = new();
        int mMsgs, mLikes, mGifts, mCoins, mFollows, mShares, mJoins, mFirstJoins, mArrivals, mNewViewers, mSpectacles, mSpoken, mFanClub, mSubs;
        int mFrames, mHitches;
        float mTime, mWorst;
        int mErrBase, mWarnBase;
        int curMinute = -1;
        DateTime minuteStart;

        // ---------- The current hour ----------

        class HourStat
        {
            public DateTime start;
            public int msgs, likes, coins, gifts, joins, rounds, chatWins, follows, shares, minutes;
            public int uniques, chatters;
            public float fpsSum;
        }

        readonly HashSet<string> hourActive = new();
        readonly HashSet<string> hourChatters = new();
        HourStat hour;
        readonly List<HourStat> hours = new();

        // ---------- Minute history (for the report: quiet periods, fps) ----------

        struct MinuteStat
        {
            public DateTime at;
            public int msgs, uniques, candidates, waiting;
            public float fps, worstMs;
            public bool silentSource;
        }

        readonly List<MinuteStat> minutes = new();

        // ---------- Totals ----------

        int totMsgs, totLikes, totGifts, totCoins, totFollows, totShares, totJoins, totArrivals, totSpectacles, totFanClub, totSubs;
        int bigGifts;
        int disconnects, reconnects, silentMinutes;
        readonly Dictionary<string, bool> platformUp = new();
        float fpsSum;
        int fpsMinutes;
        float worstFrameMs;

        // ---------- Rounds ----------

        class RoundStat
        {
            public int n;
            public DateTime start;
            public float startT, phaseT;
            public LivePhase phase;
            public float ins, show, patron;
            public int candidatesAtShow, patronLevel = 1;
            public readonly Dictionary<string, int> weapons = new();
            public readonly HashSet<string> chatters = new();
            public int msgs, likes, coins, gifts;
            // At the end:
            public bool done, chatWon, lostInShow;
            public int kills, mvpKills, players, newcomers, returning, firstRoundOfLive;
            public float duration;
        }

        RoundStat curRound;
        readonly List<RoundStat> rounds = new();
        readonly Dictionary<string, int> weaponPicks = new();
        readonly Dictionary<string, int> weaponKills = new();
        readonly Dictionary<string, int> weaponHolders = new();

        // ---------- Commentator ----------

        class PendingLine
        {
            public string kind, id;
            public float at;
            public int msgsAt;
            public float baseline;
            public LivePhase phase;
        }

        class KindStat
        {
            public int count;
            public float after, baseline;
        }

        readonly List<PendingLine> pendingLines = new();
        readonly Dictionary<string, KindStat> kinds = new();
        readonly Dictionary<string, KindStat> ctaIds = new();
        /// <summary>Messages per second, one slot a second over the last 2 minutes (the baseline before a line).</summary>
        readonly int[] msgRing = new int[120];
        int ringSecond = -1;
        /// <summary>The commentator's Spoke hook fired at least once: its log lines are no longer counted as a fallback.</summary>
        bool realSpoke;

        // ---------- Errors (log callback can run on any thread) ----------

        static int errors, warnings, exceptions, voiceRestarts, voiceGaveUp;
        static readonly object errLock = new();
        static readonly Dictionary<string, int> errorKinds = new();

        // ---------- Hooks ----------

        LiveRound hookedRound;
        LiveGifts hookedGifts;
        TikTokBridge tiktok;
        LiveCommentator commentator;
        bool includeSim;
        float sessionStartT;
        DateTime sessionStart;
        float nextSecond, nextReport;
        volatile bool closed;

        void Awake()
        {
            Instance = this;
            errors = warnings = exceptions = voiceRestarts = voiceGaveUp = 0;
            lock (errLock) errorKinds.Clear();
            Application.logMessageReceivedThreaded += OnLog;
        }

        void Start()
        {
            try
            {
                sessionStart = DateTime.Now;
                sessionStartT = Time.unscaledTime;
                var config = LiveConfig.Current ?? new LiveConfig();
                // A real audience is plugged in: an unlocked simulator's fake viewers would pollute the numbers.
                includeSim = !config.HasRealPlatform;
                tiktok = GetComponent<TikTokBridge>();
                commentator = GetComponent<LiveCommentator>();

                LiveEvents.Commented += OnCommented;
                LiveEvents.Joined += OnJoined;
                LiveEvents.Arrived += OnArrived;
                LiveEvents.Liked += OnLiked;
                LiveEvents.Gifted += OnGifted;
                LiveEvents.Followed += OnFollowed;
                LiveEvents.Shared += OnShared;
                LiveEvents.JoinedFanClub += OnFanClub;
                LiveEvents.Subscribed += OnSubscribed;
                LiveEvents.ConnectionChanged += OnConnection;
                LiveCommentator.Spoke += OnSpoke;

                OpenFiles(config);
                StartMinute(DateTime.Now);
                StartHour(DateTime.Now);
                nextReport = Time.unscaledTime + ReportEvery;
                Hook();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SURVIS] Statistiques du live désactivées : {e.Message}");
                enabled = false;
            }
        }

        void OnDestroy()
        {
            Close("arret");
            Application.logMessageReceivedThreaded -= OnLog;
            LiveEvents.Commented -= OnCommented;
            LiveEvents.Joined -= OnJoined;
            LiveEvents.Arrived -= OnArrived;
            LiveEvents.Liked -= OnLiked;
            LiveEvents.Gifted -= OnGifted;
            LiveEvents.Followed -= OnFollowed;
            LiveEvents.Shared -= OnShared;
            LiveEvents.JoinedFanClub -= OnFanClub;
            LiveEvents.Subscribed -= OnSubscribed;
            LiveEvents.ConnectionChanged -= OnConnection;
            LiveCommentator.Spoke -= OnSpoke;
            Unhook();
            if (Instance == this) Instance = null;
        }

        void OnApplicationQuit() => Close("quit");

        /// <summary>Last minute, round so far, report and the "end" record, written at once (idempotent). LiveMode calls it at quit.</summary>
        public void Close(string reason)
        {
            if (closed || !opened) return;
            closed = true;
            try
            {
                ResolveLines(Time.unscaledTime, true);
                CloseMinute(DateTime.Now);
                CloseHour();
                var w = Rec("end");
                w.Str("reason", reason).Num("dureeMin", (float)(DateTime.Now - sessionStart).TotalMinutes, 1)
                 .Num("msgs", totMsgs).Num("uniques", viewers.Count).Num("manches", CountDone())
                 .Num("erreurs", errors + exceptions).Num("avert", warnings);
                Emit(w);
                WriteReport(true);
                FlushNow(true);
                ClearMarker();
            }
            catch (Exception e) { Debug.LogWarning($"[SURVIS] Statistiques : fin d'écriture impossible ({e.Message})."); }
        }

        // ---------- Frame ----------

        void Update()
        {
            if (!opened || closed) return;
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;
            if (now - sessionStartT > 5f) // the first seconds load the set
            {
                mFrames++;
                mTime += dt;
                if (dt > mWorst) mWorst = dt;
                if (dt > 0.1f) mHitches++;
            }
            if (now < nextSecond) return;
            nextSecond = now + 1f;
            try { EverySecond(now); }
            catch (Exception e) { Debug.LogException(e); }
        }

        void EverySecond(float now)
        {
            Hook();
            int sec = Mathf.FloorToInt(now);
            if (sec != ringSecond)
            {
                // Clear the slots skipped since the last tick.
                int from = ringSecond < 0 ? sec : ringSecond + 1;
                for (int s = from; s <= sec && s - from < msgRing.Length; s++) msgRing[((s % msgRing.Length) + msgRing.Length) % msgRing.Length] = 0;
                ringSecond = sec;
            }
            ResolveLines(now, false);

            var wall = DateTime.Now;
            if (wall.Minute != curMinute)
            {
                CloseMinute(wall);
                if (wall.Hour != hour.start.Hour || wall.Date != hour.start.Date)
                {
                    CloseHour();
                    StartHour(wall);
                }
                StartMinute(wall);
                FlushNow(false);
            }
            if (now >= nextReport)
            {
                nextReport = now + ReportEvery;
                WriteReport(false);
            }
        }

        void Hook()
        {
            var round = LiveRound.Instance;
            if (round != hookedRound)
            {
                if (!ReferenceEquals(hookedRound, null))
                {
                    hookedRound.PhaseChanged -= OnPhase;
                    hookedRound.RoundEnded -= OnRoundEnded;
                }
                hookedRound = round;
                if (round)
                {
                    round.PhaseChanged += OnPhase;
                    round.RoundEnded += OnRoundEnded;
                    if (curRound == null) BeginRoundStat(round.Round, round.Phase);
                }
            }
            var gifts = LiveGifts.Instance;
            if (gifts != hookedGifts)
            {
                if (!ReferenceEquals(hookedGifts, null)) hookedGifts.SpectacleStarted -= OnSpectacle;
                hookedGifts = gifts;
                if (gifts) gifts.SpectacleStarted += OnSpectacle;
            }
        }

        void Unhook()
        {
            if (!ReferenceEquals(hookedRound, null))
            {
                hookedRound.PhaseChanged -= OnPhase;
                hookedRound.RoundEnded -= OnRoundEnded;
            }
            if (!ReferenceEquals(hookedGifts, null)) hookedGifts.SpectacleStarted -= OnSpectacle;
            hookedRound = null;
            hookedGifts = null;
        }

        // ---------- Viewers ----------

        bool Counts(LiveViewer v) => v != null && !string.IsNullOrEmpty(v.id) && (includeSim || v.platform != "sim");

        ViewerStat Seen(LiveViewer v)
        {
            if (viewers.TryGetValue(v.id, out var s))
            {
                if (!string.IsNullOrEmpty(v.name)) s.name = v.name;
                return s;
            }
            if (viewers.Count >= MaxViewers) return null;
            s = new ViewerStat { hash = Hash(v.id), name = v.name, firstSeen = Time.unscaledTime, newcomer = LiveProfiles.IsNewcomer(v) };
            viewers[v.id] = s;
            mNewViewers++;
            Emit(Rec("viewer").Str("h", s.hash).Bool("nouveau", s.newcomer).Str("plateforme", v.platform));
            return s;
        }

        void Active(LiveViewer v)
        {
            minuteActive.Add(v.id);
            hourActive.Add(v.id);
        }

        void OnCommented(LiveViewer v, string text)
        {
            if (!Counts(v)) return;
            var s = Seen(v);
            Active(v);
            minuteChatters.Add(v.id);
            hourChatters.Add(v.id);
            mMsgs++;
            totMsgs++;
            if (hour != null) hour.msgs++;
            if (ringSecond >= 0) msgRing[ringSecond % msgRing.Length]++;
            if (s != null)
            {
                s.msgs++;
                if (s.firstMsg < 0f) s.firstMsg = Time.unscaledTime;
            }
            if (curRound != null)
            {
                curRound.msgs++;
                curRound.chatters.Add(v.id);
            }
        }

        void OnJoined(LiveViewer v)
        {
            if (!Counts(v)) return;
            var s = Seen(v);
            Active(v);
            mJoins++;
            totJoins++;
            if (hour != null) hour.joins++;
            if (s != null)
            {
                if (s.joins == 0) mFirstJoins++;
                s.joins++;
            }
        }

        void OnArrived(LiveViewer v)
        {
            if (!Counts(v)) return;
            Seen(v);
            mArrivals++;
            totArrivals++;
        }

        void OnLiked(LiveViewer v, int count)
        {
            if (!Counts(v)) return;
            var s = Seen(v);
            Active(v);
            mLikes += count;
            totLikes += count;
            if (hour != null) hour.likes += count;
            if (s != null) s.likes += count;
            if (curRound != null) curRound.likes += count;
        }

        void OnGifted(LiveGift g)
        {
            if (g == null || !Counts(g.viewer)) return;
            var s = Seen(g.viewer);
            Active(g.viewer);
            int coins = g.TotalCoins;
            mGifts++;
            mCoins += coins;
            totGifts++;
            totCoins += coins;
            if (hour != null)
            {
                hour.gifts++;
                hour.coins += coins;
            }
            if (s != null) s.coins += coins;
            if (curRound != null)
            {
                curRound.gifts++;
                curRound.coins += coins;
            }
            if (coins >= 500)
            {
                bigGifts++;
                Emit(Rec("gift").Str("cadeau", g.giftName).Num("pieces", coins).Str("phase", Phase()));
            }
        }

        void OnFollowed(LiveViewer v)
        {
            if (!Counts(v)) return;
            Seen(v);
            mFollows++;
            totFollows++;
            if (hour != null) hour.follows++;
        }

        void OnShared(LiveViewer v)
        {
            if (!Counts(v)) return;
            Seen(v);
            mShares++;
            totShares++;
            if (hour != null) hour.shares++;
        }

        void OnFanClub(LiveViewer v)
        {
            if (!Counts(v)) return;
            mFanClub++;
            totFanClub++;
        }

        void OnSubscribed(LiveViewer v, int months)
        {
            if (!Counts(v)) return;
            mSubs++;
            totSubs++;
        }

        void OnSpectacle(LiveViewer v, int tier)
        {
            mSpectacles++;
            totSpectacles++;
        }

        void OnConnection(string platform, bool connected, string message)
        {
            platform ??= "?";
            bool had = platformUp.TryGetValue(platform, out bool was);
            if (had && was && !connected) disconnects++;
            if (had && !was && connected) reconnects++;
            platformUp[platform] = connected;
            // The message is the adapter's own French status (an address, a reason): no viewer data in it.
            Emit(Rec("conn").Str("plateforme", platform).Bool("connecte", connected).Str("info", Cut(message, 80)));
        }

        // ---------- Rounds ----------

        string Phase() => hookedRound ? hookedRound.Phase.ToString() : "";

        void BeginRoundStat(int n, LivePhase phase)
        {
            curRound = new RoundStat { n = n, start = DateTime.Now, startT = Time.unscaledTime, phaseT = Time.unscaledTime, phase = phase };
        }

        void OnPhase(LivePhase phase)
        {
            try
            {
                var round = hookedRound;
                float now = Time.unscaledTime;
                if (phase == LivePhase.Inscriptions || curRound == null || curRound.done)
                {
                    BeginRoundStat(round ? round.Round : 0, phase);
                    return;
                }
                AddPhaseTime(curRound, now);
                curRound.phase = phase;
                curRound.phaseT = now;
                if (phase == LivePhase.Show && round)
                {
                    curRound.candidatesAtShow = round.Total;
                    curRound.patronLevel = round.PatronLevel;
                    curRound.weapons.Clear();
                    foreach (var c in Candidate.All)
                    {
                        if (!c || c.Viewer == null || !Counts(c.Viewer)) continue;
                        Inc(curRound.weapons, c.WeaponFamily);
                        Inc(weaponPicks, c.WeaponFamily);
                    }
                }
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        static void AddPhaseTime(RoundStat r, float now)
        {
            float d = now - r.phaseT;
            switch (r.phase)
            {
                case LivePhase.Inscriptions: r.ins += d; break;
                case LivePhase.Show: r.show += d; break;
                case LivePhase.Patron: r.patron += d; break;
            }
        }

        void OnRoundEnded(bool chatWon)
        {
            try
            {
                var round = hookedRound;
                if (curRound == null) BeginRoundStat(round ? round.Round : 0, LivePhase.Show);
                var r = curRound;
                float now = Time.unscaledTime;
                bool fought = r.phase == LivePhase.Patron;
                AddPhaseTime(r, now);
                r.phase = LivePhase.Coupez;
                r.phaseT = now;
                r.done = true;
                r.chatWon = chatWon;
                r.lostInShow = !chatWon && !fought;
                r.duration = now - r.startT;

                var hashes = new List<string>(32);
                var kills = new Dictionary<string, int>();
                if (round)
                {
                    foreach (var e in round.Recap)
                    {
                        if (e == null || e.viewer == null || !Counts(e.viewer)) continue;
                        r.players++;
                        r.kills += e.kills;
                        if (e.mvp) r.mvpKills = e.kills;
                        if (e.weaponFamily != null)
                        {
                            Inc(kills, e.weaponFamily, e.kills);
                            Inc(weaponKills, e.weaponFamily, e.kills);
                            Inc(weaponHolders, e.weaponFamily);
                        }
                        var s = Seen(e.viewer);
                        if (s == null) continue;
                        s.rounds++;
                        if (s.rounds == 1) r.firstRoundOfLive++;
                        if (s.newcomer) r.newcomers++;
                        else r.returning++;
                        hashes.Add(s.hash);
                    }
                }
                if (r.candidatesAtShow == 0) r.candidatesAtShow = r.players;
                if (rounds.Count < MaxRounds) rounds.Add(r);
                if (hour != null)
                {
                    hour.rounds++;
                    if (chatWon) hour.chatWins++;
                }

                var w = Rec("round");
                w.Num("n", r.n).Str("debut", r.start.ToString("HH:mm:ss")).Str("resultat", chatWon ? "chat" : "patron")
                 .Bool("perduPendantShow", r.lostInShow).Num("niveauPatron", r.patronLevel)
                 .Num("dureeS", r.duration, 0).Num("inscriptionsS", r.ins, 0).Num("showS", r.show, 0).Num("patronS", r.patron, 0)
                 .Num("candidatsDebut", r.candidatesAtShow).Num("joueurs", r.players).Num("attente", round ? round.Waiting : 0)
                 .Num("tues", r.kills).Num("tuesMvp", r.mvpKills)
                 .Num("chatTotal", round ? round.ChatWins : 0).Num("patronTotal", round ? round.PatronWins : 0)
                 .Num("koManche", round ? round.RoundFalls : 0).Num("relevesChat", round ? round.RoundChatRevives : 0)
                 .Num("soinsChat", round ? round.RoundChatHeals : 0)
                 .Num("ecrivains", r.chatters.Count).Num("msgs", r.msgs).Num("likes", r.likes)
                 .Num("cadeaux", r.gifts).Num("pieces", r.coins)
                 .Num("nouveaux", r.newcomers).Num("habitues", r.returning).Num("premiereManche", r.firstRoundOfLive)
                 .Map("armes", r.weapons).Map("tuesParArme", kills).List("joueursH", hashes);
                Emit(w);
                r.chatters.Clear(); // the report only needs the count
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        int CountDone()
        {
            int n = 0;
            foreach (var r in rounds) if (r.done) n++;
            return n;
        }

        static void Inc(Dictionary<string, int> d, string key, int by = 1)
        {
            if (string.IsNullOrEmpty(key)) key = "?";
            d.TryGetValue(key, out int n);
            d[key] = n + by;
        }

        // ---------- Commentator ----------

        void OnSpoke(string kind, string id)
        {
            realSpoke = true;
            RecordLine(kind, id);
        }

        /// <summary>No Spoke hook in this commentator: its "commentateur : «...»" log line counts as a line of unknown kind.</summary>
        void OnSpokeLogLine()
        {
            if (!realSpoke) RecordLine("?", "");
        }

        void RecordLine(string kind, string id)
        {
            try
            {
                if (closed) return;
                float now = Time.unscaledTime;
                kind = string.IsNullOrEmpty(kind) ? "autre" : kind;
                id = NormalizeId(id);
                mSpoken++;
                // Baseline: the messages of the 60 s before the line, scaled to 20 s.
                int before = 0;
                if (ringSecond >= 0)
                    for (int s = 1; s <= 60; s++)
                        before += msgRing[(((ringSecond - s) % msgRing.Length) + msgRing.Length) % msgRing.Length];
                pendingLines.Add(new PendingLine
                {
                    kind = kind, id = id, at = now, msgsAt = totMsgs, baseline = before * (AfterLine / 60f),
                    phase = hookedRound ? hookedRound.Phase : LivePhase.Inscriptions,
                });
                if (pendingLines.Count > 64) ResolveLines(now, true);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>A line's 20 s are over: its record, and the totals per kind (the report's "which lines make people write").</summary>
        void ResolveLines(float now, bool all)
        {
            for (int i = 0; i < pendingLines.Count; i++)
            {
                var p = pendingLines[i];
                if (!all && now - p.at < AfterLine) continue;
                int after = totMsgs - p.msgsAt;
                // Two lines 10 s apart share messages: fine for ranking kinds, said in the report.
                Add(kinds, p.kind, after, p.baseline);
                if (p.kind == "cta" && p.id.Length > 0) Add(ctaIds, p.id, after, p.baseline);
                Emit(Rec("say").Str("sorte", p.kind).Str("id", p.id).Str("phase", p.phase.ToString())
                    .Num("msgsApres20s", after).Num("base20s", p.baseline, 1));
                pendingLines.RemoveAt(i--);
            }
        }

        static void Add(Dictionary<string, KindStat> d, string key, int after, float baseline)
        {
            if (!d.TryGetValue(key, out var k))
            {
                if (d.Count >= 200) return;
                d[key] = k = new KindStat();
            }
            k.count++;
            k.after += after;
            k.baseline += baseline;
        }

        /// <summary>"PLUS QUE 3 PLACES · ÉCRIS TON ARME" and "PLUS QUE 5 PLACES..." are the same line: numbers become #.</summary>
        static string NormalizeId(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            var sb = new System.Text.StringBuilder(Mathf.Min(id.Length, 60));
            bool digit = false;
            foreach (char c in id)
            {
                if (sb.Length >= 60) break;
                if (char.IsDigit(c))
                {
                    if (!digit) sb.Append('#');
                    digit = true;
                    continue;
                }
                digit = false;
                sb.Append(c);
            }
            return sb.ToString();
        }

        // ---------- Log (any thread) ----------

        static void OnLog(string message, string stack, LogType type)
        {
            try
            {
                switch (type)
                {
                    case LogType.Error:
                    case LogType.Assert:
                        Interlocked.Increment(ref errors);
                        KeepError(message);
                        break;
                    case LogType.Exception:
                        Interlocked.Increment(ref exceptions);
                        KeepError(message);
                        break;
                    case LogType.Warning:
                        Interlocked.Increment(ref warnings);
                        if (message == null) break;
                        if (message.IndexOf("voix interrompue", StringComparison.Ordinal) >= 0) Interlocked.Increment(ref voiceRestarts);
                        else if (message.IndexOf("voix indisponible", StringComparison.Ordinal) >= 0) Interlocked.Increment(ref voiceGaveUp);
                        break;
                    case LogType.Log:
                        // Fallback when the commentator has no Spoke hook: its log line counts as a line of unknown kind.
                        // Any thread: a plain reference check (Unity's "alive" test belongs to the main thread).
                        var me = Instance;
                        if (!ReferenceEquals(me, null) && !me.realSpoke && message != null && message.IndexOf("commentateur : «", StringComparison.Ordinal) >= 0)
                            LiveEvents.Post(() => { if (Instance) Instance.OnSpokeLogLine(); });
                        break;
                }
            }
            catch (Exception) { /* never log from the log callback */ }
        }

        static void KeepError(string message)
        {
            string key = Cut(message, 100) ?? "?";
            lock (errLock)
            {
                if (errorKinds.TryGetValue(key, out int n)) errorKinds[key] = n + 1;
                else if (errorKinds.Count < 50) errorKinds[key] = 1;
            }
        }

        static string Cut(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int nl = s.IndexOf('\n');
            if (nl >= 0) s = s.Substring(0, nl);
            return s.Length > max ? s.Substring(0, max) : s;
        }

        // ---------- Minutes and hours ----------

        void StartMinute(DateTime wall)
        {
            curMinute = wall.Minute;
            minuteStart = wall;
            minuteActive.Clear();
            minuteChatters.Clear();
            mMsgs = mLikes = mGifts = mCoins = mFollows = mShares = mJoins = mFirstJoins = mArrivals = mNewViewers = mSpectacles = mSpoken = mFanClub = mSubs = 0;
            mFrames = mHitches = 0;
            mTime = mWorst = 0f;
            mErrBase = errors + exceptions;
            mWarnBase = warnings;
        }

        void CloseMinute(DateTime wall)
        {
            if (curMinute < 0) return;
            var round = hookedRound;
            float fps = mTime > 0.5f ? mFrames / mTime : 0f;
            float worst = mWorst * 1000f;
            if (fps > 0f)
            {
                fpsSum += fps;
                fpsMinutes++;
                if (hour != null) hour.fpsSum += fps;
            }
            if (worst > worstFrameMs) worstFrameMs = worst;
            string conn = ConnState(out float quiet);
            if (conn == "silencieux") silentMinutes++;
            if (hour != null) hour.minutes++;

            var w = Rec("min");
            w.Str("m", minuteStart.ToString("HH:mm"))
             .Num("vus", minuteActive.Count).Num("ecrivains", minuteChatters.Count).Num("nouveauxVus", mNewViewers)
             .Num("msgs", mMsgs).Num("likes", mLikes).Num("cadeaux", mGifts).Num("pieces", mCoins)
             .Num("follows", mFollows).Num("partages", mShares).Num("fanClub", mFanClub).Num("abos", mSubs)
             .Num("arrivees", mArrivals).Num("inscriptions", mJoins).Num("premieresInscriptions", mFirstJoins)
             .Num("candidats", round ? round.Total : 0).Num("attente", round ? round.Waiting : 0)
             .Str("phase", round ? round.Phase.ToString() : "").Num("manche", round ? round.Round : 0)
             .Num("spectateursTikTok", LiveEvents.ViewerCount)
             .Num("fps", fps, 1).Num("pireImageMs", worst, 0).Num("acoups", mHitches)
             .Str("connexion", conn).Num("silenceSourceS", quiet, 0)
             .Num("phrases", mSpoken).Num("spectacles", mSpectacles)
             .Str("commentateur", commentator ? commentator.CurrentMode.ToString() : "absent")
             .Num("erreurs", errors + exceptions - mErrBase).Num("avert", warnings - mWarnBase);
            Emit(w);

            if (minutes.Count >= MaxMinutes) minutes.RemoveAt(0);
            minutes.Add(new MinuteStat
            {
                at = minuteStart, msgs = mMsgs, uniques = minuteActive.Count, fps = fps, worstMs = worst,
                candidates = round ? round.Total : 0, waiting = round ? round.Waiting : 0, silentSource = conn == "silencieux",
            });
        }

        /// <summary>"ok", "silencieux" (TikTok connected, nothing for 2 min), "attente" (TikFinity open, no live), "absent", "off" (no TikTok set).</summary>
        string ConnState(out float quiet)
        {
            quiet = 0f;
            if (!tiktok) return "off";
            if (tiktok.Connected)
            {
                quiet = Mathf.Max(0f, tiktok.SecondsSinceLastEvent);
                return quiet >= 120f ? "silencieux" : "ok";
            }
            if (tiktok.SourceOpen) return "attente";
            return tiktok.SourceMissing ? "absent" : "connexion";
        }

        void StartHour(DateTime wall)
        {
            hour = new HourStat { start = new DateTime(wall.Year, wall.Month, wall.Day, wall.Hour, 0, 0) };
            hourActive.Clear();
            hourChatters.Clear();
        }

        void CloseHour()
        {
            if (hour == null) return;
            hour.uniques = hourActive.Count;
            hour.chatters = hourChatters.Count;
            if (hour.minutes > 0)
            {
                Emit(Rec("hour").Str("h", hour.start.ToString("HH:00")).Num("minutes", hour.minutes)
                    .Num("uniques", hour.uniques).Num("ecrivains", hour.chatters).Num("msgs", hour.msgs).Num("likes", hour.likes)
                    .Num("cadeaux", hour.gifts).Num("pieces", hour.coins).Num("inscriptions", hour.joins)
                    .Num("manches", hour.rounds).Num("victoiresChat", hour.chatWins)
                    .Num("fps", hour.fpsSum / hour.minutes, 1));
                hours.Add(hour);
            }
            hourActive.Clear();
            hourChatters.Clear();
        }
    }
}
