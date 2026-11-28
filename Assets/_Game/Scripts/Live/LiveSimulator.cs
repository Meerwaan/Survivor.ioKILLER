using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Survivor
{
    /// <summary>
    /// Fake viewers, to play and test the live without a platform: they push into <see cref="LiveEvents"/> exactly like
    /// the TikTok and Twitch adapters do (platform "sim"). LiveMode adds it when LiveConfig.simulator is on.
    ///
    /// Keys (the admin console keeps F1-F7 and 1-4):
    /// F8 one new viewer comments, Shift+F8 ten. F9 automatic mode on/off. F10 the chat's activity (passive, normal, very
    /// active). G a small gift (Rose combo x1-15), Shift+G 30 coins (Donut), Ctrl+G 100 (Cœurs), B 500 (Pistolet à
    /// billets), Alt+G 1000 (Galaxie). L one playing viewer taps likes hard for 5 s (tap-to-boost: their candidate fires
    /// faster), Ctrl+L three viewers at once, Shift+L a burst of 60 likes spread over several viewers (the audimat).
    /// K a follow, P a share, U a fan club join (an existing viewer comments with the fan club flag), J a subscription,
    /// R a raid.
    ///
    /// Automatic mode keeps about <see cref="autoTarget"/> candidates in the arena and plays a chat at the chosen
    /// <see cref="activity"/> (version 6: the chat's activity decides the round, so it is what a test sets):
    ///   PASSIVE     they join (one comment each) and then do nothing: no likes, no comments, no gifts.
    ///   NORMAL      a quarter of the players tap at any moment of a fight, someone writes every few seconds, half of the
    ///               K.O.'d ones write back within a few seconds, a small gift now and then, a medium one rarely.
    ///   TRÈS ACTIF  most players tap, someone writes every second, nine K.O.'d in ten write back at once, gifts of every
    ///               tier (small every 6-12 s, 10-99 every 25-40 s, 100+ every 70-100 s, 1000 now and then).
    /// It runs on game time, so a test at 3x speed sees the same chat as one at 1x. It starts on only when no real
    /// platform is set in survis_config.json: fake gifts must never show up in a real live by accident (F9 turns it on
    /// anyway). Console: one "[SIM]" line per gift of 100 coins or more, per activity change and per keyboard tap session.
    /// </summary>
    public class LiveSimulator : MonoBehaviour
    {
        public enum Activity { Passive, Normal, VeryActive }

        public bool autoFill = true;
        public int autoTarget = 16;
        [Tooltip("How much the fake chat does (F10 cycles): PASSIVE joins and watches, NORMAL taps and writes some, TRÈS ACTIF does everything a lot.")]
        public Activity activity = Activity.Normal;
        [Tooltip("New viewers who drop in during a fight, above autoTarget at most (0 = the arena stays at autoTarget: tests). Never in PASSIVE.")]
        public int midRoundExtra = 6;

        const string Platform = "sim";

        /// <summary>What one activity level does (0 = never).</summary>
        struct Profile
        {
            /// <summary>Seconds between two comments from viewers already in (a random one each time).</summary>
            public Vector2 chatEvery;
            /// <summary>Chance a K.O.'d viewer writes back, and how long they take.</summary>
            public float reviveChance;
            public Vector2 reviveDelay;
            /// <summary>Share of the players tapping at any moment of a fight, their likes per second, how long a session lasts.</summary>
            public float tapShare;
            public Vector2 tapRate, tapSeconds;
            /// <summary>Background likes per second at most, spread over random viewers (the audimat).</summary>
            public float likesPerSecond;
            public Vector2 smallEvery, mediumEvery, bigEvery, hugeEvery, socialEvery;
        }

        static readonly Profile[] Profiles =
        {
            new Profile(), // passive: nothing at all
            new Profile
            {
                chatEvery = new Vector2(2.5f, 5f), reviveChance = 0.5f, reviveDelay = new Vector2(2f, 8f),
                tapShare = 0.25f, tapRate = new Vector2(4f, 10f), tapSeconds = new Vector2(3f, 7f), likesPerSecond = 3f,
                smallEvery = new Vector2(20f, 40f), mediumEvery = new Vector2(90f, 150f), socialEvery = new Vector2(20f, 40f),
            },
            new Profile
            {
                chatEvery = new Vector2(0.8f, 1.6f), reviveChance = 0.9f, reviveDelay = new Vector2(1f, 4f),
                tapShare = 0.6f, tapRate = new Vector2(7f, 15f), tapSeconds = new Vector2(4f, 9f), likesPerSecond = 10f,
                smallEvery = new Vector2(6f, 12f), mediumEvery = new Vector2(25f, 40f), bigEvery = new Vector2(70f, 100f),
                hugeEvery = new Vector2(240f, 420f), socialEvery = new Vector2(12f, 25f),
            },
        };

        static readonly string[] ActivityNames = { "PASSIF", "NORMAL", "TRÈS ACTIF" };

        Profile P => Profiles[Mathf.Clamp((int)activity, 0, Profiles.Length - 1)];

        int counter;
        Activity shownActivity;
        float nextAuto, nextChat, nextLike, nextSmall, nextMedium, nextBig, nextHuge, nextSocial, nextTapper;
        readonly List<LiveViewer> pick = new();

        /// <summary>One viewer tapping likes hard for a while; sent in batches like TikTok does (every 0.4-1 s).</summary>
        class Tapper
        {
            public LiveUserInfo user;
            public string id;
            public float rate, until, lastSend, nextSend;
            /// <summary>Started by the keyboard (L): it does not count in the automatic share.</summary>
            public bool manual;
        }

        readonly List<Tapper> tappers = new();
        /// <summary>K.O.'d viewers who will write back: when, who.</summary>
        readonly List<(float at, LiveViewer viewer)> comebacks = new();

        static readonly string[] Names =
        {
            "lea", "max", "nina", "kenzo", "ines", "yanis", "sarah", "theo", "lina", "adam", "jade", "noah",
            "zoe", "ryan", "emma", "sami", "manon", "enzo", "chloe", "nael", "louna", "ilyes", "maya", "tom",
        };

        static readonly string[] Suffixes = { "_92", "du13", ".off", "_tv", "77", "x", "_fr", ".prd", "_ttv", "2k8", "_", "69", "31", "bzh" };

        static readonly string[] Comments =
        {
            "go", "je joue", "moi", "on va le défoncer", "allez", "le patron va tomber", "je suis là", "let's go",
            "hello", "trop bien ce jeu", "c'est parti", "on gagne celle-là", "1", "first", "encore moi",
            "pompe", "machette", "tesla", "revolver",
        };

        /// <summary>What a K.O.'d viewer writes (never a weapon word: that would change their weapon).</summary>
        static readonly string[] ComebackComments =
        {
            "debout !", "je me relève", "pas fini", "encore !", "relève toi", "allez allez", "je reviens", "noooon", "go go",
        };

        static readonly string[] Raiders = { "la_team_ostrov", "zonardtv", "kevin_live", "streamdu93", "chaine_de_nuit" };

        void OnEnable() => Candidate.Fell += OnFell;

        void OnDisable() => Candidate.Fell -= OnFell;

        void Start()
        {
            var config = LiveConfig.Current;
            if (autoFill && (config.tiktok || !string.IsNullOrEmpty(config.twitchChannel)))
            {
                autoFill = false;
                Debug.Log("[SURVIS] Une vraie plateforme est réglée : faux spectateurs automatiques coupés (F9 pour les lancer quand même).");
            }
            shownActivity = activity;
            ResetTimers();
        }

        /// <summary>The next gift, follow, tap session... from now, at the current activity.</summary>
        void ResetTimers()
        {
            float t = Time.time;
            var p = P;
            nextSmall = Next(t, p.smallEvery);
            nextMedium = Next(t, p.mediumEvery);
            nextBig = Next(t, p.bigEvery);
            nextHuge = Next(t, p.hugeEvery);
            nextSocial = Next(t, p.socialEvery);
            nextChat = Next(t, p.chatEvery);
            nextTapper = t + 0.5f;
        }

        /// <summary>A moment in <paramref name="every"/> seconds from <paramref name="t"/>; never when the range is zero.</summary>
        static float Next(float t, Vector2 every) => every.y <= 0f ? float.MaxValue : t + Random.Range(every.x, every.y);

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null) Keys(kb);
            if (activity != shownActivity)
            {
                shownActivity = activity;
                ResetTimers();
                Debug.Log($"[SIM] activité du chat : {ActivityNames[(int)activity]}");
            }
            UpdateTappers(); // keyboard sessions run with the automatic mode off too
            if (!autoFill) return;
            AutoFill();
            Chatter();
            Comebacks();
            AutoLikes();
            AutoTappers();
            AutoGifts();
            AutoSocial();
        }

        void Keys(Keyboard kb)
        {
            bool shift = kb.shiftKey.isPressed, ctrl = kb.ctrlKey.isPressed, alt = kb.altKey.isPressed;
            if (kb.f8Key.wasPressedThisFrame)
            {
                int n = shift ? 10 : 1;
                for (int i = 0; i < n; i++) NewViewer();
            }
            if (kb.f9Key.wasPressedThisFrame)
            {
                autoFill = !autoFill;
                Debug.Log($"[SURVIS] Faux spectateurs automatiques : {(autoFill ? "oui" : "non")}.");
            }
            if (kb.f10Key.wasPressedThisFrame) activity = (Activity)(((int)activity + 1) % Profiles.Length);
            if (kb.gKey.wasPressedThisFrame)
            {
                if (alt) Gift(Giver(), "Galaxie", 1000, 1);
                else if (ctrl) Gift(Giver(), "Cœurs", 100, 1);
                else if (shift) Gift(Giver(), "Donut", 30, 1);
                else Gift(Giver(), "Rose", 1, Random.Range(1, 16));
            }
            if (kb.bKey.wasPressedThisFrame) Gift(Giver(), "Pistolet à billets", 500, 1);
            if (kb.lKey.wasPressedThisFrame)
            {
                if (shift) LikeBurst(60);
                else
                {
                    int n = ctrl ? 3 : 1;
                    for (int i = 0; i < n; i++)
                    {
                        var user = Player();
                        if (StartTapper(user, 14f, 5f, true)) Debug.Log($"[SIM] {user.name} tape des likes (14/s, 5 s)");
                    }
                }
            }
            if (kb.kKey.wasPressedThisFrame) LiveEvents.Follow(Someone(0.4f));
            if (kb.pKey.wasPressedThisFrame) LiveEvents.Share(Someone(0.2f));
            if (kb.uKey.wasPressedThisFrame) FanClubJoin();
            if (kb.jKey.wasPressedThisFrame) Subscribe();
            if (kb.rKey.wasPressedThisFrame) Raid();
        }

        // ---------- Viewers ----------

        /// <summary>The simulator's own viewers (never a real TikTok / Twitch viewer: we do not speak for them).</summary>
        void SimViewers()
        {
            pick.Clear();
            foreach (var v in LiveEvents.Viewers)
                if (v.platform == Platform) pick.Add(v);
        }

        /// <summary>
        /// An existing viewer as the adapters would send them again: the RAW user id (LiveViewer.id is
        /// "platform:userId"; passing it whole would create a new viewer "sim:sim:..." and a new saved profile).
        /// </summary>
        static LiveUserInfo Info(LiveViewer v)
        {
            int colon = v.id.IndexOf(':');
            return new LiveUserInfo(v.platform, colon >= 0 ? v.id.Substring(colon + 1) : v.id, v.name);
        }

        LiveUserInfo NewUser()
        {
            counter++;
            string name = Names[Random.Range(0, Names.Length)] + Suffixes[Random.Range(0, Suffixes.Length)];
            return new LiveUserInfo(Platform, "sim_" + counter, name);
        }

        /// <summary>
        /// A random simulated viewer who plays (has a candidate), or a new one with probability
        /// <paramref name="newChance"/> (or when there is none) as long as the arena has room under
        /// <see cref="autoTarget"/> + <see cref="midRoundExtra"/>: a test with 3 candidates stays at 3.
        /// </summary>
        LiveUserInfo Someone(float newChance)
        {
            Players();
            bool room = RoomForNew;
            if (room && (pick.Count == 0 || Random.value < newChance)) return NewUser();
            if (pick.Count == 0) SimViewers();
            if (pick.Count == 0) return NewUser();
            return Info(pick[Random.Range(0, pick.Count)]);
        }

        /// <summary>A newcomer may still drop in (a gift or a follow from someone new makes them join).</summary>
        bool RoomForNew
        {
            get
            {
                var round = LiveRound.Instance;
                return !round || round.Total < autoTarget + (activity == Activity.Passive ? 0 : midRoundExtra);
            }
        }

        /// <summary>The simulator's viewers who have a candidate right now.</summary>
        void Players()
        {
            pick.Clear();
            foreach (var v in LiveEvents.Viewers)
                if (v.platform == Platform && Candidate.Of(v)) pick.Add(v);
        }

        /// <summary>Gifts come mostly from viewers already playing, sometimes from a newcomer (a gift makes them join).</summary>
        LiveUserInfo Giver() => Someone(0.25f);

        // Version 8: with the weapon rule on, a fake viewer signs up by naming a weapon (as a real one must).
        void NewViewer() => LiveEvents.Comment(NewUser(), LiveRound.JoinByWeapon ? Candidate.Families[Random.Range(0, Candidate.Families.Length)] : Comments[Random.Range(0, Comments.Length)]);

        // ---------- Events ----------

        static void Gift(LiveUserInfo user, string giftName, int coinsEach, int count)
        {
            LiveEvents.Gift(user, giftName, coinsEach, count);
            int total = coinsEach * count;
            if (total >= 100) Debug.Log($"[SIM] {user.name} : {giftName} x{count} ({total} pièces)");
        }

        /// <summary>L: about <paramref name="total"/> likes, split between 3 to 6 viewers, like a chat that wakes up.</summary>
        void LikeBurst(int total)
        {
            int givers = Random.Range(3, 7);
            for (int i = 0; i < givers && total > 0; i++)
            {
                int n = i == givers - 1 ? total : Mathf.Max(1, Random.Range(total / (givers - i) / 2, total / (givers - i) * 2));
                n = Mathf.Min(n, total);
                total -= n;
                LiveEvents.Like(Someone(0.15f), n);
            }
        }

        /// <summary>A simulated viewer who has a standing candidate and is not tapping already (a new one if there is none).</summary>
        LiveUserInfo Player()
        {
            Players();
            for (int i = pick.Count - 1; i >= 0; i--)
            {
                var c = Candidate.Of(pick[i]);
                if (!c || c.Down || Tapping(pick[i].id)) pick.RemoveAt(i);
            }
            return pick.Count > 0 ? Info(pick[Random.Range(0, pick.Count)]) : Someone(0.1f);
        }

        bool Tapping(string id)
        {
            for (int i = 0; i < tappers.Count; i++)
                if (tappers[i].id == id) return true;
            return false;
        }

        /// <summary>One viewer starts tapping <paramref name="rate"/> likes a second for <paramref name="seconds"/> (false: already tapping).</summary>
        bool StartTapper(LiveUserInfo user, float rate, float seconds, bool manual)
        {
            string id = user.platform + ":" + user.userId;
            if (Tapping(id)) return false;
            float t = Time.time;
            tappers.Add(new Tapper { user = user, id = id, rate = rate, until = t + seconds, lastSend = t, nextSend = t + Random.Range(0.2f, 0.5f), manual = manual });
            return true;
        }

        /// <summary>The tap sessions send their likes in batches, like the platforms do (a count every 0.4-1 s).</summary>
        void UpdateTappers()
        {
            if (tappers.Count == 0) return;
            float t = Time.time;
            for (int i = tappers.Count - 1; i >= 0; i--)
            {
                var tap = tappers[i];
                bool over = t >= tap.until;
                if (t >= tap.nextSend || over)
                {
                    int n = Mathf.RoundToInt(tap.rate * (Mathf.Min(t, tap.until) - tap.lastSend) * Random.Range(0.8f, 1.2f));
                    if (n > 0) LiveEvents.Like(tap.user, n);
                    tap.lastSend = t;
                    tap.nextSend = t + Random.Range(0.4f, 1f);
                }
                if (over) tappers.RemoveAt(i);
            }
        }

        /// <summary>
        /// Automatic mode, during the fights: about <see cref="Profile.tapShare"/> of the players tap at any moment, each in
        /// a session of a few seconds (viewers take turns, like a real chat).
        /// </summary>
        void AutoTappers()
        {
            var p = P;
            float t = Time.time;
            if (p.tapShare <= 0f || t < nextTapper) return;
            nextTapper = t + Random.Range(0.3f, 0.7f);
            var round = LiveRound.Instance;
            if (!round || !round.Fighting) return;
            int auto = 0;
            foreach (var tap in tappers)
                if (!tap.manual) auto++;
            int want = Mathf.RoundToInt(p.tapShare * round.Standing);
            if (auto >= want) return;
            var user = Player();
            if (!Candidate.Of(LiveEvents.Find(user.platform + ":" + user.userId))) return; // nobody standing to tap for
            StartTapper(user, Random.Range(p.tapRate.x, p.tapRate.y), Random.Range(p.tapSeconds.x, p.tapSeconds.y), false);
        }

        /// <summary>U: a viewer who plays but is not in the fan club joins it (they comment with the fan club flag on).</summary>
        void FanClubJoin()
        {
            SimViewers();
            for (int i = pick.Count - 1; i >= 0; i--)
                if (pick[i].fanClub) pick.RemoveAt(i);
            var user = pick.Count > 0 ? Info(pick[Random.Range(0, pick.Count)]) : NewUser();
            user.fanClub = true;
            user.fanClubLevel = 1;
            LiveEvents.Comment(user, "je rejoins le fan club !");
        }

        /// <summary>J: a subscription = Subscribe and a gift worth the configured value, like the real adapters.</summary>
        void Subscribe()
        {
            var user = Someone(0.2f);
            LiveEvents.Subscribe(user, Random.Range(1, 13));
            Gift(user, "Abonnement", LiveConfig.Current.tiktokSubValue, 1);
        }

        void Raid()
        {
            counter++;
            var raider = new LiveUserInfo(Platform, "sim_raid_" + counter, Raiders[Random.Range(0, Raiders.Length)]);
            LiveEvents.Raid(raider, Random.Range(5, 120));
        }

        // ---------- Automatic mode ----------

        /// <summary>Viewers already in keep writing now and then: their candidates light up, and heal during a fight.</summary>
        void Chatter()
        {
            if (Time.time < nextChat) return;
            nextChat = Next(Time.time, P.chatEvery);
            Players();
            if (pick.Count == 0) return;
            var who = pick[Random.Range(0, pick.Count)];
            // Version 8 (LiveRivalry): now and then a viewer challenges another one ("duel @lea_92"), or asks for a revenge.
            if (pick.Count >= 2 && Random.value < 0.06f)
            {
                var other = pick[Random.Range(0, pick.Count)];
                if (other != who)
                {
                    LiveEvents.Comment(Info(who), Random.value < 0.2f ? "revanche !" : "duel @" + other.name);
                    return;
                }
            }
            LiveEvents.Comment(Info(who), Comments[Random.Range(0, Comments.Length)]);
        }

        /// <summary>A fake viewer's candidate fell: at this activity, they may write back in a few seconds (it brings it back).</summary>
        void OnFell(Candidate c)
        {
            if (!autoFill || !c || c.Viewer == null || c.Viewer.platform != Platform) return;
            var p = P;
            if (p.reviveChance <= 0f || Random.value >= p.reviveChance) return;
            comebacks.Add((Time.time + Random.Range(p.reviveDelay.x, p.reviveDelay.y), c.Viewer));
        }

        void Comebacks()
        {
            if (comebacks.Count == 0) return;
            float t = Time.time;
            for (int i = comebacks.Count - 1; i >= 0; i--)
            {
                if (comebacks[i].at > t) continue;
                var v = comebacks[i].viewer;
                comebacks.RemoveAt(i);
                var c = Candidate.Of(v);
                if (c && c.Down) LiveEvents.Comment(Info(v), ComebackComments[Random.Range(0, ComebackComments.Length)]);
            }
        }

        /// <summary>Tops the arena up during the inscriptions, and now and then someone new drops in mid-round (not in PASSIVE).</summary>
        void AutoFill()
        {
            var round = LiveRound.Instance;
            if (!round || Time.time < nextAuto) return;
            if (round.Phase == LivePhase.Inscriptions && round.Total < autoTarget)
            {
                nextAuto = Time.time + 0.35f;
                NewViewer();
            }
            else if (activity != Activity.Passive && round.Fighting && round.Total < autoTarget + midRoundExtra)
            {
                nextAuto = Time.time + Random.Range(5f, 11f);
                NewViewer();
            }
            else nextAuto = Time.time + 1f;
        }

        /// <summary>
        /// Background likes from random viewers, a few per second, at a rate that drifts between calm and frantic (Perlin
        /// noise), so the audimat gauge is seen filling at different speeds.
        /// </summary>
        void AutoLikes()
        {
            float max = P.likesPerSecond;
            float t = Time.time;
            if (max <= 0f || t < nextLike) return;
            float interval = Random.Range(0.3f, 0.7f);
            nextLike = t + interval;
            Players();
            if (pick.Count == 0) return;
            float perSecond = max * (0.15f + 0.85f * Mathf.PerlinNoise(t * 0.03f, 0.37f));
            int taps = Mathf.RoundToInt(perSecond * interval * Random.Range(0.5f, 1.5f));
            if (taps > 0) LiveEvents.Like(Info(pick[Random.Range(0, pick.Count)]), taps);
        }

        void AutoGifts()
        {
            var p = P;
            float t = Time.time;
            if (t >= nextSmall)
            {
                nextSmall = Next(t, p.smallEvery);
                float r = Random.value;
                if (r < 0.7f) Gift(Giver(), "Rose", 1, Random.Range(1, 16));
                else if (r < 0.85f) Gift(Giver(), "TikTok", 1, Random.Range(1, 6));
                else Gift(Giver(), "Cœur", 5, 1);
            }
            if (t >= nextMedium)
            {
                nextMedium = Next(t, p.mediumEvery);
                float r = Random.value;
                if (r < 0.5f) Gift(Giver(), "Donut", 30, Random.Range(1, 4));
                else if (r < 0.75f) Gift(Giver(), "Rosa", 10, Random.Range(1, 10));
                else Gift(Giver(), "Parfum", 20, Random.Range(1, 5));
            }
            if (t >= nextBig)
            {
                nextBig = Next(t, p.bigEvery);
                float r = Random.value;
                if (r < 0.4f) Gift(Giver(), "Cœurs", 100, 1);
                else if (r < 0.75f) Gift(Giver(), "Confettis", 100, 1);
                else Gift(Giver(), "Pistolet à billets", 500, 1);
            }
            if (t >= nextHuge)
            {
                nextHuge = Next(t, p.hugeEvery);
                Gift(Giver(), "Galaxie", 1000, 1);
            }
        }

        void AutoSocial()
        {
            float t = Time.time;
            if (t < nextSocial) return;
            nextSocial = Next(t, P.socialEvery);
            if (Random.value < 0.6f) LiveEvents.Follow(Someone(0.3f));
            else LiveEvents.Share(Someone(0.1f));
        }
    }
}
