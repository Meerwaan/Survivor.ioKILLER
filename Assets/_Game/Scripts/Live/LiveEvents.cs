using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    /// <summary>A spectator of the live, as the platform names them.</summary>
    public class LiveViewer
    {
        /// <summary>
        /// Stable key: "<platform>:<platform id>" (TikTok's numeric user id, Twitch's user-id). It stays the same when
        /// the display name changes, and two platforms never collide.
        /// </summary>
        public string id;
        public string name;
        /// <summary>The platform's @handle when it differs from the display name (TikTok uniqueId): "duel @handle" finds them.</summary>
        public string handle;
        /// <summary>"tiktok", "twitch" or "sim" (the keyboard simulator).</summary>
        public string platform = "sim";
        /// <summary>Name color on screen (picked from the id, so a viewer keeps it).</summary>
        public Color color;
        /// <summary>Time.unscaledTime of the viewer's last action.</summary>
        public float lastSeen;
        public string lastComment;

        // ---------- What the platform says about them (updated on every event that carries it) ----------

        /// <summary>Member of the creator's fan club (TikTok) — a Twitch subscriber counts too. Unlocks "sous contrat".</summary>
        public bool fanClub;
        /// <summary>Fan club level when the platform sends it (0 = unknown).</summary>
        public int fanClubLevel;
        /// <summary>Paying subscriber (TikTok LIVE Subscription, Twitch sub).</summary>
        public bool subscriber;
        public bool follower;
        public bool moderator;

        // ---------- This live ----------

        /// <summary>Gift value given in this live, in TikTok coins (Twitch Bits and subs are converted, see LiveEvents.Gift).</summary>
        public int coinsThisLive;
        /// <summary>Likes sent in this live.</summary>
        public int likesThisLive;
        /// <summary>The viewer has a candidate (or a spot in the queue): they commented or gave a gift.</summary>
        public bool playing;
        /// <summary>
        /// Played at least once in this live. An idle candidate that gave its spot up comes back with any message (the
        /// weapon rule, <see cref="LiveEvents.JoinByComment"/>, is for the first entry only).
        /// </summary>
        public bool joinedOnce;
    }

    /// <summary>What a platform knows about a user on one event. Null fields = not sent, keep the old value.</summary>
    public struct LiveUserInfo
    {
        public string platform;
        /// <summary>The platform's own user id (numeric for TikTok and Twitch). LiveEvents adds the platform prefix.</summary>
        public string userId;
        public string name;
        /// <summary>The @handle (TikTok uniqueId), null when not sent.</summary>
        public string handle;
        public bool? fanClub;
        public int? fanClubLevel;
        public bool? subscriber;
        public bool? follower;
        public bool? moderator;

        public LiveUserInfo(string platform, string userId, string name)
        {
            this.platform = platform;
            this.userId = userId;
            this.name = name;
            handle = null;
            fanClub = subscriber = follower = moderator = null;
            fanClubLevel = null;
        }
    }

    /// <summary>One gift (a whole combo counts once: the adapters send it when the combo ends).</summary>
    public class LiveGift
    {
        public LiveViewer viewer;
        /// <summary>Platform's gift name ("Rose", "Galaxy", "Bits", "Sub"...), shown in the alert.</summary>
        public string giftName;
        /// <summary>How many of it (a combo of 10 roses = 10).</summary>
        public int count;
        /// <summary>Value of ONE of it, in TikTok coins.</summary>
        public int coinsEach;
        public int TotalCoins => Mathf.Max(0, coinsEach) * Mathf.Max(1, count);
    }

    /// <summary>
    /// The live event bus (Docs/ModeLive.md section 11). Every platform adapter pushes here: the keyboard simulator,
    /// the TikTok bridge, Twitch chat. The game only listens here, so a platform can change without touching it.
    ///
    /// THREADS: the public entry points (Comment, Like, Gift...) must run on Unity's main thread. A network adapter
    /// that reads on a background thread wraps its calls in <see cref="Post"/>; LiveMode pumps the queue every frame.
    /// </summary>
    public static class LiveEvents
    {
        /// <summary>A viewer starts playing (first comment or first gift of this live): their candidate enters.</summary>
        public static event Action<LiveViewer> Joined;
        /// <summary>Any comment, the first one included (after <see cref="Joined"/>).</summary>
        public static event Action<LiveViewer, string> Commented;
        /// <summary>A viewer opens the live (TikTok "member" event). They do not play yet: regulars get announced.</summary>
        public static event Action<LiveViewer> Arrived;
        /// <summary>A batch of likes (taps) from one viewer.</summary>
        public static event Action<LiveViewer, int> Liked;
        /// <summary>A gift (after <see cref="Joined"/> when it is the viewer's first action).</summary>
        public static event Action<LiveGift> Gifted;
        public static event Action<LiveViewer> Followed;
        public static event Action<LiveViewer> Shared;
        /// <summary>Joined the fan club (TikTok) — fired once, when the flag turns on.</summary>
        public static event Action<LiveViewer> JoinedFanClub;
        /// <summary>A paid subscription (months = cumulative months when known, else 1). The gift value comes as a Gifted too.</summary>
        public static event Action<LiveViewer, int> Subscribed;
        /// <summary>Another channel raids this one (Twitch): the raider and how many viewers they bring.</summary>
        public static event Action<LiveViewer, int> Raided;
        /// <summary>The platform's current viewer count.</summary>
        public static event Action<int> ViewerCountChanged;
        /// <summary>A platform adapter connected / lost its connection (platform, connected, message for the log).</summary>
        public static event Action<string, bool, string> ConnectionChanged;

        static readonly Dictionary<string, LiveViewer> viewers = new();
        static readonly ConcurrentQueue<Action> posted = new();

        /// <summary>Every viewer seen in this live.</summary>
        public static IReadOnlyCollection<LiveViewer> Viewers => viewers.Values;
        public static int ViewerCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Joined = null;
            Commented = null;
            Arrived = null;
            Liked = null;
            Gifted = null;
            Followed = null;
            Shared = null;
            JoinedFanClub = null;
            Subscribed = null;
            Raided = null;
            ViewerCountChanged = null;
            ConnectionChanged = null;
            JoinByComment = null;
            viewers.Clear();
            while (posted.TryDequeue(out _)) { }
            ViewerCount = 0;
        }

        static readonly Color[] Palette =
        {
            UIKit.Hex(0xF4C84A), UIKit.Hex(0x5FD08A), UIKit.Hex(0x6EC6FF), UIKit.Hex(0xFF8A65), UIKit.Hex(0xD59CFF),
            UIKit.Hex(0xFFE082), UIKit.Hex(0x80CBC4), UIKit.Hex(0xF48FB1), UIKit.Hex(0xAED581), UIKit.Hex(0xFFB74D),
        };

        // ---------- Threads ----------

        /// <summary>Runs <paramref name="action"/> on the main thread at the next frame (safe from any thread).</summary>
        public static void Post(Action action)
        {
            if (action != null) posted.Enqueue(action);
        }

        /// <summary>LiveMode calls this every frame: runs what the network threads posted.</summary>
        public static void Pump()
        {
            int guard = 0;
            while (guard++ < 500 && posted.TryDequeue(out var a))
            {
                try { a(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        // ---------- Entry points (main thread) ----------

        /// <summary>
        /// Which first comment signs a viewer up (version 8, Docs/ModeLive.md 20): null = any comment; else only the ones
        /// this returns true for (LiveRound: the message names a weapon). A gift always signs up; a viewer who already
        /// played in this live comes back with any message.
        /// </summary>
        public static Func<LiveViewer, string, bool> JoinByComment;

        /// <summary>
        /// A comment. The first comment (one that names a weapon when <see cref="JoinByComment"/> asks for it) or the first
        /// gift of a viewer makes them join. <see cref="Commented"/> fires for every comment, a viewer not playing included.
        /// </summary>
        public static void Comment(LiveUserInfo user, string text)
        {
            var v = Touch(user);
            if (v == null) return;
            v.lastComment = text ?? "";
            if (!v.playing && (v.joinedOnce || JoinByComment == null || JoinByComment(v, v.lastComment))) Play(v);
            Commented?.Invoke(v, v.lastComment);
        }

        /// <summary>Shortcut for the simulator and old code: a comment from a "sim" viewer.</summary>
        public static void Comment(string id, string name, string text) => Comment(new LiveUserInfo("sim", id, name), text);

        public static void Arrive(LiveUserInfo user)
        {
            var v = Touch(user);
            if (v != null) Arrived?.Invoke(v);
        }

        public static void Like(LiveUserInfo user, int count)
        {
            var v = Touch(user);
            if (v == null || count <= 0) return;
            v.likesThisLive += count;
            Liked?.Invoke(v, count);
        }

        /// <summary>
        /// A gift worth <paramref name="coinsEach"/> TikTok coins, <paramref name="count"/> times (send a combo ONCE, at its end).
        /// Twitch: 1 Bit = 1 coin; a sub is converted by the Twitch adapter (LiveConfig has the rates).
        /// </summary>
        public static void Gift(LiveUserInfo user, string giftName, int coinsEach, int count)
        {
            var v = Touch(user);
            if (v == null) return;
            var gift = new LiveGift { viewer = v, giftName = giftName ?? "Cadeau", coinsEach = Mathf.Max(0, coinsEach), count = Mathf.Max(1, count) };
            v.coinsThisLive += gift.TotalCoins;
            Play(v);
            Gifted?.Invoke(gift);
        }

        public static void Follow(LiveUserInfo user)
        {
            user.follower = true;
            var v = Touch(user);
            if (v != null) Followed?.Invoke(v);
        }

        public static void Share(LiveUserInfo user)
        {
            var v = Touch(user);
            if (v != null) Shared?.Invoke(v);
        }

        public static void Subscribe(LiveUserInfo user, int months)
        {
            user.subscriber = true;
            user.fanClub = true;
            var v = Touch(user);
            if (v != null) Subscribed?.Invoke(v, Mathf.Max(1, months));
        }

        public static void Raid(LiveUserInfo user, int viewerCount)
        {
            var v = Touch(user);
            if (v != null) Raided?.Invoke(v, Mathf.Max(0, viewerCount));
        }

        public static void SetViewerCount(int count)
        {
            ViewerCount = Mathf.Max(0, count);
            ViewerCountChanged?.Invoke(ViewerCount);
        }

        public static void SetConnection(string platform, bool connected, string message)
        {
            Debug.Log($"[SURVIS] {platform} : {(connected ? "connecté" : "déconnecté")} {message}");
            ConnectionChanged?.Invoke(platform, connected, message ?? "");
        }

        /// <summary>The viewer, if seen in this live (key = "platform:userId").</summary>
        public static LiveViewer Find(string key) => key != null && viewers.TryGetValue(key, out var v) ? v : null;

        // ---------- Internals ----------

        static void Play(LiveViewer v)
        {
            if (v.playing) return;
            v.playing = v.joinedOnce = true;
            Joined?.Invoke(v);
        }

        static LiveViewer Touch(LiveUserInfo user)
        {
            if (string.IsNullOrEmpty(user.userId)) return null;
            string platform = string.IsNullOrEmpty(user.platform) ? "sim" : user.platform;
            string key = platform + ":" + user.userId;
            if (!viewers.TryGetValue(key, out var v))
            {
                v = new LiveViewer { id = key, platform = platform, color = Palette[StableHash(key) % Palette.Length] };
                viewers[key] = v;
            }
            if (!string.IsNullOrEmpty(user.name)) v.name = user.name;
            else if (string.IsNullOrEmpty(v.name)) v.name = user.userId;
            if (!string.IsNullOrEmpty(user.handle)) v.handle = user.handle;
            v.lastSeen = Time.unscaledTime;

            if (user.follower.HasValue) v.follower = v.follower || user.follower.Value;
            if (user.subscriber.HasValue) v.subscriber = user.subscriber.Value;
            if (user.moderator.HasValue) v.moderator = user.moderator.Value;
            if (user.fanClubLevel.HasValue && user.fanClubLevel.Value > 0) v.fanClubLevel = user.fanClubLevel.Value;
            bool club = (user.fanClub ?? v.fanClub) || v.subscriber;
            if (club && !v.fanClub)
            {
                v.fanClub = true;
                JoinedFanClub?.Invoke(v);
            }
            return v;
        }

        /// <summary>FNV-1a: the same number for the same id on every run (string.GetHashCode is not guaranteed to be).</summary>
        public static int StableHash(string s)
        {
            uint h = 2166136261;
            for (int i = 0; i < s.Length; i++) h = (h ^ s[i]) * 16777619;
            return (int)(h & 0x7fffffff);
        }
    }
}
