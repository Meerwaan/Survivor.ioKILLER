using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survivor
{
    public enum LivePhase { Inscriptions, Show, Patron, Coupez }

    /// <summary>
    /// One round of SURVIS, about 2 minutes, then the next one (Docs/ModeLive.md section 4):
    /// INSCRIPTIONS (10 s: everyone back on their feet, newcomers join) -> LE SHOW (60 s: enemies walk in from the sides
    /// of the screen, a telegraphed horde every 20 s, the Patron's drones now and then) -> LE PATRON (45 s: he drops into
    /// the arena, kill him before the clock runs out) -> COUPEZ (10 s: result, then the recap the HUD draws from
    /// <see cref="Recap"/>).
    ///
    /// The threat is kept visible and in proportion to the chat: the stream aims for a number of enemies on stage per
    /// candidate standing (0.8 -> 1.9 each, 3 at least), the hordes and the Patron's attacks follow the crowd too, and the
    /// enemies' health follows the damage the chat really deals (boosts divided out), so each one takes a few seconds of
    /// fire instead of dying as it arrives. The candidates' weapons only aim at what the viewers can see (LiveArena.OnStage).
    ///
    /// Version 6 (Docs/ModeLive.md 18): THE CHAT MAKES THE WIN. The Patron is measured a few seconds after his landing
    /// (the chat's own damage, boosts divided out), then armored so that this unboosted chat would need 1.2x the time
    /// left (+0.05 per level): a chat that only watches loses. What wins is what the viewers do: likes (tap boost, the
    /// audimat), comments (a K.O. candidate gets back up when its viewer writes, a standing one heals), gifts (boosts and
    /// spectacles, 25 % of his health at most). The HUD shows the forecast ("À CE RYTHME : IL TOMBE / IL S'EN SORT").
    /// No hidden rubber band any more: a chat win raises the Patron's level by one (record of the night), a loss lowers it.
    /// The RunDirector is off in the live mode: this class spawns, with the director's enemies. Kills are credited to the
    /// candidate whose weapon made them (Combat.KilledBy), the round's MVP wears the crown in the next one, and the
    /// profiles are updated every round.
    /// </summary>
    public class LiveRound : MonoBehaviour
    {
        public static LiveRound Instance { get; private set; }

        [Header("Durations (s)")]
        [Tooltip("28/11 (owner): 10 s was too short for a viewer who just landed to read the rules and write a weapon.")]
        public float inscriptionsTime = 20f;
        [Tooltip("The first viewer to join an empty arena gets at least this long before the show (B3, 28/11: with TikTok's " +
                 "2-10 s delay, a show starting 2 s after the first join meant nobody saw the INSCRITS list nor a countdown).")]
        public float firstJoinWindow = 25f;
        public float showTime = 60f;
        public float patronTime = 45f;
        [Tooltip("The result, then the recap (podium, awards, sponsors): 10 s (spec 14.4).")]
        public float coupezTime = 10f;

        [Header("Le show")]
        [Tooltip("A horde walks in every this many seconds of the show.")]
        public float peakEvery = 20f;
        [Tooltip("Living enemies at most. Kept low on purpose: the stream is watched on a phone.")]
        public int maxAlive = 150;
        [Tooltip("Candidates on screen at most (readability on a phone); the next ones wait for the next round.")]
        public int maxCandidates = 24;
        [Tooltip("When viewers wait for a spot, candidates whose viewer did nothing (comment, like, gift) for this long " +
                 "give theirs up at the next inscriptions. Their next comment brings them back.")]
        public float idleSeconds = 120f;
        [Tooltip("TikTok never says when a viewer leaves: a candidate whose viewer did nothing (comment, like, gift, " +
                 "opening the live) during the whole round just played is taken off at the next inscriptions, room or not " +
                 "(28/11: a viewer gone stayed on screen forever). Their next comment brings them back.")]
        public bool retireSilentAfterRound = true;
        [Tooltip("Seconds the chat gets to write when the whole chat is K.O. (a comment then brings its candidate back at " +
                 "once, without the usual wait) before the Patron wins.")]
        public float allDownGrace = 7f;

        [Header("Le show : la menace")]
        [Tooltip("Enemies on stage the stream aims for at the start of the show, for 16 candidates standing: in proportion " +
                 "to the candidates standing (2 candidates = 1/8 of it), never fewer than aliveFloor.")]
        public float aliveStart = 13f;
        [Tooltip("Enemies on stage the stream aims for at the end of the show (same scaling).")]
        public float aliveEnd = 30f;
        [Tooltip("Enemies on stage during the Patron's fight (his adds), same scaling.")]
        public float alivePatron = 9f;
        [Tooltip("Fewest enemies the stream keeps on stage whatever the crowd: the screen is never empty.")]
        public float aliveFloor = 3f;
        [Tooltip("Horde bodies per candidate standing (+5 % per Patron level), 4 at least, 48 at most.")]
        public float hordePerCandidate = 1.9f;
        [Tooltip("The Patron's attacks (and the show's drone strikes) come every attackEvery x sqrt(this / candidates " +
                 "standing), between x0.85 and x2.2: two candidates are not hit by the barrage 24 share.")]
        public float attackCrowd = 12f;
        [Tooltip("Seconds an enemy should hold under its share of the chat's fire: its health is set from the damage the " +
                 "chat really deals per second (boosts divided out) x this / the enemies on stage. Higher = tougher crowds.")]
        public float enemyLifeSeconds = 6f;
        [Tooltip("Same for the adds of the Patron's fight (the chat shoots him: the adds must still fall).")]
        public float addLifeSeconds = 2.5f;
        [Tooltip("1 = the enemies' health follows the chat's power exactly (the kills come at the same pace all show long); " +
                 "below 1 the candidates' levels show as faster kills.")]
        [Range(0f, 1f)] public float healthFollowsPower = 0.9f;
        [Tooltip("Enemy groups per second the stream sends at most (stage empty) and at least (stage full).")]
        public float feedMaxRate = 8f, feedMinRate = 0.5f;
        [Tooltip("Meters past the screen edge an enemy appears (negative = just inside the picture: it is seen at once, walking in).")]
        public float entryOutset = -0.4f;
        [Tooltip("Damage per second one standing candidate deals to the enemies at the start of a show (before it is measured).")]
        public float firstDpsGuess = 20f;
        [Tooltip("Seconds the chat's damage per second is smoothed over.")]
        public float dpsSmoothing = 3f;
        [Tooltip("Health of the enemy the scaling is written for (the Ambré, 9): every type keeps its toughness relative to it.")]
        public float standardEnemyHealth = 9f;
        [Tooltip("XP of a kill for its killer (x the enemy's own XP): the kills are fewer and tougher than in the solo game.")]
        public float killXp = 1.4f;

        [Header("Les hordes")]
        [Tooltip("Seconds of warning (red marks on the screen edge, a callout, the horde sound) before a horde walks in.")]
        public float hordeWarn = 1.8f;
        [Tooltip("Seconds a horde takes to walk in, body after body: a front, not a pop.")]
        public float hordeSpread = 2.6f;
        [Tooltip("Health of a horde body relative to the stream's: a wave is many, not tough.")]
        public float hordeHealth = 0.6f;

        [Header("Lisibilité")]
        [Tooltip("Ground disc under every enemy (additive): red = enemy at a glance on a phone. Candidates keep their viewer-colored rings.")]
        public Color enemyMarkColor = new(0.95f, 0.1f, 0.06f, 1f);
        [Tooltip("Size of that disc (1 = just around the body).")]
        public float enemyMarkScale = 1f;

        [Header("Kills and the crown")]
        [Tooltip("A kill nobody's weapon claims (old code, the environment) goes to the closest candidate standing within this.")]
        public float creditRadius = 6f;
        [Tooltip("Share of the Patron's targeted attacks (drone strike, strafe, airdrop) aimed at the crowned candidate.")]
        [Range(0f, 1f)] public float crownedFocus = 0.4f;

        [Header("Le Patron")]
        [Tooltip("Body size of the Patron (x his model, built 3.1 m tall): 1.45 = about 4.5 m, 2.2 times a candidate. At 1.9 " +
                 "(5.9 m) his head reached the HUD and the tilted view stretched him into a dark mass (owner, 28/11).")]
        public float patronScale = 1.45f;
        [Tooltip("His hit and contact radius grows less than his body (the band is narrow).")]
        public float patronHitScale = 1.5f;
        [Tooltip("His walking speed x the boss body's (bigger steps).")]
        public float patronSpeed = 1.2f;
        [Tooltip("Meters he falls from when he arrives (the helicopter drops him): untouchable while falling.")]
        public float patronDropHeight = 20f;
        [Tooltip("Version 6, the heart of it: once measured, his health lasts THIS x the time left against the chat's own " +
                 "damage (nobody boosted, nobody falling). Above 1, a chat that only watches loses; the likes, the comments " +
                 "(comebacks, heals) and the gifts are what bring him down. The K.O.s weigh on top of it: a chat that does " +
                 "nothing has about half its candidates down during his fight.")]
        public float patronHardness = 1.2f;
        [Tooltip("More per Patron level (the visible progression: +1 level per chat win, -1 per loss).")]
        public float patronHardnessPerLevel = 0.05f;
        [Tooltip("Never more than this, whatever the level.")]
        public float patronHardnessMax = 2f;
        [Tooltip("x the hardness for a round with ONE candidate, rising to x1 at smallCrowdUpTo candidates (28/11: a small " +
                 "live lost every round at level 1 and the newcomers left). 1 candidate at level 1 = 1.2 x 0.75 = 0.9: one who " +
                 "stays up wins; the level then climbs until the taps and comments are needed again.")]
        [Range(0.5f, 1f)] public float smallCrowdEase = 0.75f;
        public int smallCrowdUpTo = 6;
        [Tooltip("First guess of (damage per second on the Patron) / (damage per second on the show's enemies) for one " +
                 "candidate (he is one target, the adds pull some of the fire). Learnt after every fight.")]
        public float patronShowRatio = 0.4f;
        [Tooltip("How much one fight moves that ratio (0-1).")]
        [Range(0f, 1f)] public float patronLearnRate = 0.7f;
        [Tooltip("Health floor (base boss health = 900).")]
        public float patronMinHealth = 1500f;
        [Tooltip("Seconds after his landing during which the chat's real damage on him is measured (he shrugs most of it " +
                 "off meanwhile); then his armor is set once so the fight lasts what it should. Falls, likes and gifts " +
                 "after that decide.")]
        public float patronCalibrateSeconds = 4f;
        [Tooltip("x damage he takes while being measured.")]
        public float patronCalibrateArmor = 0.2f;
        [Tooltip("Extra measuring seconds for a small crowd (this / the candidates standing, the window 8 s at most): the " +
                 "fire of one or two candidates is noisy. With so few, the measure is also blended with what one candidate " +
                 "dealt in the previous fights.")]
        public float patronCalibrateSmallCrowd = 4f;
        [Tooltip("A show enemy is sized from this share of one candidate's damage per second on the Patron (one big " +
                 "target everyone reaches; in the show the fire is spread and the ranges are short).")]
        public float enemyPotentialShare = 0.8f;
        [Tooltip("Before the first Patron was measured: one candidate's damage per second on a single target (guess).")]
        public float firstPotentialGuess = 250f;
        [Tooltip("Seconds between the Patron's special attacks in his phase at level 1 and 12 candidates (2 % fewer per " +
                 "level, 2.8 s at least; longer for fewer candidates: attackCrowd). The AI; the admin plays them by hand.")]
        public float attackEvery = 4.5f;
        [Tooltip("Seconds between drone strikes during the show.")]
        public float showStrikeEvery = 13f;
        [Tooltip("Share of the candidates who see a red circle coming and step out of it (the others get hit).")]
        [Range(0f, 1f)] public float dodgeChance = 0.6f;

        [Header("Équilibre des armes")]
        [Tooltip("Damage of each family in the live, before the automatic balance: revolver, pompe, machette, tesla.")]
        public float[] familyDamage = { 0.85f, 1f, 1.35f, 0.9f };
        [Tooltip("After every round, the families' damage is nudged so each gets about the same kills per candidate " +
                 "(candidates with gift or contract levels are left out of the count).")]
        public bool balanceFamilies = true;
        [Tooltip("How hard one round nudges the balance (0-1).")]
        [Range(0f, 1f)] public float balanceStrength = 0.5f;

        public LivePhase Phase { get; private set; } = LivePhase.Inscriptions;
        public float TimeLeft { get; private set; }
        public int Round { get; private set; }
        public int ChatWins { get; private set; }
        public int PatronWins { get; private set; }
        public int PatronLevel { get; private set; } = 1;
        /// <summary>Highest Patron level the chat has beaten in this live (0 = none yet).</summary>
        public int RecordLevel { get; private set; }
        public Enemy Patron { get; private set; }
        public bool LastChatWon { get; private set; }
        public Candidate LastMvp { get; private set; }
        public int LastMvpKills { get; private set; }
        /// <summary>Most kills this round so far (the HUD always names them).</summary>
        public Candidate Leader { get; private set; }

        /// <summary>
        /// How hard the Patron is right now: x the time left the chat's own (unboosted) damage needs to bring him down.
        /// From his level only (version 6: no hidden rubber band); kept under its old name for older readers.
        /// </summary>
        public float PatronToughness => PatronHardness;
        public float PatronHardness => Mathf.Min(patronHardnessMax, patronHardness + patronHardnessPerLevel * (PatronLevel - 1)) * SmallCrowdFactor;

        /// <summary>x the hardness for a small round (<see cref="smallCrowdEase"/> with one candidate, 1 from <see cref="smallCrowdUpTo"/>).</summary>
        float SmallCrowdFactor => smallCrowdUpTo <= 1 ? 1f
            : Mathf.Lerp(smallCrowdEase, 1f, Mathf.Clamp01((Total - 1f) / (smallCrowdUpTo - 1f)));

        // ---------- The stakes on screen (version 6) — read by LiveHUD ----------

        /// <summary>Damage per second the Patron really takes right now (everything: likes, gifts, after his armor), smoothed over ~3 s.</summary>
        public float PatronDpsNow => patronDpsNow;
        /// <summary>He is being measured (the first seconds after his landing): no forecast yet.</summary>
        public bool PatronMeasuring => Phase == LivePhase.Patron && PatronAlive && !patronCalibrated;
        /// <summary>
        /// The live forecast: seconds he needs to fall at the chat's current pace / seconds left. Below 1 he falls in
        /// time, above 1 he gets away. 99 before his measure or while nobody hurts him.
        /// </summary>
        public float PatronOutlook { get; private set; } = 99f;
        /// <summary>The whole chat is K.O.: a comment brings a candidate back at once, else the Patron wins in <see cref="AllDownLeft"/> s.</summary>
        public bool AllDown => allDownAt >= 0f;
        public float AllDownLeft => allDownAt >= 0f ? Mathf.Max(0f, allDownAt + allDownGrace - phaseTime) : 0f;
        /// <summary>This round: falls, candidates brought back by their viewer's comment, heals from comments.</summary>
        public int RoundFalls { get; private set; }
        public int RoundChatRevives { get; private set; }
        public int RoundChatHeals { get; private set; }
        /// <summary>Candidates K.O. right now.</summary>
        public int DownCount
        {
            get
            {
                int n = 0;
                foreach (var c in Candidate.All)
                    if (c && c.Down) n++;
                return n;
            }
        }
        /// <summary>The chat's damage per second on the enemies right now, boosts divided out (smoothed).</summary>
        public float ChatDps => chatDps;
        /// <summary>Enemies alive right now, the Patron and the props left out.</summary>
        public int EnemiesAlive => RegularAlive();
        /// <summary>The automatic balance of the four families (x their damage), in <see cref="Candidate.Families"/> order.</summary>
        public IReadOnlyList<float> FamilyBalance => familyBalance;

        // ---------- Leaderboard (contract shared with LiveHUD / LiveGifts: keep these names) ----------

        /// <summary>Last round's MVP: wears the crown this round (null in the first round).</summary>
        public Candidate Crowned { get; private set; }

        /// <summary>This round's candidates by kills, most first (refreshed a few times a second during the fight).</summary>
        public readonly List<Candidate> Board = new(64);

        /// <summary>One line of the end-of-round recap (a snapshot: the candidate may be gone by the time it is drawn).</summary>
        public class RecapEntry
        {
            public LiveViewer viewer;
            public int kills;
            public float patronDamage;
            public int weaponLevel;
            public string weaponFamily;
            /// <summary>This live's kills, all rounds.</summary>
            public int liveKills;
            public bool mvp;
            public bool contract;
            /// <summary>Weapon levels gifts bought this live (LiveProfiles.WouldKeepLevels takes it for the contract nudge).</summary>
            public int sponsorLevels;
            /// <summary>Power tier 0-5 at the end of the round (aura color: Candidate.TierColor).</summary>
            public int weaponTier;
            /// <summary>MVP rounds in this live (this one included).</summary>
            public int crowns;
            public bool star;
            /// <summary>Still on their feet when the round ended.</summary>
            public bool standing;
        }

        /// <summary>The round that just ended, best first (filled when COUPEZ starts, before <see cref="RoundEnded"/>).</summary>
        public readonly List<RecapEntry> Recap = new(64);

        /// <summary>Free awards of the round that just ended (null = nobody): the last one standing, the best first-live viewer.</summary>
        public LiveViewer LastStanding { get; private set; }
        public LiveViewer BestRookie { get; private set; }
        /// <summary>The round that just ended beat the live's record (a higher Patron level than ever tonight).</summary>
        public bool NewRecord { get; private set; }

        /// <summary>The round is over and <see cref="Recap"/> is filled (chat won?).</summary>
        public event Action<bool> RoundEnded;

        /// <summary>The owner plays the Patron by hand (admin console): the AI attacks stop.</summary>
        public bool ManualPatron { get; set; }
        /// <summary>Admin pause: the clock and the spawns stop.</summary>
        public bool Paused { get; set; }

        public bool Fighting => Phase == LivePhase.Show || Phase == LivePhase.Patron;
        public bool PatronAlive => Patron && !Patron.IsDead && Patron.gameObject.activeInHierarchy;
        public int Total => Candidate.All.Count;
        public int Waiting => waiting.Count;
        /// <summary>Viewers waiting for a spot, next first (under contract, then givers, then by arrival; a gift jumps the line).</summary>
        public IReadOnlyList<LiveViewer> Queue => waiting;
        /// <summary>1 = next in line, 0 = not waiting.</summary>
        public int QueuePosition(LiveViewer viewer) => waiting.IndexOf(viewer) + 1;
        public int Standing
        {
            get
            {
                int n = 0;
                foreach (var c in Candidate.All)
                    if (c && !c.Down) n++;
                return n;
            }
        }

        public event Action<LivePhase> PhaseChanged;
        /// <summary>A big banner: title, color, subtitle, seconds.</summary>
        public event Action<string, Color, string, float> Announced;
        /// <summary>The Patron speaks (taunt line).</summary>
        public event Action<string> Said;
        /// <summary>A short callout in the HUD (the Patron's attacks, the hordes): never in the middle of the action.</summary>
        public event Action<string> CalledOut;

        // ---------- Danger zones (the candidates step out of them: Candidate reads this) ----------

        /// <summary>A red circle about to go off. The candidates who notice it (<see cref="dodgeChance"/>) step out.</summary>
        public struct Danger
        {
            public Vector3 at;
            public float radius, from, until;
            public int id;
        }

        /// <summary>The red circles live right now (drone strikes, strafes, the Patron's landing).</summary>
        public static readonly List<Danger> Dangers = new(32);
        static int dangerIds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Dangers.Clear();
            dangerIds = 0;
        }

        static readonly Color Red = new(2.6f, 0.35f, 0.25f);
        static readonly Color Cyan = new(0.45f, 1.9f, 2.2f);
        static readonly Color PatronGold = new(2.4f, 1.8f, 0.5f);

        RunDirector director;
        float phaseTime, pending, nextPeak, nextAttack, nextFallLine, nextBoard;
        bool eliteDone, lastHordeRight, patronGuards;

        // The chat's damage per second on the enemies (own weapons, boosts divided out): sets the enemies' health.
        float chatDps, startDps = 1f, dmgBucket, dmgClock;
        /// <summary>At the Patron's arrival: the chat's damage per second (sets his adds' health) and per candidate (his health).</summary>
        float patronPhaseDps, patronShowDps;
        /// <summary>Learnt (damage per second on him) / (damage per second on the show's enemies), per candidate. -1 = not yet.</summary>
        float patronRatio = -1f;
        /// <summary>The chat's own damage on the Patron this fight, boosts divided out (calibration) and raw (boost share).</summary>
        float patronDamage, patronRawDamage, standingSeconds;
        /// <summary>
        /// The Patron's measuring window (phase time it starts, -1 = none; its length): the chat's unboosted damage on him
        /// before his armor (and the same with the boosts, for the first forecast), the candidates standing meanwhile, then
        /// his armor is set once (<see cref="CalibratePatron"/>). The show's damage cannot size him: it only counts what the
        /// enemies on stage could absorb, far below what the chat can really deal.
        /// </summary>
        float calibrateStart = -1f, calibrateWindow, calibrateRaw, calibrateBoosted, calibrateStanding;
        bool patronCalibrated;
        /// <summary>The forecast's measure: damage he took (all of it) since the last sample, and the smoothed rate.</summary>
        float patronHitBucket, patronHitClock, patronDpsNow, patronHpAtEnd = -1f, nextStakeLine;
        /// <summary>Phase time the whole chat went down (-1 = somebody stands).</summary>
        float allDownAt = -1f;
        /// <summary>The level and hardness of the round that just ended (the console line).</summary>
        int playedLevel = 1;
        float playedHardness = 1f;
        /// <summary>One candidate's unboosted damage per second on a single target, measured on the Patron (0 = not yet).</summary>
        float potentialDps;
        /// <summary>The last one to fall in this round: "DERNIER DEBOUT" when nobody stands at the end.</summary>
        Candidate lastFallen;
        readonly List<(float at, Action act)> scheduled = new();
        readonly List<LiveViewer> waiting = new();
        readonly List<Enemy> scratch = new(256);
        readonly float[] familyBalance = { 1f, 1f, 1f, 1f };
        readonly float[] familyKills = new float[4];
        readonly int[] familyCount = new int[4];

        /// <summary>Kills first, then the damage on the Patron, then the live's kills; a fixed last key so the board never flickers.</summary>
        static readonly IComparer<Candidate> ByKills = Comparer<Candidate>.Create(CompareKills);

        static int CompareKills(Candidate a, Candidate b)
        {
            int k = b.RoundKills.CompareTo(a.RoundKills);
            if (k != 0) return k;
            k = b.RoundPatronDamage.CompareTo(a.RoundPatronDamage);
            if (k != 0) return k;
            k = b.LiveKills.CompareTo(a.LiveKills);
            return k != 0 ? k : string.CompareOrdinal(a.Viewer != null ? a.Viewer.id : "", b.Viewer != null ? b.Viewer.id : "");
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Dangers.Clear();
            if (patronLook) Destroy(patronLook);
            if (patronWindupLook) Destroy(patronWindupLook);
        }

        void OnEnable()
        {
            Combat.KilledBy += OnKilledBy;
            Enemy.DamagedBy += OnDamagedBy;
            Candidate.Fell += OnFell;
            Candidate.ChatRevived += OnChatRevived;
            LiveEvents.Joined += OnJoined;
            LiveEvents.Commented += OnCommented;
            LiveEvents.Gifted += OnGifted;
            // Version 8 (Docs/ModeLive.md 20): to play, a viewer names a weapon ("pompe", "je prends le revolver", "🔪").
            var config = LiveConfig.Current;
            LiveEvents.JoinByComment = config == null || config.inscriptionParArme ? NamesWeapon : null;
        }

        /// <summary>The first message signs up only when it names a weapon (anywhere in it).</summary>
        static bool NamesWeapon(LiveViewer viewer, string text) => Candidate.FindFamily(text) != null;

        /// <summary>The weapon rule is on: the HUD says "ÉCRIS TON ARME" instead of "ÉCRIS DANS LE CHAT".</summary>
        public static bool JoinByWeapon => LiveConfig.Current == null || LiveConfig.Current.inscriptionParArme;

        void OnDisable()
        {
            if (LiveEvents.JoinByComment == (Func<LiveViewer, string, bool>)NamesWeapon) LiveEvents.JoinByComment = null;
            Combat.KilledBy -= OnKilledBy;
            Enemy.DamagedBy -= OnDamagedBy;
            Candidate.Fell -= OnFell;
            Candidate.ChatRevived -= OnChatRevived;
            LiveEvents.Joined -= OnJoined;
            LiveEvents.Commented -= OnCommented;
            LiveEvents.Gifted -= OnGifted;
        }

        void Start()
        {
            director = RunDirector.Instance;
            BeginInscriptions();
        }

        // ---------- Scaling ----------

        float ShowProgress => Mathf.Clamp01(phaseTime / Mathf.Max(1f, showTime));

        /// <summary>
        /// Health multiplier of a new enemy (on its type's own health). The chat's real damage per second (boosts divided
        /// out) x the seconds it should hold / the enemies on stage = what one enemy gets of the fire. It follows the
        /// chat's power a little less than in proportion, so the levels still show; a higher Patron level adds a little.
        /// </summary>
        float EnemyHealth
        {
            get
            {
                bool patron = Phase == LivePhase.Patron;
                float dps = patron ? patronPhaseDps : chatDps;
                // What the chat CAN deal, not only what the few enemies on stage could absorb (that measure feeds itself:
                // weak enemies die at the edge, the measure stays low, the next ones are weak too). Measured on the
                // Patron; before the first one, a guess. Lower at the start of the show (the weapons level up during it).
                float potential = potentialDps > 0f ? potentialDps : firstPotentialGuess;
                float growth = patron ? 1f : Mathf.Lerp(0.55f, 1f, ShowProgress);
                dps = Mathf.Max(dps, potential * enemyPotentialShare * growth * Mathf.Max(1, Standing));
                float reference = Mathf.Max(1f, startDps);
                float power = reference * Mathf.Pow(Mathf.Max(dps, reference * 0.25f) / reference, healthFollowsPower);
                float alive = patron ? AliveTarget(aliveEnd) : ShowAliveTarget;
                float life = patron ? addLifeSeconds : enemyLifeSeconds;
                float standard = power * life / Mathf.Max(4f, alive) * (1f + 0.04f * (PatronLevel - 1));
                return Mathf.Clamp(standard / Mathf.Max(1f, standardEnemyHealth), 0.5f, 400f);
            }
        }

        float EnemyDamage => (1f + 0.06f * (PatronLevel - 1)) * (1f + 0.04f * (AverageLevel - 1f));

        /// <summary>
        /// Enemies on stage in proportion to the candidates standing (the targets are written for 16): the pressure on
        /// each candidate is about the same for 2 or 24, with a small floor so the screen is never empty.
        /// </summary>
        float AliveTarget(float forSixteen) => Mathf.Max(aliveFloor, forSixteen / 16f * Mathf.Min(Standing, 24));
        float ShowAliveTarget => AliveTarget(Mathf.Lerp(aliveStart, aliveEnd, ShowProgress));

        /// <summary>
        /// x the seconds between the Patron's attacks (and the show's drones): sqrt(12 / standing), x0.85 to x2.2. One drone
        /// strike hits one or two candidates: 2 candidates get one every ~10 s, 24 one every ~4 s.
        /// </summary>
        float CrowdAttackScale => Mathf.Clamp(Mathf.Sqrt(attackCrowd / Mathf.Max(1, Standing)), 0.85f, 2.2f);
        float AttackEvery => Mathf.Max(2.8f, attackEvery * (1f - 0.02f * (PatronLevel - 1))) * CrowdAttackScale;
        /// <summary>x the Patron's own hits (his body, his rings): a lone candidate is not one-shot by what 24 share.</summary>
        float PatronCrowdDamage => Mathf.Clamp(0.55f + Standing / 20f, 0.6f, 1f);

        /// <summary>Average level of the candidates standing (1 when nobody stands).</summary>
        public float AverageLevel
        {
            get
            {
                int n = 0;
                float sum = 0f;
                foreach (var c in Candidate.All)
                    if (c && !c.Down)
                    {
                        n++;
                        sum += c.Level;
                    }
                return n > 0 ? sum / n : 1f;
            }
        }

        /// <summary>
        /// Damage multiplier of a weapon family in the live (Candidate.ApplyStats): its base (<see cref="familyDamage"/>)
        /// x the automatic balance, so the four families get about the same share of the kills.
        /// </summary>
        public float FamilyPower(string family)
        {
            int i = Array.IndexOf(Candidate.Families, family);
            if (i < 0 || i >= familyBalance.Length) return 1f;
            float b = familyDamage != null && i < familyDamage.Length ? familyDamage[i] : 1f;
            return Mathf.Max(0.05f, b) * familyBalance[i];
        }

        // ---------- Flow ----------

        void Update()
        {
            var gm = GameManager.Instance;
            if (!gm || gm.State != GameState.Playing) return;
            RunScheduled();
            PruneDangers();
            // The kills board, a few times a second (COUPEZ keeps the final one for the recap).
            if (Phase != LivePhase.Coupez && Time.time >= nextBoard)
            {
                nextBoard = Time.time + 0.25f;
                RefreshBoard();
            }
            if (Paused) return;

            float dt = Time.deltaTime;
            TimeLeft -= dt;
            phaseTime += dt;
            if (Fighting) TrackDps(dt);

            switch (Phase)
            {
                case LivePhase.Inscriptions:
                    // The first one into an empty arena: a real window, so they see their name in INSCRITS and the
                    // countdown, and the next ones (TikTok's delay) get in too.
                    if (Total > 0 && inscribedAtStart == 0)
                    {
                        inscribedAtStart = Total;
                        TimeLeft = Mathf.Max(TimeLeft, firstJoinWindow);
                    }
                    if (TimeLeft <= 0f)
                    {
                        if (Total == 0) TimeLeft = 2f; // nobody yet: hold the inscriptions open
                        else BeginShow();
                    }
                    break;

                case LivePhase.Show:
                    UpdateShow(dt);
                    if (phaseTime > 2f && AllDownLost()) EndRound(false);
                    else if (TimeLeft <= 0f) BeginPatron();
                    break;

                case LivePhase.Patron:
                    if (!PatronAlive) EndRound(true);
                    else if (TimeLeft <= 0f || AllDownLost()) EndRound(false);
                    else UpdatePatron(dt);
                    break;

                case LivePhase.Coupez:
                    if (TimeLeft <= 0f) BeginInscriptions();
                    break;
            }
        }

        /// <summary>
        /// Operator (F6, LiveMode finds it by name): ends the current moment now (inscriptions → show, show → Patron,
        /// COUPEZ → next inscriptions). Never during the Patron's fight, nor during empty inscriptions. Paused: no effect.
        /// </summary>
        public void SkipPhase()
        {
            if (Phase == LivePhase.Patron || (Phase == LivePhase.Inscriptions && Total == 0)) return;
            TimeLeft = 0f;
        }

        void SetPhase(LivePhase phase, float duration)
        {
            Phase = phase;
            TimeLeft = duration;
            phaseTime = 0f;
            allDownAt = -1f;
            PhaseChanged?.Invoke(phase);
        }

        /// <summary>
        /// Nobody stands: the chat gets <see cref="allDownGrace"/> seconds to write (a comment then brings its candidate
        /// back at once), with a red banner. True once they are over and still nobody stands: the Patron wins.
        /// </summary>
        bool AllDownLost()
        {
            if (Total == 0) return true;
            if (Standing > 0)
            {
                allDownAt = -1f;
                return false;
            }
            if (allDownAt < 0f)
            {
                allDownAt = phaseTime;
                Announce("TOUT LE CHAT EST K.O. !", UIKit.Blood, $"ÉCRIVEZ DANS LE CHAT POUR VOUS RELEVER · {Mathf.RoundToInt(allDownGrace)} s", 3f);
                Say(PatronLines.Pick(PatronLines.AllDown));
                SFX.Play(SfxId.Alert, 0.9f, 0.8f);
            }
            return phaseTime - allDownAt >= allDownGrace;
        }

        void BeginInscriptions()
        {
            Round++;
            SetPhase(LivePhase.Inscriptions, inscriptionsTime);
            Dangers.Clear();

            // The viewers gone (silent the whole round) leave the stage; then the ones who waited for a free spot come in
            // first (idle candidates make room for them).
            RetireSilent();
            PruneWaiting();
            roundOpenedAt = Time.unscaledTime;
            MakeRoom();
            while (waiting.Count > 0 && Total < maxCandidates)
            {
                var viewer = waiting[0];
                waiting.RemoveAt(0);
                Candidate.Create(viewer, LiveArena.Center);
            }

            // Every candidate fresh (the crowned one gets its +2 levels in ResetForRound), lined up in the part of the
            // band the inscriptions menus leave in view; BeginShow spreads them over the whole band.
            int i = 0, count = Total;
            inscribedAtStart = count;
            foreach (var c in Candidate.All)
                if (c) c.ResetForRound(LiveArena.HomeSpot(i++, count, LiveArena.LineupShare));
            Leader = null;
            lastFallen = null;
            RoundFalls = RoundChatRevives = RoundChatHeals = 0;
            PatronOutlook = 99f;
            patronDpsNow = 0f;
            RefreshBoard();

            Announce($"MANCHE {Round}", UIKit.Gold, JoinByWeapon ? "INSCRIPTIONS · ÉCRIS TON ARME POUR JOUER" : "INSCRIPTIONS · ÉCRIS POUR JOUER", 2.5f);
            Say(PatronLines.Pick(PatronLines.Inscriptions));
        }

        void BeginShow()
        {
            SetPhase(LivePhase.Show, showTime);
            // Off the line-up: everyone walks to their spot on the whole band as the menus go (the names intro shows them).
            int spot = 0, spots = Total;
            foreach (var c in Candidate.All)
                if (c) c.Home = LiveArena.HomeSpot(spot++, spots);
            pending = 0f;
            nextPeak = peakEvery;
            nextAttack = showStrikeEvery;
            eliteDone = false;
            // Everyone starts the round at level 1 again: the measure starts from the first guess and follows within seconds.
            startDps = Mathf.Max(1f, firstDpsGuess * Mathf.Max(1, Standing));
            chatDps = startDps;
            dmgBucket = dmgClock = 0f;
            Announce("QUE LE SHOW COMMENCE !", UIKit.Ink, "K.O. ? ÉCRIS DANS LE CHAT POUR TE RELEVER", 2.2f);
            Say(PatronLines.Pick(PatronLines.ShowStart));
            SFX.Play(SfxId.Alert, 0.8f, 0.9f);
            // The Patron names the crowned one a moment later (his first line stays readable).
            var crowned = Crowned;
            if (crowned && crowned.Viewer != null)
            {
                string name = crowned.Viewer.name;
                Schedule(2.8f, () =>
                {
                    if (Fighting && crowned) Say(PatronLines.Pick(PatronLines.Crown, name));
                });
            }
        }

        void BeginPatron()
        {
            SetPhase(LivePhase.Patron, patronTime);
            nextAttack = 3.5f;
            SpawnPatron();
            Announce("LE PATRON ARRIVE", UIKit.Gold, "SANS VOS LIKES ET VOS MESSAGES, IL GAGNE !", 2.5f);
            Say(PatronLines.Pick(PatronLines.Arrives));
            SFX.Play(SfxId.BossRoar);
            SFX.Play(SfxId.Horde, 0.5f, 0.8f);
            if (CameraFollow.Instance) CameraFollow.Instance.Shake(0.3f);
        }

        void EndRound(bool chatWon)
        {
            if (Phase == LivePhase.Coupez) return;
            LastChatWon = chatWon;
            bool fought = Phase == LivePhase.Patron;

            // What one candidate dealt to the Patron per second this fight (boosts divided out), against what it dealt to
            // the show's enemies just before: the next Patron's health comes from that ratio. A lucky or boosted fight
            // moves it, never by more than x2.5 / x0.4 at once.
            if (fought && standingSeconds > 3f && patronDamage > 0f && patronShowDps > 0f)
            {
                float measured = patronDamage / standingSeconds / patronShowDps;
                float ratio = patronRatio > 0f ? patronRatio : patronShowRatio;
                float next = Mathf.Lerp(ratio, measured, patronLearnRate);
                patronRatio = Mathf.Clamp(Mathf.Clamp(next, ratio * 0.4f, ratio * 2.5f), 0.03f, 5f);
            }
            // Version 6: no hidden toughness any more (it made the chat win two rounds in three whatever it did). The
            // only thing a result changes is the Patron's visible level, below.
            patronHpAtEnd = fought && PatronAlive ? Patron.HealthFraction : fought ? 0f : -1f;
            playedLevel = PatronLevel;
            playedHardness = PatronHardness;
            int oldRecord = RecordLevel;
            if (chatWon)
            {
                ChatWins++;
                RecordLevel = Mathf.Max(RecordLevel, PatronLevel);
                PatronLevel++;
            }
            else
            {
                PatronWins++;
                PatronLevel = Mathf.Max(1, PatronLevel - 1);
            }
            NewRecord = RecordLevel > oldRecord;

            scheduled.Clear();
            ClearStage();

            // The weapon families' balance, from this round's kills (the crowned one and the boosted ones left out).
            BalanceFamilies(Crowned);
            LogTuning(chatWon, fought);

            // The final board: the MVP (most kills, then the most damage on the Patron) wears the crown next round.
            RefreshBoard();
            var mvp = Board.Count > 0 && Board[0].RoundKills > 0 ? Board[0] : null;
            LastMvp = mvp;
            LastMvpKills = mvp ? mvp.RoundKills : 0;
            if (Crowned && Crowned != mvp) Crowned.ClearBuff(LiveBuff.Crown);
            Crowned = mvp;
            if (mvp)
            {
                mvp.Crowns++;
                // Through the COUPEZ and the whole next round; the next ResetForRound gives the +2 levels.
                mvp.Buff(LiveBuff.Crown, coupezTime + inscriptionsTime + showTime + patronTime + 10f);
            }

            FillRecap(mvp);
            PickAwards();
            foreach (var c in Candidate.All)
            {
                if (!c || c.Viewer == null) continue;
                LiveProfiles.RecordRound(c.Viewer, c.RoundKills, c == mvp);
                LiveProfiles.KeepSponsorLevels(c.Viewer, c.SponsorLevels);
            }
            LiveProfiles.Save();

            SetPhase(LivePhase.Coupez, coupezTime);
            // A short result banner: the HUD draws the recap (podium, awards, sponsors) right after it.
            Announce(chatWon ? "LE CHAT GAGNE !" : "LE PATRON GAGNE", chatWon ? UIKit.Safe : UIKit.Blood, "", 2.6f);
            if (mvp) mvp.Ping("", coupezTime);
            Say(PatronLines.Pick(chatWon ? PatronLines.ChatWins : PatronLines.PatronWins));
            SFX.Play(chatWon ? SfxId.Success : SfxId.Fail);
            RoundEnded?.Invoke(chatWon);
        }

        /// <summary>
        /// Nudges each family's damage so the four get about the same kills per candidate: a family over the average is
        /// toned down, one under it toned up (more for a family many candidates held: a single candidate is noise). The
        /// geometric mean stays 1, so the chat's power as a whole never drifts. Candidates whose levels came from gifts or
        /// a contract, and the crowned one, are left out of the count ("at equal levels").
        /// </summary>
        void BalanceFamilies(Candidate crowned)
        {
            if (!balanceFamilies) return;
            int families = Mathf.Min(familyBalance.Length, Candidate.Families.Length);
            Array.Clear(familyKills, 0, familyKills.Length);
            Array.Clear(familyCount, 0, familyCount.Length);
            float total = 0f;
            int n = 0;
            foreach (var c in Candidate.All)
            {
                if (!c || c.Viewer == null || c == crowned || c.SwitchedThisRound) continue;
                if (c.SponsorLevels + c.ContractLevels > 3) continue;
                int f = Array.IndexOf(Candidate.Families, c.WeaponFamily);
                if (f < 0 || f >= families) continue;
                familyKills[f] += c.RoundKills;
                familyCount[f]++;
                total += c.RoundKills;
                n++;
            }
            if (n < 4 || total < 20f) return;
            float mean = total / n;
            for (int f = 0; f < families; f++)
            {
                if (familyCount[f] == 0) continue;
                float rate = familyKills[f] / familyCount[f];
                float ratio = Mathf.Clamp((rate + 1f) / (mean + 1f), 0.25f, 4f);
                float weight = familyCount[f] / (familyCount[f] + 2f);
                familyBalance[f] = Mathf.Clamp(familyBalance[f] * Mathf.Pow(ratio, -balanceStrength * weight), 0.5f, 2f);
            }
            float log = 0f;
            for (int f = 0; f < families; f++) log += Mathf.Log(familyBalance[f]);
            float norm = Mathf.Exp(log / families);
            for (int f = 0; f < families; f++) familyBalance[f] = Mathf.Clamp(familyBalance[f] / norm, 0.5f, 2f);
        }

        /// <summary>One console line per round: what the self-tuning settled on (to read while testing, and to copy into the defaults).</summary>
        void LogTuning(bool chatWon, bool fought)
        {
            var sb = new System.Text.StringBuilder(200);
            sb.Append("[SURVIS] manche ").Append(Round).Append(chatWon ? " : chat" : " : patron")
              .Append(" (niv ").Append(playedLevel).Append(')');
            if (fought)
            {
                float fight = patronTime - TimeLeft;
                sb.Append(" | patron ").Append(Mathf.RoundToInt(fight)).Append(" s, PV restants ")
                  .Append(Mathf.RoundToInt(Mathf.Max(0f, patronHpAtEnd) * 100f)).Append(" %, debout ")
                  .Append((standingSeconds / Mathf.Max(1f, fight)).ToString("0.0")).Append(" en moyenne, boosts x")
                  .Append((patronDamage > 0f ? patronRawDamage / patronDamage : 1f).ToString("0.00"));
                var gifts = LiveGifts.Instance;
                if (gifts) sb.Append(", spectacles ").Append(Mathf.RoundToInt((1f - gifts.PatronShareLeft01) * 25f)).Append(" %");
            }
            else sb.Append(" | perdu pendant le show (").Append(Mathf.RoundToInt(phaseTime)).Append(" s)");
            sb.Append(" | candidats ").Append(Total).Append(" | K.O. ").Append(RoundFalls)
              .Append(", relevés par le chat ").Append(RoundChatRevives).Append(", soins ").Append(RoundChatHeals)
              .Append(" | ratio ").Append((patronRatio > 0f ? patronRatio : patronShowRatio).ToString("0.00"))
              .Append(" | dureté ").Append(playedHardness.ToString("0.00"))
              .Append(" | dps/candidat ").Append(Mathf.RoundToInt(fought ? patronShowDps : chatDps / Mathf.Max(1, Standing)))
              .Append(" | familles");
            for (int f = 0; f < familyBalance.Length && f < Candidate.Families.Length; f++)
                sb.Append(' ').Append(Candidate.Families[f]).Append(' ').Append(FamilyPower(Candidate.Families[f]).ToString("0.00"));
            Debug.Log(sb.ToString());
        }

        /// <summary>Every candidate of the round, best first, as a snapshot the HUD can draw after they are gone.</summary>
        void FillRecap(Candidate mvp)
        {
            Recap.Clear();
            foreach (var c in Board)
            {
                if (!c || c.Viewer == null) continue;
                Recap.Add(new RecapEntry
                {
                    viewer = c.Viewer,
                    kills = c.RoundKills,
                    patronDamage = c.RoundPatronDamage,
                    weaponLevel = c.WeaponLevel,
                    weaponFamily = c.WeaponFamily,
                    liveKills = c.LiveKills,
                    mvp = c == mvp,
                    contract = LiveProfiles.UnderContract(c.Viewer),
                    sponsorLevels = c.SponsorLevels,
                    weaponTier = c.WeaponTier,
                    crowns = c.Crowns,
                    star = c.Star,
                    standing = !c.Down,
                });
            }
        }

        /// <summary>
        /// The two free awards, so anyone can be named: DERNIER DEBOUT (the one standing with the most health left; when
        /// nobody stands, the last one who fell) and MEILLEUR NOUVEAU (most kills on their first live).
        /// </summary>
        void PickAwards()
        {
            Candidate standing = null, rookie = null;
            foreach (var c in Candidate.All)
            {
                if (!c || c.Viewer == null) continue;
                if (!c.Down && (!standing || c.HealthFraction > standing.HealthFraction ||
                                (Mathf.Approximately(c.HealthFraction, standing.HealthFraction) && CompareKills(c, standing) < 0)))
                    standing = c;
                if (c.RoundKills > 0 && LiveProfiles.IsNewcomer(c.Viewer) && (!rookie || CompareKills(c, rookie) < 0)) rookie = c;
            }
            if (!standing && lastFallen && lastFallen.Viewer != null) standing = lastFallen;
            LastStanding = standing ? standing.Viewer : null;
            BestRookie = rookie ? rookie.Viewer : null;
        }

        /// <summary>The board of this round's kills, most first; the leader is named by the HUD once they have a kill.</summary>
        void RefreshBoard()
        {
            Board.Clear();
            foreach (var c in Candidate.All)
                if (c) Board.Add(c);
            Board.Sort(ByKills);
            Leader = Board.Count > 0 && Board[0].RoundKills > 0 ? Board[0] : null;
        }

        /// <summary>"Coupez !": the Patron leaves if he still stands, the remaining enemies vanish in a puff.</summary>
        void ClearStage()
        {
            scratch.Clear();
            scratch.AddRange(Enemy.Active);
            var fx = GameFX.Instance;
            int puffs = 0;
            foreach (var e in scratch)
            {
                if (!e || e.IsProp) continue;
                if (fx && puffs++ < 40) fx.Smoke(e.transform.position, 0.4f, 2, 0.8f);
                Pool.Instance.Despawn(e.gameObject);
            }
            scratch.Clear();
            Patron = null;
            Dangers.Clear();
            foreach (var p in FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None))
                if (p.gameObject.activeInHierarchy) Pool.Instance.Despawn(p.gameObject);
        }

        // ---------- The chat's damage per second ----------

        /// <summary>Smooths the damage the chat's own weapons dealt to the enemies (boosts divided out) into a per-second rate.</summary>
        void TrackDps(float dt)
        {
            dmgClock += dt;
            if (dmgClock < 0.5f) return;
            float instant = dmgBucket / dmgClock;
            chatDps += (instant - chatDps) * (1f - Mathf.Exp(-dmgClock / Mathf.Max(0.1f, dpsSmoothing)));
            dmgBucket = dmgClock = 0f;
        }

        // ---------- The show: the stream from the sides, the hordes, the drones ----------

        void UpdateShow(float dt)
        {
            Feed(ShowAliveTarget, dt);

            // A horde every 20 s, as long as it has the time to walk in.
            if (phaseTime >= nextPeak && TimeLeft > hordeWarn + hordeSpread + 1f)
            {
                nextPeak += peakEvery;
                Horde(1f);
            }

            if (!eliteDone && phaseTime >= showTime * 0.5f)
            {
                eliteDone = true;
                var entry = PickEntry();
                if (entry != null && entry.enemy.canBeElite)
                {
                    bool right = Random.value < 0.5f;
                    Vector3 at = LiveArena.SideEntry(right, Random.Range(LiveArena.EntryBottom, LiveArena.EntryTop), entryOutset + 0.6f);
                    Spawn(entry.enemy, at, EnemyHealth, EnemyDamage, true);
                }
            }

            if (!ManualPatron && phaseTime >= nextAttack)
            {
                nextAttack = phaseTime + showStrikeEvery * CrowdAttackScale * Random.Range(0.8f, 1.2f);
                DroneStrike();
            }
        }

        void UpdatePatron(float dt)
        {
            int standing = Standing;
            standingSeconds += standing * dt;
            Feed(AliveTarget(alivePatron), dt); // a thin stream: the Patron is the show now

            // His zone: his whole body in the picture, under the HUD, above TikTok's comments (refreshed: the camera may move).
            Patron.SetLeash(PatronZone);

            if (!patronCalibrated && calibrateStart >= 0f && phaseTime >= calibrateStart)
            {
                calibrateStanding += standing * dt;
                // A huge burst (gifts, a raid) eats him during his measure: measured sooner, so he still gets a fight.
                bool early = phaseTime >= calibrateStart + 1.5f && Patron.HealthFraction < 0.7f;
                if (early || phaseTime >= calibrateStart + calibrateWindow) CalibratePatron();
            }
            UpdateForecast(dt);

            // Half his health: he calls his guards.
            if (!patronGuards && Patron.HealthFraction <= 0.5f)
            {
                patronGuards = true;
                Airdrop();
            }

            if (!ManualPatron && phaseTime >= nextAttack)
            {
                nextAttack = phaseTime + AttackEvery * Random.Range(0.8f, 1.2f);
                switch (Random.Range(0, 4))
                {
                    case 0: DroneStrike(); break;
                    case 1: Airdrop(); break;
                    case 2: Strafe(); break;
                    default: Container(); break;
                }
            }
        }

        /// <summary>
        /// End of the measuring window: the chat's own damage per second on him (boosts divided out) is known, so his
        /// armor is set once: what he has left lasts <see cref="PatronHardness"/> x the time left against that damage
        /// (1.2 at level 1). Above 1 on purpose: a chat that only watches loses; the likes (boosts, the audimat), the
        /// comments (comebacks, heals) and the gifts after that decide. Falls slow him down. A small crowd's measure is
        /// noisy (a shotgun's bursts, the adds pulling the fire): blended with what one candidate dealt in the previous
        /// fights. Also teaches the show what a candidate can deal.
        /// </summary>
        void CalibratePatron()
        {
            patronCalibrated = true;
            if (!PatronAlive) return;
            float window = Mathf.Max(0.5f, phaseTime - calibrateStart);
            float measured = calibrateRaw / window;
            float crowd = Mathf.Max(0.5f, calibrateStanding / window);
            float prior = potentialDps * crowd;
            float dps = measured;
            if (prior > 0f) dps = measured > 0f ? Mathf.Lerp(prior, measured, crowd / (crowd + 1f)) : prior;
            if (dps <= 0f)
            {
                Patron.DamageTakenMult = 1f;
                return;
            }
            if (measured > 0f)
            {
                float perCandidate = measured / crowd;
                potentialDps = potentialDps > 0f ? Mathf.Lerp(potentialDps, perCandidate, 0.7f * crowd / (crowd + 1f)) : perCandidate;
            }
            float left = Patron.HealthFraction * Patron.MaxHealth;
            float timeLeft = Mathf.Max(5f, TimeLeft);
            float hardness = PatronHardness;
            Patron.DamageTakenMult = Mathf.Clamp(left / (dps * timeLeft * hardness), 0.01f, 10f);
            // The forecast starts right away from the same measure: the chat's pace with the boosts it had meanwhile.
            float boosted = calibrateRaw > 0f ? Mathf.Clamp(calibrateBoosted / calibrateRaw, 1f, 8f) : 1f;
            patronDpsNow = left / (timeLeft * hardness) * boosted;
            patronHitBucket = patronHitClock = 0f;
            PatronOutlook = hardness / boosted;
            Debug.Log($"[SURVIS] Patron mesuré : {measured:0} dégâts/s hors boosts sur {window:0.0} s ({crowd:0.0} debout, " +
                      $"{measured / crowd:0} par candidat{(prior > 0f ? $", gardé {dps:0}" : "")}), boosts x{boosted:0.00}, " +
                      $"armure x{Patron.DamageTakenMult:0.00} : sans boost il lui faudrait {hardness:0.00} x {timeLeft:0} s.");
        }

        /// <summary>
        /// The forecast the HUD shows under his bar: the damage he really takes (smoothed over ~3 s: likes, gifts, falls
        /// all in it) against what he has left and the clock. Now and then he gloats when the chat is losing.
        /// </summary>
        void UpdateForecast(float dt)
        {
            patronHitClock += dt;
            if (patronHitClock >= 0.25f)
            {
                float instant = patronHitBucket / patronHitClock;
                patronDpsNow += (instant - patronDpsNow) * (1f - Mathf.Exp(-patronHitClock / 3f));
                patronHitBucket = patronHitClock = 0f;
            }
            if (!patronCalibrated)
            {
                PatronOutlook = 99f;
                return;
            }
            float left = Patron.HealthFraction * Patron.MaxHealth;
            PatronOutlook = patronDpsNow > 0.01f ? Mathf.Min(99f, left / patronDpsNow / Mathf.Max(0.5f, TimeLeft)) : 99f;
            if (PatronOutlook > 1.08f && TimeLeft > 6f && phaseTime >= nextStakeLine)
            {
                nextStakeLine = phaseTime + Random.Range(11f, 16f);
                Say(PatronLines.Pick(PatronLines.Winning));
            }
        }

        int RegularAlive()
        {
            int n = 0;
            var list = Enemy.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e && !e.IsProp && !e.IsBoss && !e.IsDead) n++;
            }
            return n;
        }

        /// <summary>
        /// The stream: tops the stage up toward <paramref name="target"/> enemies, fast when it is empty, a trickle when it
        /// is full. Each group walks in from the left or the right edge, at a height of the band: it is seen coming.
        /// </summary>
        void Feed(float target, float dt)
        {
            int alive = RegularAlive();
            float gap = target - alive;
            float rate = gap > 0f
                ? Mathf.Lerp(feedMinRate, feedMaxRate, Mathf.Clamp01(gap / Mathf.Max(4f, target * 0.5f)))
                : feedMinRate * 0.3f;
            pending += rate * dt;
            if (pending < 1f) return;
            float health = EnemyHealth, damage = EnemyDamage;
            while (pending >= 1f)
            {
                pending -= 1f;
                var entry = PickEntry();
                if (entry == null) continue;
                bool right = Random.value < 0.5f;
                float vy = Random.Range(LiveArena.EntryBottom, LiveArena.EntryTop);
                Vector3 at = LiveArena.SideEntry(right, vy, entryOutset + entry.enemy.hitRadius);
                int group = Mathf.Max(1, entry.groupSize);
                for (int i = 0; i < group; i++)
                {
                    Vector2 j = group > 1 ? Random.insideUnitCircle * 1.2f : Vector2.zero;
                    Spawn(entry.enemy, at + new Vector3(Mathf.Abs(j.x) * (right ? 1f : -1f), 0f, j.y), health, damage);
                }
            }
        }

        /// <summary>The director's stream mix, read as if this many minutes had passed: it gets nastier with the Patron's level.</summary>
        SpawnEntry PickEntry()
        {
            if (!director) return null;
            float minutes = 0.8f + 0.45f * (PatronLevel - 1) + 1.2f * ShowProgress;
            float seconds = minutes * 60f;
            float total = 0f;
            foreach (var e in director.entries)
                if (Eligible(e, seconds)) total += e.WeightAt(minutes);
            if (total <= 0f) return null;
            float roll = Random.value * total;
            foreach (var e in director.entries)
            {
                if (!Eligible(e, seconds)) continue;
                roll -= e.WeightAt(minutes);
                if (roll <= 0f) return e;
            }
            return null;
        }

        static bool Eligible(SpawnEntry e, float seconds) =>
            e.enemy && e.enemy.prefab && seconds >= e.startTime && seconds < e.endTime &&
            e.enemy.behaviour != EnemyBehaviour.Thief && e.enemy.behaviour != EnemyBehaviour.Prop && e.enemy.behaviour != EnemyBehaviour.Boss;

        /// <summary>
        /// A horde: red marks flash on one screen edge (both from level 3 now and then, always for the admin's F3 double
        /// one), the HUD calls it, then a front of bodies walks in from there over a few seconds. Many, not tough.
        /// </summary>
        public void Horde(float size)
        {
            if (!Fighting || !director || !director.hordeEnemy) return;
            int room = maxAlive - Enemy.Active.Count;
            // In proportion to the candidates standing (30 for 16 at level 1, as before; 4 for one or two).
            float bodies = hordePerCandidate * (1f + 0.05f * (PatronLevel - 1)) * Standing;
            int count = Mathf.Min(room, Mathf.RoundToInt(Mathf.Clamp(bodies, 4f, 48f) * size));
            if (count <= 0) return;
            bool right = lastHordeRight = !lastHordeRight; // alternate sides: the next one comes from the other
            bool both = size > 1.01f || (PatronLevel >= 3 && Random.value < 0.35f);
            WarnEdge(right);
            if (both) WarnEdge(!right);
            Callout(both ? "HORDE DES DEUX CÔTÉS !" : right ? "HORDE À DROITE !" : "HORDE À GAUCHE !");
            SFX.Play(SfxId.Horde, 0.8f);
            if (CameraFollow.Instance) CameraFollow.Instance.Shake(0.1f);

            float health = EnemyHealth * hordeHealth, damage = EnemyDamage;
            for (int i = 0; i < count; i++)
            {
                bool side = !both || (i & 1) == 0 ? right : !right;
                // Spread over the band's height (golden-ratio steps): a front, not a queue.
                float vy = Mathf.Lerp(LiveArena.EntryBottom, LiveArena.EntryTop, Mathf.Repeat(i * 0.618034f + Random.value * 0.12f, 1f));
                var data = HordeBody();
                float delay = hordeWarn + hordeSpread * i / count;
                Schedule(delay, () =>
                {
                    if (Fighting && data) Spawn(data, LiveArena.SideEntry(side, vy, entryOutset + data.hitRadius), health, damage);
                });
            }
        }

        EnemyData HordeBody()
        {
            var data = director.hordeEnemy;
            float roll = Random.value;
            if (PatronLevel >= 2 && director.hordeFastEnemy && roll < 0.25f) data = director.hordeFastEnemy;
            else if (PatronLevel >= 4 && director.hordeHeavyEnemy && roll > 0.95f) data = director.hordeHeavyEnemy;
            else if (PatronLevel >= 3 && director.hordeKamikaze && roll > 0.9f) data = director.hordeKamikaze;
            return data;
        }

        /// <summary>Four red circles filling on a screen edge: "they come from here".</summary>
        void WarnEdge(bool right)
        {
            var fx = GameFX.Instance;
            if (!fx) return;
            for (int i = 0; i < 4; i++)
            {
                float vy = Mathf.Lerp(LiveArena.EntryBottom + 0.02f, LiveArena.EntryTop - 0.02f, i / 3f);
                fx.Telegraph(LiveArena.EdgePoint(right, vy, 0.15f), 1.5f, Red, hordeWarn);
            }
        }

        Enemy Spawn(EnemyData data, Vector3 position, float health, float damage, bool elite = false, bool ignoreCap = false)
        {
            if (!data || !data.prefab || !Pool.Instance) return null;
            if (!ignoreCap && Enemy.Active.Count >= maxAlive) return null;
            if (data.behaviour == EnemyBehaviour.Ranged && director && Enemy.ShooterCount >= director.maxShooters)
                data = director.hordeFastEnemy ? director.hordeFastEnemy : director.hordeEnemy;
            if (!data) return null;
            position = RunDirector.SafeSpawnPoint(position, data.hitRadius);
            var enemy = Pool.Instance.Spawn<Enemy>(data.prefab, position, Quaternion.identity);
            enemy.Init(data, health, damage, 1f, elite);
            LiveEnemyMarks.Mark(enemy, enemyMarkColor, enemyMarkScale);
            // The shooters keep their distance: without this they could spit from behind the HUD, where nobody may
            // aim (LiveArena.OnStage). They walk in from the side and stay in the band, seen and hit back.
            if (data.behaviour == EnemyBehaviour.Ranged)
            {
                var band = LiveArena.Bounds;
                enemy.SetLeash(Rect.MinMaxRect(band.xMin - 1.4f, band.yMin - 0.3f, band.xMax + 1.4f, band.yMax + 0.3f));
            }
            return enemy;
        }

        // ---------- The Patron ----------

        /// <summary>
        /// He drops from the sky (the helicopter) onto a gold circle in the middle of the band, 2.2 times a candidate's
        /// size, kept in his zone for the whole fight. His health: what one candidate deals per second in the show right
        /// now (boosts divided out) x the learnt ratio of that on him x the candidates standing x the fight length wanted.
        /// </summary>
        void SpawnPatron()
        {
            // His own body (Konrad Vell in his REGEN exoskeleton, LiveSetArt.patron) when it exists, the solo boss otherwise.
            var art = LiveSetArt.Load();
            var data = art && art.patron && art.patron.prefab ? art.patron : director ? director.boss : null;
            if (!data) return;
            int standing = Mathf.Max(1, Standing);
            patronShowDps = Mathf.Max(1f, chatDps > 0f ? chatDps / standing : firstDpsGuess);
            patronPhaseDps = Mathf.Max(chatDps, startDps);
            float ratio = patronRatio > 0f ? patronRatio : patronShowRatio;
            // A first guess (his armor sets the real length once he is measured).
            float health = Mathf.Max(patronMinHealth, patronShowDps * ratio * standing * (patronTime - 5f) * PatronHardness);
            patronDamage = patronRawDamage = standingSeconds = 0f;
            patronHitBucket = patronHitClock = patronDpsNow = 0f;
            PatronOutlook = 99f;
            patronGuards = false;

            // Where he lands: in the zone that keeps his whole body in the picture (his size from the last measure, or
            // the model's), a little above its middle.
            var zone = PatronZone;
            Vector3 at = new(zone.center.x, 0f, Mathf.Lerp(zone.yMin, zone.yMax, 0.6f));
            Patron = Spawn(data, at, health / Mathf.Max(1f, data.maxHealth), EnemyDamage * PatronCrowdDamage, false, true);
            if (!Patron) return;
            // Twenty candidates hit him every frame: with the white hit flash he was a white blob. His wind-ups still glow.
            Patron.HitFlash = false;
            Patron.SetLiveBody(patronScale, patronHitScale, patronSpeed);
            Patron.SetLiveLook(PatronLook(Patron.BodyMaterial), patronWindupLook);
            MeasurePatronBody();
            Patron.SetLeash(PatronZone);

            // The drop: untouchable while falling (Enemy.UpdateDrop: 45 m/s²), planted a moment after the landing.
            float fall = Mathf.Sqrt(2f * Mathf.Max(1f, patronDropHeight) / 45f);
            // Then a few seconds of measuring under heavy armor (CalibratePatron).
            Patron.DamageTakenMult = patronCalibrateArmor;
            patronCalibrated = false;
            calibrateRaw = calibrateBoosted = calibrateStanding = 0f;
            calibrateStart = phaseTime + fall;
            calibrateWindow = Mathf.Min(8f, patronCalibrateSeconds + patronCalibrateSmallCrowd / standing);
            nextStakeLine = calibrateStart + calibrateWindow + 8f;
            Patron.DropIn(patronDropHeight);
            Patron.Hold(fall + 0.7f);
            float radius = Patron.Radius + 1.2f;
            if (GameFX.Instance) GameFX.Instance.Telegraph(at, radius, PatronGold, fall);
            AddDanger(at, radius, fall);
            float damage = 25f * EnemyDamage;
            Schedule(fall, () => Landed(at, radius, damage));
        }

        /// <summary>
        /// The Patron's body as the camera must keep it (meters): its reach around his feet and its height. Measured on his
        /// model at every landing (<see cref="MeasurePatronBody"/>); until then the model's known size x <see cref="patronScale"/>.
        /// </summary>
        public float PatronBodyRadius => patronBodyRadius > 0f ? patronBodyRadius : 1.15f * patronScale;
        public float PatronBodyHeight => patronBodyHeight > 0f ? patronBodyHeight : 3.1f * patronScale;
        float patronBodyRadius, patronBodyHeight;
        /// <summary>Candidates in the arena when these inscriptions opened (0 = empty: the first join gets <see cref="firstJoinWindow"/>).</summary>
        int inscribedAtStart = -1;

        /// <summary>Ground rectangle his feet keep to: his whole body in the picture, under the HUD (LiveArena.PatronZone).</summary>
        public Rect PatronZone => LiveArena.PatronZone(PatronBodyRadius, PatronBodyHeight);

        /// <summary>
        /// His size once enlarged (Enemy.SetLiveBody), from his renderers' bounds, before the drop lifts his model: the
        /// widest of his width and depth (arms, shoulder plates, pack, gauntlet: he turns) with a margin for the charge's
        /// lean, and the top of his pack. A measure out of reason keeps the model's known size.
        /// </summary>
        void MeasurePatronBody()
        {
            patronBodyRadius = patronBodyHeight = 0f;
            if (!Patron) return;
            var visual = Patron.transform.Find("Visual");
            var renderers = (visual ? visual : Patron.transform).GetComponentsInChildren<Renderer>();
            bool any = false;
            Bounds b = default;
            foreach (var r in renderers)
            {
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                if (!any) b = r.bounds;
                else b.Encapsulate(r.bounds);
                any = true;
            }
            if (!any) return;
            Vector3 p = Patron.transform.position;
            float radius = 1.1f * Mathf.Max(b.extents.x + Mathf.Abs(b.center.x - p.x), b.extents.z + Mathf.Abs(b.center.z - p.z));
            float height = b.max.y - p.y;
            float scale = Mathf.Max(0.1f, patronScale);
            if (height < 1.5f * scale || height > 6f * scale || radius < 0.4f * scale || radius > 3f * scale) return;
            patronBodyRadius = radius;
            patronBodyHeight = height;
        }

        Material patronLook, patronWindupLook;

        /// <summary>
        /// The Patron as the top-down camera must read him (owner, 28/11: "une masse sombre avec une boîte blanche"): his
        /// own palette material with a gold rim and a gold outline (the show's color: the boss, the money), more light on
        /// what faces up (head, shoulder plates) and a little more ambient so the midnight-blue suit reads blue, not black.
        /// The cyan REGEN lights are the palette's own emission. Built once from his material (null: none to build from).
        /// </summary>
        Material PatronLook(Material source)
        {
            if (patronLook) return patronLook;
            if (!source || !source.HasProperty("_Glow")) return null;
            patronLook = new Material(source) { name = "Patron Live Look (runtime)" };
            patronLook.SetColor("_Glow", PatronRimGold);
            patronLook.SetFloat("_GlowRim", 1f);
            // 0.5 / 1.35 blew the white shoulder plates out (capture 28/11).
            if (patronLook.HasProperty("_TopLight")) patronLook.SetFloat("_TopLight", 0.35f);
            if (patronLook.HasProperty("_Ambient")) patronLook.SetFloat("_Ambient", 1.2f);
            if (patronLook.HasProperty("_OutlineWidth")) patronLook.SetFloat("_OutlineWidth", 2.4f);
            if (patronLook.HasProperty("_EmissionStrength")) patronLook.SetFloat("_EmissionStrength", 1.3f);
            // His wind-ups (14 % of his fight, measured): the elites' amber over his whole body made him an orange blob, and
            // amber is the infection's color (16.1). A warmer gold wash instead; the last third stays the white flash.
            patronWindupLook = new Material(patronLook) { name = "Patron Live Windup (runtime)" };
            patronWindupLook.SetColor("_Glow", PatronRimGold * 0.55f);
            patronWindupLook.SetFloat("_GlowRim", 0.35f);
            return patronLook;
        }

        /// <summary>The rim and outline of the Patron: the show's gold (#F6C445), in linear light, not the elites' amber.</summary>
        static readonly Color PatronRimGold = new(0.85f, 0.58f, 0.12f, 1f);

        /// <summary>The landing: a gold shockwave, the crowd shoved back, whoever stood under him hurt.</summary>
        void Landed(Vector3 at, float radius, float damage)
        {
            if (!PatronAlive) return;
            var fx = GameFX.Instance;
            if (fx)
            {
                fx.Ring(at, radius + 1.5f, PatronGold, 0.5f);
                fx.DustBurst(at, radius * 0.8f);
            }
            if (CameraFollow.Instance) CameraFollow.Instance.Shake(0.45f);
            SFX.Play(SfxId.Thud, 1f, 0.7f);
            EnemyTargets.HurtInCircle(at, radius, damage);
            var list = Enemy.Active;
            float shove = radius + 2f;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (i >= list.Count) continue;
                var e = list[i];
                if (!e || e.IsBoss || e.IsProp || e.IsDead) continue;
                Vector3 d = e.transform.position - at;
                d.y = 0f;
                float sqr = d.sqrMagnitude;
                if (sqr > shove * shove || sqr < 0.0001f) continue;
                e.Push(d / Mathf.Sqrt(sqr) * 9f);
            }
        }

        /// <summary>Drone strike: a red circle on the most crowded spot, then a blast.</summary>
        public void DroneStrike()
        {
            if (!Fighting) return;
            var c = AttackTarget();
            if (!c) return;
            Vector2 j = Random.insideUnitCircle * 0.8f;
            Vector3 at = c.Position + new Vector3(j.x, 0f, j.y);
            at.y = 0f;
            const float radius = 2.3f, delay = 1.2f;
            if (GameFX.Instance) GameFX.Instance.Telegraph(at, radius, Red, delay);
            AddDanger(at, radius, delay);
            SFX.Play(SfxId.Alert, 0.6f, 1.4f);
            float damage = 38f * EnemyDamage;
            Schedule(delay, () =>
            {
                // A tight blast and a ring at the real radius: what was hit reads at a glance, no smoke over the crowd.
                if (GameFX.Instance)
                {
                    GameFX.Instance.Explosion(at, radius * 0.5f, Combat.ExplosionColor);
                    GameFX.Instance.Ring(at, radius, Red, 0.35f);
                }
                if (CameraFollow.Instance) CameraFollow.Instance.Shake(0.25f);
                SFX.Play(SfxId.Explosion);
                EnemyTargets.HurtInCircle(at, radius, damage);
            });
            Callout("FRAPPE DE DRONE !");
        }

        /// <summary>
        /// Largage: REGEN-SEC units drop next to the candidates (placeholder bodies until their models exist): 2 for a
        /// small crowd, 4 from 14 candidates standing.
        /// </summary>
        public void Airdrop()
        {
            if (!Fighting || !director) return;
            var c = AttackTarget();
            Vector3 around = c ? c.Position : LiveArena.Center;
            const float delay = 1f;
            int units = Mathf.Clamp(Mathf.FloorToInt(Standing / 4f + 0.5f), 2, 4);
            for (int i = 0; i < units; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 360f / units + Random.Range(-25f, 25f), 0f) * Vector3.forward;
                Vector3 at = LiveArena.Clamp(around + dir * 3.2f, 0.5f);
                var data = i < 2 && director.assaultRangedEnemy ? director.assaultRangedEnemy : director.hordeFastEnemy;
                if (GameFX.Instance) GameFX.Instance.Telegraph(at, 0.8f, Cyan, delay);
                float health = EnemyHealth * 1.5f, damage = EnemyDamage;
                Schedule(delay, () =>
                {
                    if (GameFX.Instance) GameFX.Instance.DustBurst(at, 1f);
                    Spawn(data, at, health, damage, false, true);
                });
            }
            SFX.Play(SfxId.Whoosh, 0.9f, 0.7f);
            Callout("LARGAGE !");
        }

        /// <summary>Rafale: the helicopter strafes a line across a candidate, circle after circle.</summary>
        public void Strafe()
        {
            if (!Fighting) return;
            var c = AttackTarget();
            if (!c) return;
            Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 180f), 0f) * Vector3.forward;
            const int shots = 8;
            const float spacing = 1.5f, radius = 1.1f, firstDelay = 0.9f, step = 0.12f;
            float damage = 22f * EnemyDamage;
            for (int i = 0; i < shots; i++)
            {
                Vector3 at = c.Position + dir * ((i - (shots - 1) * 0.5f) * spacing);
                at.y = 0f;
                float delay = firstDelay + i * step;
                if (GameFX.Instance) GameFX.Instance.Telegraph(at, radius, Red, delay);
                AddDanger(at, radius, delay);
                Schedule(delay, () =>
                {
                    if (GameFX.Instance)
                    {
                        GameFX.Instance.Flash(at + Vector3.up * 0.3f, 0.9f, new Color(3f, 2f, 0.8f), 0.08f);
                        GameFX.Instance.Sparks(at + Vector3.up * 0.2f, new Color(2.5f, 1.8f, 0.7f), 8);
                    }
                    SFX.Play(SfxId.Gunshot, 0.5f, 0.8f);
                    EnemyTargets.HurtInCircle(at, radius, damage);
                });
            }
            Callout("RAFALE !");
        }

        /// <summary>Conteneur: a REGEN container lands away from the candidates and lets infected out.</summary>
        public void Container()
        {
            if (!Fighting || !director || !director.hordeEnemy) return;
            Vector3 at = LiveArena.Center;
            float best = -1f;
            for (int tries = 0; tries < 8; tries++)
            {
                Vector3 p = LiveArena.RandomPoint(0.8f);
                float min = float.MaxValue;
                foreach (var c in Candidate.All)
                    if (c && !c.Down) min = Mathf.Min(min, (c.Position - p).sqrMagnitude);
                if (min > best)
                {
                    best = min;
                    at = p;
                }
            }
            const float delay = 1.3f;
            if (GameFX.Instance) GameFX.Instance.Telegraph(at, 1.6f, Cyan, delay);
            SFX.Play(SfxId.Metal, 0.9f, 0.7f);
            float health = EnemyHealth, damage = EnemyDamage;
            // Half an infected per candidate standing, 3 to 8.
            int count = Mathf.Clamp(Mathf.FloorToInt(Standing * 0.5f + 0.5f), 3, 8);
            Schedule(delay, () =>
            {
                if (GameFX.Instance)
                {
                    GameFX.Instance.Smoke(at, 1.2f, 8, 1.2f);
                    GameFX.Instance.Ring(at, 2.2f, Cyan, 0.4f);
                }
                SFX.Play(SfxId.Break);
                for (int i = 0; i < count; i++)
                {
                    Vector3 d = Quaternion.Euler(0f, i * 360f / count, 0f) * Vector3.forward;
                    var data = i % 3 == 0 && director.hordeFastEnemy ? director.hordeFastEnemy : director.hordeEnemy;
                    var e = Spawn(data, at + d * 0.6f, health, damage, false, true);
                    if (e) e.Push(d * 6f);
                }
            });
            Callout("CONTENEUR !");
        }

        /// <summary>
        /// Who a targeted attack (drone strike, strafe, airdrop) goes for: the crowned candidate 40 % of the time when he
        /// stands ("Le Patron le vise en priorité"), else the most crowded spot.
        /// </summary>
        Candidate AttackTarget()
        {
            var crowned = Crowned;
            if (crowned && !crowned.Down && Random.value < crownedFocus) return crowned;
            return CrowdedCandidate();
        }

        Candidate CrowdedCandidate()
        {
            Candidate best = null;
            int bestCount = -1;
            int alive = Standing;
            if (alive == 0) return null;
            for (int s = 0; s < 6; s++)
            {
                Candidate pick = null;
                for (int tries = 0; tries < 10 && !pick; tries++)
                {
                    var c = Candidate.All[Random.Range(0, Candidate.All.Count)];
                    if (c && !c.Down) pick = c;
                }
                if (!pick) continue;
                int count = 0;
                foreach (var o in Candidate.All)
                    if (o && !o.Down && (o.Position - pick.Position).sqrMagnitude < 2.5f * 2.5f) count++;
                if (count > bestCount)
                {
                    bestCount = count;
                    best = pick;
                }
            }
            return best;
        }

        /// <summary>A short red line in the HUD (and sometimes a Patron line).</summary>
        public void Callout(string text)
        {
            CalledOut?.Invoke(text);
            if (Random.value < 0.4f) Say(PatronLines.Pick(PatronLines.Attack));
        }

        /// <summary>A red circle about to go off for <paramref name="seconds"/>: the candidates who notice step out of it.</summary>
        public void AddDanger(Vector3 at, float radius, float seconds)
        {
            at.y = 0f;
            float now = Time.time;
            Dangers.Add(new Danger { at = at, radius = radius, from = now, until = now + Mathf.Max(0.05f, seconds), id = ++dangerIds });
        }

        static void PruneDangers()
        {
            if (Dangers.Count == 0) return;
            float now = Time.time;
            for (int i = Dangers.Count - 1; i >= 0; i--)
                if (Dangers[i].until < now) Dangers.RemoveAt(i);
        }

        // ---------- Admin ----------

        /// <summary>Admin F4: everyone back on their feet, full health.</summary>
        public void ReviveAll()
        {
            foreach (var c in Candidate.All)
            {
                if (!c) continue;
                if (c.Down) c.Revive(1f);
                else c.Heal(c.MaxHealth);
            }
            Announce("TOUT LE MONDE DEBOUT !", UIKit.Safe, "", 1.5f);
            SFX.Play(SfxId.Heal);
        }

        public void TogglePatronControl()
        {
            ManualPatron = !ManualPatron;
            if (ManualPatron) Say(PatronLines.Pick(PatronLines.Live));
        }

        // ---------- Viewers and kills ----------

        void OnJoined(LiveViewer viewer)
        {
            joinedViewer = viewer;
            joinedFrame = Time.frameCount;
            if (Total >= maxCandidates)
            {
                Enqueue(viewer);
                return;
            }
            var home = FreeSpot();
            var c = Candidate.Create(viewer, home);
            c.ResetForRound(home);
            var fx = GameFX.Instance;
            using var arrival = LiveClarity.Major(); // "I'm in": the viewer must see where they landed
            if (fx)
            {
                fx.Flash(home + Vector3.up, 1f, Cyan, 0.15f);
                fx.Ring(home, 1.5f, Cyan, 0.4f);
            }
        }

        /// <summary>A spot in the band away from everyone's (a newcomer mid-round; the next inscriptions lay the grid again).</summary>
        Vector3 FreeSpot()
        {
            Vector3 best = LiveArena.Center;
            float bestSqr = -1f;
            // During the inscriptions the menus cover the band's upper part: a newcomer lands where they can see themselves.
            bool lineup = Phase == LivePhase.Inscriptions;
            for (int tries = 0; tries < 12; tries++)
            {
                Vector3 p = lineup ? LiveArena.RandomPoint(0.8f, LiveArena.LineupShare) : LiveArena.RandomPoint(0.8f);
                float min = float.MaxValue;
                foreach (var c in Candidate.All)
                    if (c) min = Mathf.Min(min, (c.Home - p).sqrMagnitude);
                if (min > bestSqr)
                {
                    bestSqr = min;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>
        /// A comment lights the viewer's candidate up (name, message): that is how they find themselves. A family word
        /// ("pompe", "éclair"...) switches their weapon, and the bubble says which. During the fight it also keeps the
        /// candidate alive (version 6): K.O., it gets back up (once every 15 s; when the whole chat is down, at once);
        /// standing, it heals a quarter of its health (once every 10 s).
        /// </summary>
        void OnCommented(LiveViewer viewer, string text)
        {
            // The message that signed the viewer up names their weapon anywhere in it ("je prends la pompe"); later
            // ones change it when they start with it or are short ("pompe", "go machette") (version 8, ModeLive.md 20).
            bool signingUp = viewer == joinedViewer && Time.frameCount == joinedFrame;
            string family = signingUp || !viewer.playing ? Candidate.FindFamily(text) : Candidate.AskedFamily(text);
            var c = Candidate.Of(viewer);
            if (!c)
            {
                // Waiting for a spot: the choice waits in the profile, the candidate will be born with it.
                if (family != null && viewer.playing) LiveProfiles.Get(viewer).weapon = family;
                return;
            }
            if (Fighting && c.ChatAction(AllDown) == Candidate.ChatEffect.Healed) RoundChatHeals++;
            if (family == null)
            {
                c.Ping(text);
                return;
            }
            var change = c.ChooseWeapon(family);
            string title = Candidate.FamilyTitle(family);
            c.Ping(change == Candidate.WeaponChange.Later ? $"{title} dans {Mathf.CeilToInt(c.WeaponSwitchIn)} s" : $"{title} !");
            WeaponChosen?.Invoke(c, change);
        }

        /// <summary>A viewer named a weapon: their candidate took it now, waits for it, or already had it (LiveRivalry reads it).</summary>
        public event Action<Candidate, Candidate.WeaponChange> WeaponChosen;
        /// <summary>The viewer whose comment just made them join, and that frame: that first message names the weapon.</summary>
        LiveViewer joinedViewer;
        int joinedFrame = -1;

        void OnFell(Candidate c)
        {
            if (!c) return;
            if (Fighting)
            {
                lastFallen = c;
                RoundFalls++;
            }
            if (Time.time < nextFallLine || c.Viewer == null) return;
            nextFallLine = Time.time + 6f;
            Say(PatronLines.Pick(PatronLines.Fall, c.Viewer.name));
        }

        /// <summary>A viewer wrote and their candidate is back up: counted, and now and then the Patron grumbles.</summary>
        void OnChatRevived(Candidate c)
        {
            if (!c) return;
            RoundChatRevives++;
            if (Time.time < nextFallLine || c.Viewer == null) return;
            nextFallLine = Time.time + 6f;
            Say(PatronLines.Pick(PatronLines.Comeback, c.Viewer.name));
        }

        /// <summary>The candidate a hit came from (its weapon, projectile, blade, fire...), or null for anything else.</summary>
        static Candidate CandidateOf(GameObject attacker) => attacker ? attacker.GetComponentInParent<Candidate>(true) : null;

        /// <summary>
        /// Every hit on every enemy comes here, so the cheap tests come first. Only the candidates' OWN weapons count for
        /// the measures (the enemies' health, the Patron's calibration), each hit divided by the candidate's boosts (Rage,
        /// Giant, Frenzy, the likes): a gift or a like storm must never make the next enemies or the next Patron tougher
        /// (spec 14.2). A lent weapon (a gift) and the team spectacles are left out; the lent weapon's hits on the Patron
        /// still count for its candidate's recap and the MVP tie-break.
        /// </summary>
        void OnDamagedBy(Enemy e, float amount, GameObject attacker)
        {
            if (amount <= 0f) return;
            bool onPatron = ReferenceEquals(e, Patron);
            // The forecast counts everything he really loses (the candidates, their lent weapons, the spectacles).
            if (onPatron && Phase == LivePhase.Patron) patronHitBucket += amount;
            if (!attacker) return;
            if (!attacker.TryGetComponent(out Candidate c))
            {
                if (!onPatron) return;
                c = CandidateOf(attacker);
                if (!c) return;
                c.RoundPatronDamage += amount;
                c.LivePatronDamage += amount;
                return;
            }
            float boost = Mathf.Max(1f, c.BoostMultiplier);
            if (onPatron)
            {
                c.RoundPatronDamage += amount;
                c.LivePatronDamage += amount;
                if (Phase == LivePhase.Patron)
                {
                    // Before his armor: the next Patron's first health guess learns what the chat really deals, not what
                    // got through this one's armor (that shrank the guess round after round until a boosted chat killed
                    // him during his measure).
                    float bare = amount / Mathf.Max(0.01f, e.DamageTakenMult);
                    patronDamage += bare / boost;
                    patronRawDamage += bare;
                    if (!patronCalibrated && calibrateStart >= 0f && phaseTime >= calibrateStart)
                    {
                        calibrateRaw += bare / boost;
                        calibrateBoosted += bare;
                    }
                }
                return;
            }
            if (Fighting) dmgBucket += amount / boost;
        }

        /// <summary>
        /// The kill goes to the candidate whose weapon made it (Combat.KilledBy): XP and a kill on the board. A kill made
        /// by something that is not a candidate (a team spectacle) is nobody's; an unknown one goes to the closest
        /// candidate standing. Everyone else gets 10 % of the XP: the chat levels up together.
        /// </summary>
        void OnKilledBy(Enemy e, GameObject attacker)
        {
            if (!Fighting || !e) return;
            float xp = Mathf.Max(0.5f, e.XP) * killXp;
            Candidate killer = ReferenceEquals(attacker, null) ? Closest(e.transform.position, creditRadius) : CandidateOf(attacker);
            if (killer)
            {
                killer.RoundKills++;
                killer.LiveKills++;
                killer.AddXP(xp);
                if (!Leader || killer.RoundKills > Leader.RoundKills) Leader = killer;
            }
            float share = xp * 0.1f;
            foreach (var c in Candidate.All)
                if (c && c != killer) c.AddXP(share);
        }

        static Candidate Closest(Vector3 p, float radius)
        {
            Candidate best = null;
            float bestSqr = radius * radius;
            foreach (var c in Candidate.All)
            {
                if (!c || c.Down) continue;
                Vector3 d = c.Position - p;
                float sqr = d.x * d.x + d.z * d.z;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = c;
                }
            }
            return best;
        }

        // ---------- The waiting line ----------

        /// <summary>0 = under contract, 1 = gave coins this live, 2 = everyone else.</summary>
        static int QueuePriority(LiveViewer v) => LiveProfiles.UnderContract(v) ? 0 : v.coinsThisLive > 0 ? 1 : 2;

        /// <summary>Into the line by priority (under contract, then givers, then the rest), in arrival order within each.</summary>
        void Enqueue(LiveViewer viewer)
        {
            if (viewer == null || waiting.Contains(viewer)) return;
            int priority = QueuePriority(viewer);
            int at = waiting.Count;
            for (int i = 0; i < waiting.Count; i++)
                if (QueuePriority(waiting[i]) > priority)
                {
                    at = i;
                    break;
                }
            waiting.Insert(at, viewer);
        }

        /// <summary>A gift while waiting: straight to the front of the line.</summary>
        void OnGifted(LiveGift gift)
        {
            if (gift == null || gift.viewer == null) return;
            int i = waiting.IndexOf(gift.viewer);
            if (i <= 0) return;
            waiting.RemoveAt(i);
            waiting.Insert(0, gift.viewer);
        }

        /// <summary>
        /// The line only moves when someone leaves: at the inscriptions, candidates whose viewer has been silent for
        /// <see cref="idleSeconds"/> give their spot to the ones waiting (never to someone of a lower priority, never the
        /// crowned one). Their next comment brings them back.
        /// </summary>
        /// <summary>Time.unscaledTime the round just played opened its inscriptions (-1 = no round played yet).</summary>
        float roundOpenedAt = -1f;

        /// <summary>
        /// TikTok sends no "left the live": a candidate whose viewer did nothing at all (comment, like, gift, opening the
        /// live) since the round just played opened is taken off, room or not. The keyboard simulator's viewers stay.
        /// Their next comment brings them back (any message: they played once).
        /// </summary>
        void RetireSilent()
        {
            if (!retireSilentAfterRound || roundOpenedAt < 0f) return;
            retireScratch.Clear();
            foreach (var c in Candidate.All)
                if (c && c.Viewer != null && c.Viewer.platform != "sim" && c.Viewer.lastSeen < roundOpenedAt)
                    retireScratch.Add(c);
            foreach (var c in retireScratch)
            {
                Debug.Log($"[SURVIS] {c.Viewer.name} n'a rien fait de la manche : son perso quitte le plateau.");
                c.Viewer.playing = false;
                c.Retire();
            }
            retireScratch.Clear();
        }

        readonly List<Candidate> retireScratch = new();

        /// <summary>
        /// Same rule for the waiting line: a viewer who did nothing since the round just played opened has most likely
        /// left the live. Without this, after hours of a busy live the line fills with ghosts who get a spot (and push out
        /// quiet real players in MakeRoom) for a whole round each. Their next comment puts them back in line.
        /// </summary>
        void PruneWaiting()
        {
            if (!retireSilentAfterRound || roundOpenedAt < 0f) return;
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                var v = waiting[i];
                if (v == null) { waiting.RemoveAt(i); continue; }
                if (v.platform == "sim" || v.lastSeen >= roundOpenedAt) continue;
                v.playing = false;
                waiting.RemoveAt(i);
            }
        }

        void MakeRoom()
        {
            int free = Mathf.Max(0, maxCandidates - Total);
            float now = Time.unscaledTime;
            // Spot j freed here goes to waiting[free + j]: never retire someone for a viewer of a lower priority.
            for (int next = free; next < waiting.Count; next++)
            {
                Candidate idle = null;
                int idlePriority = -1;
                foreach (var c in Candidate.All)
                {
                    if (!c || c.Viewer == null || c == Crowned || now - c.Viewer.lastSeen < idleSeconds) continue;
                    int p = QueuePriority(c.Viewer);
                    if (!idle || p > idlePriority || (p == idlePriority && c.Viewer.lastSeen < idle.Viewer.lastSeen))
                    {
                        idle = c;
                        idlePriority = p;
                    }
                }
                if (!idle || idlePriority < QueuePriority(waiting[next])) break;
                idle.Viewer.playing = false; // LiveEvents makes them join again on their next comment or gift
                idle.Retire();
            }
        }

        // ---------- The Patron's ground ring ----------

        Transform patronRing;
        Renderer patronRingRenderer;
        MaterialPropertyBlock patronRingBlock;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        /// <summary>A big gold ring under the Patron: he is found at a glance, without a floating name over the HUD.</summary>
        void LateUpdate()
        {
            bool on = Phase == LivePhase.Patron && PatronAlive;
            if (on && !patronRing) BuildPatronRing();
            if (!patronRing) return;
            patronRing.gameObject.SetActive(on);
            if (!on) return;
            Vector3 p = Patron.transform.position;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
            patronRing.position = new Vector3(p.x, 0.07f, p.z);
            patronRing.localScale = Vector3.one * (Patron.Radius * 2.6f + 0.3f * pulse);
            patronRingBlock.SetColor(BaseColor, new Color(2.4f, 1.8f, 0.5f, 1f) * (0.8f + 0.4f * pulse));
            patronRingRenderer.SetPropertyBlock(patronRingBlock);
        }

        void BuildPatronRing()
        {
            var fx = GameFX.Instance;
            if (!fx || !fx.ringMaterial) return;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quad.GetComponent<Collider>());
            quad.name = "Patron Ring";
            patronRing = quad.transform;
            patronRing.rotation = Quaternion.Euler(90f, 0f, 0f);
            patronRingRenderer = quad.GetComponent<Renderer>();
            patronRingRenderer.sharedMaterial = fx.ringMaterial;
            patronRingRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            patronRingBlock = new MaterialPropertyBlock();
        }

        // ---------- Helpers ----------

        void Schedule(float delay, Action act) => scheduled.Add((Time.time + delay, act));

        void RunScheduled()
        {
            if (scheduled.Count == 0) return;
            float now = Time.time;
            // What the show schedules is the Patron's side (landings, drone blasts, strafes, drops): danger, drawn in
            // full whatever the crowd (LiveClarity).
            using var danger = LiveClarity.Major();
            for (int i = scheduled.Count - 1; i >= 0; i--)
            {
                if (i >= scheduled.Count || scheduled[i].at > now) continue;
                var act = scheduled[i].act;
                scheduled.RemoveAt(i);
                act();
            }
        }

        /// <summary>A big banner (title, color, subtitle, seconds): LiveGifts uses it too.</summary>
        public void Announce(string title, Color color, string subtitle, float seconds) => Announced?.Invoke(title, color, subtitle, seconds);

        /// <summary>The Patron says a line on his screens (LiveGifts thanks the givers with it).</summary>
        public void Say(string line) => Said?.Invoke(line);
    }
}
