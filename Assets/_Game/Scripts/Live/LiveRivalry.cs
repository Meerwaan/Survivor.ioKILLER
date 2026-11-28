using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survivor
{
    /// <summary>
    /// Version 8 (Docs/ModeLive.md 20): the viewers against EACH OTHER, on top of the chat against the Patron. The owner:
    /// "qui va être le meilleur", "que le niveau de dopamine soit au max", and it must stay free to play (TikTok's rules:
    /// no gift decides a result, nobody sabotages anybody). Everything here is earned by playing (kills, likes, comments):
    ///   - LA GUERRE DES ARMES: each round, the kills per member of each weapon family; the winning family's holders get
    ///     +1 weapon level in the next round. Teams form in the chat ("TEAM POMPE"), and naming a weapon is how you join one.
    ///   - LES SÉRIES: kills without a K.O. (<see cref="streakSteps"/>): SÉRIE 25 "EN FEU", 50 "INARRÊTABLE", 100
    ///     "LÉGENDAIRE" (on the monitor). A fall ends it (the Patron gloats from <see cref="streakEndLine"/>): staying alive
    ///     (likes, comments) matters to you, not only to the team.
    ///   - LE CLASSEMENT QUI BOUGE: "pseudo PREND LA TÊTE" / "PASSE 1er", "pseudo VEUT LA COURONNE" when the crowned one is
    ///     passed; "RECORD PERSO" when a viewer beats their own best round.
    ///   - LES DUELS: "duel @pseudo" (or "défi", "vs", "1v1", "battle", "revanche"): "DUEL ! A DÉFIE B", the most kills
    ///     until the end of the round; a tie goes to the most damage on the Patron, and the result says so. Won and lost
    ///     duels are kept in the profile.
    ///   - LE TICKET D'OR: at every show start one viewer who wrote or tapped during the inscriptions is drawn (the
    ///     newcomers and the ones who never gave twice as likely): GÉANT 10 s and +2 levels. A reason to write every round.
    ///   - LE ROI DU TAPOTAGE: the round's top tapper, named at COUPEZ.
    /// It also coaches the sign-up by weapon (a viewer who writes without naming a weapon is told how to play) and shows
    /// the owner's promo line (survis_config.json "promo") at the inscriptions.
    ///
    /// Nothing is drawn here: the news goes through LiveGifts.News (a small one = a line on the strip, a big one = a
    /// moment on the set's monitor), the candidates' bubbles (Candidate.Ping) and the Patron's line (LiveRound.Say).
    /// </summary>
    public class LiveRivalry : MonoBehaviour
    {
        public static LiveRivalry Instance { get; private set; }

        [Header("Séries (tués sans K.O.)")]
        [Tooltip("Steps of a streak: a bubble on the candidate; from the second one a line on the strip; the last one on the monitor.")]
        public int[] streakSteps = { 25, 50, 100 };
        [Tooltip("A fall ends a streak this long or longer out loud (the Patron gloats).")]
        public int streakEndLine = 30;

        [Header("Le classement")]
        [Tooltip("Kills the new first must have before a lead change is announced.")]
        public int overtakeMinKills = 15;
        [Tooltip("Seconds between two lead changes announced.")]
        public float overtakeGap = 7f;
        [Tooltip("A personal record is only announced over a best round of at least this many kills.")]
        public int recordMinKills = 20;

        [Header("La guerre des armes")]
        [Tooltip("Weapon levels for the round the winning family's holders get.")]
        public int warBonusLevels = 1;
        [Tooltip("A family's score = its kills / its members, a lone member counting as this many (a single hero can win, rarely).")]
        public int warMinMembers = 2;

        [Header("Duels")]
        public int maxDuels = 4;
        [Tooltip("Seconds a viewer waits between two duel requests.")]
        public float duelRequestGap = 20f;
        [Tooltip("Seconds between two score bubbles of one duel.")]
        public float duelPingGap = 7f;

        [Header("Ticket d'or")]
        public int ticketMinCandidates = 3;
        public float ticketGiantSeconds = 10f;
        public int ticketLevels = 2;

        [Header("Les nouvelles")]
        [Tooltip("Seconds between two lines this class puts on the strip (the gifts' and the Patron's lines come between).")]
        public float newsGap = 2.6f;
        [Tooltip("Seconds between two moments this class puts on the monitor (else they go to the strip).")]
        public float bigGap = 5f;
        [Tooltip("Seconds between two coaching lines for viewers who write without naming a weapon (each viewer once a minute).")]
        public float joinHintGap = 8f;

        static readonly Color Gold = UIKit.Hex(0xF6C445);
        static readonly Color Mint = UIKit.Hex(0x4FDB8F);
        static readonly Color Pink = UIKit.Hex(0xFF4F7B);
        static readonly Color Cyan = UIKit.Hex(0x3CCBDD);

        static readonly string[] StreakNames = { "EN FEU", "INARRÊTABLE", "LÉGENDAIRE" };
        static readonly string[] DuelWords = { "duel", "defi", "defie", "vs", "1v1", "revanche", "battle" };

        /// <summary>
        /// The weapons a viewer can type, as a sentence for the coaching line: "REVOLVER, POMPE, MACHETTE OU TESLA"
        /// (one strip line with the viewer's name: measured 640 px at the strip's smallest size, the room is 786).
        /// </summary>
        public static string WeaponWords
        {
            get
            {
                if (weaponWords != null) return weaponWords;
                var sb = new StringBuilder(48);
                var families = Candidate.Families;
                for (int i = 0; i < families.Length; i++)
                {
                    if (i > 0) sb.Append(i == families.Length - 1 ? " OU " : ", ");
                    sb.Append(Candidate.FamilyTitle(families[i]));
                }
                return weaponWords = sb.ToString();
            }
        }
        static string weaponWords;

        // ---------- Read by the HUD or tests (no drawing here) ----------

        /// <summary>Last round's winning family ("" = none): its holders get <see cref="warBonusLevels"/> this round.</summary>
        public string WarWinner { get; private set; } = "";
        /// <summary>This round's score of a family so far (kills / members): the war's standing.</summary>
        public float WarScore(string family)
        {
            int f = System.Array.IndexOf(Candidate.Families, family);
            return f >= 0 ? Score(f) : 0f;
        }
        /// <summary>The duels running (or waiting for the next round).</summary>
        public IReadOnlyList<Duel> Duels => duels;

        public class Duel
        {
            public Candidate a, b;
            /// <summary>Round it counts in (a duel asked during COUPEZ counts in the next one).</summary>
            public int round;
            /// <summary>Kills each had when it started (0 when it covers the whole round).</summary>
            public int baseA, baseB;
            public int leader; // 1 = a ahead, -1 = b ahead, 0 = level
            public float nextPing;
            public int ScoreA => a ? Mathf.Max(0, a.RoundKills - baseA) : 0;
            public int ScoreB => b ? Mathf.Max(0, b.RoundKills - baseB) : 0;
        }

        // ---------- State ----------

        class Track
        {
            public int lastKills, streakBase, step, bestStreak, prevBest = -1;
            public bool recordShown;
        }

        readonly Dictionary<Candidate, Track> tracks = new();
        readonly List<Candidate> scratch = new(64);
        readonly List<Duel> duels = new();
        readonly Dictionary<LiveViewer, LiveViewer> lastOpponent = new();
        readonly Dictionary<LiveViewer, float> nextDuelRequest = new();
        readonly Dictionary<LiveViewer, int> likesThisRound = new();
        readonly Dictionary<LiveViewer, float> hinted = new();
        readonly HashSet<LiveViewer> activeInInscriptions = new();
        readonly float[] warKills = new float[4];
        readonly int[] warMembers = new int[4];

        LiveRound round;
        Candidate lastLeader, lastTicket;
        LiveViewer bestStreakViewer;
        int bestStreakRound;
        float nextOvertake, nextSay, nextHint, nextSmall, nextBig;
        bool warMidDone;

        struct News
        {
            public int priority;
            public LiveViewer viewer;
            public string title, subtitle;
            public Color color;
            public float seconds;
        }

        readonly List<News> pending = new(8);

        // ---------- Life ----------

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            Candidate.Fell += OnFell;
            LiveEvents.Commented += OnCommented;
            LiveEvents.Liked += OnLiked;
            Hook();
        }

        void OnDisable()
        {
            Candidate.Fell -= OnFell;
            LiveEvents.Commented -= OnCommented;
            LiveEvents.Liked -= OnLiked;
            Unhook();
        }

        void Hook()
        {
            var r = LiveRound.Instance;
            if (r == round) return;
            Unhook();
            round = r;
            if (!round) return;
            round.PhaseChanged += OnPhase;
            round.RoundEnded += OnRoundEnded;
        }

        void Unhook()
        {
            if (!round) return;
            round.PhaseChanged -= OnPhase;
            round.RoundEnded -= OnRoundEnded;
            round = null;
        }

        void Update()
        {
            if (!round) Hook();
            if (!round) return;
            float now = Time.unscaledTime;
            FlushNews(now);
            if (!round.Fighting) return;
            TrackKills();
            TrackLeader();
            UpdateDuels();
            if (!warMidDone && round.Phase == LivePhase.Show && round.TimeLeft < round.showTime * 0.5f)
            {
                warMidDone = true;
                int lead = WarLeader(out _);
                if (lead >= 0)
                    Post(0, null, $"GUERRE DES ARMES : {Candidate.FamilyWithArticle(Candidate.Families[lead])} MÈNE", "", Cyan, 3f);
            }
        }

        // ---------- The phases ----------

        void OnPhase(LivePhase phase)
        {
            switch (phase)
            {
                case LivePhase.Inscriptions:
                    tracks.Clear();
                    likesThisRound.Clear();
                    activeInInscriptions.Clear();
                    System.Array.Clear(warKills, 0, warKills.Length);
                    lastLeader = null;
                    bestStreakViewer = null;
                    bestStreakRound = 0;
                    warMidDone = false;
                    if (!string.IsNullOrEmpty(WarWinner))
                    {
                        string t = Candidate.FamilyTitle(WarWinner);
                        Post(2, null, $"ÉQUIPE {t} : +{warBonusLevels} NIVEAU CETTE MANCHE", "", Cyan, 3.5f);
                    }
                    // Only announced when it can be drawn (DrawTicket needs ticketMinCandidates): a promise kept.
                    if (round.Total >= ticketMinCandidates) Post(0, null, "ÉCRIS : UN TICKET D'OR EST TIRÉ", "", Gold, 3f);
                    string promo = LiveConfig.Current != null ? LiveConfig.Current.promo : "";
                    if (!string.IsNullOrWhiteSpace(promo) && round.Round % 2 == 1) Post(0, null, promo.Trim(), "", Gold, 4f);
                    break;

                case LivePhase.Show:
                    GiveWarBonus();
                    StartDuels();
                    DrawTicket();
                    break;
            }
        }

        /// <summary>Last round's winning family: its holders start the fight with +1 level (whoever switched to it in the inscriptions too).</summary>
        void GiveWarBonus()
        {
            if (string.IsNullOrEmpty(WarWinner) || warBonusLevels <= 0) return;
            foreach (var c in Candidate.All)
                if (c && c.WeaponFamily == WarWinner) c.AddRoundLevels(warBonusLevels);
        }

        // ---------- Kills: streaks, records, the war ----------

        Track TrackOf(Candidate c)
        {
            if (tracks.TryGetValue(c, out var t)) return t;
            t = new Track { lastKills = c.RoundKills, streakBase = c.RoundKills };
            var p = c.Viewer != null ? LiveProfiles.Peek(c.Viewer) : null;
            t.prevBest = p != null ? p.bestRoundKills : 0;
            tracks[c] = t;
            return t;
        }

        void TrackKills()
        {
            foreach (var c in Candidate.All)
            {
                if (!c || c.Viewer == null) continue;
                var t = TrackOf(c);
                int kills = c.RoundKills;
                if (kills == t.lastKills) continue;
                int delta = kills - t.lastKills;
                t.lastKills = kills;
                if (delta < 0)
                {
                    t.streakBase = kills;
                    continue;
                }
                int f = System.Array.IndexOf(Candidate.Families, c.WeaponFamily);
                if (f >= 0 && f < warKills.Length) warKills[f] += delta;

                int streak = kills - t.streakBase;
                if (streak > t.bestStreak) t.bestStreak = streak;
                if (streak > bestStreakRound)
                {
                    bestStreakRound = streak;
                    bestStreakViewer = c.Viewer;
                }
                while (t.step < streakSteps.Length && streak >= streakSteps[t.step])
                {
                    StreakStep(c, t.step, streakSteps[t.step]);
                    t.step++;
                }

                if (!t.recordShown && t.prevBest >= recordMinKills && kills > t.prevBest)
                {
                    t.recordShown = true;
                    c.Ping("RECORD PERSO !", 3f);
                    Post(1, c.Viewer, $"{Name(c.Viewer, 16)} : RECORD PERSO", "", Gold, 3f);
                    LiveCommentator.Rivalry(LiveCommentator.Note.RecordPerso, c.Viewer);
                }
            }
        }

        void StreakStep(Candidate c, int step, int kills)
        {
            string label = StreakNames[Mathf.Min(step, StreakNames.Length - 1)];
            c.Ping($"SÉRIE {kills} · {label}", 3f);
            LiveCommentator.Rivalry(LiveCommentator.Note.Streak, c.Viewer, null, kills);
            if (step == 0) return;
            bool last = step >= streakSteps.Length - 1;
            if (last)
            {
                // The monitor shows the subtitle's pieces of 16 characters at most ("100 tués sans tomber" vanished).
                Big(c.Viewer, label, $"série de {kills}", Gold, 3.5f, $"{Name(c.Viewer, 16)} : {label}");
                Say($"{Name(c.Viewer)} en série de {kills}. Quelqu'un peut l'arrêter ?");
            }
            else Post(1, c.Viewer, $"{Name(c.Viewer, 16)} : SÉRIE DE {kills}", "", Gold, 3f);
        }

        void OnFell(Candidate c)
        {
            if (!c || !round || !round.Fighting || !tracks.TryGetValue(c, out var t)) return;
            int streak = c.RoundKills - t.streakBase;
            t.streakBase = c.RoundKills;
            t.step = 0;
            if (streak >= streakEndLine && c.Viewer != null)
                Say($"Fin de la série pour {Name(c.Viewer)} : {streak}. Au suivant.");
        }

        /// <summary>The war's leading family right now (-1 = none: fewer than two families in it, or no kill).</summary>
        int WarLeader(out float best)
        {
            CountMembers();
            int lead = -1, families = 0;
            best = 0f;
            for (int f = 0; f < warKills.Length; f++)
            {
                if (warMembers[f] == 0 && warKills[f] <= 0f) continue;
                families++;
                float s = Score(f);
                if (s > best + 0.001f)
                {
                    best = s;
                    lead = f;
                }
            }
            return families >= 2 ? lead : -1;
        }

        float Score(int f) => warKills[f] / Mathf.Max(warMinMembers, Mathf.Max(1, warMembers[f]));

        void CountMembers()
        {
            System.Array.Clear(warMembers, 0, warMembers.Length);
            foreach (var c in Candidate.All)
            {
                if (!c || c.Viewer == null) continue;
                int f = System.Array.IndexOf(Candidate.Families, c.WeaponFamily);
                if (f >= 0 && f < warMembers.Length) warMembers[f]++;
            }
        }

        // ---------- The board ----------

        void TrackLeader()
        {
            var leader = round.Leader;
            if (!leader || leader == lastLeader) return;
            // Too early to name anyone: the first leader worth a line (overtakeMinKills) "PREND LA TÊTE", the next ones
            // "PASSE 1er" (the first kills used to set lastLeader, so "PREND LA TÊTE" could never show).
            if (leader.Viewer == null || leader.RoundKills < overtakeMinKills) return;
            var previous = lastLeader;
            lastLeader = leader;
            float now = Time.unscaledTime;
            if (now < nextOvertake) return;
            nextOvertake = now + overtakeGap;
            leader.Ping("1er !", 2.5f);
            string name = Name(leader.Viewer, 16);
            if (previous && previous.Viewer != null && previous == round.Crowned)
            {
                Post(2, leader.Viewer, $"{name} VEUT LA COURONNE", "", Gold, 3f);
                LiveCommentator.Rivalry(LiveCommentator.Note.WantsCrown, leader.Viewer, previous.Viewer);
            }
            else if (previous && previous.Viewer != null)
            {
                Post(1, leader.Viewer, $"{name} PASSE 1er", "", Gold, 3f);
                LiveCommentator.Rivalry(LiveCommentator.Note.Overtake, leader.Viewer, previous.Viewer);
            }
            else
            {
                Post(1, leader.Viewer, $"{name} PREND LA TÊTE", "", Gold, 3f);
                LiveCommentator.Rivalry(LiveCommentator.Note.Lead, leader.Viewer);
            }
        }

        // ---------- Duels ----------

        /// <summary>"duel @lea", "défi max", "vs @nina", "revanche": a duel until the end of the round (or the next one during COUPEZ).</summary>
        bool TryDuel(LiveViewer v, string text)
        {
            if (!round || v == null || string.IsNullOrEmpty(text)) return false;
            int i = 0, n = Mathf.Min(text.Length, 120);
            while (i < n && (char.IsWhiteSpace(text[i]) || text[i] == '!' || text[i] == '/')) i++;
            int start = i;
            while (i < n && char.IsLetterOrDigit(text[i])) i++;
            if (i == start) return false;
            string word = Fold(text.Substring(start, i - start));
            if (System.Array.IndexOf(DuelWords, word) < 0) return false;

            var me = Candidate.Of(v);
            // A duel word from someone not playing: not a duel. Not consumed either, so the coaching line (OnCommented)
            // tells them how to play first ("lea : ÉCRIS REVOLVER, POMPE, MACHETTE OU TESLA").
            if (!me) return false;
            float now = Time.unscaledTime;
            if (nextDuelRequest.TryGetValue(v, out float at) && now < at) return true;
            nextDuelRequest[v] = now + duelRequestGap;

            Candidate them = null;
            if (word == "revanche")
            {
                if (lastOpponent.TryGetValue(v, out var o)) them = Candidate.Of(o);
            }
            else them = FindByName(text.Substring(i), me);
            if (!them)
            {
                me.Ping(word == "revanche" ? "REVANCHE : PERSONNE À DÉFIER" : "DUEL : PSEUDO INTROUVABLE", 3f);
                return true;
            }
            if (InDuel(me) || InDuel(them))
            {
                me.Ping(InDuel(me) ? "TU ES DÉJÀ EN DUEL" : $"{Short(Name(them.Viewer), 14)} EST DÉJÀ EN DUEL", 3f);
                return true;
            }
            if (duels.Count >= maxDuels)
            {
                me.Ping("TROP DE DUELS EN COURS", 3f);
                return true;
            }

            bool now_ = round.Phase != LivePhase.Coupez;
            var d = new Duel { a = me, b = them, round = round.Round + (now_ ? 0 : 1) };
            if (round.Fighting)
            {
                d.baseA = me.RoundKills;
                d.baseB = them.RoundKills;
            }
            duels.Add(d);
            lastOpponent[v] = them.Viewer;
            lastOpponent[them.Viewer] = v;
            me.Ping($"DUEL vs {Short(Name(them.Viewer), 14)}", 3.5f);
            them.Ping($"DUEL vs {Short(Name(v), 14)}", 3.5f);
            Post(2, v, $"DUEL ! {Name(v, 12)} DÉFIE {Name(them.Viewer, 12)}", now_ ? "" : "prochaine manche", Mint, 3.5f);
            LiveCommentator.Rivalry(LiveCommentator.Note.Duel, v, them.Viewer);
            if (Random.value < 0.5f) Say($"Un duel ? {Name(v)} contre {Name(them.Viewer)}. Battez-vous, ça fait de l'audience.");
            return true;
        }

        bool InDuel(Candidate c)
        {
            foreach (var d in duels)
                if (d.a == c || d.b == c) return true;
            return false;
        }

        /// <summary>The candidate a duel request names: "@handle" or the display name, case and accents aside, else a unique prefix.</summary>
        static Candidate FindByName(string rest, Candidate me)
        {
            int i = 0, n = rest.Length;
            while (i < n && (char.IsWhiteSpace(rest[i]) || rest[i] == '@' || rest[i] == ':' || rest[i] == ',')) i++;
            int start = i;
            while (i < n && !char.IsWhiteSpace(rest[i])) i++;
            if (i - start < 2) return null;
            string want = Key(rest.Substring(start, i - start));
            if (want.Length < 2) return null;
            Candidate prefix = null;
            int prefixes = 0;
            foreach (var c in Candidate.All)
            {
                if (!c || c == me || c.Viewer == null) continue;
                string name = Key(c.Viewer.name), handle = Key(c.Viewer.handle);
                if (name == want || handle == want) return c;
                if (want.Length >= 3 && (name.StartsWith(want, System.StringComparison.Ordinal) || handle.StartsWith(want, System.StringComparison.Ordinal)))
                {
                    prefix = c;
                    prefixes++;
                }
            }
            return prefixes == 1 ? prefix : null;
        }

        /// <summary>A name to compare: lower case, no accents, only letters, digits, '_' and '.'.</summary>
        static string Key(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                char c = FoldChar(ch);
                if (char.IsLetterOrDigit(c) || c == '_' || c == '.') sb.Append(c);
            }
            return sb.ToString();
        }

        void StartDuels()
        {
            // A duel asked during the COUPEZ or the inscriptions counts this whole round, from zero.
            foreach (var d in duels)
                if (d.round == round.Round) d.baseA = d.baseB = 0;
        }

        void UpdateDuels()
        {
            float now = Time.unscaledTime;
            for (int i = duels.Count - 1; i >= 0; i--)
            {
                var d = duels[i];
                if (!d.a || !d.b)
                {
                    duels.RemoveAt(i); // a candidate left the arena
                    continue;
                }
                if (d.round != round.Round) continue;
                int sa = d.ScoreA, sb = d.ScoreB;
                int leader = sa > sb ? 1 : sb > sa ? -1 : 0;
                if (leader == d.leader || leader == 0 || now < d.nextPing) continue;
                d.leader = leader;
                d.nextPing = now + duelPingGap;
                var ahead = leader > 0 ? d.a : d.b;
                ahead.Ping($"DUEL {Mathf.Max(sa, sb)}-{Mathf.Min(sa, sb)}", 2.5f);
            }
        }

        /// <summary>COUPEZ: every duel of the round is settled (profiles: won / lost), the first result on the monitor.</summary>
        void SettleDuels()
        {
            bool first = true;
            for (int i = duels.Count - 1; i >= 0; i--)
            {
                var d = duels[i];
                if (d.round != round.Round) continue;
                duels.RemoveAt(i);
                if (!d.a || !d.b || d.a.Viewer == null || d.b.Viewer == null) continue;
                int sa = d.ScoreA, sb = d.ScoreB;
                bool tieBreak = sa == sb;
                if (tieBreak)
                {
                    float pa = d.a.RoundPatronDamage, pb = d.b.RoundPatronDamage;
                    if (Mathf.Approximately(pa, pb))
                    {
                        Post(1, null, $"ÉGALITÉ {sa}-{sb} : {Name(d.a.Viewer, 12)} / {Name(d.b.Viewer, 12)}", "", Mint, 3f);
                        continue;
                    }
                    if (pa > pb) sa++; else sb++; // the damage on the Patron breaks the tie (as for the crown)
                }
                var win = sa > sb ? d.a : d.b;
                var lose = win == d.a ? d.b : d.a;
                int ws = Mathf.Max(d.ScoreA, d.ScoreB), ls = Mathf.Min(d.ScoreA, d.ScoreB);
                var wp = LiveProfiles.Get(win.Viewer);
                var lp = LiveProfiles.Get(lose.Viewer);
                if (wp != null) wp.duelWins++;
                if (lp != null) lp.duelLosses++;
                string w = Name(win.Viewer, 12), l = Name(lose.Viewer, 12);
                // Spec 20.2: "A GAGNE LE DUEL · 23-17 contre B". A tie ("7-7") is won on the damage on the Patron, and the
                // line says so, else "A BAT B 7-7" read as a mistake. Every line fits one strip line (786 px at 24-32).
                string line = tieBreak
                    ? $"{w} GAGNE LE DUEL {ws}-{ls} : PLUS DE DÉGÂTS AU PATRON"
                    : $"{w} GAGNE LE DUEL · {ws}-{ls} contre {l}";
                // The monitor: 13 characters a line at its smallest size (name / "dégâts Patron" / "GAGNE LE DUEL");
                // the strip: "lea · GAGNE LE DUEL · dégâts Patron · égalité 7-7".
                if (first && tieBreak) Big(win.Viewer, "GAGNE LE DUEL", $"dégâts Patron · égalité {ws}-{ls}", Mint, 3.5f, line);
                else if (first) Big(win.Viewer, "GAGNE LE DUEL", $"vs {l} · {ws}-{ls}", Mint, 3.5f, line);
                else Post(2, win.Viewer, line, "", Mint, 3f);
                LiveCommentator.Rivalry(LiveCommentator.Note.DuelWon, win.Viewer, lose.Viewer, ws, $"{ws} à {ls}");
                first = false;
            }
        }

        // ---------- The golden ticket ----------

        void DrawTicket()
        {
            int total = round.Total;
            if (total < ticketMinCandidates) return;
            scratch.Clear();
            float sum = 0f;
            foreach (var c in Candidate.All)
            {
                if (!c || c.Viewer == null || c == round.Crowned || c == lastTicket) continue;
                if (activeInInscriptions.Count > 0 && !activeInInscriptions.Contains(c.Viewer)) continue;
                scratch.Add(c);
                sum += Weight(c);
            }
            if (scratch.Count == 0) return;
            float pick = Random.value * sum;
            Candidate won = scratch[scratch.Count - 1];
            foreach (var c in scratch)
            {
                pick -= Weight(c);
                if (pick <= 0f)
                {
                    won = c;
                    break;
                }
            }
            lastTicket = won;
            won.Buff(LiveBuff.Giant, ticketGiantSeconds, 1f);
            won.AddRoundLevels(ticketLevels);
            won.Ping("TICKET D'OR !", 3f);
            Big(won.Viewer, "TICKET D'OR", $"géant {Mathf.RoundToInt(ticketGiantSeconds)} s · arme +{ticketLevels}", Gold, 3.5f, $"TICKET D'OR : {Name(won.Viewer, 16)}");
            LiveCommentator.Rivalry(LiveCommentator.Note.GoldenTicket, won.Viewer);
        }

        /// <summary>The newcomers and the ones who never gave are drawn more often: the ticket is the free players' jackpot.</summary>
        static float Weight(Candidate c) =>
            (LiveProfiles.IsNewcomer(c.Viewer) ? 2f : 1f) * (c.Viewer.coinsThisLive <= 0 ? 1.5f : 1f);

        // ---------- Chat and likes ----------

        void OnCommented(LiveViewer v, string text)
        {
            if (v == null || !round) return;
            if (round.Phase == LivePhase.Inscriptions) activeInInscriptions.Add(v);
            if (TryDuel(v, text)) return;
            // The weapon rule is on and this viewer wrote without naming one (a "duel @x" from a non-player too): tell
            // them how to play, by name, with the words to type. One strip line (name cut to 12: fits at 24-32 px, never
            // wraps), and the least important news (0): a streak or a record (1) goes first.
            if (!v.playing && LiveEvents.JoinByComment != null)
            {
                float now = Time.unscaledTime;
                if (now < nextHint || (hinted.TryGetValue(v, out float at) && now < at)) return;
                nextHint = now + joinHintGap;
                hinted[v] = now + 60f;
                Post(0, v, $"{Name(v, 12)} : ÉCRIS {WeaponWords}", "", Gold, 3.5f);
            }
        }

        void OnLiked(LiveViewer v, int count)
        {
            if (v == null || !round || count <= 0) return;
            if (round.Phase == LivePhase.Inscriptions) activeInInscriptions.Add(v);
            if (!round.Fighting) return;
            likesThisRound.TryGetValue(v, out int n);
            likesThisRound[v] = n + count;
        }

        // ---------- COUPEZ ----------

        void OnRoundEnded(bool chatWon)
        {
            // The duels first: a viewer's own result gets the set's monitor (the weapon war goes to the strip if the
            // monitor is still busy with it).
            SettleDuels();

            // The weapon war.
            int lead = WarLeader(out float best);
            WarWinner = lead >= 0 && best > 0f ? Candidate.Families[lead] : "";
            if (WarWinner.Length > 0)
            {
                string t = Candidate.FamilyWithArticle(WarWinner);
                // The monitor: "GUERRE / DES ARMES" (its two-line title), then "MACHETTE", "GAGNE" (13 characters a line: the
                // subtitle "GUERRE DES ARMES" showed "GUERRE DES A…", 28/11).
                Big(null, "GUERRE DES ARMES", $"{Candidate.FamilyTitle(WarWinner)} · GAGNE", Cyan, 3.5f, $"GUERRE DES ARMES : {t} GAGNE");
                LiveCommentator.Rivalry(LiveCommentator.Note.WeaponWar, null, null, 0, t.ToLowerInvariant());
                foreach (var c in Candidate.All)
                    if (c && c.Viewer != null && c.WeaponFamily == WarWinner && c.RoundKills > 0 && LiveProfiles.Get(c.Viewer) is LiveProfile p) p.warWins++;
            }

            // The best streak of the round, kept in the profile.
            foreach (var pair in tracks)
            {
                var c = pair.Key;
                if (!c || c.Viewer == null) continue;
                int streak = Mathf.Max(pair.Value.bestStreak, c.RoundKills - pair.Value.streakBase);
                var p = LiveProfiles.Get(c.Viewer);
                if (p != null && streak > p.bestStreak) p.bestStreak = streak;
            }
            if (bestStreakViewer != null && bestStreakRound >= streakSteps[0])
            {
                Post(1, bestStreakViewer, $"MEILLEURE SÉRIE : {Name(bestStreakViewer, 14)} ({bestStreakRound})", "", Gold, 3f);
                LiveCommentator.Rivalry(LiveCommentator.Note.BestStreak, bestStreakViewer, null, bestStreakRound);
            }

            // The top tapper.
            LiveViewer tapper = null;
            int most = 0;
            foreach (var pair in likesThisRound)
                if (pair.Value > most)
                {
                    most = pair.Value;
                    tapper = pair.Key;
                }
            if (tapper != null && most >= 30)
            {
                Post(1, tapper, $"ROI DU TAPOTAGE : {Name(tapper, 16)} · {Thousands(most)} likes", "", Pink, 3f);
                LiveCommentator.Rivalry(LiveCommentator.Note.TopTapper, tapper, null, most);
            }

            LiveProfiles.Save();
        }

        // ---------- News ----------

        /// <summary>A line for the strip: now if the last one was long enough ago, else it waits (the most important first).</summary>
        void Post(int priority, LiveViewer viewer, string title, string subtitle, Color color, float seconds)
        {
            var item = new News { priority = priority, viewer = viewer, title = title, subtitle = subtitle, color = color, seconds = seconds };
            float now = Time.unscaledTime;
            if (pending.Count == 0 && now >= nextSmall)
            {
                Send(item, now);
                return;
            }
            int at = pending.Count;
            for (int i = 0; i < pending.Count; i++)
                if (pending[i].priority < priority)
                {
                    at = i;
                    break;
                }
            pending.Insert(at, item);
            if (pending.Count > 4) pending.RemoveAt(pending.Count - 1); // the least important waiting one gives way
        }

        void FlushNews(float now)
        {
            if (pending.Count == 0 || now < nextSmall) return;
            var item = pending[0];
            pending.RemoveAt(0);
            Send(item, now);
        }

        /// <summary>In the editor, every piece of news goes to the Console too ("[SURVIS] rivalité : ..."), to read a test.</summary>
        static void Log(string kind, LiveViewer viewer, string title, string subtitle)
        {
            if (Application.isEditor) Debug.Log($"[SURVIS] rivalité {kind} : {(viewer != null ? viewer.name + " | " : "")}{title} | {subtitle}");
        }

        void Send(News item, float now)
        {
            Log("bandeau", item.viewer, item.title, item.subtitle);
            nextSmall = now + newsGap;
            var gifts = LiveGifts.Instance;
            if (gifts) gifts.News(item.viewer, item.title, item.subtitle, item.color, item.seconds, false);
        }

        /// <summary>A moment on the set's monitor ("BRAVO ! pseudo"); too soon after the last one, a line on the strip.</summary>
        /// <param name="line">What the strip shows instead when the monitor is busy (one short line).</param>
        void Big(LiveViewer viewer, string title, string subtitle, Color color, float seconds, string line)
        {
            float now = Time.unscaledTime;
            var gifts = LiveGifts.Instance;
            if (now < nextBig || !gifts)
            {
                Post(2, viewer, line, "", color, seconds);
                return;
            }
            nextBig = now + bigGap;
            Log("moniteur", viewer, title, subtitle);
            gifts.News(viewer, title, subtitle, color, seconds, true);
        }

        /// <summary>The Patron comments (not too often: his own lines come first).</summary>
        void Say(string line)
        {
            float now = Time.unscaledTime;
            if (!round || now < nextSay) return;
            nextSay = now + 12f;
            round.Say(line);
        }

        // ---------- Helpers ----------

        /// <summary>The viewer's on-screen name: the moderated one (an offensive name is masked everywhere).</summary>
        static string Name(LiveViewer v, int max = 18) => v == null ? "" : Short(ChatFilter.Name(v.name), max);

        static string Short(string s, int max) => string.IsNullOrEmpty(s) ? "" : s.Length <= max ? s : s.Substring(0, max - 1) + "…";

        /// <summary>"1 240": French thousands with a plain space (the fonts have no narrow no-break space).</summary>
        static string Thousands(int n)
        {
            string s = Mathf.Abs(n).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var sb = new StringBuilder(s.Length + 4);
            if (n < 0) sb.Append('-');
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && (s.Length - i) % 3 == 0) sb.Append(' ');
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        static string Fold(string s)
        {
            var chars = new char[s.Length];
            for (int i = 0; i < s.Length; i++) chars[i] = FoldChar(s[i]);
            return new string(chars);
        }

        static char FoldChar(char c)
        {
            c = char.ToLowerInvariant(c);
            switch (c)
            {
                case 'à': case 'â': case 'ä': case 'á': return 'a';
                case 'é': case 'è': case 'ê': case 'ë': return 'e';
                case 'î': case 'ï': case 'í': return 'i';
                case 'ô': case 'ö': case 'ó': return 'o';
                case 'ù': case 'û': case 'ü': case 'ú': return 'u';
                case 'ç': return 'c';
                default: return c;
            }
        }
    }
}
