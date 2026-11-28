using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survivor
{
    /// <summary>
    /// The promo shoot (Docs/Promo.md): runs the live with a scripted fake chat over two rounds and marks five clips
    /// (<see cref="ClipStarted"/> / <see cref="ClipEnded"/>), each with its burned-in lines and its end card.
    /// The editor's recorder (PromoRecorder, menu Survivor > Promo > Tourner les clips promo) turns each clip into a
    /// vertical MP4. In a build (SURVIS.exe -promo), the same show plays with its lines, to film it with the Xbox Game Bar.
    ///
    /// Round 1, a chat that plays hard: 1 "écris ton arme" (inscriptions on an empty arena), 2 "tape l'écran" and
    /// 3 "quelle arme" (the show), 4 "contre le Patron" (his whole fight and the result). Round 2, the chat goes silent:
    /// 5 "le Patron gagne". Then <see cref="Finished"/>.
    ///
    /// It never reaches a real audience: the TikTok / Twitch adapters and the keyboard simulator are removed, and the
    /// viewers' profiles go to a throwaway file (survis_profiles_promo.json), not the real one.
    /// </summary>
    public class PromoDirector : MonoBehaviour
    {
        public const string EditorFlag = "survis_promo";
        const string ProfilesFile = "survis_profiles_promo.json";

        /// <summary>A clip starts (its id = the video's file name).</summary>
        public static event Action<string> ClipStarted;
        public static event Action<string> ClipEnded;
        /// <summary>The whole shoot is over.</summary>
        public static event Action Finished;
        public static bool Active { get; private set; }
        public static string CurrentClip { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Active = false;
            CurrentClip = null;
        }

        public static bool Requested()
        {
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(EditorFlag, false)) return true;
#endif
            return Array.IndexOf(Environment.GetCommandLineArgs(), "-promo") >= 0;
        }

        // Before LiveMode's Start (it waits one frame, then calls LiveProfiles.BeginLive): the profiles must already
        // point at the throwaway file.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Requested() || Active) return;
            Active = true;
            LiveProfiles.FileName = ProfilesFile;
            try
            {
                string path = System.IO.Path.Combine(Application.persistentDataPath, ProfilesFile);
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path); // every shoot starts with nobody known
            }
            catch (Exception e) { Debug.LogWarning("[PROMO] " + e.Message); }
            new GameObject("SURVIS Promo Director").AddComponent<PromoDirector>();
        }

        PromoConfig config;
        PromoCaptions captions;
        LiveRound round;
        readonly List<LiveUserInfo> users = new();
        readonly Dictionary<string, LiveUserInfo> byName = new();
        LiveUserInfo me;
        int nextPseudo;
        /// <summary>Round 1 plays hard (cheers, write-backs, taps); round 2 is silent.</summary>
        bool chatActive;
        bool? lastChatWon;

        void OnEnable() => Candidate.Fell += OnFell;

        void OnDisable()
        {
            Candidate.Fell -= OnFell;
            if (round) round.RoundEnded -= OnRoundEnded;
        }

        bool isolated;

        // LateUpdate of the very frame LiveMode adds its components (its Start resumes in the coroutine phase, before
        // this): they are removed before their own Start, so the keyboard simulator never signs anyone up.
        void LateUpdate()
        {
            if (!isolated && LiveMode.Active && LiveRound.Instance) Isolate();
        }

        IEnumerator Start()
        {
            config = PromoConfig.Load();
            while (!isolated) yield return null;
            yield return null;
            round = LiveRound.Instance;
            round.RoundEnded += OnRoundEnded;
            captions = PromoCaptions.Create(transform);
            me = User(string.IsNullOrWhiteSpace(config.toi) ? "ton_pseudo" : config.toi.Trim());
            Debug.Log("[PROMO] Tournage lancé : 5 clips sur 2 manches (~5 min). Textes : " + PromoConfig.FilePath);
            yield return Shoot();
            captions.Clear();
            Debug.Log("[PROMO] Tournage terminé.");
            Finished?.Invoke();
        }

        /// <summary>No real audience, no keyboard fake viewers, no operator panel in the picture.</summary>
        void Isolate()
        {
            isolated = true;
            foreach (var b in FindObjectsByType<TikTokBridge>()) { b.enabled = false; Destroy(b); }
            foreach (var t in FindObjectsByType<TwitchChat>()) { t.enabled = false; Destroy(t); }
            foreach (var s in FindObjectsByType<LiveSimulator>()) { s.enabled = false; Destroy(s); }
            var op = GameObject.Find("Live Operator Canvas");
            if (op) op.SetActive(false);
        }

        // ---------- The shoot ----------

        IEnumerator Shoot()
        {
            // Shorter show phases than a real live: the clips need the moments, not the waiting.
            round.showTime = 42f;
            chatActive = true;

            // Round 1: wait for the empty inscriptions.
            while (round.Phase != LivePhase.Inscriptions) yield return null;
            yield return Real(1.2f);

            // ---- Clip 1: write a weapon, your character comes in ----
            var c1 = Begin("1_ecris_ton_arme");
            yield return Hook(c1, 2.6f);
            captions.Line(Step(c1, 0));
            yield return Real(0.9f);
            LiveEvents.Comment(me, "pompe");
            yield return Real(2.6f);
            captions.Line(Step(c1, 1));
            yield return Real(2.6f);
            captions.Line(Step(c1, 2));
            string[] weapons = Candidate.Families;
            for (int i = 0; i < 11; i++)
            {
                LiveEvents.Comment(NewUser(), weapons[(i + 1) % weapons.Length]);
                yield return Real(0.35f);
            }
            while (round.Phase == LivePhase.Inscriptions) yield return null;
            captions.Line(Step(c1, 3), true);
            StartCoroutine(Cheers());
            StartCoroutine(Audimat());
            yield return Real(3f);
            yield return EndCard(c1);
            End(c1);

            // ---- Clip 2: tap the screen, your character fires faster ----
            yield return Real(1.2f);
            if (round.Phase == LivePhase.Show)
            {
                var c2 = Begin("2_tape_l_ecran");
                StartCoroutine(Tap(me, 12f, 14));
                yield return Hook(c2, 2.2f);
                captions.Line(Step(c2, 0));
                yield return Real(4f);
                captions.Line(Step(c2, 1));
                yield return Real(4f);
                yield return EndCard(c2);
                End(c2);
            }

            // ---- Clip 3: which weapon wins? ----
            yield return Real(1f);
            if (round.Phase == LivePhase.Show && round.TimeLeft > 12f)
            {
                var c3 = Begin("3_quelle_arme");
                for (int i = 0; i < 4; i++) StartCoroutine(Tap(users[Random.Range(1, users.Count)], 8f, 9));
                yield return Hook(c3, 3f, true);
                captions.Line(Step(c3, 0));
                yield return Real(4f);
                captions.Line(Step(c3, 1));
                yield return Real(3f);
                yield return EndCard(c3);
                End(c3);
            }

            // ---- Clip 4: the whole chat against the Patron ----
            while (round.Phase != LivePhase.Patron) yield return null;
            lastChatWon = null;
            var c4 = Begin("4_contre_le_patron");
            StartCoroutine(Tappers(40f));
            yield return Hook(c4, 3f, true);
            captions.Line(Step(c4, 0));
            yield return Real(4f);
            captions.Line(null);
            while (round.Phase == LivePhase.Patron) yield return null;
            yield return Real(1.2f);
            captions.Line(lastChatWon == false ? Step(c4, 2) : Step(c4, 1), true);
            yield return Real(3.5f);
            yield return EndCard(c4);
            End(c4);

            // Round 2: the chat goes silent (every candidate stays, nobody writes, nobody taps).
            chatActive = false; // cheers, taps and the audimat stop on their own
            round.showTime = 22f;
            round.patronTime = 20f; // a silent chat loses at the bell: the clip stays short
            while (round.Phase != LivePhase.Inscriptions) yield return null;
            yield return Real(1f);
            if (round.Total < 6)
                for (int i = 0; i < 8; i++)
                {
                    LiveEvents.Comment(NewUser(), weapons[i % weapons.Length]);
                    yield return Real(0.3f);
                }

            // ---- Clip 5: nobody plays, the Patron wins ----
            while (round.Phase != LivePhase.Patron) yield return null;
            lastChatWon = null;
            var c5 = Begin("5_le_patron_gagne");
            yield return Hook(c5, 3f, true);
            captions.Line(Step(c5, 0));
            yield return Real(4f);
            captions.Line(null);
            while (round.Phase == LivePhase.Patron) yield return null;
            yield return Real(1.2f);
            captions.Line(lastChatWon == true ? Step(c5, 2) : Step(c5, 1), true);
            yield return Real(3.5f);
            yield return EndCard(c5);
            End(c5);
        }

        // ---------- Clips and lines ----------

        PromoConfig.Clip Begin(string id)
        {
            var clip = config.Find(id) ?? new PromoConfig.Clip { id = id, etapes = Array.Empty<string>() };
            CurrentClip = id;
            captions.Demo(config.tagDemo, config.texteDemo);
            Debug.Log("[PROMO] Clip " + id);
            ClipStarted?.Invoke(id);
            return clip;
        }

        void End(PromoConfig.Clip clip)
        {
            captions.Clear();
            CurrentClip = null;
            ClipEnded?.Invoke(clip.id);
        }

        IEnumerator Hook(PromoConfig.Clip clip, float seconds, bool big = true)
        {
            captions.Line(clip.accroche, big);
            yield return Real(seconds);
        }

        static string Step(PromoConfig.Clip clip, int i) => clip.etapes != null && i < clip.etapes.Length ? clip.etapes[i] : "";

        IEnumerator EndCard(PromoConfig.Clip clip)
        {
            captions.End(config.rendezVous, config.compte, string.IsNullOrWhiteSpace(clip.fin) ? config.slogan : clip.fin);
            yield return Real(2.8f);
        }

        static IEnumerator Real(float seconds)
        {
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until) yield return null;
        }

        void OnRoundEnded(bool chatWon) => lastChatWon = chatWon;

        // ---------- The fake chat ----------

        LiveUserInfo User(string name)
        {
            if (byName.TryGetValue(name, out var u)) return u;
            u = new LiveUserInfo("sim", "promo_" + users.Count, name);
            users.Add(u);
            byName[name] = u;
            return u;
        }

        LiveUserInfo NewUser()
        {
            var pool = config.pseudos != null && config.pseudos.Length > 0 ? config.pseudos : new PromoConfig().pseudos;
            string name = pool[nextPseudo % pool.Length];
            if (nextPseudo >= pool.Length) name += "_" + (nextPseudo / pool.Length + 1);
            nextPseudo++;
            return User(name);
        }

        string Cry()
        {
            var pool = config.cris != null && config.cris.Length > 0 ? config.cris : new PromoConfig().cris;
            return pool[Random.Range(0, pool.Length)];
        }

        /// <summary>Someone of the chat shouts every second or so (speech bubbles), never "me".</summary>
        IEnumerator Cheers()
        {
            while (chatActive)
            {
                yield return Real(Random.Range(0.8f, 1.6f));
                if (users.Count > 1 && round.Phase != LivePhase.Coupez) LiveEvents.Comment(users[Random.Range(1, users.Count)], Cry());
            }
        }

        /// <summary>Background likes spread over the chat (the audimat gauge).</summary>
        IEnumerator Audimat()
        {
            while (chatActive)
            {
                yield return Real(0.3f);
                if (users.Count > 0) LiveEvents.Like(users[Random.Range(0, users.Count)], Random.Range(2, 6));
            }
        }

        /// <summary>One viewer taps hard for a while: their candidate fires faster (tap-to-boost).</summary>
        IEnumerator Tap(LiveUserInfo user, float seconds, int perSecond)
        {
            float until = Time.unscaledTime + seconds;
            while (chatActive && Time.unscaledTime < until)
            {
                yield return Real(0.25f);
                LiveEvents.Like(user, Mathf.Max(1, perSecond / 4));
            }
        }

        /// <summary>During the Patron's fight, most of the chat taps in turns.</summary>
        IEnumerator Tappers(float seconds)
        {
            float until = Time.unscaledTime + seconds;
            while (chatActive && Time.unscaledTime < until && round.Phase == LivePhase.Patron)
            {
                StartCoroutine(Tap(users[Random.Range(0, users.Count)], Random.Range(3f, 6f), Random.Range(8, 15)));
                yield return Real(0.6f);
            }
        }

        /// <summary>Round 1: a K.O.'d viewer writes back within a couple of seconds (that revives them).</summary>
        void OnFell(Candidate c)
        {
            if (!chatActive || c == null || c.Viewer == null) return;
            if (!byName.TryGetValue(c.Viewer.name, out var u)) return;
            StartCoroutine(WriteBack(u));
        }

        IEnumerator WriteBack(LiveUserInfo u)
        {
            yield return Real(Random.Range(1f, 2.5f));
            if (chatActive) LiveEvents.Comment(u, "je reviens !");
        }
    }
}
