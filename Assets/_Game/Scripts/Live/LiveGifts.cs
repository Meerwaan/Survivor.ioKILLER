using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survivor
{
    /// <summary>
    /// Everything viewers pay or tap for (Docs/ModeLive.md 14.2 and 14.3): gifts by coin value, likes (the audimat
    /// gauge for the team, tap-to-boost for the tapper's own candidate: Candidate.AddLikes), follows, shares, fan club
    /// joins, subs, raids, turned into boosts on the candidates and team spectacles.
    /// Every gift does two things at once: a boost for the giver's own candidate (to climb the kill board) and a bit of
    /// audimat for the team. From 100 coins it also queues a team spectacle in the giver's name (LiveGifts.Spectacles.cs).
    /// The HUD reads <see cref="Tiers"/>, <see cref="Audimat01"/>, <see cref="TopDonors"/>, the spectacle queue, and
    /// listens to <see cref="Alert"/>: this class never draws a banner itself.
    /// Nothing here ever helps the Patron or hurts another viewer (TikTok's rules on games driven by gifts).
    /// </summary>
    public partial class LiveGifts : MonoBehaviour
    {
        public static LiveGifts Instance { get; private set; }

        /// <summary>Indexes in <see cref="Tiers"/>.</summary>
        public const int TierBoost = 0, TierGiant = 1, TierOrbital = 2, TierBomb = 3, TierStar = 4;

        /// <summary>A gift tier, by coin value: what the on-screen legend shows.</summary>
        public class Tier
        {
            /// <summary>Smallest value (TikTok coins) of the tier.</summary>
            public int minCoins;
            /// <summary>Short name shown on screen ("BOOST", "GÉANT"...).</summary>
            public string title;
            /// <summary>One short line for the legend ("ton arme +1, tir x2").</summary>
            public string legend;
            /// <summary>Example gift for the legend ("Rose").</summary>
            public string example;
            public Color color;
            /// <summary>Helps the whole chat, not only the giver.</summary>
            public bool team;
        }

        public static readonly List<Tier> Tiers = new();

        /// <summary>
        /// Filled before anything reads it (the HUD may draw the legend before this component wakes up). Examples are
        /// real TikTok gifts at the tier's price: Rose 1, Doughnut 30, Hand Hearts 100, Money Gun 500, Galaxy 1000.
        /// </summary>
        static LiveGifts()
        {
            Tiers.Add(new Tier { minCoins = 1, title = "BOOST", legend = "ton arme +1, tir x2", example = "Rose", color = UIKit.Hex(0x7CE38B) });
            Tiers.Add(new Tier { minCoins = 10, title = "GÉANT", legend = "ton perso géant, arme +3", example = "Donut", color = UIKit.Hex(0x5AB8FF) });
            Tiers.Add(new Tier { minCoins = 100, title = "FRAPPE ORBITALE", legend = "ton arme +6, laser pour tous", example = "Cœurs", color = UIKit.Hex(0xFF5FC8), team = true });
            Tiers.Add(new Tier { minCoins = 500, title = "BOMBARDEMENT", legend = "ton arme ultime, bombes", example = "Money Gun", color = UIKit.Hex(0xFF8A3D), team = true });
            Tiers.Add(new Tier { minCoins = 1000, title = "LA STAR DU SOIR", legend = "tenue d'or, écran rasé", example = "Galaxie", color = UIKit.Hex(0xF4C84A), team = true });
        }

        /// <summary>Index in <see cref="Tiers"/> for a value in coins (-1 = below the first tier).</summary>
        public static int TierOf(int coins)
        {
            int t = -1;
            for (int i = 0; i < Tiers.Count; i++)
                if (coins >= Tiers[i].minCoins) t = i;
            return t;
        }

        /// <summary>
        /// Weapon levels a gift of this value buys: always more for more coins, but less and less per coin, so a whale
        /// is strong without making the rest of the chat pointless. 1 coin +1, 5 +2, 10 +3, 30 +4, 100 +6, 500 +9 (the
        /// evolution from a fresh weapon, which needs 5), 1000 +15 (the evolution and 10 more), then slowly up to +20.
        /// </summary>
        public static int LevelsFor(int coins)
        {
            if (coins <= 0) return 0;
            if (coins <= LevelCurve[0].x) return Mathf.RoundToInt(LevelCurve[0].y);
            for (int i = 1; i < LevelCurve.Length; i++)
            {
                Vector2 a = LevelCurve[i - 1], b = LevelCurve[i];
                if (coins > b.x) continue;
                float t = Mathf.Log(coins / a.x) / Mathf.Log(b.x / a.x);
                return Mathf.FloorToInt(Mathf.Lerp(a.y, b.y, t) + 0.001f);
            }
            return Mathf.RoundToInt(LevelCurve[LevelCurve.Length - 1].y);
        }

        static readonly Vector2[] LevelCurve =
        {
            new(1, 1), new(5, 2), new(10, 3), new(30, 4), new(100, 6), new(500, 9), new(1000, 15), new(30000, 20),
        };

        /// <summary>What the HUD pops when something is bought: who, what it does, how loud.</summary>
        public class GiftAlert
        {
            public LiveViewer viewer;
            /// <summary>Big line ("GÉANT !").</summary>
            public string title;
            /// <summary>Small line ("lea_92 · Donut x3 · ton candidat devient géant").</summary>
            public string subtitle;
            public Color color;
            /// <summary>-1 for likes / follows / shares, else the gift tier.</summary>
            public int tier = -1;
            /// <summary>Gifts in the combo (x10).</summary>
            public int count = 1;
            public float seconds = 2.5f;
            /// <summary>A big one: full-width banner; else a small line in the feed.</summary>
            public bool big;
        }

        public event Action<GiftAlert> Alert;

        /// <summary>The likes gauge 0-1: full = the whole chat is revived and enraged.</summary>
        public float Audimat01 { get; protected set; }

        /// <summary>Likes the audimat needs right now to fill: it follows the chat's likes rate (about 30 s of fight).</summary>
        public int AudimatGoal => Mathf.RoundToInt(Mathf.Clamp(likesPerSecond * AudimatFillSeconds, AudimatMinGoal, AudimatMaxGoal));
        /// <summary>The chat's likes per second, smoothed over ~20 s.</summary>
        public float LikesPerSecond => likesPerSecond;
        /// <summary>Likes of the whole chat in this live.</summary>
        public int TotalLikes { get; private set; }
        /// <summary>Shares that gave the chat a level this round (3 at most).</summary>
        public int SharesThisRound => sharesThisRound;

        /// <summary>Team spectacles waiting their turn (one at a time), and the name of the next giver ("" = none).</summary>
        public int QueuedSpectacles { get; protected set; }
        public string NextSpectacle { get; protected set; } = "";

        /// <summary>The biggest givers of this live (coins), most first.</summary>
        public List<LiveViewer> TopDonors(int count)
        {
            var list = new List<LiveViewer>();
            foreach (var v in LiveEvents.Viewers)
                if (v.coinsThisLive > 0) list.Add(v);
            list.Sort((a, b) => b.coinsThisLive.CompareTo(a.coinsThisLive));
            if (list.Count > count) list.RemoveRange(count, list.Count - count);
            return list;
        }

        /// <summary>The HUD's handler must never break the gift that raised the alert.</summary>
        protected void RaiseAlert(GiftAlert alert)
        {
            if (alert == null) return;
            try { Alert?.Invoke(alert); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ---------- Tuning ----------

        /// <summary>Seconds of fight the audimat should take to fill at the chat's current likes rate.</summary>
        const float AudimatFillSeconds = 30f;
        /// <summary>RAGE for the whole chat when the audimat is full (version 6: 10 s, was 8: the likes are what wins).</summary>
        const float AudimatRage = 10f;
        /// <summary>
        /// No real ceiling (version 6): the old 6000 let a 10 000-viewer live fill it every few seconds (permanent RAGE
        /// and revives). The goal follows the likes rate whatever the audience.
        /// </summary>
        const int AudimatMinGoal = 60, AudimatMaxGoal = 400000;
        /// <summary>"LE PUBLIC EN VEUT PLUS" at most once every this many seconds of fight: a like storm waits, full.</summary>
        const float AudimatEvery = 25f;
        /// <summary>
        /// Seconds of team RAGE the gifts may give in one round, all together (lasers, the star): a gift storm helps a lot
        /// but cannot make the whole fight boosted on its own. The audimat's RAGE (the likes) is not counted.
        /// </summary>
        const float TeamRageBudget = 20f;
        /// <summary>Seconds over which the likes rate is smoothed: a like storm raises the goal, but not at once.</summary>
        const float RateSmoothing = 20f;
        /// <summary>The same tier again from the same viewer within 30 s lasts 70 % as long (down to a third).</summary>
        const float RepeatWindow = 30f, RepeatFactor = 0.7f, RepeatFloor = 0.34f;
        /// <summary>Seconds between two Patron lines from here (thanks, fan club, raid): the biggest one waiting wins.</summary>
        const float LineEvery = 4f;
        const int SharesPerRound = 3;

        static readonly float[] AlertSeconds = { 2.5f, 3f, 3.5f, 4f, 5f };
        static readonly int[] LikeMilestones = { 100, 250, 500, 1000, 2500, 5000, 10000, 25000, 50000, 100000, 250000, 500000, 1000000 };

        static readonly Color LikeColor = UIKit.Hex(0xFF7EB6);
        static readonly Color FollowColor = UIKit.Hex(0xB9E4FF);
        static readonly Color ShareColor = UIKit.Hex(0xD59CFF);
        static readonly Color ClubColor = UIKit.Hex(0xFFD86B);
        static readonly Color SubColor = UIKit.Hex(0xFFB0E0);
        static readonly Color RaidColor = UIKit.Hex(0xA98BFF);

        // ---------- State ----------

        /// <summary>What we remember about one viewer for this live.</summary>
        class ViewerState
        {
            public readonly float[] tierAt = { -999f, -999f, -999f, -999f, -999f };
            public readonly float[] tierFactor = { 1f, 1f, 1f, 1f, 1f };
            public bool followed;
            /// <summary>Bought while waiting for a spot: given when their candidate appears.</summary>
            public int pendingLevels;
            public bool pendingStar;
        }

        readonly Dictionary<string, ViewerState> states = new();
        /// <summary>Viewers we got an event from in this live (a fan club "join" on first sight is an old member).</summary>
        readonly HashSet<string> seen = new();
        readonly List<LiveViewer> pendingViewers = new();
        readonly List<(LiveViewer viewer, bool firstSight)> clubJoins = new();
        readonly HashSet<string> subsNow = new(), arrivedNow = new();
        /// <summary>Round levels bought during COUPEZ: the next round start would wipe them, so they wait for the show.</summary>
        readonly Dictionary<LiveViewer, int> heldRoundLevels = new();
        int heldShareLevels, sharesThisRound, nextMilestone;
        float lastAudimatAt = -999f, teamRageUsed;
        float likesPerSecond = AudimatMinGoal / AudimatFillSeconds, likeBucket, likeClock;
        float nextPendingCheck, nextSmallSound, nextGiantSound, nextFollowSound;
        float popTokens = 10f, popTokensAt;
        string pendingLine;
        float pendingLineScore, nextLineAt;
        LiveRound hookedRound;

        // ---------- Life cycle ----------

        void Awake() => Instance = this;

        void OnEnable()
        {
            LiveEvents.Gifted += OnGifted;
            LiveEvents.Liked += OnLiked;
            LiveEvents.Followed += OnFollowed;
            LiveEvents.Shared += OnShared;
            LiveEvents.JoinedFanClub += OnJoinedFanClub;
            LiveEvents.Subscribed += OnSubscribed;
            LiveEvents.Raided += OnRaided;
            LiveEvents.Arrived += OnArrived;
            LiveEvents.Joined += OnSeen;
            LiveEvents.Commented += OnCommented;
            HookRound();
        }

        void OnDisable()
        {
            LiveEvents.Gifted -= OnGifted;
            LiveEvents.Liked -= OnLiked;
            LiveEvents.Followed -= OnFollowed;
            LiveEvents.Shared -= OnShared;
            LiveEvents.JoinedFanClub -= OnJoinedFanClub;
            LiveEvents.Subscribed -= OnSubscribed;
            LiveEvents.Raided -= OnRaided;
            LiveEvents.Arrived -= OnArrived;
            LiveEvents.Joined -= OnSeen;
            LiveEvents.Commented -= OnCommented;
            UnhookRound();
            StopSpectacles();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>LiveRound may come after us (or be rebuilt): its phase event is hooked whenever it shows up.</summary>
        void HookRound()
        {
            var round = LiveRound.Instance;
            if (ReferenceEquals(round, hookedRound)) return;
            UnhookRound();
            if (!round) return;
            round.PhaseChanged += OnPhaseChanged;
            hookedRound = round;
        }

        void UnhookRound()
        {
            if (!ReferenceEquals(hookedRound, null)) hookedRound.PhaseChanged -= OnPhaseChanged;
            hookedRound = null;
        }

        void Update()
        {
            try
            {
                HookRound();
                float now = Time.time;
                ProcessClubJoins();
                if (pendingViewers.Count > 0 && now >= nextPendingCheck)
                {
                    nextPendingCheck = now + 0.5f;
                    ApplyPending();
                }
                UpdateLikesRate(Time.deltaTime);
                UpdateAudimat();
                UpdateLine(now);
                UpdateSpectacles();
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        void OnPhaseChanged(LivePhase phase)
        {
            try
            {
                switch (phase)
                {
                    case LivePhase.Inscriptions:
                        patronShareUsed = 0f;
                        teamRageUsed = 0f;
                        sharesThisRound = heldShareLevels; // the ones bought during COUPEZ count for this round
                        break;
                    case LivePhase.Show:
                        fightStartedAt = Time.time;
                        FlushHeldRoundLevels();
                        break;
                }
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ---------- Gifts ----------

        void OnGifted(LiveGift gift)
        {
            try { HandleGift(gift); }
            catch (Exception e) { Debug.LogException(e); }
        }

        void HandleGift(LiveGift gift)
        {
            var v = gift?.viewer;
            if (v == null) return;
            Seen(v);
            int coins = gift.TotalCoins;
            int tier = TierOf(coins);
            string name = Name(v);
            string what = Clean(gift.giftName, 24);
            if (gift.count > 1) what += " x" + gift.count;

            if (tier < 0)
            {
                RaiseAlert(new GiftAlert { viewer = v, title = "MERCI", subtitle = $"{name} · {what}", color = UIKit.Ink, count = gift.count, seconds = 2f });
                return;
            }

            var t = Tiers[tier];
            int levels = LevelsFor(coins);
            var st = State(v);
            float k = Diminish(st, tier);
            var c = CandidateOf(v);
            if (c) Personal(c, tier, levels, k, what);
            else
            {
                // Waiting for a spot (24 on screen at most): the levels are theirs, given when their candidate enters.
                st.pendingLevels += levels;
                st.pendingStar |= tier == TierStar;
                if (!pendingViewers.Contains(v)) pendingViewers.Add(v);
            }

            AddAudimat(GiftAudimat(coins));
            if (t.team) Enqueue(tier, v, name);

            RaiseAlert(new GiftAlert
            {
                viewer = v,
                title = t.title,
                subtitle = $"{name} · {what} · {Effect(tier, levels)}",
                color = t.color,
                tier = tier,
                count = gift.count,
                seconds = AlertSeconds[Mathf.Clamp(tier, 0, AlertSeconds.Length - 1)],
                big = tier >= TierOrbital,
            });
            if (coins >= 10) QueueLine(ThanksLine(tier, name), coins);
            GiftSound(tier);
        }

        /// <summary>
        /// The giver's own boost, right away: weapon levels, back on their feet with full health, and the tier's toy.
        /// Timed boosts asked outside the fight are held by the candidate until the show starts.
        /// </summary>
        void Personal(Candidate c, int tier, int levels, float k, string what)
        {
            if (levels > 0) c.AddSponsorLevels(levels);
            if (c.Down) c.Revive(1f);
            else c.Heal(c.MaxHealth);
            switch (tier)
            {
                case TierBoost: c.Buff(LiveBuff.Frenzy, 8f * k); break;
                case TierGiant:
                    c.Buff(LiveBuff.Giant, 12f * k);
                    GiantWave(c.Position, Tiers[tier].color);
                    break;
                case TierOrbital: c.GiveSpecialWeapon(typeof(FlamethrowerWeapon), 15f * k); break;
                case TierBomb: c.GiveSpecialWeapon(typeof(SawWeapon), 20f * k); break;
                default:
                    c.Star = true;
                    c.Buff(LiveBuff.Shield, 20f * k);
                    break;
            }
            c.Ping(what, 3.5f);
            // A flood of roses must not eat the shared FX buffers: small pops are rate-limited, big ones never.
            if (tier > TierBoost || TakePopToken()) Pop(c.Position, tier);
        }

        static string Effect(int tier, int levels) => tier switch
        {
            TierBoost => $"arme +{levels}, tir x2",
            TierGiant => $"arme +{levels}, géant",
            TierOrbital => $"arme +{levels}, laser pour tous",
            TierBomb => "arme ultime, bombes pour tous",
            _ => "arme ultime +10, LA BOMBE",
        };

        /// <summary>Gifts give the team a little audimat too: a bit more for bigger ones, never a full gauge.</summary>
        static float GiftAudimat(int coins) => Mathf.Min(0.2f, 0.02f + 0.04f * Mathf.Log10(1f + coins));

        /// <summary>Diminishing returns: the same tier from the same viewer within 30 s lasts 70 % as long, then 70 % of that.</summary>
        static float Diminish(ViewerState st, int tier)
        {
            float now = Time.time;
            if (now - st.tierAt[tier] < RepeatWindow) st.tierFactor[tier] = Mathf.Max(RepeatFloor, st.tierFactor[tier] * RepeatFactor);
            else st.tierFactor[tier] = 1f;
            st.tierAt[tier] = now;
            return st.tierFactor[tier];
        }

        /// <summary>Viewers who gave while queued for a spot: their candidate got created at a round start.</summary>
        void ApplyPending()
        {
            for (int i = pendingViewers.Count - 1; i >= 0; i--)
            {
                var v = pendingViewers[i];
                var c = CandidateOf(v);
                if (!c) continue;
                pendingViewers.RemoveAt(i);
                var st = State(v);
                if (st.pendingLevels > 0)
                {
                    c.AddSponsorLevels(st.pendingLevels);
                    c.Ping($"cadeaux : arme +{st.pendingLevels}", 3f);
                }
                if (st.pendingStar) c.Star = true;
                st.pendingLevels = 0;
                st.pendingStar = false;
            }
        }

        static string ThanksLine(int tier, string name)
        {
            var lines = tier switch
            {
                TierGiant => Random.value < 0.5f ? PatronLines.Giant : PatronLines.Thanks,
                TierOrbital => PatronLines.Orbital,
                TierBomb => PatronLines.Bomb,
                TierStar => PatronLines.Star,
                _ => PatronLines.Thanks,
            };
            return Line(lines, name);
        }

        static string Line(string[] lines, string name) => lines == null || lines.Length == 0 ? null : PatronLines.Pick(lines, name);

        // ---------- Likes and the audimat ----------

        void OnLiked(LiveViewer v, int count)
        {
            try
            {
                if (v == null || count <= 0) return;
                Seen(v);
                likeBucket += count;
                TotalLikes += count;
                AddAudimat(count / (float)AudimatGoal);
                CheckLikeMilestone();

                // Personal: tap-to-boost. The faster the viewer taps, the faster and harder their candidate fires
                // (Candidate.LikeBoost, up to x2), easing back a few seconds after they stop. One mechanic, always on:
                // it replaced the old "every 20 likes, FRÉNÉSIE 3 s".
                var c = CandidateOf(v);
                if (c) c.AddLikes(count);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        void AddAudimat(float amount)
        {
            if (amount > 0f) Audimat01 = Mathf.Min(1f, Audimat01 + amount);
        }

        /// <summary>The goal follows the likes rate, so the gauge fills about every 30 s whether 20 or 20 000 people tap.</summary>
        void UpdateLikesRate(float dt)
        {
            likeClock += dt;
            if (likeClock < 1f) return;
            float instant = likeBucket / likeClock;
            likesPerSecond += (instant - likesPerSecond) * (1f - Mathf.Exp(-likeClock / RateSmoothing));
            likeBucket = 0f;
            likeClock = 0f;
        }

        /// <summary>Full during a fight: the whole chat back up, healed, enraged. Full outside one: it waits for the show.</summary>
        void UpdateAudimat()
        {
            if (Audimat01 < 1f) return;
            var round = LiveRound.Instance;
            if (!round || !round.Fighting || Time.time - fightStartedAt < 3f || Time.time - lastAudimatAt < AudimatEvery) return;
            lastAudimatAt = Time.time;
            Audimat01 = 0f;
            ReviveAll(true);
            BuffAll(LiveBuff.Rage, AudimatRage, false);
            RaiseAlert(new GiftAlert { title = "LE PUBLIC EN VEUT PLUS", subtitle = "tout le chat relevé et soigné · RAGE 10 s", color = LikeColor, seconds = 3.5f, big = true });
            SFX.Play(SfxId.Success, 0.8f, 1.1f);
            SFX.Play(SfxId.Frenzy, 0.7f);
            if (CameraFollow.Instance) CameraFollow.Instance.Shake(0.15f);
        }

        void CheckLikeMilestone()
        {
            int reached = -1;
            while (nextMilestone < LikeMilestones.Length && TotalLikes >= LikeMilestones[nextMilestone]) reached = LikeMilestones[nextMilestone++];
            if (reached < 0) return;
            RaiseAlert(new GiftAlert { title = $"{Thousands(reached)} LIKES !", subtitle = "merci le chat · l'audimat monte", color = LikeColor, seconds = 2.5f });
            SFX.Play(SfxId.Bell, 0.5f, 1.3f);
        }

        // ---------- Follows, shares, fan club, subs, raids ----------

        void OnFollowed(LiveViewer v)
        {
            try
            {
                if (v == null) return;
                Seen(v);
                var st = State(v);
                if (st.followed) return; // an unfollow / follow loop gives nothing more
                st.followed = true;
                AddAudimat(0.03f);
                var c = CandidateOf(v);
                if (c)
                {
                    c.Buff(LiveBuff.Shield, 5f);
                    c.Ping("suit le compte", 3f);
                }
                RaiseAlert(new GiftAlert { viewer = v, title = $"MERCI @{Name(v)}", subtitle = c ? "suit le compte · bouclier 5 s" : "suit le compte", color = FollowColor, seconds = 2.5f });
                if (Time.time >= nextFollowSound)
                {
                    nextFollowSound = Time.time + 0.5f;
                    SFX.Play(SfxId.Bell, 0.4f, 1.4f);
                }
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>A share helps everyone: +1 level for the whole chat this round, 3 times per round at most.</summary>
        void OnShared(LiveViewer v)
        {
            try
            {
                if (v == null) return;
                Seen(v);
                AddAudimat(0.04f);
                string name = Name(v);
                var round = LiveRound.Instance;
                bool coupez = round && round.Phase == LivePhase.Coupez;
                bool counts = coupez ? heldShareLevels < SharesPerRound : sharesThisRound < SharesPerRound;
                if (!counts)
                {
                    RaiseAlert(new GiftAlert { viewer = v, title = $"MERCI @{name}", subtitle = "a partagé le live", color = ShareColor, seconds = 2f });
                    return;
                }
                if (coupez) heldShareLevels++;
                else
                {
                    sharesThisRound++;
                    foreach (var c in Candidate.All)
                        if (c) c.AddRoundLevels(1);
                }
                RaiseAlert(new GiftAlert { viewer = v, title = "+1 NIVEAU POUR TOUT LE CHAT", subtitle = $"merci {name} pour le partage", color = ShareColor, seconds = 3f });
                SFX.Play(SfxId.Success, 0.5f, 1.25f);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>
        /// LiveEvents fires this from inside the event that carried the flag, before that event: it is handled next frame,
        /// once we know whether a sub came with it and whether we had seen this viewer before. A member we see for the
        /// first time tonight was already in the club: no "join" fanfare (LiveProfiles gives their contract levels).
        /// </summary>
        void OnJoinedFanClub(LiveViewer v)
        {
            if (v != null) clubJoins.Add((v, !seen.Contains(v.id ?? "")));
        }

        void ProcessClubJoins()
        {
            try
            {
                for (int i = 0; i < clubJoins.Count; i++)
                {
                    var (v, firstSight) = clubJoins[i];
                    if (v == null) continue;
                    string id = v.id ?? "";
                    bool viaSub = subsNow.Contains(id);
                    string name = Name(v);
                    if (firstSight && !viaSub)
                    {
                        // An old member's first comment or gift tonight: a small line. Their arrival is the HUD's to announce.
                        if (!arrivedNow.Contains(id))
                            RaiseAlert(new GiftAlert { viewer = v, title = "SOUS CONTRAT", subtitle = $"{name} · membre du fan club", color = ClubColor, seconds = 2.5f });
                        continue;
                    }
                    GiveRoundLevels(v, 2);
                    QueueLine(Line(PatronLines.FanClub, name), 300f);
                    if (viaSub) continue; // the ABONNEMENT banner says it already
                    RaiseAlert(new GiftAlert { viewer = v, title = "SOUS CONTRAT", subtitle = $"{name} rejoint le fan club · +2 niveaux", color = ClubColor, seconds = 4f, big = true });
                    SFX.Play(SfxId.Pact, 0.9f);
                    var c = CandidateOf(v);
                    if (c) Pop(c.Position, TierStar);
                }
            }
            finally
            {
                clubJoins.Clear();
                subsNow.Clear();
                arrivedNow.Clear();
            }
        }

        /// <summary>The value of a sub arrives separately as a gift (a BOMBARDEMENT): this is only the banner.</summary>
        void OnSubscribed(LiveViewer v, int months)
        {
            try
            {
                if (v == null) return;
                Seen(v);
                subsNow.Add(v.id ?? "");
                string name = Name(v);
                RaiseAlert(new GiftAlert
                {
                    viewer = v,
                    title = "ABONNEMENT",
                    subtitle = months > 1 ? $"{name} · {months} mois · sous contrat" : $"{name} s'abonne · sous contrat",
                    color = SubColor,
                    seconds = 4f,
                    big = true,
                });
                SFX.Play(SfxId.Pact, 0.9f, 1.1f);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        void OnRaided(LiveViewer v, int viewers)
        {
            try
            {
                if (v == null) return;
                Seen(v);
                string name = Name(v);
                ReviveAll(true);
                BuffAll(LiveBuff.Rage, 15f, false);
                AddAudimat(0.1f);
                RaiseAlert(new GiftAlert
                {
                    viewer = v,
                    title = "RAID !",
                    subtitle = viewers > 0 ? $"{name} arrive avec {Thousands(viewers)} spectateurs · RAGE 15 s" : $"{name} débarque · RAGE 15 s",
                    color = RaidColor,
                    seconds = 4f,
                    big = true,
                });
                QueueLine(Line(PatronLines.Raid, name), 2000f + viewers);
                SFX.Play(SfxId.Horde, 0.6f, 1.3f);
                SFX.Play(SfxId.Success, 0.8f);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        void OnArrived(LiveViewer v)
        {
            if (v == null) return;
            arrivedNow.Add(v.id ?? "");
            Seen(v);
        }

        void OnSeen(LiveViewer v) => Seen(v);

        void OnCommented(LiveViewer v, string text) => Seen(v);

        void Seen(LiveViewer v)
        {
            if (v != null) seen.Add(v.id ?? "");
        }

        /// <summary>Round-only levels (fan club join). During COUPEZ the next round start would wipe them: held for the show.</summary>
        void GiveRoundLevels(LiveViewer v, int levels)
        {
            var round = LiveRound.Instance;
            var c = CandidateOf(v);
            if (!c || (round && round.Phase == LivePhase.Coupez))
            {
                heldRoundLevels.TryGetValue(v, out int held);
                heldRoundLevels[v] = held + levels;
                return;
            }
            c.AddRoundLevels(levels);
        }

        void FlushHeldRoundLevels()
        {
            if (heldShareLevels > 0)
            {
                foreach (var c in Candidate.All)
                    if (c) c.AddRoundLevels(heldShareLevels);
                heldShareLevels = 0;
            }
            if (heldRoundLevels.Count == 0) return;
            foreach (var kv in heldRoundLevels)
            {
                var c = CandidateOf(kv.Key);
                if (c) c.AddRoundLevels(kv.Value);
            }
            heldRoundLevels.Clear();
        }

        // ---------- The Patron's thanks ----------

        /// <summary>One slot: a bigger gift (or a raid) replaces a smaller line still waiting for the 4 s gap.</summary>
        void QueueLine(string line, float score)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (pendingLine != null && score <= pendingLineScore) return;
            pendingLine = line;
            pendingLineScore = score;
        }

        void UpdateLine(float now)
        {
            if (pendingLine == null || now < nextLineAt) return;
            var round = LiveRound.Instance;
            if (round)
            {
                try { round.Say(pendingLine); }
                catch (Exception e) { Debug.LogException(e); }
            }
            pendingLine = null;
            pendingLineScore = 0f;
            nextLineAt = now + LineEvery;
        }

        // ---------- Helpers ----------

        ViewerState State(LiveViewer v)
        {
            string key = v.id ?? "";
            if (!states.TryGetValue(key, out var st))
            {
                st = new ViewerState();
                states[key] = st;
            }
            return st;
        }

        static Candidate CandidateOf(LiveViewer v)
        {
            if (v == null) return null;
            var all = Candidate.All;
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i];
                if (!c || c.Viewer == null) continue;
                if (c.Viewer == v || c.Viewer.id == v.id) return c;
            }
            return null;
        }

        static void ReviveAll(bool heal)
        {
            foreach (var c in Candidate.All)
            {
                if (!c) continue;
                if (c.Down) c.Revive(1f);
                else if (heal) c.Heal(c.MaxHealth);
            }
        }

        /// <summary>The seconds of team RAGE a gift may still give this round (<see cref="TeamRageBudget"/>), taken from the budget.</summary>
        float GiftRage(float seconds)
        {
            float allowed = Mathf.Clamp(TeamRageBudget - teamRageUsed, 0f, seconds);
            teamRageUsed += allowed;
            return allowed;
        }

        static void BuffAll(LiveBuff buff, float seconds, bool standingOnly)
        {
            if (seconds <= 0f) return;
            foreach (var c in Candidate.All)
                if (c && (!standingOnly || !c.Down)) c.Buff(buff, seconds);
        }

        /// <summary>The pop on the giver's candidate, in the tier's color: bigger tier, bigger pop.</summary>
        static void Pop(Vector3 at, int tier)
        {
            var fx = GameFX.Instance;
            if (!fx) return;
            Color c = Tiers[tier].color * 2f;
            fx.Flash(at + Vector3.up * 1.3f, 0.7f + 0.3f * tier, c, 0.14f);
            fx.Sparks(at + Vector3.up * 1.2f, c, 6 + 5 * tier, 0.7f + 0.15f * tier);
            fx.Ring(at, 1.3f + 0.5f * tier, c * 0.8f, 0.4f);
            if (tier < TierOrbital) return;
            fx.Embers(at, 0.8f, 4 + 2 * tier, c);
            fx.Ring(at, 0.8f, Color.white * 1.3f, 0.25f);
        }

        /// <summary>GÉANT lands with a shockwave that shoves the enemies around (no damage: the giant does the killing).</summary>
        static void GiantWave(Vector3 at, Color color)
        {
            const float radius = 3.8f;
            var fx = GameFX.Instance;
            if (fx)
            {
                fx.Ring(at, radius, color * 1.5f, 0.45f);
                fx.Ring(at, radius * 0.5f, Color.white * 1.2f, 0.3f);
                fx.Sparks(at + Vector3.up * 0.5f, color * 2f, 14, 1.2f);
            }
            var round = LiveRound.Instance;
            if (!round || !round.Fighting) return;
            var list = Enemy.Active;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (i >= list.Count) continue;
                var e = list[i];
                if (!e || e.IsProp || e.IsDead) continue;
                Vector3 d = e.transform.position - at;
                d.y = 0f;
                float r = radius + e.Radius, sqr = d.sqrMagnitude;
                if (sqr > r * r || sqr < 0.0001f) continue;
                float dist = Mathf.Sqrt(sqr);
                e.Push(d / dist * Mathf.Lerp(14f, 5f, dist / r) * (e.IsBoss ? 0.3f : 1f));
            }
        }

        /// <summary>Dozens of roses can land in one second: the small sounds are spaced out, the big ones always play.</summary>
        void GiftSound(int tier)
        {
            float now = Time.time;
            switch (tier)
            {
                case TierBoost:
                    if (now < nextSmallSound) return;
                    nextSmallSound = now + 0.15f;
                    SFX.Play(SfxId.Coin, 0.45f, Random.Range(1.1f, 1.3f));
                    break;
                case TierGiant:
                    if (now < nextGiantSound) return;
                    nextGiantSound = now + 0.3f;
                    SFX.Play(SfxId.Frenzy, 0.6f, 0.8f);
                    SFX.Play(SfxId.Thud, 0.7f, 0.7f);
                    break;
                case TierOrbital: SFX.Play(SfxId.Relic, 0.8f); break;
                case TierBomb: SFX.Play(SfxId.Pact, 0.9f); break;
                default:
                    SFX.Play(SfxId.Evolution, 1f);
                    SFX.Play(SfxId.Bell, 0.8f, 1.2f);
                    break;
            }
        }

        /// <summary>Token bucket for the small pops (about 8 a second sustained).</summary>
        bool TakePopToken()
        {
            float now = Time.time;
            popTokens = Mathf.Min(10f, popTokens + (now - popTokensAt) * 8f);
            popTokensAt = now;
            if (popTokens < 1f) return false;
            popTokens -= 1f;
            return true;
        }

        static string Name(LiveViewer v) => Clean(string.IsNullOrEmpty(v.name) ? v.id : v.name, 22);

        /// <summary>Names and gift names come from the platform: no rich-text tags, not too long for a phone line.</summary>
        static string Clean(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "?";
            if (s.IndexOf('<') >= 0 || s.IndexOf('>') >= 0) s = s.Replace("<", "").Replace(">", "");
            s = s.Trim();
            if (s.Length == 0) return "?";
            return s.Length > max ? s.Substring(0, max - 1) + "…" : s;
        }

        /// <summary>"12 500" (a plain space: the fonts may not have the narrow no-break one).</summary>
        static string Thousands(int n)
        {
            string s = Mathf.Abs(n).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (s.Length <= 3) return n < 0 ? "-" + s : s;
            var sb = new StringBuilder(s.Length + s.Length / 3 + 1);
            if (n < 0) sb.Append('-');
            int first = s.Length % 3;
            if (first == 0) first = 3;
            sb.Append(s, 0, first);
            for (int i = first; i < s.Length; i += 3)
            {
                sb.Append(' ');
                sb.Append(s, i, 3);
            }
            return sb.ToString();
        }
    }
}
