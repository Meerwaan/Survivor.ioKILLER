using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survivor
{
    /// <summary>Timed boosts on a candidate (Candidate.Buff).</summary>
    public enum LiveBuff
    {
        /// <summary>Fires much faster.</summary>
        Frenzy,
        /// <summary>Hits much harder (team boosts give it to everyone).</summary>
        Rage,
        /// <summary>Twice the size, a lot more damage and health: "abusé", impossible to miss.</summary>
        Giant,
        /// <summary>Takes no damage (a gold bubble).</summary>
        Shield,
        /// <summary>Wears the crown: last round's MVP.</summary>
        Crown,
    }

    /// <summary>
    /// A viewer's candidate in the live mode (Docs/ModeLive.md, section 14.1): an AI survivor carrying ONE of the game's
    /// weapons (revolver, pompe, machette, tesla). It keeps its spot in the arena (a grid over the band), backs away from
    /// what comes too close (at its family's distance; the machete keeps its enemy on its blades instead), steps out of
    /// the Patron's red circles when it notices them, and the kills level its weapon up (LiveRound gives the XP): weapon
    /// levels, the evolution, then "overcharge" damage. The power reads at a glance: the candidate grows a little per tier
    /// and wears an aura in the tier color. Gifts add levels, buffs and a lent area weapon; the viewer's own likes speed up
    /// and harden its fire (<see cref="LikeBoost"/>). Enemies chase and hurt it through <see cref="EnemyTargets"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Candidate : MonoBehaviour, IEnemyTarget
    {
        public static readonly List<Candidate> All = new(64);

        /// <summary>Fired when a candidate falls (the Patron gloats).</summary>
        public static event Action<Candidate> Fell;

        /// <summary>A candidate reached a higher power tier (1-5): its aura changed color. Fired after the pop.</summary>
        public static event Action<Candidate, int> TierUp;

        /// <summary>A K.O. candidate got back up because its viewer wrote in the chat (version 6).</summary>
        public static event Action<Candidate> ChatRevived;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            Fell = null;
            TierUp = null;
            ChatRevived = null;
            visualTemplate = null;
            weaponTemplates.Clear();
            nextLevelSound = nextTierSound = 0f;
        }

        const float PersonalSpace = 1.35f, Accel = 30f, Invulnerability = 0.35f;
        const float RegenDelay = 3f, RegenPerSecond = 2f;
        /// <summary>
        /// How close an enemy may come before the candidate backs away, per family (revolver, pompe, machette, tesla).
        /// The old 3.2 m for everyone pushed the whole crowd into the middle; the shooters now hold their spot longer,
        /// the shotgun wants them close, and the machete keeps them right on its blades (see FixedUpdate).
        /// </summary>
        static readonly float[] FamilyFlee = { 1.9f, 1.5f, 0f, 2.1f };
        /// <summary>From the Patron, the shooters keep this far past his body (the machete keeps him on its blades instead).</summary>
        const float PatronFlee = 2.6f;
        /// <summary>Pull back to its spot (per meter away), at most this strong: the crowd stays spread over the band.</summary>
        const float HomePull = 0.7f, HomePullMax = 1.4f, Wander = 0.7f;

        // Tap-to-boost: the likes the viewer sent in the last seconds (a leaky bucket, LikeMemory seconds of memory)
        // give a rate; LikesForMax likes per second or more = LikeBoostMax. The boost eases toward it. Version 6: 9 likes a
        // second (was 12) for the full x2, so an ordinary tapper (4-6 a second) already gets x1.6-1.8: tapping is what wins.
        const float LikeMemory = 2.5f, LikesForMax = 9f, LikeCurve = 0.7f, LikeRise = 1.5f, LikeFall = 0.35f;
        /// <summary>Share of the like boost that goes to the fire rate (the rest to the damage): x2 = fire x1.52, damage x1.32.</summary>
        const float LikeFireShare = 0.6f;
        static readonly Color LikePink = new(1.0f, 0.5f, 0.71f);
        /// <summary>The bubble a fallen candidate shows for a few seconds (its name lights up with it).</summary>
        const string KnockedOut = "K.O.";

        /// <summary>Weapon level cap (levels, evolution and overcharge together).</summary>
        public const int MaxWeaponLevel = 30;
        /// <summary>Extra damage per overcharge level (past the evolution).</summary>
        public const float OverchargeDamage = 0.06f;
        /// <summary>The crowned candidate starts its round with this many more weapon levels.</summary>
        public const int CrownLevels = 2;
        /// <summary>Overcharge levels past the evolution for tiers 4 and 5 (a normal round ends around tier 3, big gifts reach 5).</summary>
        const int Tier4Overcharge = 5, Tier5Overcharge = 10;
        /// <summary>A timed buff never stacks past this many seconds left (gift spam stays a boost, not a permanent state).</summary>
        const float MaxBuffSeconds = 60f;
        /// <summary>A viewer who just joined can still pick a weapon this long, even mid-round: they are inscribing.</summary>
        const float JoinGrace = 2.5f;
        /// <summary>Speed (m/s) a giant shoves what it touches with.</summary>
        const float GiantPush = 4f;

        public LiveViewer Viewer { get; private set; }
        public PlayerStats Stats { get; private set; }
        /// <summary>This round's level from the kills' XP (1 at every round start). Each level is one weapon level.</summary>
        public int Level { get; private set; } = 1;
        public float XP { get; private set; }
        /// <summary>
        /// XP to the next level. With one weapon every level shows (tier, aura), so the curve is a bit slower than the
        /// old 3-weapon one: an average candidate ends the round evolved (tier 3), the round's best tier 4.
        /// </summary>
        public float XPRequired => 3f + 3f * (Level - 1);
        public float Health { get; private set; }
        public float MaxHealth => Stats ? Stats.maxHealth : 100f;
        public float HealthFraction => MaxHealth > 0f ? Mathf.Clamp01(Health / MaxHealth) : 0f;
        public bool Down { get; private set; }
        /// <summary>Kills credited this round (MVP).</summary>
        public int RoundKills { get; set; }
        /// <summary>Spot it keeps in the arena (LiveArena.HomeSpot).</summary>
        public Vector3 Home { get; set; }

        /// <summary>
        /// "Look, that's me": the viewer just joined or wrote in the chat. Until then the HUD shows the name, the message
        /// and the health above the candidate, and its ground ring glows. Nobody else gets a name: the screen stays readable.
        /// </summary>
        public float SpotlightUntil { get; private set; }
        public bool Spotlit => Time.time < SpotlightUntil;
        /// <summary>The viewer's last message, shown in a bubble while spotlit.</summary>
        public string Bubble { get; private set; } = "";

        // ---------- Live API (contract shared by LiveRound, LiveGifts, LiveHUD: keep these names) ----------

        /// <summary>The candidate's ONE weapon family, the one it holds right now: "revolver", "pompe", "machette", "tesla".</summary>
        public string WeaponFamily { get; private set; } = "revolver";
        /// <summary>Families a viewer can pick by typing the word in the chat.</summary>
        public static readonly string[] Families = { "revolver", "pompe", "machette", "tesla" };

        /// <summary>What <see cref="ChooseWeapon"/> did: nothing (already held), the weapon changed, or it changes when the wait is over.</summary>
        public enum WeaponChange { Same, Now, Later }

        /// <summary>
        /// Seconds between two weapon changes during the fight (version 8): typing the four words in a row does not make
        /// the candidate flicker through them. Outside the fight a change is always at once.
        /// </summary>
        public const float WeaponSwitchCooldown = 8f;
        /// <summary>The weapon changed during this round's fight: the families' balance leaves this candidate out.</summary>
        public bool SwitchedThisRound { get; private set; }
        /// <summary>Seconds before a weapon asked for during the fight arrives (0 = nothing waits).</summary>
        public float WeaponSwitchIn => switchPending ? Mathf.Max(0f, nextSwitchAt - Time.time) : 0f;

        /// <summary>
        /// The viewer typed a family name (version 8, Docs/ModeLive.md 20): the weapon changes AT ONCE, during the fight
        /// too, at the candidate's current level (BuildWeapon levels the new one to where it stands). During the fight,
        /// once every <see cref="WeaponSwitchCooldown"/> seconds: a word typed in the wait is kept and the weapon changes
        /// when it is over. The choice is kept in their profile. <see cref="ChosenFamily"/> tells what comes next.
        /// </summary>
        public WeaponChange ChooseWeapon(string family)
        {
            if (Array.IndexOf(Families, family) < 0) return WeaponChange.Same;
            var profile = Viewer != null ? LiveProfiles.Get(Viewer) : null;
            if (profile != null) profile.weapon = family;
            ChosenFamily = family;
            if (family == WeaponFamily)
            {
                switchPending = false;
                return WeaponChange.Same;
            }
            var round = LiveRound.Instance;
            bool fight = round && round.Fighting && Time.time - createdAt >= JoinGrace;
            if (fight && Time.time < nextSwitchAt)
            {
                switchPending = true;
                return WeaponChange.Later;
            }
            SwitchWeapon(fight);
            return WeaponChange.Now;
        }

        /// <summary>Takes <see cref="ChosenFamily"/> now, at the same level; during the fight it shows (a ring in the viewer's color) and starts the wait.</summary>
        void SwitchWeapon(bool fight)
        {
            switchPending = false;
            WeaponFamily = ChosenFamily;
            BuildWeapon();
            ApplyStats();
            shownTier = WeaponTier;
            if (!fight) return;
            SwitchedThisRound = true;
            nextSwitchAt = Time.time + WeaponSwitchCooldown;
            var fx = GameFX.Instance;
            if (fx && !Down && Viewer != null) fx.Ring(Position, 1.6f * bodyScale, Viewer.color * 1.6f, 0.35f);
        }

        /// <summary>
        /// The main weapon's level counting the evolution as one more and every overcharge level (1 = fresh, capped at
        /// <see cref="MaxWeaponLevel"/>). What the HUD shows as the weapon's power.
        /// </summary>
        public int WeaponLevel => Mathf.Min(MaxWeaponLevel, (weapon ? weapon.Level + (weapon.Evolved ? 1 : 0) : 1) + Overcharge);

        /// <summary>
        /// Visual power tier 0-5 (aura color, size, shot size), from <see cref="WeaponLevel"/>: 0 = levels 1-2,
        /// 1 = 3-4, 2 = maxed, 3 = evolved, 4 = evolved + 5 overcharge, 5 = evolved + 10 (gold, the big gifts).
        /// </summary>
        public int WeaponTier
        {
            get
            {
                int max = weapon ? weapon.MaxLevel : 5;
                int level = WeaponLevel;
                int evolved = max + 1;
                if (level >= evolved + Tier5Overcharge) return 5;
                if (level >= evolved + Tier4Overcharge) return 4;
                if (level >= evolved) return 3;
                if (level >= max) return 2;
                return level >= 3 ? 1 : 0;
            }
        }

        /// <summary>Weapon levels bought by gifts: kept the whole live, applied again at every round start.</summary>
        public int SponsorLevels { get; private set; }

        /// <summary>Gift: levels kept the whole live, applied right now too.</summary>
        public void AddSponsorLevels(int levels)
        {
            if (levels <= 0) return;
            SponsorLevels = Mathf.Min(MaxWeaponLevel - 1, SponsorLevels + levels);
            for (int i = 0; i < levels && PowerUp(); i++) { }
            PowerChanged();
        }

        /// <summary>Levels for this round only (a share of the live, the fan club join): applied now, gone next round.</summary>
        public void AddRoundLevels(int levels)
        {
            if (levels <= 0) return;
            roundLevels += levels;
            for (int i = 0; i < levels && PowerUp(); i++) { }
            PowerChanged();
        }

        /// <summary>Starting levels from the viewer's contract (LiveProfiles.StartingLevels), set at creation and every round start.</summary>
        public int ContractLevels { get; set; }

        /// <summary>
        /// A timed boost (gifts, likes, the crown). Strength scales the effect (1 = the default effect: Frenzy fires x2,
        /// Rage hits x2, Giant hits x3 with x2 size and health). Giving it again extends it (up to 60 s left) and keeps the
        /// stronger strength. Outside the fight (inscriptions, COUPEZ) it is held and starts with the show; the crown
        /// starts at once.
        /// </summary>
        public void Buff(LiveBuff buff, float seconds, float strength = 1f)
        {
            int i = (int)buff;
            if (i < 0 || i >= BuffCount || seconds <= 0f) return;
            strength = Mathf.Clamp(strength, 0.1f, 4f);
            var round = LiveRound.Instance;
            if (buff != LiveBuff.Crown && round && !round.Fighting)
            {
                buffs[i].heldSeconds = Mathf.Min(MaxBuffSeconds, buffs[i].heldSeconds + seconds);
                buffs[i].heldStrength = Mathf.Max(buffs[i].heldStrength, strength);
                anyHeld = true;
                return;
            }
            StartBuff(i, seconds, strength);
        }

        public bool HasBuff(LiveBuff buff) => (int)buff >= 0 && (int)buff < BuffCount && buffs[(int)buff].until > Time.time;
        public float BuffLeft(LiveBuff buff) => HasBuff(buff) ? buffs[(int)buff].until - Time.time : 0f;

        /// <summary>
        /// A gift lends an area weapon (MolotovWeapon, GrenadeWeapon, FlamethrowerWeapon, SawWeapon) for a while, maxed
        /// and evolved: one spectacle at a time, a new one replaces the old. Outside the fight it waits for the show.
        /// </summary>
        public void GiveSpecialWeapon(Type weaponType, float seconds)
        {
            if (weaponType == null || seconds <= 0f || !typeof(Weapon).IsAssignableFrom(weaponType) || weaponType.IsAbstract) return;
            if (weaponType == typeof(GasWeapon)) return; // its cloud is a child visual of the player: not portable
            var round = LiveRound.Instance;
            if (round && !round.Fighting)
            {
                heldSpecialSeconds = heldSpecial == weaponType ? Mathf.Max(heldSpecialSeconds, seconds) : seconds;
                heldSpecial = weaponType; // a newer gift replaces the one waiting
                anyHeld = true;
                return;
            }
            StartSpecial(weaponType, seconds);
        }

        /// <summary>The star of the night (a 1000+ coin gift): gold look for the whole live.</summary>
        public bool Star
        {
            get => star;
            set
            {
                if (star == value) return;
                star = value;
                ApplyStarTint();
            }
        }

        /// <summary>Kills this live (all rounds).</summary>
        public int LiveKills { get; set; }
        /// <summary>Damage dealt to the Patron this round / this live.</summary>
        public float RoundPatronDamage { get; set; }
        public float LivePatronDamage { get; set; }
        /// <summary>Rounds won as MVP in this live.</summary>
        public int Crowns { get; set; }

        // ---------- Live API: extras ----------

        /// <summary>The family the viewer picked: what the candidate holds from the next round (same as WeaponFamily when nothing waits).</summary>
        public string ChosenFamily { get; private set; } = "revolver";
        /// <summary>Overcharge levels past the evolution (each one +6 % damage).</summary>
        public int Overcharge { get; private set; }
        /// <summary>The main weapon reached its evolution ("ARME ULTIME").</summary>
        public bool WeaponEvolved => weapon && weapon.Evolved;
        /// <summary>Weapon levels still needed to evolve (0 once evolved): "arme ultime tout de suite" = AddSponsorLevels(LevelsToEvolve).</summary>
        public int LevelsToEvolve => weapon ? (weapon.Evolved ? 0 : weapon.MaxLevel - weapon.Level + 1) : 0;
        /// <summary>The on-screen name of the held family ("POMPE").</summary>
        public string WeaponTitle => FamilyTitle(WeaponFamily);
        /// <summary>The game's own name of the held weapon ("Revolver", or its evolution's name).</summary>
        public string WeaponName => weapon ? weapon.CurrentName : WeaponTitle;
        /// <summary>The lent area weapon right now (null = none) and its seconds left.</summary>
        public Type SpecialWeapon => specialGo ? specialType : null;
        public float SpecialLeft => specialGo ? Mathf.Max(0f, specialUntil - Time.time) : 0f;
        /// <summary>Strength of an active buff (0 when off); seconds of a buff waiting for the show.</summary>
        public float BuffStrength(LiveBuff buff) => HasBuff(buff) ? buffs[(int)buff].strength : 0f;
        public float HeldBuff(LiveBuff buff) => (int)buff >= 0 && (int)buff < BuffCount ? buffs[(int)buff].heldSeconds : 0f;
        /// <summary>Ends a buff now (LiveRound takes the crown back).</summary>
        public void ClearBuff(LiveBuff buff)
        {
            int i = (int)buff;
            if (i < 0 || i >= BuffCount) return;
            buffs[i].until = 0f;
            buffs[i].heldSeconds = 0f;
            RefreshBuffs();
        }

        /// <summary>Damage multiplier from the buffs right now (Rage, Giant): the Patron's calibration divides it out.</summary>
        public float BuffDamageMult =>
            (HasBuff(LiveBuff.Rage) ? 1f + buffs[(int)LiveBuff.Rage].strength : 1f) *
            (HasBuff(LiveBuff.Giant) ? 1f + 2f * buffs[(int)LiveBuff.Giant].strength : 1f);
        /// <summary>Fire rate multiplier from Frenzy (x2 at strength 1).</summary>
        public float FireRateMult => HasBuff(LiveBuff.Frenzy) ? 1f + buffs[(int)LiveBuff.Frenzy].strength : 1f;
        /// <summary>
        /// Everything the boosts add to the damage per second (damage x fire rate): the buffs (gifts, the audimat, the
        /// crown) and the viewer's likes. The Patron's calibration and the enemies' health divide it out.
        /// </summary>
        public float BoostMultiplier => BuffDamageMult * FireRateMult * Mathf.Max(1f, LikeBoost);

        // ---------- Tap-to-boost (likes during the round) — contract shared with LiveHUD: keep these names ----------
        /// <summary>
        /// Personal multiplier from the viewer's own likes during the fight: 1 = nobody tapping, up to
        /// <see cref="LikeBoostMax"/> for a viewer tapping hard. It decays a few seconds after they stop.
        /// Applied to the fire rate and the damage (<see cref="ApplyStats"/>); fed by <see cref="AddLikes"/>.
        /// </summary>
        public float LikeBoost { get; set; } = 1f;
        /// <summary>The boost's ceiling (what <see cref="LikeHeat"/> = 1 means).</summary>
        public const float LikeBoostMax = 2f;
        /// <summary>0-1: how hard the viewer is tapping right now (0 = not at all). The HUD shows it next to the candidate.</summary>
        public float LikeHeat => Mathf.Clamp01((LikeBoost - 1f) / (LikeBoostMax - 1f));

        /// <summary>
        /// The viewer tapped <paramref name="count"/> likes (LiveGifts, from the platform's batched like events). About
        /// 9 likes a second (a fast tapper does 10-15) gives the full x2 within 2-3 s; 3 a second about x1.46. It eases back
        /// to x1 over a few seconds once they stop.
        /// </summary>
        public void AddLikes(int count)
        {
            if (count <= 0) return;
            likeBucket = Mathf.Min(likeBucket + count, LikesForMax * LikeMemory * 1.5f);
        }

        /// <summary>The like boost eases toward what the recent tap rate asks; the stats follow when it moved.</summary>
        void UpdateLikes(float dt)
        {
            if (likeBucket > 0f)
            {
                likeBucket *= Mathf.Exp(-dt / LikeMemory);
                if (likeBucket < 0.05f) likeBucket = 0f;
            }
            float rate = likeBucket / LikeMemory;
            float target = 1f + (LikeBoostMax - 1f) * Mathf.Pow(Mathf.Clamp01(rate / LikesForMax), LikeCurve);
            float boost = Mathf.Clamp(LikeBoost, 1f, LikeBoostMax);
            LikeBoost = Mathf.MoveTowards(boost, target, (target > boost ? LikeRise : LikeFall) * dt);
            if (Mathf.Abs(LikeBoost - appliedLike) > 0.02f || (LikeBoost <= 1f && appliedLike > 1f)) ApplyStats();

            // A subtle cue: once they really tap, the candidate "heats up" (one small pink pop), the HUD says x1.6.
            bool hot = LikeHeat >= 0.6f;
            if (hot && !likeHot && !Down && GameFX.Instance) GameFX.Instance.Ring(Position, 1.3f * bodyScale, LikePink * 1.6f, 0.3f);
            likeHot = hot ? true : LikeHeat > 0.4f && likeHot;
        }

        // ---------- The chat keeps its candidate alive (version 6) — contract shared with LiveRound / LiveHUD ----------

        /// <summary>A K.O. candidate whose viewer writes during the fight gets back up with this share of its health...</summary>
        public const float ChatReviveHealth = 0.5f;
        /// <summary>... at most once every this many seconds (a comment during the wait brings it back when the wait is over).</summary>
        public const float ChatReviveCooldown = 15f;
        /// <summary>A standing candidate whose viewer writes during the fight gets this share of its health back...</summary>
        public const float ChatHealShare = 0.25f;
        /// <summary>... at most once every this many seconds.</summary>
        public const float ChatHealCooldown = 10f;

        /// <summary>What a comment during the fight did (<see cref="ChatAction"/>).</summary>
        public enum ChatEffect { None, Healed, Revived, Pending }

        /// <summary>Time.time of its last fall (the HUD names the latest K.O. first).</summary>
        public float DownSince { get; private set; }
        /// <summary>The viewer wrote while K.O. before its comeback was ready: back up in <see cref="ChatReviveIn"/> seconds.</summary>
        public bool ChatRevivePending { get; private set; }
        /// <summary>Seconds before a comment can bring it back (0 = writing now brings it back at once).</summary>
        public float ChatReviveIn => Mathf.Max(0f, chatReviveReadyAt - Time.time);

        /// <summary>
        /// The viewer wrote in the chat during the fight. K.O.: back up with half its health when its last comeback was
        /// 15 s ago or more, else back up as soon as those 15 s are over (<paramref name="anyway"/>: the whole chat is
        /// down, the last chance skips the wait). Standing: a quarter of its health back, once every 10 s.
        /// </summary>
        public ChatEffect ChatAction(bool anyway)
        {
            float now = Time.time;
            if (Down)
            {
                if (anyway || now >= chatReviveReadyAt)
                {
                    ChatComeback();
                    return ChatEffect.Revived;
                }
                ChatRevivePending = true;
                return ChatEffect.Pending;
            }
            if (now < chatHealReadyAt || HealthFraction >= 0.995f) return ChatEffect.None;
            chatHealReadyAt = now + ChatHealCooldown;
            Heal(MaxHealth * ChatHealShare);
            if (GameFX.Instance) GameFX.Instance.Ring(Position, 1.1f * bodyScale, GameFX.Heal * 1.6f, 0.35f);
            return ChatEffect.Healed;
        }

        /// <summary>Back on its feet thanks to its viewer: half its health, a ring in its color, the next comeback in 15 s.</summary>
        void ChatComeback()
        {
            ChatRevivePending = false;
            chatReviveReadyAt = Time.time + ChatReviveCooldown;
            Revive(ChatReviveHealth);
            var fx = GameFX.Instance;
            using var moment = LiveClarity.Major(); // the viewer's own comeback: drawn in full whatever the crowd
            if (fx && Viewer != null)
            {
                fx.Ring(Position, 2f, Viewer.color * 2f, 0.5f);
                fx.Flash(Position + Vector3.up * 1.2f, 0.9f, GameFX.Heal * 2f, 0.15f);
            }
            ChatRevived?.Invoke(this);
        }

        /// <summary>The viewer is "sous contrat" (refreshed every second): a thin gold ring around their ring.</summary>
        public bool UnderContract { get; private set; }

        /// <summary>The candidate of a viewer (null when they have none: not playing, or waiting for a spot).</summary>
        public static Candidate Of(LiveViewer viewer)
        {
            if (viewer == null) return null;
            for (int i = 0; i < All.Count; i++)
                if (All[i] && All[i].Viewer == viewer) return All[i];
            return null;
        }

        /// <summary>On-screen name of a family ("pompe" -> "POMPE").</summary>
        public static string FamilyTitle(string family)
        {
            int i = Array.IndexOf(Families, family);
            return i >= 0 ? FamilyTitles[i] : "";
        }

        /// <summary>The family with its article, for a sentence ("LE REVOLVER GAGNE", never "LA REVOLVER").</summary>
        public static string FamilyWithArticle(string family)
        {
            int i = Array.IndexOf(Families, family);
            return i >= 0 && i < FamilyArticles.Length ? FamilyArticles[i] : FamilyTitle(family);
        }

        static readonly string[] FamilyArticles = { "LE REVOLVER", "LA POMPE", "LA MACHETTE", "LE TESLA" };

        /// <summary>
        /// The family a chat message asks for, or null: the message is (or starts with) a family word, in any case, with or
        /// without accents, singular or plural ("pompe", "Éclair !", "!machettes", "fusil stp").
        /// </summary>
        public static string ParseFamily(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            // No emoji here: an emoji anywhere in a long sentence ("gg 💥💥 on va le défoncer") must not switch a
            // player's weapon. AskedFamily still takes one in a short message ("💥", "go 🔪") through FindFamily.
            int n = text.Length, i = 0;
            while (i < n && !char.IsLetter(text[i]))
            {
                if (char.IsDigit(text[i])) return null; // "1", "2k8": not a command
                if (text[i] == '@') return null;        // "@tesla_queen bien joué": a name, not a weapon
                if (++i > 3) return null;
            }
            int start = i;
            while (i < n && char.IsLetter(text[i])) i++;
            int length = i - start;
            if (length < 3 || length > 12) return null;
            var chars = new char[length];
            for (int k = 0; k < length; k++) chars[k] = Fold(text[start + k]);
            string word = new string(chars);
            string family = MatchFamily(word);
            if (family == null && word.Length > 4 && word[word.Length - 1] == 's') family = MatchFamily(word.Substring(0, word.Length - 1));
            return family;
        }

        /// <summary>
        /// The family a message names ANYWHERE in it, or null (version 8: how a viewer signs up, "je prends la pompe",
        /// "go machette !", "🔫"). The first family word of the first 12 words wins; a word right after "pas", "plus",
        /// "non" or "sans" does not count ("pas la pompe").
        /// </summary>
        public static string FindFamily(string text) => FindFamily(text, 12);

        /// <summary>
        /// The weapon a viewer already playing asks for: the message starts with a family word, or it is short (4 words at
        /// most) and names one ("je veux la pompe"). A long sentence that only mentions a weapon changes nothing.
        /// </summary>
        public static string AskedFamily(string text)
        {
            string first = ParseFamily(text);
            if (first != null) return first;
            return FindFamily(text, 4) is string f && CountWords(text) <= 4 ? f : null;
        }

        static string FindFamily(string text, int maxWords)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string emoji = EmojiFamily(text);
            if (emoji != null) return emoji;
            int n = Mathf.Min(text.Length, 200), i = 0, words = 0;
            bool negated = false;
            var chars = new char[12];
            while (i < n && words < maxWords)
            {
                while (i < n && !char.IsLetter(text[i])) i++;
                int start = i;
                while (i < n && char.IsLetter(text[i])) i++;
                int length = i - start;
                if (length == 0) break;
                words++;
                if (InMention(text, start))
                {
                    // "duel @glock_92", "gg @tesla_queen": a viewer's name, never a weapon. Skip the whole handle.
                    while (i < n && !char.IsWhiteSpace(text[i])) i++;
                    negated = false;
                    continue;
                }
                // B6 (28/11): the gun names written with digits ("ak47", "ak-47", "m4", "m16", "mp5"): the letters alone
                // are too short to be read below.
                if (length <= 3 && i < n && (char.IsDigit(text[i]) || text[i] == '-') && AlnumFamily(text, start) is string gun)
                {
                    if (!negated) return gun;
                    negated = false;
                    continue;
                }
                if (length > 12) { negated = false; continue; }
                for (int k = 0; k < length; k++) chars[k] = Fold(text[start + k]);
                string word = new string(chars, 0, length);
                if (length <= 2 && (i >= n || !char.IsLetterOrDigit(text[i])) && AlnumFamily(text, start) is string shortGun)
                {
                    // "ak" alone.
                    if (!negated) return shortGun;
                    negated = false;
                    continue;
                }
                if (word == "pas" || word == "plus" || word == "non" || word == "sans")
                {
                    negated = true;
                    continue;
                }
                // "pas la pompe", "pas d'épée", "sans l'éclair", "pas ma pompe": the small words keep the "pas".
                if (length <= 2 || Determiners.Contains(word)) continue;
                string family = length >= 3 ? MatchFamily(word) : null;
                if (family == null && length > 4 && word[length - 1] == 's') family = MatchFamily(word.Substring(0, length - 1));
                if (family != null && !negated) return family;
                negated = false;
            }
            return null;
        }

        /// <summary>
        /// The letters-and-digits word at <paramref name="start"/> ("ak47", "AK-47", "m4") when it is a gun's name: the
        /// revolver (the game's gun). Null otherwise.
        /// </summary>
        static string AlnumFamily(string text, int start)
        {
            int n = Mathf.Min(text.Length, start + 8);
            var sb = new System.Text.StringBuilder(8);
            int j = start;
            for (; j < n; j++)
            {
                char ch = text[j];
                if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
                else if (ch != '-') break;
            }
            if (j < text.Length && char.IsLetterOrDigit(text[j])) return null; // longer than any gun name
            return GunNames.Contains(sb.ToString()) ? "revolver" : null;
        }

        static readonly HashSet<string> GunNames = new() { "ak", "ak47", "ak74", "m4", "m4a1", "m16", "mp5", "ar15", "g36" };

        /// <summary>Words that sit between "pas" and the weapon without lifting the "pas" (folded: no accents, lower case).</summary>
        static readonly HashSet<string> Determiners = new()
        {
            "la", "le", "les", "un", "une", "de", "du", "des", "au", "aux",
            "ma", "ta", "sa", "mon", "ton", "son", "mes", "tes", "ses", "ce", "cet", "cette", "ces",
        };

        /// <summary>True when the word at <paramref name="start"/> belongs to a @handle ("@glock_92", "@_tesla").</summary>
        static bool InMention(string text, int start)
        {
            for (int j = start - 1; j >= 0 && !char.IsWhiteSpace(text[j]); j--)
                if (text[j] == '@') return true;
            return false;
        }

        static int CountWords(string text)
        {
            int words = 0;
            bool inWord = false;
            foreach (char ch in text)
            {
                bool letter = char.IsLetterOrDigit(ch);
                if (letter && !inWord) words++;
                inWord = letter;
            }
            return words;
        }

        /// <summary>🔫 revolver, 🔪 🗡 ⚔ machette, ⚡ tesla, 💥 pompe (TikTok's chat is full of emojis).</summary>
        static string EmojiFamily(string text)
        {
            if (text.IndexOf("\U0001F52B", StringComparison.Ordinal) >= 0) return "revolver";
            if (text.IndexOf("\U0001F52A", StringComparison.Ordinal) >= 0 || text.IndexOf("\U0001F5E1", StringComparison.Ordinal) >= 0 ||
                text.IndexOf('⚔') >= 0) return "machette";
            if (text.IndexOf('⚡') >= 0) return "tesla";
            if (text.IndexOf("\U0001F4A5", StringComparison.Ordinal) >= 0) return "pompe";
            return null;
        }

        static string MatchFamily(string word)
        {
            for (int i = 0; i < Synonyms.Length; i++)
                if (Synonyms[i].word == word) return Synonyms[i].family;
            return null;
        }

        /// <summary>Lower case without the French accents.</summary>
        static char Fold(char c)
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

        static readonly (string word, string family)[] Synonyms =
        {
            ("revolver", "revolver"), ("flingue", "revolver"), ("pistolet", "revolver"), ("pistol", "revolver"), ("gun", "revolver"),
            ("revo", "revolver"), ("colt", "revolver"), ("glock", "revolver"), ("gunfight", "revolver"),
            // B6 (28/11): the guns the chat names: the revolver (the game's gun); "ak47", "m4"... in AlnumFamily.
            ("sniper", "revolver"), ("kalash", "revolver"), ("kalach", "revolver"), ("kalashnikov", "revolver"),
            ("kalachnikov", "revolver"), ("mitraillette", "revolver"), ("mitrailleuse", "revolver"), ("uzi", "revolver"),
            ("famas", "revolver"), ("carabine", "revolver"), ("deagle", "revolver"),
            ("pompe", "pompe"), ("fusil", "pompe"), ("shotgun", "pompe"), ("calibre", "pompe"),
            // and the explosives: the shotgun (its bursts).
            ("bazooka", "pompe"), ("roquette", "pompe"), ("grenade", "pompe"), ("explosif", "pompe"), ("dynamite", "pompe"),
            ("rpg", "pompe"),
            ("machette", "machette"), ("machete", "machette"), ("lame", "machette"), ("sabre", "machette"),
            ("couteau", "machette"), ("cuteau", "machette"), ("knife", "machette"), ("poignard", "machette"), ("katana", "machette"),
            ("epee", "machette"), ("hache", "machette"), ("machet", "machette"),
            ("tesla", "tesla"), ("eclair", "tesla"), ("foudre", "tesla"), ("elec", "tesla"), ("electrique", "tesla"),
            ("electricite", "tesla"), ("taser", "tesla"), ("zap", "tesla"), ("eclairs", "tesla"),
        };

        /// <summary>Color of a power tier (aura, pop): 1 white, 2 green, 3 blue, 4 purple, 5 gold.</summary>
        public static Color TierColor(int tier) => TierColors[Mathf.Clamp(tier, 0, TierColors.Length - 1)];

        /// <summary>Leaves the arena for good: an idle viewer makes room for one in the queue (LiveRound).</summary>
        public void Retire()
        {
            All.Remove(this);
            EnemyTargets.List.Remove(this);
            RemoveSpecial();
            var fx = GameFX.Instance;
            if (fx)
            {
                fx.Smoke(Position, 0.4f, 3, 0.8f);
                fx.Ring(Position, 1.4f, Viewer != null ? Viewer.color : Color.white, 0.35f);
            }
            Destroy(gameObject);
        }

        // ---------- IEnemyTarget ----------
        public Vector3 Position => rb ? rb.position : transform.position;
        public Vector3 Velocity
        {
            get
            {
                if (!rb || rb.isKinematic) return Vector3.zero;
                Vector3 v = rb.linearVelocity;
                v.y = 0f;
                return v;
            }
        }
        public Vector3 Facing => facing;
        /// <summary>Grows with the body: a giant is hit (and touches) from further away.</summary>
        public float Radius => 0.4f * bodyScale;
        public bool Alive => this && !Down && isActiveAndEnabled;

        // ---------- State ----------

        Rigidbody rb;
        CapsuleCollider body;
        CharacterAnimator anim;
        Transform visual, marker, aura, contractRing, starRing, shield, crown;
        Renderer markerRenderer, auraRenderer, contractRenderer, starRenderer, shieldRenderer;
        Renderer[] bodyRenderers;
        MaterialPropertyBlock markerBlock, tintBlock;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        Vector3 moveVel, facing = Vector3.forward, visualBaseScale = Vector3.one;
        float invulnerableUntil, regenAt, seed, createdAt, nextContractCheck, nextSparkle, nextShieldFx;
        /// <summary>When an enemy last hurt this candidate (the ground ring flashes red, see UpdateMarker).</summary>
        float hurtAt = -10f;
        static readonly Color HurtRed = new(2.2f, 0.25f, 0.2f, 1f);
        /// <summary>Brightest a ground ring may be at rest / spotlit or boosted by likes (the live's bloom threshold is 1).</summary>
        const float RingCalm = 1.0f, RingBright = 1.3f;

        /// <summary><paramref name="c"/> scaled down so its brightest channel is at most <paramref name="max"/>: same hue.</summary>
        static Color KeepHue(Color c, float max)
        {
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (m <= max) return c;
            float k = max / m;
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }
        float baseSpeed, baseHealth, baseDamage, baseCooldown, baseArea;
        float bodyScale = 1f, colliderScale = 1f;
        int shownTier, roundLevels;
        bool star;
        // Likes (tap-to-boost): the bucket of recent likes, the boost the stats were last computed with, the "hot" cue.
        float likeBucket, appliedLike = 1f, nextLikeSpark;
        // The chat's comebacks and heals (version 6): when the next one is allowed.
        float chatReviveReadyAt, chatHealReadyAt;
        bool likeHot;
        // Weapon changes during the fight (version 8): when the next one is allowed, and a word typed in the wait.
        float nextSwitchAt;
        bool switchPending;
        /// <summary>Index of <see cref="WeaponFamily"/> in <see cref="Families"/> (the AI's distances per family).</summary>
        int familyIndex;

        Weapon weapon;

        GameObject specialGo;
        PlayerStats specialStats;
        Type specialType, heldSpecial;
        float specialUntil, heldSpecialSeconds;

        const int BuffCount = 5;
        struct BuffSlot
        {
            public float until, strength, heldSeconds, heldStrength;
        }
        readonly BuffSlot[] buffs = new BuffSlot[BuffCount];
        int activeMask;
        bool anyHeld;

        static readonly Type[] FamilyTypes = { typeof(RevolverWeapon), typeof(ShotgunWeapon), typeof(MacheteWeapon), typeof(TeslaWeapon) };
        static readonly string[] FamilyTitles = { "REVOLVER", "POMPE", "MACHETTE", "TESLA" };

        static readonly Color[] TierColors =
        {
            new(0.6f, 0.6f, 0.6f), new(0.9f, 0.9f, 0.9f), new(0.35f, 1.05f, 0.5f),
            new(0.35f, 0.65f, 1.45f), new(0.95f, 0.45f, 1.45f), new(1.5f, 1.1f, 0.3f),
        };
        /// <summary>Body size per tier: a little bigger at every tier, about 1.25 at the top.</summary>
        static readonly float[] TierScale = { 1f, 1.04f, 1.08f, 1.13f, 1.19f, 1.25f };
        /// <summary>Shot / blade / chain size per tier (Stats.areaMult): the power shows in the shots too.</summary>
        static readonly float[] TierArea = { 1f, 1.06f, 1.12f, 1.2f, 1.28f, 1.38f };
        static readonly Color Gold = new(1.5f, 1.1f, 0.3f);
        /// <summary>Multiplies the palette texture of the outfit: the star of the night is dressed in gold.</summary>
        static readonly Color StarTint = new(1.45f, 1.12f, 0.42f);

        // ---------- Templates, taken from the hidden player by LiveMode ----------

        static GameObject visualTemplate;
        static int layer;
        static readonly List<Weapon> weaponTemplates = new();
        static float nextLevelSound, nextTierSound;

        /// <summary>The player's look and weapons become the templates (before LiveMode hides the player).</summary>
        public static void SetTemplates(PlayerController player)
        {
            visualTemplate = player.visual ? player.visual.gameObject : null;
            layer = player.gameObject.layer;
            weaponTemplates.Clear();
            foreach (var w in player.GetComponents<Weapon>())
                if (!(w is GasWeapon)) weaponTemplates.Add(w); // the gas cloud is a child visual of the player: not portable
        }

        public static Candidate Create(LiveViewer viewer, Vector3 position)
        {
            var go = new GameObject("Candidat " + viewer.name);
            go.SetActive(false); // configured before Awake / OnEnable run
            go.layer = layer;
            go.transform.position = position;

            var rb = go.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.mass = 4f;
            rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1f, 0f);
            col.radius = 0.4f;
            col.height = 2f;

            go.AddComponent<PlayerStats>();
            var c = go.AddComponent<Candidate>();
            c.Viewer = viewer;
            c.Home = position;
            c.WeaponFamily = c.ChosenFamily = DefaultFamily(viewer);
            c.ContractLevels = Mathf.Max(0, LiveProfiles.StartingLevels(viewer));
            if (visualTemplate) c.BuildVisual(go);
            c.BuildMarker(go);
            go.SetActive(true);
            return c;
        }

        /// <summary>The family saved in the profile, else one drawn from the viewer's id (always the same for them).</summary>
        static string DefaultFamily(LiveViewer viewer)
        {
            var profile = LiveProfiles.Peek(viewer);
            if (profile != null && Array.IndexOf(Families, profile.weapon) >= 0) return profile.weapon;
            return Families[LiveEvents.StableHash(viewer.id ?? viewer.name ?? "") % Families.Length];
        }

        // ---------- Looks ----------

        /// <summary>A ring on the ground in the viewer's color: forty look-alike survivors become forty different people.</summary>
        void BuildMarker(GameObject go)
        {
            var fx = GameFX.Instance;
            if (!fx || !fx.ringMaterial) return;
            markerBlock = new MaterialPropertyBlock();
            marker = Decal(go.transform, "Marker", fx.ringMaterial, 0.05f, out markerRenderer);
            marker.localScale = Vector3.one * 1.5f;
            // The power aura glows under the ring (hidden at tier 0); the contract ring hugs it.
            if (fx.fillMaterial) aura = Decal(go.transform, "Aura", fx.fillMaterial, 0.04f, out auraRenderer);
            contractRing = Decal(go.transform, "Contract Ring", fx.ringMaterial, 0.055f, out contractRenderer);
            if (aura) aura.gameObject.SetActive(false);
            contractRing.gameObject.SetActive(false);
        }

        static Transform Decal(Transform parent, string name, Material material, float y, out Renderer renderer)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            // Now, not at the end of the frame: parented under the candidate's rigidbody, the quad's mesh collider was a
            // physics error for that frame ("Concave Mesh Colliders are not supported...", 28/11).
            DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = name;
            var t = quad.transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(0f, y, 0f);
            t.localRotation = Quaternion.Euler(90f, 0f, 0f);
            renderer = quad.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return t;
        }

        void SetColor(Renderer r, Color c)
        {
            if (!r || markerBlock == null) return;
            markerBlock.SetColor(BaseColor, c);
            r.SetPropertyBlock(markerBlock);
        }

        /// <summary>The ground rings, the aura, the bubble, the crown: once per frame, cheap (a few property blocks).</summary>
        void UpdateLook(float dt)
        {
            // Body size: the tier, and the giant's quick swell.
            float target = TierScale[WeaponTier] * (HasBuff(LiveBuff.Giant) ? Mathf.Min(2.5f, 1f + buffs[(int)LiveBuff.Giant].strength) : 1f);
            bodyScale = Mathf.Abs(bodyScale - target) < 0.003f ? target : Mathf.Lerp(bodyScale, target, 1f - Mathf.Exp(-12f * dt));
            if (visual) visual.localScale = visualBaseScale * bodyScale;
            if (body && Mathf.Abs(bodyScale - colliderScale) > 0.02f)
            {
                colliderScale = bodyScale;
                body.radius = 0.4f * bodyScale;
                body.height = 2f * bodyScale;
                body.center = new Vector3(0f, bodyScale, 0f);
            }
            float ground = Mathf.Lerp(1f, bodyScale, 0.7f); // the rings follow the body, a bit less

            float markerScale = UpdateMarker() * ground;

            if (aura)
            {
                int tier = WeaponTier;
                bool on = tier > 0 && !Down;
                if (aura.gameObject.activeSelf != on) aura.gameObject.SetActive(on);
                if (on)
                {
                    // Beauty pass: a soft glow hugging the ring, not a big disc (24 overlapping discs = colored soup).
                    float pulse = tier >= 5 ? 0.85f + 0.15f * Mathf.Sin(Time.time * 4f + seed) : 1f;
                    float strength = tier >= 5 ? 0.34f : 0.2f;
                    SetColor(auraRenderer, TierColor(tier) * (strength * pulse));
                    aura.localScale = Vector3.one * ((1.4f + 0.08f * tier) * ground);
                }
            }

            if (contractRing)
            {
                bool on = UnderContract;
                if (contractRing.gameObject.activeSelf != on) contractRing.gameObject.SetActive(on);
                if (on)
                {
                    // A thin gold line, under the bloom: under contract reads, the viewer's own color stays on top.
                    SetColor(contractRenderer, Gold * (Down ? 0.3f : 0.55f));
                    contractRing.localScale = Vector3.one * (markerScale + 0.35f);
                }
            }

            if (star && !starRing) BuildStarRing();
            if (starRing)
            {
                if (starRing.gameObject.activeSelf != star) starRing.gameObject.SetActive(star);
                if (star)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.5f + seed);
                    SetColor(starRenderer, Gold * ((Down ? 0.35f : 0.75f) + 0.25f * pulse));
                    starRing.localScale = Vector3.one * ((2.5f + 0.2f * pulse) * ground);
                    if (!Down && Time.time >= nextSparkle && GameFX.Instance)
                    {
                        nextSparkle = Time.time + Random.Range(0.5f, 1.1f);
                        GameFX.Instance.Embers(Position + Vector3.up * (0.6f * bodyScale), 0.45f * bodyScale, 2, Gold);
                    }
                }
            }

            bool shielded = HasBuff(LiveBuff.Shield) && !Down;
            if (shielded && !shield) BuildShield();
            if (shield)
            {
                if (shield.gameObject.activeSelf != shielded) shield.gameObject.SetActive(shielded);
                if (shielded)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
                    float left = BuffLeft(LiveBuff.Shield);
                    // Dims as it ends (B8, 28/11: it blinked at 5 Hz for its last 1.5 s; owner's rule: nothing blinks).
                    float fade = left < 1.5f ? Mathf.Lerp(0.35f, 1f, left / 1.5f) : 1f;
                    SetColor(shieldRenderer, new Color(0.42f, 0.31f, 0.07f) * ((0.8f + 0.3f * pulse) * fade));
                    shield.localPosition = new Vector3(0f, bodyScale, 0f);
                    shield.localScale = Vector3.one * (2.2f * bodyScale);
                }
            }

            bool crowned = HasBuff(LiveBuff.Crown);
            if (crowned && !crown) BuildCrown();
            if (crown)
            {
                if (crown.gameObject.activeSelf != crowned) crown.gameObject.SetActive(crowned);
                if (crowned)
                {
                    float bob = Down ? 0f : 0.06f * Mathf.Sin(Time.time * 3f);
                    crown.localPosition = new Vector3(0f, (Down ? 0.9f : 2.35f) * bodyScale + bob, 0f);
                    crown.localScale = Vector3.one * Mathf.Lerp(1f, bodyScale, 0.6f);
                    crown.rotation = Quaternion.Euler(0f, Time.time * 70f, 0f);
                }
            }
        }

        /// <summary>Returns the ring's scale (before the giant's growth).</summary>
        float UpdateMarker()
        {
            if (!markerRenderer) return 1.5f;
            Color c;
            float scale = 1.5f;
            if (Down) c = new Color(0.35f, 0.35f, 0.35f, 0.5f);
            else if (HealthFraction < 0.35f)
            {
                // Low health: a slow swell toward red (never an on/off blink: a dozen of those strobed the arena).
                float swell = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f + seed);
                c = Color.Lerp(Viewer.color * 1.2f, HurtRed, 0.35f + 0.5f * swell);
            }
            else if (Spotlit)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 9f);
                c = Viewer.color * (1.8f + 0.8f * pulse);
                scale = 1.9f + 0.2f * pulse;
            }
            else c = Viewer.color * 1.2f;
            // Tapping likes: the ring beats faster and brighter with the boost, and a few pink embers rise (the HUD
            // shows the "x1.6" by the name: this stays a hint).
            float heat = Down ? 0f : LikeHeat;
            if (heat > 0.05f)
            {
                float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * (6f + 8f * heat) + seed);
                c = Color.Lerp(c, Viewer.color * (1.4f + 1.1f * beat), heat);
                scale += 0.15f * heat * beat;
                if (heat > 0.35f && Time.time >= nextLikeSpark && GameFX.Instance)
                {
                    nextLikeSpark = Time.time + Mathf.Lerp(0.9f, 0.35f, heat);
                    GameFX.Instance.Embers(Position + Vector3.up * (1.9f * bodyScale), 0.25f, 1, LikePink * (1.2f + heat));
                }
            }
            // Under the bloom (Docs/ModeLive.md 17): a pastel ring pushed to x2.6 by the spotlight or the likes turned
            // white-yellow and lost the viewer's color, the one thing that tells two dozen look-alikes apart. The
            // brightness is capped (the hue stays), the spotlight and the likes show in the ring's size and beat.
            if (!Down && HealthFraction >= 0.35f) c = KeepHue(c, Spotlit || heat > 0.05f ? RingBright : RingCalm);
            // Just hit by an enemy: the ring goes red and fades back in 0.35 s. "Who is being attacked" reads on the
            // ring itself, nothing new drawn over the crowd (Docs/ModeLive.md 17).
            float hurt = Down ? 0f : 1f - Mathf.Clamp01((Time.time - hurtAt) / 0.35f);
            if (hurt > 0f) c = Color.Lerp(c, HurtRed, 0.85f * hurt);
            c.a = Down ? 0.5f : 1f;
            SetColor(markerRenderer, c);
            marker.localScale = Vector3.one * (scale * Mathf.Lerp(1f, bodyScale, 0.7f));
            return scale;
        }

        void BuildStarRing()
        {
            var fx = GameFX.Instance;
            if (!fx || !fx.ringMaterial) return;
            starRing = Decal(transform, "Star Ring", fx.ringMaterial, 0.06f, out starRenderer);
        }

        /// <summary>A soft gold bubble over the body (additive sphere): "nothing gets through" at a glance.</summary>
        void BuildShield()
        {
            var fx = GameFX.Instance;
            var material = fx ? (fx.glowMaterial ? fx.glowMaterial : fx.fillMaterial) : null;
            if (!material) return;
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(ball.GetComponent<Collider>());
            ball.name = "Shield";
            shield = ball.transform;
            shield.SetParent(transform, false);
            shieldRenderer = ball.GetComponent<Renderer>();
            shieldRenderer.sharedMaterial = material;
            shieldRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shieldRenderer.receiveShadows = false;
        }

        /// <summary>
        /// A small glowing gold crown floating over the head (a band and five diamond points, built from primitives):
        /// small enough not to hide anyone, bright enough to be found on a phone.
        /// </summary>
        void BuildCrown()
        {
            var fx = GameFX.Instance;
            var material = fx ? (fx.glowMaterial ? fx.glowMaterial : fx.fillMaterial) : null;
            if (!material) return;
            crown = new GameObject("Crown").transform;
            crown.SetParent(transform, false);
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColor, new Color(1.45f, 1.05f, 0.25f));

            var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            CrownPart(band, material, block, Vector3.zero, Quaternion.identity, new Vector3(0.5f, 0.05f, 0.5f));
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f;
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                var point = GameObject.CreatePrimitive(PrimitiveType.Cube);
                CrownPart(point, material, block, dir * 0.21f + Vector3.up * 0.1f,
                    Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, 45f), new Vector3(0.13f, 0.13f, 0.04f));
            }
            var gem = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            CrownPart(gem, material, block, Vector3.up * 0.04f, Quaternion.identity, Vector3.one * 0.12f);
        }

        void CrownPart(GameObject part, Material material, MaterialPropertyBlock block, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            Destroy(part.GetComponent<Collider>());
            part.name = "Crown Part";
            var t = part.transform;
            t.SetParent(crown, false);
            t.localPosition = position;
            t.localRotation = rotation;
            t.localScale = scale;
            var r = part.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.SetPropertyBlock(block);
        }

        /// <summary>The star's outfit: a gold multiply on the model's palette texture (property block, no new material).</summary>
        void ApplyStarTint()
        {
            if (bodyRenderers == null) return;
            if (star)
            {
                tintBlock ??= new MaterialPropertyBlock();
                tintBlock.SetColor(BaseColor, StarTint);
            }
            foreach (var r in bodyRenderers)
                if (r) r.SetPropertyBlock(star ? tintBlock : null);
            if (star && GameFX.Instance && !Down)
            {
                GameFX.Instance.Ring(Position, 2.6f, Gold, 0.5f);
                GameFX.Instance.Sparks(Position + Vector3.up, Gold * 1.3f, 20, 1.2f);
            }
        }

        /// <summary>Things this script owns under the candidate (the rest is the weapons' kit: blades, the lent weapon).</summary>
        bool IsOwn(Transform t) =>
            t == visual || t == marker || t == aura || t == contractRing || t == starRing || t == shield || t == crown;

        /// <summary>The viewer acted (joined, wrote): their candidate lights up and shows the message.</summary>
        public void Ping(string text, float seconds = 4.5f)
        {
            Bubble = string.IsNullOrEmpty(text) ? "" : text.Length > 32 ? text.Substring(0, 31) + "…" : text;
            SpotlightUntil = Time.time + seconds;
            var fx = GameFX.Instance;
            if (fx && !Down)
            {
                fx.Ring(Position, 1.8f, Viewer.color * 2f, 0.45f);
                fx.Flash(Position + Vector3.up * 1.2f, 0.7f, Viewer.color * 2f, 0.12f);
            }
        }

        /// <summary>A copy of the player's model, wearing one of its outfits (a viewer keeps the same one).</summary>
        void BuildVisual(GameObject go)
        {
            var v = Instantiate(visualTemplate, go.transform, false);
            v.name = "Visual";
            visual = v.transform;
            visualBaseScale = visual.localScale;
            foreach (var c in v.GetComponentsInChildren<Collider>(true)) Destroy(c);
            bodyRenderers = v.GetComponentsInChildren<Renderer>(true);

            var outfits = v.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (outfits.Length > 1)
            {
                int pick = LiveEvents.StableHash(Viewer.id) % outfits.Length;
                for (int i = 0; i < outfits.Length; i++) outfits[i].gameObject.SetActive(i == pick);
            }

            var animator = v.GetComponentInChildren<Animator>(true);
            if (!animator) return;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim = go.AddComponent<CharacterAnimator>();
            anim.animator = animator;
            anim.variants = new Renderer[0];
            anim.naturalSpeed = 5.2f; // the Passeur's run clip (PrototypeBuilder.Art)
            anim.minSpeed = 0.5f;
            anim.maxSpeed = 1.6f;
            anim.idleBelow = 0.4f;
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            body = GetComponent<CapsuleCollider>();
            Stats = GetComponent<PlayerStats>();
            baseSpeed = Stats.moveSpeed;
            baseHealth = Stats.maxHealth;
            baseDamage = Stats.damageMult;
            baseCooldown = Stats.cooldownMult;
            baseArea = Stats.areaMult;
            Health = Stats.maxHealth;
            seed = Random.value * 100f;
            createdAt = Time.time;
            nextContractCheck = Time.time + Random.value;
            UnderContract = Viewer != null && LiveProfiles.UnderContract(Viewer);
            All.Add(this);
            EnemyTargets.List.Add(this);
        }

        void OnDestroy()
        {
            All.Remove(this);
            EnemyTargets.List.Remove(this);
        }

        // ---------- Rounds ----------

        /// <summary>
        /// A new round: on its feet, full health, level 1, its weapon fresh and levelled again by the contract, the
        /// sponsors' levels and the crown, on its spot. Timed buffs end (held ones still wait for the show; the crown is
        /// LiveRound's), the lent weapon goes back.
        /// </summary>
        public void ResetForRound(Vector3 home)
        {
            ContractLevels = Viewer != null ? Mathf.Max(0, LiveProfiles.StartingLevels(Viewer)) : 0;
            for (int i = 0; i < BuffCount; i++)
                if (i != (int)LiveBuff.Crown) buffs[i].until = 0f;
            activeMask = BuffMask();
            RemoveSpecial();

            Level = 1;
            XP = 0f;
            RoundKills = 0;
            RoundPatronDamage = 0f;
            roundLevels = 0;
            Home = home;
            ChatRevivePending = false;
            chatReviveReadyAt = chatHealReadyAt = 0f;
            SwitchedThisRound = switchPending = false;
            nextSwitchAt = 0f;
            if (Down) StandUp();
            if (Bubble == KnockedOut)
            {
                Bubble = "";
                SpotlightUntil = Mathf.Min(SpotlightUntil, Time.time);
            }
            WeaponFamily = ChosenFamily;
            BuildWeapon();
            ApplyStats();
            Health = MaxHealth;
            shownTier = WeaponTier; // the start levels show without a pop
            Place(home);
        }

        void Place(Vector3 p)
        {
            p.y = 0f;
            rb.position = p;
            transform.position = p;
            moveVel = Vector3.zero;
            if (!rb.isKinematic) rb.linearVelocity = Vector3.zero;
        }

        // ---------- The weapon and its levels ----------

        bool IsCrowned => LiveRound.Instance && LiveRound.Instance.Crowned == this;

        /// <summary>
        /// A fresh weapon of <see cref="WeaponFamily"/>, levelled to where the candidate stands: the round's start levels
        /// (contract, sponsors, crown) plus what this round already gave (kills, shares).
        /// </summary>
        void BuildWeapon()
        {
            if (weapon)
            {
                weapon.enabled = false;
                Destroy(weapon);
            }
            weapon = null;
            // What the old weapon parented (machete blades...) goes with it; the looks and the lent weapon stay.
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (!IsOwn(child) && child.gameObject != specialGo) Destroy(child.gameObject);
            }

            Overcharge = 0;
            int f = Array.IndexOf(Families, WeaponFamily);
            if (f < 0)
            {
                f = 0;
                WeaponFamily = Families[0];
            }
            familyIndex = f;
            weapon = AddWeapon(gameObject, FamilyTypes[f]);
            int levels = ContractLevels + SponsorLevels + (IsCrowned ? CrownLevels : 0) + (Level - 1) + roundLevels;
            for (int i = 0; i < levels && PowerUp(); i++) { }
            if (Down && weapon) weapon.enabled = false;
        }

        static Weapon Template(Type type)
        {
            foreach (var t in weaponTemplates)
                if (t && t.GetType() == type) return t;
            return null;
        }

        static Weapon AddWeapon(GameObject on, Type type)
        {
            var template = Template(type);
            if (!template) return null;
            var w = (Weapon)on.AddComponent(type); // its Awake finds that object's PlayerStats
            CopySettings(template, w);
            w.LevelUp();
            return w;
        }

        /// <summary>Copies the inspector settings (prefabs, level tables...) of a template weapon, not its runtime state.</summary>
        static void CopySettings(Weapon from, Weapon to)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (var type = from.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
            {
                foreach (var f in type.GetFields(flags))
                {
                    if (f.IsNotSerialized || f.IsInitOnly) continue;
                    if (!f.IsPublic && f.GetCustomAttribute<SerializeField>() == null) continue;
                    f.SetValue(to, f.GetValue(from));
                }
            }
        }

        /// <summary>One weapon level: the game's levels, then the evolution, then overcharge. False at the cap.</summary>
        bool PowerUp()
        {
            if (WeaponLevel >= MaxWeaponLevel) return false;
            if (weapon && !weapon.IsMaxed) weapon.LevelUp();
            else if (weapon && !weapon.Evolved) weapon.Evolve();
            else Overcharge++;
            return true;
        }

        /// <summary>Stats follow the new level; a new tier pops (ring and sound), a level alone stays quiet.</summary>
        void PowerChanged()
        {
            ApplyStats();
            int tier = WeaponTier;
            if (tier > shownTier) TierPop(tier);
            shownTier = tier;
        }

        void TierPop(int tier)
        {
            var fx = GameFX.Instance;
            using var moment = LiveClarity.Major(); // a new power tier: rare, personal, drawn in full
            if (fx && !Down)
            {
                Color c = TierColor(tier);
                fx.Ring(Position, 1.5f + 0.25f * tier, c * 1.5f, 0.45f);
                fx.Sparks(Position + Vector3.up, c * 2f, 6 + 2 * tier, 0.7f);
            }
            if (Time.time >= nextTierSound)
            {
                nextTierSound = Time.time + 0.35f;
                SFX.Play(SfxId.LevelUp, 0.3f + 0.06f * tier, 0.9f + 0.07f * tier);
            }
            TierUp?.Invoke(this, tier);
        }

        public void AddXP(float amount)
        {
            if (Down || amount <= 0f) return;
            XP += amount;
            int guard = 0;
            bool leveled = false;
            while (XP >= XPRequired && guard++ < 5)
            {
                XP -= XPRequired;
                Level++;
                LevelUpFX();
                // At the cap the level still counts (enemies scale on it): a breather instead.
                if (!PowerUp()) Health = Mathf.Min(MaxHealth, Health + MaxHealth * 0.2f);
                leveled = true;
            }
            if (leveled) PowerChanged();
        }

        /// <summary>Quiet on purpose: dozens of candidates level up all the time. Only a spotlit one shows it.</summary>
        void LevelUpFX()
        {
            if (!Spotlit) return;
            var fx = GameFX.Instance;
            if (fx) fx.Ring(Position, 1.2f, GameFX.AmberBright * 1.4f, 0.3f);
            if (Time.time >= nextLevelSound)
            {
                nextLevelSound = Time.time + 0.6f;
                SFX.Play(SfxId.LevelUp, 0.25f, Random.Range(1.05f, 1.25f));
            }
        }

        /// <summary>
        /// Every number from the base stats, each time (no drift when buffs stack and end): overcharge, the buffs and the
        /// family's live power on the damage, Frenzy on the fire rate, the likes on both, the tier (and the giant) on the
        /// shot size, the giant on the health (its fraction kept). The lent weapon reads a copy.
        /// </summary>
        void ApplyStats()
        {
            if (!Stats) return;
            bool giant = HasBuff(LiveBuff.Giant);
            float giantStrength = giant ? buffs[(int)LiveBuff.Giant].strength : 0f;
            var round = LiveRound.Instance;
            float family = round ? round.FamilyPower(WeaponFamily) : 1f;
            float like = Mathf.Clamp(LikeBoost, 1f, LikeBoostMax);
            float likeFire = Mathf.Pow(like, LikeFireShare);
            appliedLike = like;
            Stats.moveSpeed = baseSpeed;
            Stats.damageMult = baseDamage * (1f + OverchargeDamage * Overcharge) * BuffDamageMult * family * (like / likeFire);
            Stats.cooldownMult = baseCooldown / (FireRateMult * likeFire);
            Stats.areaMult = baseArea * TierArea[WeaponTier] * (giant ? 1f + 0.25f * giantStrength : 1f);

            float maxHealth = baseHealth * (1f + giantStrength);
            if (!Mathf.Approximately(maxHealth, Stats.maxHealth))
            {
                float fraction = HealthFraction;
                Stats.maxHealth = maxHealth;
                if (!Down) Health = Mathf.Max(1f, fraction * maxHealth);
            }
            SyncSpecialStats();
        }

        void SyncSpecialStats()
        {
            if (!specialStats) return;
            specialStats.moveSpeed = Stats.moveSpeed;
            specialStats.maxHealth = Stats.maxHealth;
            specialStats.damageMult = Stats.damageMult;
            specialStats.cooldownMult = Stats.cooldownMult;
            specialStats.areaMult = Stats.areaMult;
            specialStats.durationMult = Stats.durationMult;
            specialStats.extraProjectiles = Stats.extraProjectiles;
            specialStats.critChance = Stats.critChance;
            specialStats.critMult = Stats.critMult;
            specialStats.ricochets = Stats.ricochets;
        }

        // ---------- Buffs ----------

        void StartBuff(int i, float seconds, float strength)
        {
            float now = Time.time;
            bool active = buffs[i].until > now;
            buffs[i].strength = active ? Mathf.Max(buffs[i].strength, strength) : strength;
            float cap = i == (int)LiveBuff.Crown ? float.MaxValue : now + MaxBuffSeconds;
            buffs[i].until = Mathf.Min((active ? buffs[i].until : now) + seconds, cap);
            if (!active) BuffStarted((LiveBuff)i);
            RefreshBuffs();
        }

        /// <summary>The show began: what gifts gave during the inscriptions / COUPEZ starts now.</summary>
        void StartHeld()
        {
            anyHeld = false;
            for (int i = 0; i < BuffCount; i++)
            {
                if (buffs[i].heldSeconds <= 0f) continue;
                float seconds = buffs[i].heldSeconds, strength = buffs[i].heldStrength;
                buffs[i].heldSeconds = buffs[i].heldStrength = 0f;
                StartBuff(i, seconds, strength);
            }
            if (heldSpecial != null)
            {
                var type = heldSpecial;
                heldSpecial = null;
                StartSpecial(type, heldSpecialSeconds);
            }
        }

        int BuffMask()
        {
            float now = Time.time;
            int mask = 0;
            for (int i = 0; i < BuffCount; i++)
                if (buffs[i].until > now) mask |= 1 << i;
            return mask;
        }

        /// <summary>A buff started or ended: the numbers follow.</summary>
        void RefreshBuffs()
        {
            activeMask = BuffMask();
            ApplyStats();
        }

        void BuffStarted(LiveBuff buff)
        {
            if (buff != LiveBuff.Giant || Down) return;
            // The giant lands: a shockwave that shoves the crowd back (no damage: the boost is the size and the hits).
            var fx = GameFX.Instance;
            if (fx)
            {
                fx.Ring(Position, 3.5f, new Color(1.4f, 1.2f, 0.9f), 0.45f);
                fx.DustBurst(Position, 1.2f);
            }
            Vector3 p = Position;
            var list = Enemy.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e.IsProp || e.IsBoss) continue;
                Vector3 d = e.transform.position - p;
                d.y = 0f;
                float sqr = d.sqrMagnitude;
                if (sqr > 3.5f * 3.5f || sqr < 0.0001f) continue;
                e.Push(d / Mathf.Sqrt(sqr) * 11f);
            }
        }

        // ---------- The lent weapon ----------

        /// <summary>
        /// The lent weapon lives on its own child object with a copy of the stats: removing it removes everything it
        /// parented, and a kill it makes is still this candidate's (Combat.Attacker finds the parent).
        /// </summary>
        void StartSpecial(Type type, float seconds)
        {
            var template = Template(type);
            if (!template) return;
            if (specialGo && specialType == type)
            {
                specialUntil = Mathf.Max(specialUntil, Time.time + seconds);
                return;
            }
            RemoveSpecial();
            specialGo = new GameObject("Special " + type.Name);
            specialGo.layer = gameObject.layer;
            specialGo.transform.SetParent(transform, false);
            specialStats = specialGo.AddComponent<PlayerStats>();
            SyncSpecialStats();
            var w = (Weapon)specialGo.AddComponent(type);
            CopySettings(template, w);
            for (int i = 0; i < 20 && !w.IsMaxed; i++) w.LevelUp();
            w.Evolve();
            specialType = type;
            specialUntil = Time.time + seconds;
            if (Down) specialGo.SetActive(false);
        }

        void RemoveSpecial()
        {
            if (specialGo) Destroy(specialGo);
            specialGo = null;
            specialStats = null;
            specialType = null;
        }

        // ---------- Health ----------

        public bool TakeHit(float damage)
        {
            if (Down || Time.time < invulnerableUntil) return false;
            var gm = GameManager.Instance;
            if (!gm || gm.State != GameState.Playing) return false;
            if (!LiveRound.Instance || !LiveRound.Instance.Fighting) return false;
            if (HasBuff(LiveBuff.Shield))
            {
                if (Time.time >= nextShieldFx && GameFX.Instance)
                {
                    nextShieldFx = Time.time + 0.3f;
                    GameFX.Instance.Sparks(Position + Vector3.up * bodyScale, Gold * 1.3f, 3);
                }
                return false;
            }

            invulnerableUntil = Time.time + Invulnerability;
            regenAt = Time.time + RegenDelay;
            damage *= 1f - Mathf.Min(0.6f, Stats.armor);
            Health = Mathf.Max(0f, Health - damage);
            hurtAt = Time.time;
            if (anim) anim.Hit();
            if (GameFX.Instance) GameFX.Instance.Blood(Position + Vector3.up, 2);
            if (Health <= 0f) Fall();
            return true;
        }

        /// <summary>
        /// Down until its viewer writes in the chat (<see cref="ChatAction"/>), the next inscriptions, the audimat, a gift
        /// or the admin: it must be seen. A red burst where it
        /// stood, a small shake, and its name lights up with "K.O." (the HUD draws the spotlit ones).
        /// </summary>
        void Fall()
        {
            Down = true;
            DownSince = Time.time;
            Health = 0f;
            moveVel = Vector3.zero;
            rb.linearVelocity = Vector3.zero;
            rb.isKinematic = true;
            if (body) body.enabled = false;
            SetKitActive(false);
            if (anim) anim.SetDead(true);
            var fx = GameFX.Instance;
            using var moment = LiveClarity.Major(); // a K.O. must be seen: who fell, where
            if (fx)
            {
                Vector3 p = Position;
                fx.Ring(p, 1.8f * bodyScale, new Color(2.2f, 0.28f, 0.22f), 0.5f);
                fx.Flash(p + Vector3.up * bodyScale, 0.8f, new Color(2.4f, 0.45f, 0.35f), 0.12f);
                fx.Blood(p + Vector3.up, 10);
            }
            if (CameraFollow.Instance) CameraFollow.Instance.Shake(0.08f);
            SFX.Play(SfxId.Hurt, 0.8f, 0.8f);
            Bubble = KnockedOut;
            SpotlightUntil = Time.time + 3f;
            Fell?.Invoke(this);
        }

        /// <summary>Back on its feet with part of its health (admin key, gifts, the audimat, its viewer's comment).</summary>
        public void Revive(float fraction)
        {
            if (!Down) return;
            ChatRevivePending = false; // up by other means: a queued comeback must not fire after its next fall
            StandUp();
            if (Bubble == KnockedOut)
            {
                // Back up: the "K.O." line goes (a revive must not read as a fall).
                Bubble = "";
                SpotlightUntil = Mathf.Min(SpotlightUntil, Time.time);
            }
            Health = Mathf.Max(1f, MaxHealth * Mathf.Clamp01(fraction));
            invulnerableUntil = Time.time + 1.5f;
            using var moment = LiveClarity.Major(); // back up: seen in full
            if (GameFX.Instance) GameFX.Instance.Ring(Position, 1.4f, GameFX.Heal * 2f, 0.45f);
        }

        void StandUp()
        {
            Down = false;
            rb.isKinematic = false;
            if (body) body.enabled = true;
            SetKitActive(true);
            if (anim) anim.SetDead(false);
        }

        public void Heal(float amount)
        {
            if (!Down) Health = Mathf.Min(MaxHealth, Health + amount);
        }

        /// <summary>A fallen candidate's weapons stop, the lent one too (and what they parented hides).</summary>
        void SetKitActive(bool on)
        {
            if (weapon) weapon.enabled = on;
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (!IsOwn(child)) child.gameObject.SetActive(on);
            }
        }

        // ---------- Every frame ----------

        void Update()
        {
            float dt = Time.deltaTime;
            if (anyHeld)
            {
                var round = LiveRound.Instance;
                if (!round || round.Fighting) StartHeld();
            }
            if (BuffMask() != activeMask) RefreshBuffs(); // one ended
            UpdateLikes(dt);
            // Its viewer wrote while K.O. during the wait: back up as soon as the wait is over.
            if (Down && ChatRevivePending && Time.time >= chatReviveReadyAt)
            {
                var round = LiveRound.Instance;
                if (round && round.Fighting) ChatComeback();
            }
            // A weapon asked for during the wait between two changes: it arrives now.
            if (switchPending && Time.time >= nextSwitchAt)
            {
                if (ChosenFamily == WeaponFamily) switchPending = false;
                else
                {
                    var round = LiveRound.Instance;
                    SwitchWeapon(round && round.Fighting);
                    Ping(WeaponTitle + " !", 2.5f);
                }
            }
            if (specialGo && Time.time >= specialUntil)
            {
                if (GameFX.Instance && !Down) GameFX.Instance.Smoke(Position + Vector3.up * 0.8f, 0.3f, 2, 0.6f);
                RemoveSpecial();
            }
            if (Time.time >= nextContractCheck)
            {
                nextContractCheck = Time.time + 1f;
                UnderContract = Viewer != null && LiveProfiles.UnderContract(Viewer);
            }
            if (!Down && Time.time >= regenAt) Heal(RegenPerSecond * dt);
            UpdateLook(dt);
        }

        // ---------- Movement ----------

        void FixedUpdate()
        {
            if (Down) return;
            var gm = GameManager.Instance;
            if (!gm || gm.State != GameState.Playing)
            {
                rb.linearVelocity = Vector3.zero;
                return;
            }

            float dt = Time.fixedDeltaTime;
            Vector3 p = rb.position;
            Vector3 steer = Vector3.zero;
            bool giant = (activeMask & (1 << (int)LiveBuff.Giant)) != 0;
            float touch = Radius + 0.25f;

            // Back away from what comes close, at the family's distance (the Patron counts more). A giant does the
            // opposite: it walks into the crowd and shoves what it touches. The machete keeps its nearest enemy right
            // on its blades' circle (closer, the blades pass over it).
            Enemy nearest = null;
            float nearestSqr = float.MaxValue;
            float flee = FamilyFlee[Mathf.Clamp(familyIndex, 0, FamilyFlee.Length - 1)];
            bool machete = weapon is MacheteWeapon;
            var enemies = Enemy.Active;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e.IsProp || e.IsDead) continue;
                Vector3 d = p - e.transform.position;
                d.y = 0f;
                float sqr = d.sqrMagnitude;
                if (sqr < nearestSqr)
                {
                    nearestSqr = sqr;
                    nearest = e;
                }
                if (giant)
                {
                    float reachG = touch + e.Radius;
                    if (sqr < reachG * reachG && sqr > 0.0001f && !e.IsBoss) e.Push(-d / Mathf.Sqrt(sqr) * GiantPush);
                    continue;
                }
                float reach = (e.IsBoss ? (machete ? 0f : PatronFlee) : flee) + e.Radius;
                if (reach <= e.Radius || sqr >= reach * reach || sqr < 0.0001f) continue;
                float dist = Mathf.Sqrt(sqr);
                steer += d / dist * (1f - dist / reach) * (e.IsBoss ? 2.5f : 1f);
            }
            if (giant && nearest && nearestSqr < 8f * 8f && nearestSqr > 0.01f)
            {
                Vector3 to = nearest.transform.position - p;
                to.y = 0f;
                steer += to.normalized * 1.2f;
            }
            else if (machete && nearest && nearestSqr < 6f * 6f && nearestSqr > 0.0001f)
            {
                // The machete keeps its nearest enemy (the Patron too) right on its blades' circle: closer, the blades
                // pass over it; farther, they miss. A little farther for the Patron, out of his swing.
                float orbit = ((MacheteWeapon)weapon).OrbitRadius;
                float keep = Mathf.Max(1.2f, orbit - 0.1f) + (nearest.IsBoss ? 0.4f : 0.2f);
                float dist = Mathf.Sqrt(nearestSqr);
                Vector3 to = (nearest.transform.position - p) / dist;
                to.y = 0f;
                if (dist < keep - 0.4f) steer -= to * (1.2f * (1f - dist / keep) + 0.3f) * (nearest.IsBoss ? 1.6f : 1f);
                else if (dist > keep + 0.6f) steer += to * (0.8f * Mathf.Clamp01((dist - keep) / 2f));
            }

            // The red circles (drone strikes, strafes, the Patron's landing): the ones who notice step out of them.
            var dangers = LiveRound.Dangers;
            if (dangers.Count > 0)
            {
                float now = Time.time;
                var round = LiveRound.Instance;
                float notice = round ? round.dodgeChance : 0.6f;
                float reaction = 0.15f + 0.5f * Mathf.Repeat(seed * 13.7f, 1f);
                for (int i = 0; i < dangers.Count; i++)
                {
                    var z = dangers[i];
                    if (now < z.from + reaction || now > z.until) continue;
                    if (Mathf.Repeat(z.id * 0.6180339f + seed * 0.37f, 1f) >= notice) continue; // this one did not see it
                    Vector3 away = p - z.at;
                    away.y = 0f;
                    float r = z.radius + Radius + 0.5f;
                    float sqr = away.sqrMagnitude;
                    if (sqr >= r * r) continue;
                    Vector3 dir = sqr > 0.0004f ? away / Mathf.Sqrt(sqr) : new Vector3(Mathf.Sin(seed), 0f, Mathf.Cos(seed));
                    steer += dir * 3f;
                }
            }

            // Its spot, with a slow personal wander so the crowd breathes.
            float t = Time.time;
            Vector3 wander = new(Mathf.Sin(t * 0.37f + seed) * Wander, 0f, Mathf.Cos(t * 0.29f + seed * 1.7f) * Wander);
            Vector3 toHome = Home + wander - p;
            toHome.y = 0f;
            steer += Vector3.ClampMagnitude(toHome * HomePull, HomePullMax);

            // A little room from the other candidates.
            for (int i = 0; i < All.Count; i++)
            {
                var o = All[i];
                if (o == this || o.Down) continue;
                Vector3 d = p - o.Position;
                d.y = 0f;
                float sqr = d.sqrMagnitude;
                if (sqr >= PersonalSpace * PersonalSpace || sqr < 0.0001f) continue;
                float dist = Mathf.Sqrt(sqr);
                steer += d / dist * (1f - dist / PersonalSpace) * 0.9f;
            }

            // Never out of the arena (off screen, or under the HUD / the TikTok overlays).
            Rect b = LiveArena.Bounds;
            if (p.x < b.xMin) steer.x += (b.xMin - p.x) * 2f;
            if (p.x > b.xMax) steer.x -= (p.x - b.xMax) * 2f;
            if (p.z < b.yMin) steer.z += (b.yMin - p.z) * 2f;
            if (p.z > b.yMax) steer.z -= (p.z - b.yMax) * 2f;

            Vector3 want = Vector3.ClampMagnitude(steer, 1f) * Stats.moveSpeed * 0.8f;
            moveVel = Vector3.MoveTowards(moveVel, want, Accel * dt);
            rb.linearVelocity = moveVel;

            // Faces where it runs; standing, faces the closest threat (it is shooting at it).
            Vector3 look = moveVel.sqrMagnitude > 0.6f ? moveVel : nearest ? nearest.transform.position - p : facing;
            look.y = 0f;
            if (look.sqrMagnitude > 0.0001f)
            {
                facing = look.normalized;
                rb.rotation = Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(facing), 720f * dt);
            }
        }
    }
}
