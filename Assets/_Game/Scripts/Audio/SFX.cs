using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survivor
{
    /// <summary>Every sound in the game. All of them are synthesized in code (see SfxSynth.cs).</summary>
    public enum SfxId
    {
        // Weapons: played by the weapon scripts.
        Gunshot, Shotgun, Zap, Throw, Slash, Saw, Ignite,
        // Combat: played automatically by Enemy / Combat.
        Hit, Kill, Gore, Explosion, Fuse, EnemyShoot, Break, Metal,
        // Pickups: played automatically by XPGem / Pickup.
        Gem, Coin, Heal, Magnet, Chest,
        // Player and UI: played automatically by GameHUD / UIKit buttons.
        Hurt, LevelUp, Evolution, Pick, Click, GameOver,
        // Events and announcements.
        Horde, BossRoar, Alert, Callout, Frenzy, Success, Fail, Thud, Squeak,
        // Run spice (World/WorldEvents, Run/*): meteors falling, relic bell, relic pickup, pact sealed.
        // Keep new ids at the END: enemy assets store sounds by number.
        Whoosh, Bell, Relic, Pact,
    }

    /// <summary>
    /// Procedural sound effects, no audio files needed: clips are synthesized at startup.
    ///
    /// HOW TO USE, from any script:
    ///     SFX.Play(SfxId.Gunshot);            // default volume and pitch
    ///     SFX.Play(SfxId.Shotgun, 0.8f);      // a bit quieter
    ///     SFX.Play(SfxId.Zap, 1f, 1.3f);      // higher pitch (evolved weapon, etc.)
    ///
    /// Call it as often as you like (every bullet, every hit): each sound has a cooldown and a voice
    /// limit, so 300 enemies never turn into noise soup. A small random pitch variation is added.
    ///
    /// Already played automatically, DON'T play them again:
    ///   Hit / Kill / Gore / EnemyShoot / Fuse   (Enemy)
    ///   Explosion                               (GameFX.Explosion: every explosion is covered)
    ///   Gem / Coin / Heal / Magnet / Chest      (pickups)
    ///   Hurt / LevelUp / Evolution / Pick / Click / GameOver / Callout (GameHUD, UIKit.Button)
    ///   Horde / BossRoar / Alert / Frenzy / Success / Fail / Thud / Squeak (RunDirector, ArenaEvents)
    ///   Whoosh / Bell / Relic / Pact            (WorldEvents, RunModifiers: meteors, relics, pacts)
    /// Weapons play their own: Gunshot, Shotgun, Zap, Throw, Slash, Saw, Ignite.
    ///
    /// The SFX object creates itself before the first scene loads and survives scene reloads. It also puts the master
    /// limiter (<see cref="MasterBus"/>) on the active AudioListener, so the whole mix never clips.
    /// </summary>
    public class SFX : MonoBehaviour
    {
        const int VoiceCount = 24;
        const string MutedKey = "sfx_muted";

        static SFX instance;

        /// <summary>Master volume, 0..1.</summary>
        public static float Volume = 1f;

        public static bool Muted
        {
            get => PlayerPrefs.GetInt(MutedKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
                PlayerPrefs.Save();
                muted = value;
                if (value && instance) instance.StopAll();
            }
        }

        static bool muted;
        static float lastGem;
        static int gemStreak;

        /// <summary>
        /// The live mix (SURVIS, set by LiveMode). Two dozen candidates fire at once, so the solo mix turns into a wall
        /// of noise (owner: "les bruitages sont horribles, il y en a beaucoup trop, on comprend rien"). In the live mix
        /// the weapons and hits are sparse and quiet, pickups and per-candidate sounds are silent, fewer voices play at
        /// once, and the show's big moments (horde, Patron, alerts, gifts) duck everything else so they always read.
        /// </summary>
        public static bool LiveMix
        {
            get => liveMix;
            set
            {
                liveMix = value;
                if (instance) instance.ApplyMix();
            }
        }

        static bool liveMix;
        /// <summary>Voices at once in the live mix (the solo mix uses all <see cref="VoiceCount"/>).</summary>
        const int LiveVoiceCap = 9;
        /// <summary>A sound of this priority or more ducks the others for <see cref="DuckSeconds"/> in the live mix.</summary>
        const int DuckPriority = 5;
        const float DuckSeconds = 0.9f, DuckVolume = 0.35f;
        float duckUntil = -99f;

        /// <summary>
        /// The commentator speaks until then (Time.unscaledTime, Live/LiveCommentator.cs). In the live mix it works like
        /// a broadcast sidechain: every sound, playing or new, glides down while the voice talks (small sounds to
        /// <see cref="VoiceDuckVolume"/>, -8 dB; the show's beats to <see cref="VoiceDuckBeats"/>, -4.4 dB) and back up
        /// after, with an attack and a release instead of a step, so nothing pumps or jumps.
        /// </summary>
        public static float VoiceDuckUntil = -99f;
        const float VoiceDuckVolume = 0.4f, VoiceDuckBeats = 0.6f;
        /// <summary>Duck glide times (s): down fast enough for the first syllable, up slowly enough to go unnoticed.</summary>
        const float DuckAttack = 0.06f, DuckRelease = 0.4f;
        /// <summary>The current duck gains (1 = untouched): small sounds, the show's beats.</summary>
        float smallGain = 1f, beatGain = 1f;
        /// <summary>Each voice's volume before ducking (Update re-applies the duck to it every frame).</summary>
        float[] voiceBase;
        AudioListener listener;
        float nextListenerCheck;

        /// <summary>How a sound behaves in the mix.</summary>
        struct Def
        {
            public float volume, cooldown, jitter;
            public int maxVoices, priority;

            public Def(float volume, float cooldown, int maxVoices, float jitter, int priority)
            {
                this.volume = volume;
                this.cooldown = cooldown;
                this.maxVoices = maxVoices;
                this.jitter = jitter;
                this.priority = priority;
            }
        }

        AudioClip[] clips;
        Def[] defs;
        float[] lastPlay;
        AudioSource[] sources;
        int[] voiceId, voicePriority;
        float[] voiceStart;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (instance) return;
            var go = new GameObject("SFX");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SFX>();
        }

        void Awake()
        {
            if (instance && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;

            int count = Enum.GetValues(typeof(SfxId)).Length;
            clips = new AudioClip[count];
            defs = new Def[count];
            lastPlay = new float[count];
            for (int i = 0; i < count; i++)
            {
                var id = (SfxId)i;
                float[] data = SfxBank.Build(id);
                var clip = AudioClip.Create("sfx_" + id, data.Length, 1, Synth.Rate, false);
                clip.SetData(data, 0);
                clips[i] = clip;
                lastPlay[i] = -99f;
            }
            ApplyMix();

            sources = new AudioSource[VoiceCount];
            voiceId = new int[VoiceCount];
            voicePriority = new int[VoiceCount];
            voiceStart = new float[VoiceCount];
            voiceBase = new float[VoiceCount];
            for (int v = 0; v < VoiceCount; v++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.loop = false;
                s.spatialBlend = 0f;
                s.dopplerLevel = 0f;
                s.priority = 64;
                sources[v] = s;
                voiceId[v] = -1;
            }
        }

        /// <summary>volume, cooldown (s), max simultaneous voices, random pitch range, priority (higher steals lower).</summary>
        static Def DefFor(SfxId id) => id switch
        {
            SfxId.Gunshot => new Def(0.45f, 0.05f, 3, 0.08f, 2),
            SfxId.Shotgun => new Def(0.6f, 0.08f, 2, 0.06f, 3),
            SfxId.Zap => new Def(0.4f, 0.06f, 3, 0.1f, 2),
            SfxId.Throw => new Def(0.4f, 0.08f, 2, 0.1f, 1),
            SfxId.Slash => new Def(0.35f, 0.07f, 2, 0.1f, 1),
            SfxId.Saw => new Def(0.3f, 0.1f, 2, 0.08f, 1),
            SfxId.Ignite => new Def(0.5f, 0.1f, 2, 0.08f, 2),
            SfxId.Hit => new Def(0.35f, 0.045f, 3, 0.15f, 0),
            SfxId.Kill => new Def(0.45f, 0.035f, 4, 0.06f, 1),
            SfxId.Gore => new Def(0.55f, 0.08f, 2, 0.1f, 2),
            SfxId.Explosion => new Def(0.75f, 0.07f, 4, 0.1f, 4),
            SfxId.Fuse => new Def(0.45f, 0.2f, 2, 0.05f, 3),
            SfxId.EnemyShoot => new Def(0.3f, 0.15f, 2, 0.1f, 1),
            SfxId.Break => new Def(0.6f, 0.06f, 2, 0.1f, 3),
            SfxId.Metal => new Def(0.4f, 0.06f, 2, 0.1f, 1),
            SfxId.Gem => new Def(0.3f, 0.03f, 3, 0f, 1),
            SfxId.Coin => new Def(0.4f, 0.05f, 2, 0.03f, 2),
            SfxId.Heal => new Def(0.6f, 0.2f, 1, 0f, 4),
            SfxId.Magnet => new Def(0.7f, 0.3f, 1, 0f, 4),
            SfxId.Chest => new Def(0.8f, 0.3f, 1, 0f, 5),
            SfxId.Hurt => new Def(0.6f, 0.15f, 1, 0.08f, 4),
            SfxId.LevelUp => new Def(0.7f, 0.3f, 1, 0f, 5),
            SfxId.Evolution => new Def(0.9f, 0.5f, 1, 0f, 6),
            SfxId.Pick => new Def(0.6f, 0.05f, 1, 0f, 5),
            SfxId.Click => new Def(0.5f, 0.04f, 2, 0f, 5),
            SfxId.GameOver => new Def(0.9f, 0.5f, 1, 0f, 6),
            SfxId.Horde => new Def(0.8f, 1f, 1, 0f, 5),
            SfxId.BossRoar => new Def(0.9f, 0.8f, 1, 0.05f, 6),
            SfxId.Alert => new Def(0.7f, 0.3f, 1, 0f, 5),
            SfxId.Callout => new Def(0.65f, 0.15f, 1, 0.04f, 4),
            SfxId.Frenzy => new Def(0.85f, 0.5f, 1, 0f, 6),
            SfxId.Success => new Def(0.85f, 0.5f, 1, 0f, 6),
            SfxId.Fail => new Def(0.7f, 0.5f, 1, 0f, 5),
            SfxId.Thud => new Def(0.7f, 0.1f, 2, 0.08f, 3),
            SfxId.Squeak => new Def(0.5f, 0.3f, 1, 0.12f, 3),
            SfxId.Whoosh => new Def(0.45f, 0.12f, 2, 0.1f, 3),
            SfxId.Bell => new Def(0.55f, 0.4f, 1, 0.02f, 3),
            SfxId.Relic => new Def(0.85f, 0.4f, 1, 0f, 6),
            SfxId.Pact => new Def(0.9f, 0.6f, 1, 0f, 6),
            _ => new Def(0.5f, 0.05f, 2, 0.05f, 1),
        };

        /// <summary>
        /// The live mix, per sound (volume 0 = silent). Weapons: one quiet shot now and then stands for the whole
        /// crowd's fire. Kills: a soft, rare tick. Pickups, hurts and level-ups: silent (dozens of candidates).
        /// The show's announcements keep their solo timing and duck the rest.
        ///
        /// Levels come from measured loudness, not guesses: each clip's K-weighted loudness (Audio/VoiceDsp.Loudness,
        /// noted after each line, dBFS at volume 1) gives volume = 10^((target - loudness) / 20). Targets, against the
        /// commentator at -17 (Live/LiveVoice.cs): the show's beats -19 to -21 (they read, the words stay on top, and
        /// they lose 4.4 dB more while the voice talks), events (explosion, thud, whoosh) -23 to -25, the crowd's fire
        /// -30 to -31. Before (27 nov.), the Patron's roar sat at -6 and the horde at -9: 8 to 11 dB over the voice,
        /// and clipping when they met.
        /// </summary>
        static Def LiveDefFor(SfxId id) => id switch
        {
            SfxId.Gunshot => new Def(0.15f, 0.16f, 1, 0.1f, 1),   // -14.3 → -31
            SfxId.Shotgun => new Def(0.09f, 0.24f, 1, 0.08f, 1),  // -8.7 → -30
            SfxId.Zap => new Def(0.1f, 0.2f, 1, 0.12f, 1),        // -11.1 → -31
            SfxId.Throw => new Def(0.09f, 0.25f, 1, 0.1f, 1),     // -10.5 → -31
            SfxId.Slash => new Def(0.1f, 0.2f, 1, 0.12f, 1),      // -11.1 → -31
            SfxId.Saw => new Def(0.11f, 0.3f, 1, 0.08f, 1),       // -12.2 → -31
            SfxId.Ignite => new Def(0.17f, 0.3f, 1, 0.08f, 2),    // -13.7 → -29
            SfxId.Hit => new Def(0f, 1f, 0, 0f, 0),
            SfxId.Kill => new Def(0.16f, 0.14f, 1, 0.1f, 1),      // -13.9 → -30
            SfxId.Gore => new Def(0.16f, 0.4f, 1, 0.1f, 1),       // -14.9 → -31
            SfxId.Explosion => new Def(0.25f, 0.18f, 2, 0.1f, 4), // -11.1 → -23
            SfxId.Fuse => new Def(0.13f, 0.4f, 1, 0.05f, 3),      // -7.2 → -25
            SfxId.EnemyShoot => new Def(0.1f, 0.4f, 1, 0.1f, 1),  // -11.2 → -31
            SfxId.Break => new Def(0.25f, 0.2f, 1, 0.1f, 2),      // -15.9 → -28
            SfxId.Metal => new Def(0.19f, 0.2f, 1, 0.1f, 1),      // -16.4 → -31
            SfxId.Gem or SfxId.Coin or SfxId.Magnet or SfxId.Chest or SfxId.Heal => new Def(0f, 1f, 0, 0f, 0),
            SfxId.Hurt => new Def(0f, 1f, 0, 0f, 0),
            SfxId.LevelUp => new Def(0.24f, 1.2f, 1, 0f, 3),      // -14.7 → -27
            SfxId.Evolution => new Def(0.5f, 1.5f, 1, 0f, 5),     // -16.1 → -22
            SfxId.Pick or SfxId.Click => new Def(0f, 1f, 0, 0f, 0),
            SfxId.Callout => new Def(0.28f, 0.7f, 1, 0.04f, 4),   // -10.0 → -21
            SfxId.Thud => new Def(0.32f, 0.25f, 1, 0.08f, 3),     // -14.0 → -24
            SfxId.Squeak => new Def(0.16f, 0.6f, 1, 0.12f, 2),    // -8.8 → -25
            SfxId.Whoosh => new Def(0.2f, 0.3f, 1, 0.1f, 3),      // -11.0 → -25
            // The show's beats: the solo timing and priority, at a broadcast level.
            SfxId.Horde => new Def(0.25f, 1f, 1, 0f, 5),          // -6.8 → -19
            SfxId.BossRoar => new Def(0.2f, 0.8f, 1, 0.05f, 6),   // -4.8 → -19
            SfxId.Alert => new Def(0.35f, 0.3f, 1, 0f, 5),        // -10.8 → -20
            SfxId.Frenzy => new Def(0.42f, 0.5f, 1, 0f, 6),       // -12.4 → -20
            SfxId.Success => new Def(0.41f, 0.5f, 1, 0f, 6),      // -12.2 → -20
            SfxId.Fail => new Def(0.35f, 0.5f, 1, 0f, 5),         // -12.0 → -21
            SfxId.GameOver => new Def(0.5f, 0.5f, 1, 0f, 6),      // -15.0 → -21
            SfxId.Bell => new Def(0.42f, 0.4f, 1, 0.02f, 3),      // -15.5 → -23
            SfxId.Relic => new Def(0.45f, 0.4f, 1, 0f, 6),        // -13.1 → -20
            SfxId.Pact => new Def(0.48f, 0.6f, 1, 0f, 6),         // -13.6 → -20
            _ => DefFor(id),
        };

        void ApplyMix()
        {
            if (clips == null) return;
            defs ??= new Def[clips.Length];
            for (int i = 0; i < clips.Length; i++)
                defs[i] = liveMix ? LiveDefFor((SfxId)i) : DefFor((SfxId)i);
        }

        // ---------- Public API ----------

        /// <summary>Plays a sound. Cheap and safe to spam: cooldowns and voice limits do the filtering.</summary>
        public static void Play(SfxId id, float volume = 1f, float pitch = 1f)
        {
            if (muted || !instance || volume <= 0f) return;
            instance.PlayVoice((int)id, volume, pitch);
        }

        /// <summary>XP gem "pling": quick consecutive pickups climb the scale (Vampire Survivors style).</summary>
        public static void PlayGem()
        {
            float now = Time.unscaledTime;
            gemStreak = now - lastGem < 0.4f ? Mathf.Min(gemStreak + 1, 18) : 0;
            lastGem = now;
            Play(SfxId.Gem, 1f, Mathf.Pow(2f, gemStreak / 12f));
        }

        // ---------- Voices ----------

        void PlayVoice(int id, float volume, float pitch)
        {
            if (id < 0 || id >= clips.Length) return;
            float now = Time.unscaledTime;
            var def = defs[id];
            if (def.volume <= 0f || def.maxVoices <= 0) return;
            if (now - lastPlay[id] < def.cooldown) return;

            if (liveMix)
            {
                // Fewer voices at once: a small sound never takes the last free voices from the show's beats.
                int busy = 0;
                for (int v = 0; v < VoiceCount; v++) if (sources[v].isPlaying) busy++;
                if (busy >= LiveVoiceCap && def.priority < DuckPriority) return;
                if (def.priority >= DuckPriority) duckUntil = now + DuckSeconds;
                // The ducking itself is applied, and kept up to date while the sound plays, by Update.
            }

            int same = 0, oldestSame = -1, free = -1, steal = -1;
            float oldestSameTime = float.MaxValue, stealTime = float.MaxValue;
            for (int v = 0; v < VoiceCount; v++)
            {
                if (!sources[v].isPlaying)
                {
                    if (free < 0) free = v;
                    continue;
                }
                if (voiceId[v] == id)
                {
                    same++;
                    if (voiceStart[v] < oldestSameTime)
                    {
                        oldestSameTime = voiceStart[v];
                        oldestSame = v;
                    }
                }
                if (voicePriority[v] <= def.priority && voiceStart[v] < stealTime)
                {
                    stealTime = voiceStart[v];
                    steal = v;
                }
            }

            int pick = same >= def.maxVoices ? oldestSame : free >= 0 ? free : steal;
            if (pick < 0) return;

            lastPlay[id] = now;
            var s = sources[pick];
            s.clip = clips[id];
            voiceBase[pick] = Mathf.Clamp01(def.volume * volume * Volume);
            s.volume = voiceBase[pick] * (def.priority >= DuckPriority ? beatGain : smallGain);
            s.pitch = Mathf.Clamp(pitch * (1f + Random.Range(-def.jitter, def.jitter)), 0.3f, 3f);
            s.Play();
            voiceId[pick] = id;
            voicePriority[pick] = def.priority;
            voiceStart[pick] = now;
        }

        /// <summary>The live mix's ducking (a glided sidechain), and the master limiter kept on the active listener.</summary>
        void Update()
        {
            float now = Time.unscaledTime, dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f);
            float smallTarget = 1f, beatTarget = 1f;
            if (liveMix)
            {
                if (now < VoiceDuckUntil)
                {
                    smallTarget = VoiceDuckVolume;
                    beatTarget = VoiceDuckBeats;
                }
                if (now < duckUntil) smallTarget = Mathf.Min(smallTarget, DuckVolume);
            }
            float small0 = smallGain, beat0 = beatGain;
            smallGain = Glide(smallGain, smallTarget, dt);
            beatGain = Glide(beatGain, beatTarget, dt);
            // A new sound starts at the current gains (PlayVoice): the playing ones only need it while the gains move.
            if (sources != null && (smallGain != small0 || beatGain != beat0))
                for (int v = 0; v < VoiceCount; v++)
                {
                    var s = sources[v];
                    if (s && s.isPlaying) s.volume = voiceBase[v] * (voicePriority[v] >= DuckPriority ? beatGain : smallGain);
                }

            if (now >= nextListenerCheck || now < nextListenerCheck - 2f)
            {
                nextListenerCheck = now + 1f;
                KeepMasterBus();
            }
        }

        static float Glide(float g, float target, float dt)
        {
            float tau = target < g ? DuckAttack : DuckRelease;
            g += (target - g) * (1f - Mathf.Exp(-dt / tau));
            return Mathf.Abs(g - target) < 0.001f ? target : Mathf.Clamp01(g);
        }

        /// <summary>The listener lives on the camera, which scenes replace: the limiter follows it.</summary>
        void KeepMasterBus()
        {
            try
            {
                if (!listener || !listener.isActiveAndEnabled) listener = FindAnyObjectByType<AudioListener>();
                if (listener && !listener.GetComponent<MasterBus>()) listener.gameObject.AddComponent<MasterBus>();
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        void StopAll()
        {
            if (sources == null) return;
            foreach (var s in sources) if (s) s.Stop();
        }
    }
}
