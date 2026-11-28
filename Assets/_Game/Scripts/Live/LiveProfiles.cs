using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Survivor
{
    /// <summary>What the game remembers about a viewer from one live to the next (Docs/ModeLive.md sections 7, 8 and 14.6).</summary>
    [Serializable]
    public class LiveProfile
    {
        /// <summary>LiveViewer.id ("platform:userId").</summary>
        public string id;
        public string name;
        public string platform;
        /// <summary>Different lives attended (a comment, a like or a gift in it).</summary>
        public int lives;
        /// <summary>Lives in a row (a gap of more than a few days breaks it).</summary>
        public int streak;
        /// <summary>Kills, crowns, coins over every live.</summary>
        public int totalKills;
        public int crowns;
        public int totalCoins;
        public int bestRoundKills;
        /// <summary>The weapon family they chose last ("pompe"...): kept for everyone.</summary>
        public string weapon;
        /// <summary>Weapon levels bought by gifts, saved for the ones under contract.</summary>
        public int savedSponsorLevels;

        /// <summary>Show day of the last live they attended (<see cref="LiveProfiles.ShowDay"/>; 0 = never).</summary>
        public int lastLiveDay;
        /// <summary>
        /// Ever seen in the fan club / as a paying subscriber. The platforms don't send the badges on every event, so a
        /// member seen once stays "sous contrat" even on a live where the flag doesn't come through.
        /// </summary>
        public bool fanClub;
        public bool subscriber;
        /// <summary>Which run of the live mode <see cref="sponsorLevelsLive"/> belongs to (see LiveProfiles.KeepSponsorLevels).</summary>
        public long sponsorRun;
        /// <summary>The part of <see cref="savedSponsorLevels"/> bought in that run.</summary>
        public int sponsorLevelsLive;

        // Version 8, the rivalry (LiveRivalry, Docs/ModeLive.md 20): kept for everyone, like the kills.
        /// <summary>Duels won and lost ("duel @pseudo"), over every live.</summary>
        public int duelWins, duelLosses;
        /// <summary>Longest kill streak (kills without a K.O.), over every live.</summary>
        public int bestStreak;
        /// <summary>Rounds their weapon won the weapon war while they held it.</summary>
        public int warWins;
    }

    /// <summary>
    /// A JSON file of every viewer ever seen (Application.persistentDataPath/survis_profiles.json), loaded when the live
    /// starts and written at the end of every round. Attendance is counted here, from the live's events: the first
    /// comment, like or gift of a viewer in a live counts it (just opening the live does not). Main thread only.
    ///
    /// The file is written atomically (temp file, then replace, keeping the previous save as ".bak"). A broken file is
    /// kept aside and the backup loaded instead; a file that can't even be read is never overwritten.
    /// </summary>
    public static class LiveProfiles
    {
        /// <summary>The file name in Application.persistentDataPath. A test run can point it at a throwaway file before BeginLive.</summary>
        public static string FileName = DefaultFileName;

        const string DefaultFileName = "survis_profiles.json";
        const int FileVersion = 1;
        /// <summary>Round ends call Save every couple of minutes; this keeps a burst of calls (round end + quit) to one write.</summary>
        const float SaveInterval = 5f;
        /// <summary>A live that runs past midnight is still the same show: the show day turns at 6 in the morning.</summary>
        const int ShowDayRolloverHours = 6;
        /// <summary>The streak goes on when the previous live they attended was at most this many days before.</summary>
        const int StreakGapDays = 3;
        /// <summary>"Sous contrat" by money: coins given over every live (Docs/ModeLive.md 14.6).</summary>
        const int ContractCoins = 300;
        /// <summary>Starting levels: rank bonus + contract bonus + one per 3 saved sponsor levels, capped (14.6).</summary>
        const int ContractBonus = 2, LevelsPerStartingLevel = 3, MaxStartingLevels = 6;

        static readonly int[] RankLives = { 0, 3, 6, 15, 30 };
        static readonly string[] RankNames = { "", "Habitué", "Favori du public", "Vétéran", "Légende du show" };

        [Serializable]
        class ProfileFile
        {
            public int version = FileVersion;
            public string savedAt;
            public List<LiveProfile> profiles = new();
        }

        static readonly Dictionary<string, LiveProfile> profiles = new();
        /// <summary>Viewers who did something in this run of the live mode (their attendance is settled).</summary>
        static readonly HashSet<string> present = new();
        /// <summary>Reused for every write (the list is filled, serialized, then emptied).</summary>
        static readonly ProfileFile writeBuffer = new();

        static bool loaded, subscribed, pendingSave, readOnly;
        static float lastSave;
        static int liveDay, regularsPresent, newcomersPresent;
        static long liveRun;

        /// <summary>A viewer reached a new presence rank (1-4) when they showed up in this live: the HUD announces it.</summary>
        public static event Action<LiveViewer, int> RankedUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Unsubscribe();
            RankedUp = null;
            FileName = DefaultFileName;
            profiles.Clear();
            present.Clear();
            writeBuffer.profiles.Clear();
            loaded = pendingSave = readOnly = false;
            lastSave = -SaveInterval;
            liveDay = regularsPresent = newcomersPresent = 0;
            liveRun = 0;
        }

        static string FilePath => Path.Combine(Application.persistentDataPath, string.IsNullOrEmpty(FileName) ? DefaultFileName : FileName);

        // ---------- The live ----------

        /// <summary>Loads the file (once per session) and starts a new live: LiveMode calls it when the live starts.</summary>
        public static void BeginLive()
        {
            EnsureLoaded();
            // A scene reload starts the live again: what the throttle held back goes to disk first.
            if (pendingSave) Save(true);
            present.Clear();
            regularsPresent = newcomersPresent = 0;
            liveDay = ShowDay(DateTime.Now);
            liveRun = DateTime.UtcNow.Ticks;
            Subscribe();
        }

        /// <summary>Writes the file at most once every 5 s (end of every round, and when the live stops).</summary>
        public static void Save() => Save(false);

        /// <summary>Writes the file; <paramref name="force"/> skips the 5 s throttle (a skipped write is done by the next call).</summary>
        public static void Save(bool force)
        {
            if (!loaded) return; // nothing loaded: never write an empty list over the file
            float now = Time.unscaledTime;
            if (!force && now - lastSave < SaveInterval)
            {
                pendingSave = true;
                return;
            }
            lastSave = now;
            pendingSave = false;
            Write();
        }

        /// <summary>Day number of a live: two runs of the live mode the same show day are one live for attendance.</summary>
        public static int ShowDay(DateTime localTime) =>
            (int)(localTime.AddHours(-ShowDayRolloverHours).Date.Ticks / TimeSpan.TicksPerDay);

        // ---------- Profiles ----------

        /// <summary>
        /// The viewer's profile (created on first sight, name kept up to date). Reading it does NOT count attendance: the
        /// live's events do (<see cref="BeginLive"/>). Use <see cref="Peek"/> for lookups that shouldn't create one.
        /// </summary>
        public static LiveProfile Get(LiveViewer viewer)
        {
            var p = GetOrCreate(viewer);
            if (p == null) return new LiveProfile { id = "" }; // no id: a throwaway, never saved
            Refresh(p, viewer);
            return p;
        }

        /// <summary>The viewer's profile if the game knows them, else null (e.g. "Arrived" announcements of regulars).</summary>
        public static LiveProfile Peek(LiveViewer viewer)
        {
            if (viewer == null || string.IsNullOrEmpty(viewer.id)) return null;
            EnsureLoaded();
            return profiles.TryGetValue(viewer.id, out var p) ? p : null;
        }

        /// <summary>True on the viewer's very first live (or unknown): the recap's "MEILLEUR NOUVEAU".</summary>
        public static bool IsNewcomer(LiveViewer viewer)
        {
            var p = Peek(viewer);
            return p == null || p.lives <= 1;
        }

        /// <summary>Round end: adds the round's kills (and a crown) to the viewer's record over every live.</summary>
        public static void RecordRound(LiveViewer viewer, int kills, bool crowned)
        {
            var p = GetOrCreate(viewer);
            if (p == null) return;
            kills = Mathf.Max(0, kills);
            p.totalKills += kills;
            if (kills > p.bestRoundKills) p.bestRoundKills = kills;
            if (crowned) p.crowns++;
        }

        /// <summary>
        /// For a viewer under contract: the weapon levels their gifts bought in this live, as a running total (call it at
        /// every round end, it replaces this live's share instead of adding it again). Ignored without a contract.
        /// </summary>
        public static void KeepSponsorLevels(LiveViewer viewer, int boughtThisLive)
        {
            if (!UnderContract(viewer)) return;
            var p = GetOrCreate(viewer);
            if (p == null) return;
            int before = p.savedSponsorLevels - (p.sponsorRun == liveRun ? p.sponsorLevelsLive : 0);
            p.sponsorRun = liveRun;
            p.sponsorLevelsLive = Mathf.Max(0, boughtThisLive);
            p.savedSponsorLevels = Mathf.Max(0, before) + p.sponsorLevelsLive;
        }

        // ---------- Ranks and contract ----------

        /// <summary>0 = nobody yet, 1 Habitué (3 lives), 2 Favori du public (6), 3 Vétéran (15), 4 Légende du show (30).</summary>
        public static int RankIndex(LiveProfile p) => p == null ? 0 : RankFor(p.lives);

        /// <summary>"" for rank 0, else the rank's name.</summary>
        public static string RankName(int rank) => rank >= 0 && rank < RankNames.Length ? RankNames[rank] : "";

        static int RankFor(int lives)
        {
            int rank = 0;
            for (int i = 1; i < RankLives.Length; i++)
                if (lives >= RankLives[i]) rank = i;
            return rank;
        }

        /// <summary>
        /// "Sous contrat": their candidate is theirs from one live to the next. Fan club member or subscriber (now, or seen
        /// once before), or 300 coins given over every live, this one included.
        /// </summary>
        public static bool UnderContract(LiveViewer viewer)
        {
            if (viewer == null) return false;
            if (viewer.fanClub || viewer.subscriber) return true;
            var p = Peek(viewer);
            int coins = Mathf.Max(p != null ? p.totalCoins : 0, viewer.coinsThisLive);
            return coins >= ContractCoins || (p != null && (p.fanClub || p.subscriber));
        }

        /// <summary>Weapon levels the candidate starts every round with, from the contract (0 without one, 6 at most).</summary>
        public static int StartingLevels(LiveViewer viewer)
        {
            if (!UnderContract(viewer)) return 0;
            var p = Peek(viewer);
            // Only what earlier lives saved: this live's gifts already count in full through Candidate.SponsorLevels.
            int earlier = p == null ? 0 : p.savedSponsorLevels - (p.sponsorRun == liveRun ? p.sponsorLevelsLive : 0);
            return Levels(RankIndex(p), Mathf.Max(0, earlier));
        }

        /// <summary>
        /// For the ones without a contract (the "join the fan club" nudge): what <see cref="StartingLevels"/> would give
        /// them next live, at their rank now, if they were under contract with this live's sponsor levels saved.
        /// </summary>
        public static int WouldKeepLevels(LiveViewer viewer, int sponsorLevelsThisLive)
        {
            if (viewer == null) return 0;
            var p = Peek(viewer);
            int saved = (p != null ? p.savedSponsorLevels : 0) + Mathf.Max(0, sponsorLevelsThisLive);
            return Levels(RankIndex(p), saved);
        }

        static int Levels(int rank, int savedSponsorLevels) =>
            Mathf.Min(MaxStartingLevels, rank + ContractBonus + Mathf.Max(0, savedSponsorLevels) / LevelsPerStartingLevel);

        // ---------- HUD numbers ----------

        /// <summary>Cheap numbers for the HUD (no allocation).</summary>
        public readonly struct ProfileStats
        {
            /// <summary>Viewers the game remembers, every live included.</summary>
            public readonly int known;
            /// <summary>Viewers who commented, liked or gave in this live.</summary>
            public readonly int present;
            /// <summary>Present viewers with a presence rank (3 lives or more).</summary>
            public readonly int regulars;
            /// <summary>Present viewers on their very first live.</summary>
            public readonly int newcomers;

            public ProfileStats(int known, int present, int regulars, int newcomers)
            {
                this.known = known;
                this.present = present;
                this.regulars = regulars;
                this.newcomers = newcomers;
            }
        }

        public static ProfileStats Stats => new(profiles.Count, present.Count, regularsPresent, newcomersPresent);

        // ---------- Attendance (live events) ----------

        static void Subscribe()
        {
            Unsubscribe();
            subscribed = true;
            // BeginLive runs before LiveRound / LiveGifts / the HUD subscribe: attendance, rank and coins are settled
            // before they read them (a candidate's starting levels, "sous contrat" after a big gift).
            LiveEvents.Joined += OnJoined;
            LiveEvents.Commented += OnCommented;
            LiveEvents.Liked += OnLiked;
            LiveEvents.Gifted += OnGifted;
            LiveEvents.Arrived += OnArrived;
            LiveEvents.JoinedFanClub += OnContractNews;
            LiveEvents.Subscribed += OnSubscribed;
            Application.quitting += OnQuitting;
        }

        static void Unsubscribe()
        {
            if (!subscribed) return;
            subscribed = false;
            LiveEvents.Joined -= OnJoined;
            LiveEvents.Commented -= OnCommented;
            LiveEvents.Liked -= OnLiked;
            LiveEvents.Gifted -= OnGifted;
            LiveEvents.Arrived -= OnArrived;
            LiveEvents.JoinedFanClub -= OnContractNews;
            LiveEvents.Subscribed -= OnSubscribed;
            Application.quitting -= OnQuitting;
        }

        // We are the first listener of these events: an exception here would cut the others off (no candidate would
        // enter), so every handler swallows and logs.
        static void OnJoined(LiveViewer v)
        {
            try { Attend(v); }
            catch (Exception e) { Debug.LogException(e); }
        }

        static void OnCommented(LiveViewer v, string text)
        {
            try { Attend(v); }
            catch (Exception e) { Debug.LogException(e); }
        }

        static void OnLiked(LiveViewer v, int count)
        {
            try { Attend(v); }
            catch (Exception e) { Debug.LogException(e); }
        }

        static void OnGifted(LiveGift gift)
        {
            try
            {
                var p = gift != null ? Attend(gift.viewer) : null;
                if (p != null) p.totalCoins += gift.TotalCoins;
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>Just opening the live: no attendance, no new profile (lurkers aren't saved); known ones get their name updated.</summary>
        static void OnArrived(LiveViewer v)
        {
            try
            {
                var p = Peek(v);
                if (p != null) Refresh(p, v);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>Fan club join / subscription: remembered at once (that's the contract), attendance comes with their actions.</summary>
        static void OnContractNews(LiveViewer v)
        {
            try
            {
                var p = GetOrCreate(v);
                if (p != null) Refresh(p, v);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        static void OnSubscribed(LiveViewer v, int months) => OnContractNews(v);

        static void OnQuitting() => Save(true);

        /// <summary>The viewer did something: the first time in this live counts the live (lives, streak, rank up).</summary>
        static LiveProfile Attend(LiveViewer v)
        {
            var p = GetOrCreate(v);
            if (p == null) return null;
            Refresh(p, v);
            if (!present.Add(p.id)) return p;

            int before = RankIndex(p);
            if (p.lastLiveDay != liveDay)
            {
                int gap = liveDay - p.lastLiveDay;
                p.streak = p.lastLiveDay > 0 && gap > 0 && gap <= StreakGapDays ? p.streak + 1 : 1;
                p.lives++;
                p.lastLiveDay = liveDay;
            }
            // else: a second run of the live mode the same day, already counted.

            int after = RankIndex(p);
            if (after >= 1) regularsPresent++;
            if (p.lives <= 1) newcomersPresent++;
            if (after > before) RaiseRankedUp(v, after);
            return p;
        }

        static void RaiseRankedUp(LiveViewer v, int rank)
        {
            try { RankedUp?.Invoke(v, rank); }
            catch (Exception e) { Debug.LogException(e); }
        }

        static LiveProfile GetOrCreate(LiveViewer v)
        {
            if (v == null || string.IsNullOrEmpty(v.id)) return null;
            EnsureLoaded();
            if (!profiles.TryGetValue(v.id, out var p))
            {
                p = new LiveProfile { id = v.id, name = v.name, platform = v.platform };
                profiles.Add(v.id, p);
            }
            return p;
        }

        /// <summary>Name, platform and the contract badges, from what the platform says right now.</summary>
        static void Refresh(LiveProfile p, LiveViewer v)
        {
            if (!string.IsNullOrEmpty(v.name)) p.name = v.name;
            if (!string.IsNullOrEmpty(v.platform)) p.platform = v.platform;
            if (v.fanClub) p.fanClub = true;
            if (v.subscriber) p.subscriber = true;
        }

        // ---------- File ----------

        static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            profiles.Clear();

            string path = FilePath;
            var main = Read(path, out var file);
            if (main == ReadResult.Ok)
            {
                Fill(file);
                Debug.Log($"[SURVIS] Profils chargés : {profiles.Count} spectateurs ({path}).");
                return;
            }
            if (main == ReadResult.Unreadable)
            {
                // Locked or no permission: the file may be fine, so this session must never write over it.
                readOnly = true;
                Debug.LogError($"[SURVIS] Profils : lecture impossible de {path}. Rien ne sera écrit pendant ce live, pour ne pas l'écraser.");
                return;
            }
            if (main == ReadResult.Corrupt && !KeepAside(path)) readOnly = true;

            // Missing or broken: the previous save (.bak) is the next best thing.
            var backup = Read(path + ".bak", out file);
            if (backup == ReadResult.Ok)
            {
                Fill(file);
                Debug.LogWarning($"[SURVIS] Profils : fichier {(main == ReadResult.Missing ? "absent" : "abîmé")}, sauvegarde précédente rechargée ({profiles.Count} spectateurs).");
            }
            else if (main == ReadResult.Missing && backup == ReadResult.Missing)
                Debug.Log($"[SURVIS] Profils : pas encore de fichier, premier live ({path}).");
            else
                Debug.LogWarning("[SURVIS] Profils illisibles (fichier et sauvegarde) : on repart de zéro. Le fichier abîmé est gardé à côté.");
        }

        enum ReadResult { Ok, Missing, Corrupt, Unreadable }

        static ReadResult Read(string path, out ProfileFile file)
        {
            file = null;
            string json;
            try
            {
                if (!File.Exists(path)) return ReadResult.Missing;
                json = File.ReadAllText(path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SURVIS] Profils : {path} : {e.Message}");
                return ReadResult.Unreadable;
            }
            try { file = JsonUtility.FromJson<ProfileFile>(json); }
            catch (Exception e)
            {
                Debug.LogWarning($"[SURVIS] Profils : {path} abîmé ({e.Message}).");
                return ReadResult.Corrupt;
            }
            return file != null && file.profiles != null ? ReadResult.Ok : ReadResult.Corrupt;
        }

        static void Fill(ProfileFile file)
        {
            foreach (var p in file.profiles)
            {
                if (p == null || string.IsNullOrEmpty(p.id)) continue;
                // A duplicated id (hand-edited file): keep the one with the most history.
                if (profiles.TryGetValue(p.id, out var old) && old.lives >= p.lives) continue;
                profiles[p.id] = p;
            }
        }

        /// <summary>Renames a broken file so nothing overwrites it (the owner may want it back). False if it couldn't.</summary>
        static bool KeepAside(string path)
        {
            string kept = Path.Combine(Path.GetDirectoryName(path) ?? "",
                Path.GetFileNameWithoutExtension(path) + $".corrupt-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            try
            {
                File.Move(path, kept);
                Debug.LogWarning($"[SURVIS] Profils : fichier abîmé gardé sous {kept}.");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SURVIS] Profils : impossible de mettre de côté {path} ({e.Message}). Rien ne sera écrit pendant ce live.");
                return false;
            }
        }

        static void Write()
        {
            if (readOnly) return;
            string path = FilePath, tmp = path + ".tmp", bak = path + ".bak";
            try
            {
                writeBuffer.version = FileVersion;
                writeBuffer.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                foreach (var p in profiles.Values)
                    if (!IsEmpty(p)) writeBuffer.profiles.Add(p);
                string json = JsonUtility.ToJson(writeBuffer);
                writeBuffer.profiles.Clear();

                File.WriteAllText(tmp, json);
                if (!File.Exists(path)) File.Move(tmp, path);
                else
                {
                    try { File.Replace(tmp, path, bak); } // one atomic swap, the old file becomes the .bak
                    catch (Exception)
                    {
                        // Some file systems can't replace: same result, in steps (the .bak is there before the swap).
                        File.Copy(path, bak, true);
                        File.Copy(tmp, path, true);
                        File.Delete(tmp);
                    }
                }
            }
            catch (Exception e)
            {
                writeBuffer.profiles.Clear();
                Debug.LogWarning($"[SURVIS] Profils : écriture impossible ({e.Message}).");
            }
        }

        /// <summary>Nothing worth keeping (a profile only looked up, never active): left out of the file.</summary>
        static bool IsEmpty(LiveProfile p) =>
            p.lives <= 0 && p.totalCoins <= 0 && p.totalKills <= 0 && p.crowns <= 0 && p.savedSponsorLevels <= 0 &&
            !p.fanClub && !p.subscriber && string.IsNullOrEmpty(p.weapon);
    }
}
