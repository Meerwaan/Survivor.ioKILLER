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
    /// F8 one new viewer comments, Shift+F8 ten. F9 automatic mode on/off.
    /// G a small gift (Rose combo x1-15), Shift+G 30 coins (Donut), Ctrl+G 100 (Cœurs), B 500 (Pistolet à billets),
    /// Alt+G 1000 (Galaxie). L one playing viewer taps likes hard for 5 s (tap-to-boost: their candidate fires faster),
    /// Ctrl+L three viewers at once, Shift+L a burst of 60 likes spread over several viewers (the audimat).
    /// K a follow, P a share, U a fan club join (an existing viewer comments with the fan club flag), J a subscription,
    /// R a raid.
    ///
    /// Automatic mode keeps about <see cref="autoTarget"/> candidates in the arena, makes them chat, tap likes
    /// continuously at a varying rate (and now and then one viewer taps hard for a few seconds, like a real fan), and
    /// gives gifts of every tier (small every 6-12 s, 10-99 every 25-40 s, 100+ every 70-100 s, 1000 rarely) plus a
    /// follow or a share now and then, so a round runs and shows everything on its own. It starts on only when no real
    /// platform is set in survis_config.json: fake gifts must never show up in a real live by accident (F9 turns it on
    /// anyway). Console: one "[SIM]" line per gift of 100 coins or more and per keyboard tap session, nothing else.
    /// </summary>
    public class LiveSimulator : MonoBehaviour
    {
        public bool autoFill = true;
        public int autoTarget = 16;
        [Tooltip("Automatic mode: seconds between two viewers starting a hard tap session (tap-to-boost).")]
        public Vector2 tapSessionEvery = new(4f, 9f);
        [Tooltip("Likes per second of a tap session (a fast tapper does 10-15).")]
        public Vector2 tapRate = new(7f, 16f);
        [Tooltip("Seconds a tap session lasts.")]
        public Vector2 tapSeconds = new(3f, 7f);

        const string Platform = "sim";

        int counter;
        float nextAuto, nextChat, nextLike, nextSmall, nextMedium, nextBig, nextHuge, nextSocial, nextTapper;
        readonly List<LiveViewer> pick = new();

        /// <summary>One viewer tapping likes hard for a while; sent in batches like TikTok does (every 0.4-1 s).</summary>
        class Tapper
        {
            public LiveUserInfo user;
            public string id;
            public float rate, until, lastSend, nextSend;
        }

        readonly List<Tapper> tappers = new();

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

        static readonly string[] Raiders = { "la_team_ostrov", "zonardtv", "kevin_live", "streamdu93", "chaine_de_nuit" };

        void Start()
        {
            var config = LiveConfig.Current;
            if (autoFill && (config.tiktok || !string.IsNullOrEmpty(config.twitchChannel)))
            {
                autoFill = false;
                Debug.Log("[SURVIS] Une vraie plateforme est réglée : faux spectateurs automatiques coupés (F9 pour les lancer quand même).");
            }
            float t = Time.unscaledTime;
            nextSmall = t + Random.Range(6f, 12f);
            nextMedium = t + Random.Range(25f, 40f);
            nextBig = t + Random.Range(70f, 100f);
            nextHuge = t + Random.Range(240f, 420f);
            nextSocial = t + Random.Range(12f, 25f);
            nextTapper = t + Random.Range(tapSessionEvery.x, tapSessionEvery.y);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null) Keys(kb);
            UpdateTappers(); // keyboard sessions run with the automatic mode off too
            if (!autoFill) return;
            AutoFill();
            Chatter();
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
                        if (StartTapper(user, 14f, 5f)) Debug.Log($"[SIM] {user.name} tape des likes (14/s, 5 s)");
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

        /// <summary>A random simulated viewer, or a new one with probability <paramref name="newChance"/> (or when there is none).</summary>
        LiveUserInfo Someone(float newChance)
        {
            SimViewers();
            if (pick.Count == 0 || Random.value < newChance) return NewUser();
            return Info(pick[Random.Range(0, pick.Count)]);
        }

        /// <summary>Gifts come mostly from viewers already playing, sometimes from a newcomer (a gift makes them join).</summary>
        LiveUserInfo Giver() => Someone(0.25f);

        void NewViewer() => LiveEvents.Comment(NewUser(), Comments[Random.Range(0, Comments.Length)]);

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

        /// <summary>A simulated viewer who has a candidate and is not tapping already (a new one if there is none).</summary>
        LiveUserInfo Player()
        {
            SimViewers();
            for (int i = pick.Count - 1; i >= 0; i--)
                if (!Candidate.Of(pick[i]) || Tapping(pick[i].id)) pick.RemoveAt(i);
            return pick.Count > 0 ? Info(pick[Random.Range(0, pick.Count)]) : Someone(0.1f);
        }

        bool Tapping(string id)
        {
            for (int i = 0; i < tappers.Count; i++)
                if (tappers[i].id == id) return true;
            return false;
        }

        /// <summary>One viewer starts tapping <paramref name="rate"/> likes a second for <paramref name="seconds"/> (false: already tapping).</summary>
        bool StartTapper(LiveUserInfo user, float rate, float seconds)
        {
            string id = user.platform + ":" + user.userId;
            if (Tapping(id)) return false;
            float t = Time.unscaledTime;
            tappers.Add(new Tapper { user = user, id = id, rate = rate, until = t + seconds, lastSend = t, nextSend = t + Random.Range(0.2f, 0.5f) });
            return true;
        }

        /// <summary>The tap sessions send their likes in batches, like the platforms do (a count every 0.4-1 s).</summary>
        void UpdateTappers()
        {
            if (tappers.Count == 0) return;
            float t = Time.unscaledTime;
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

        /// <summary>Automatic mode: now and then one playing viewer taps hard for a few seconds (tap-to-boost).</summary>
        void AutoTappers()
        {
            float t = Time.unscaledTime;
            if (t < nextTapper) return;
            nextTapper = t + Random.Range(tapSessionEvery.x, tapSessionEvery.y);
            var round = LiveRound.Instance;
            if (!round || !round.Fighting) return;
            StartTapper(Player(), Random.Range(tapRate.x, tapRate.y), Random.Range(tapSeconds.x, tapSeconds.y));
        }

        /// <summary>U: a viewer who plays but is not in the fan club joins it (they comment with the flag on).</summary>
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

        /// <summary>Viewers already in keep writing now and then: their candidates light up.</summary>
        void Chatter()
        {
            if (Time.unscaledTime < nextChat) return;
            nextChat = Time.unscaledTime + Random.Range(1.2f, 2.8f);
            SimViewers();
            if (pick.Count == 0) return;
            LiveEvents.Comment(Info(pick[Random.Range(0, pick.Count)]), Comments[Random.Range(0, Comments.Length)]);
        }

        /// <summary>Tops the arena up during the inscriptions, and now and then someone new drops in mid-round.</summary>
        void AutoFill()
        {
            var round = LiveRound.Instance;
            if (!round || Time.unscaledTime < nextAuto) return;
            if (round.Phase == LivePhase.Inscriptions && round.Total < autoTarget)
            {
                nextAuto = Time.unscaledTime + 0.35f;
                NewViewer();
            }
            else if (round.Fighting && round.Total < autoTarget + 6)
            {
                nextAuto = Time.unscaledTime + Random.Range(5f, 11f);
                NewViewer();
            }
            else nextAuto = Time.unscaledTime + 1f;
        }

        /// <summary>
        /// Taps all the time from several viewers, a few per second, at a rate that drifts between calm and frantic
        /// (Perlin noise), so the audimat gauge is seen filling at different speeds.
        /// </summary>
        void AutoLikes()
        {
            float t = Time.unscaledTime;
            if (t < nextLike) return;
            float interval = Random.Range(0.3f, 0.7f);
            nextLike = t + interval;
            SimViewers();
            if (pick.Count == 0) return;
            float perSecond = 1.5f + 9f * Mathf.PerlinNoise(t * 0.03f, 0.37f);
            int taps = Mathf.Max(1, Mathf.RoundToInt(perSecond * interval * Random.Range(0.5f, 1.5f)));
            LiveEvents.Like(Info(pick[Random.Range(0, pick.Count)]), taps);
        }

        void AutoGifts()
        {
            float t = Time.unscaledTime;
            if (t >= nextSmall)
            {
                nextSmall = t + Random.Range(6f, 12f);
                float r = Random.value;
                if (r < 0.7f) Gift(Giver(), "Rose", 1, Random.Range(1, 16));
                else if (r < 0.85f) Gift(Giver(), "TikTok", 1, Random.Range(1, 6));
                else Gift(Giver(), "Cœur", 5, 1);
            }
            if (t >= nextMedium)
            {
                nextMedium = t + Random.Range(25f, 40f);
                float r = Random.value;
                if (r < 0.5f) Gift(Giver(), "Donut", 30, Random.Range(1, 4));
                else if (r < 0.75f) Gift(Giver(), "Rosa", 10, Random.Range(1, 10));
                else Gift(Giver(), "Parfum", 20, Random.Range(1, 5));
            }
            if (t >= nextBig)
            {
                nextBig = t + Random.Range(70f, 100f);
                float r = Random.value;
                if (r < 0.4f) Gift(Giver(), "Cœurs", 100, 1);
                else if (r < 0.75f) Gift(Giver(), "Confettis", 100, 1);
                else Gift(Giver(), "Pistolet à billets", 500, 1);
            }
            if (t >= nextHuge)
            {
                nextHuge = t + Random.Range(240f, 420f);
                Gift(Giver(), "Galaxie", 1000, 1);
            }
        }

        void AutoSocial()
        {
            float t = Time.unscaledTime;
            if (t < nextSocial) return;
            nextSocial = t + Random.Range(12f, 25f);
            if (Random.value < 0.6f) LiveEvents.Follow(Someone(0.3f));
            else LiveEvents.Share(Someone(0.1f));
        }
    }
}
