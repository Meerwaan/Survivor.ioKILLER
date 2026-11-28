using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace Survivor
{
    /// <summary>
    /// Turns TikTok LIVE events into <see cref="ILiveSink"/> calls. Both sources speak the same language: TikFinity's
    /// local socket and our Node bridge (Tools/LiveBridge) send {"event": "chat", "data": {...}} with the FLAT field
    /// names of tiktok-live-connector 1.x (userId, uniqueId, nickname, followRole, isSubscriber, teamMemberLevel,
    /// giftType, diamondCount, repeatCount, repeatEnd...). The bridge also sends {"event": "status"} about its own
    /// TikTok connection. Every field is guarded: they vary between versions, and a missing one must never cost an event.
    ///
    /// Gift combos reach the game ONCE with their final count (Docs/ModeLive.md 14.2): a streakable gift (giftType 1)
    /// sends an event per tap and a last one with repeatEnd, so it is held until repeatEnd, or closed after 6 s of
    /// silence with the highest count seen (TikTok sometimes never sends the end). Duplicates are dropped by msgId and
    /// by combo (userId, giftId, groupId): a late end or a re-sent event only ever adds what was not counted yet.
    ///
    /// Connection rule: an open socket does not prove TikFinity is attached to a live, so "connected" is reported when
    /// the first real event arrives (or when the bridge says so), "disconnected" on streamEnd / socket loss.
    ///
    /// Thread-safe (one lock): the socket task calls <see cref="HandleMessage"/>, a timer calls <see cref="Tick"/>.
    /// Pure C# (no UnityEngine) so it can be tested outside the editor.
    /// </summary>
    public sealed class TikTokEvents
    {
        public const string Platform = "tiktok";
        /// <summary>Platform name in LiveEvents.SetConnection.</summary>
        public const string ConnectionName = "TikTok";
        /// <summary>The 1-coin gift a viewer sends to join the creator's fan club.</summary>
        public const string FanClubGift = "Heart Me";
        public const string SubGiftName = "Super Fan";

        const long ComboTimeoutMs = 6000;
        const long ComboMemoryMs = 60000;
        const long ShareRepeatMs = 3000;
        const long SubRepeatMs = 10000;
        const int IdMemory = 4096;

        sealed class Combo
        {
            public LiveUserInfo user;
            public string name;
            public int coins;
            /// <summary>Highest repeatCount seen.</summary>
            public int max;
            /// <summary>Count already sent to the game.</summary>
            public int sent;
            public bool open;
            public long at;
        }

        readonly ILiveSink sink;
        readonly int subValue;
        readonly string source;
        readonly object gate = new object();
        readonly Stopwatch clock = Stopwatch.StartNew();

        readonly Dictionary<string, Combo> combos = new();
        readonly List<string> scratch = new();
        readonly HashSet<string> seen = new();
        readonly Queue<string> seenOrder = new();
        readonly HashSet<string> followed = new();
        readonly Dictionary<string, long> lastShare = new();
        readonly Dictionary<string, long> lastSub = new();
        long lastTotalLikes = -1;
        long lastEventAt = -1;
        bool live;
        volatile string status = "";

        /// <param name="subValue">Coins a Super Fan / subscription counts for (LiveConfig.tiktokSubValue).</param>
        /// <param name="sourceLabel">"TikFinity" or "le pont", for the messages.</param>
        public TikTokEvents(ILiveSink sink, int subValue, string sourceLabel)
        {
            this.sink = sink;
            this.subValue = Math.Max(0, subValue);
            source = sourceLabel ?? "TikTok";
        }

        /// <summary>Events are flowing from a live (or the bridge says it is connected to one).</summary>
        public bool Live { get { lock (gate) return live; } }

        /// <summary>Last status line (the bridge's own words while it retries), for a HUD or a log.</summary>
        public string Status => status;

        /// <summary>
        /// Seconds since the last event from the live (any viewer event or viewer count), -1 before the first one.
        /// The operator panel uses it: a source that silently lost the live still has its socket open. Any thread.
        /// </summary>
        public float SecondsSinceLastEvent
        {
            get
            {
                long at = Interlocked.Read(ref lastEventAt);
                return at < 0 ? -1f : (Now - at) / 1000f;
            }
        }

        long Now => clock.ElapsedMilliseconds;

        // ---------- Socket lifecycle (called by the adapter) ----------

        public void SocketOpened(string url)
        {
            lock (gate)
            {
                live = false;
                status = $"relais {source} ouvert ({url}), en attente d'événements du live";
                sink.Connection(ConnectionName, false, status);
            }
        }

        /// <summary>The socket dropped: open combos are closed (sent) now, the connection is reported lost.</summary>
        public void SocketClosed(string reason)
        {
            lock (gate)
            {
                CloseCombos(true);
                status = reason ?? "";
                if (!live) return;
                live = false;
                sink.Connection(ConnectionName, false, status);
            }
        }

        /// <summary>About once a second: closes the combos that never got their end, forgets the old ones.</summary>
        public void Tick()
        {
            lock (gate) CloseCombos(false);
        }

        // ---------- Messages ----------

        /// <summary>One text message from the socket. Unknown or broken messages are ignored.</summary>
        public void HandleMessage(string json)
        {
            var root = MiniJson.ParseObject(json);
            if (root == null) return;
            string ev = MiniJson.Str(root, "event");
            if (string.IsNullOrEmpty(ev)) return;
            var data = MiniJson.Obj(root, "data") ?? root;
            lock (gate) Handle(ev, data);
        }

        void Handle(string ev, Dictionary<string, object> d)
        {
            switch (ev)
            {
                case "status": // our bridge, about its own TikTok connection
                {
                    string message = MiniJson.Str(d, "message") ?? "";
                    SetLive(MiniJson.Bool(d, "connected") ?? false, message);
                    status = message;
                    return;
                }
                case "connected": SetLive(true, $"connecté au live ({source})"); return;
                case "disconnected": SetLive(false, $"déconnecté du live ({source})"); return;
                case "streamEnd": SetLive(false, "le live est terminé"); return;
                case "roomUser":
                {
                    EventArrived();
                    int? viewers = MiniJson.Int(d, "viewerCount") ?? MiniJson.Int(d, "totalUser");
                    if (viewers.HasValue && viewers.Value >= 0) sink.ViewerCount(viewers.Value);
                    return;
                }
                case "chat": case "gift": case "like": case "member": case "follow": case "share": case "social":
                case "subscribe": case "superFan": case "superFanJoin":
                    break;
                default: return; // TikFinity forwards many other kinds (emote, envelope, battles...)
            }

            if (!ReadUser(d, out var user)) return;
            EventArrived();
            string msgId = MiniJson.Str(d, "msgId") ?? MiniJson.Str(MiniJson.Obj(d, "common"), "msgId");

            switch (ev)
            {
                case "chat":
                    if (Seen("chat", msgId)) return;
                    sink.Comment(user, MiniJson.Str(d, "comment") ?? MiniJson.Str(d, "content") ?? "");
                    return;
                case "gift":
                    OnGift(d, user, msgId);
                    return;
                case "like":
                    if (Seen("like", msgId)) return;
                    OnLike(d, user);
                    return;
                case "member":
                    // Someone opens the live (actionId 1 in tiktok-live-connector 1.x; other values are not
                    // documented). Every member event counts: an arrival only ever announces a regular, once per live.
                    if (Seen("member", msgId)) return;
                    sink.Arrive(user);
                    return;
                case "follow":
                    if (!Seen("social", msgId)) OnFollow(user);
                    return;
                case "share":
                    if (!Seen("social", msgId)) OnShare(user);
                    return;
                case "social":
                {
                    if (Seen("social", msgId)) return;
                    string kind = (MiniJson.Str(d, "displayType") ?? MiniJson.Str(d, "label") ?? "").ToLowerInvariant();
                    if (kind.Contains("follow")) OnFollow(user);
                    else if (kind.Contains("share")) OnShare(user);
                    return;
                }
                default: // subscribe, superFan, superFanJoin (Super Fan replaced LIVE Subscription in 2025)
                    if (Seen("sub", msgId)) return;
                    OnSubscribe(d, user);
                    return;
            }
        }

        void SetLive(bool on, string message)
        {
            if (live == on) return;
            live = on;
            if (!on) CloseCombos(true);
            sink.Connection(ConnectionName, on, message);
        }

        /// <summary>A real live event: the source is attached to a live.</summary>
        void EventArrived()
        {
            Interlocked.Exchange(ref lastEventAt, Now);
            if (live) return;
            live = true;
            status = $"événements reçus ({source})";
            sink.Connection(ConnectionName, true, status);
        }

        // ---------- Users ----------

        /// <summary>
        /// The viewer of an event. Flat fields first (TikFinity, the bridge), the nested "user" object as a fallback.
        /// Flags only go out when the event carries them (null = keep what LiveEvents knows); subscriber only ever
        /// goes out as true, because isSubscriber may describe the retired LIVE Subscription and must not undo a Super Fan.
        /// </summary>
        static bool ReadUser(Dictionary<string, object> d, out LiveUserInfo user)
        {
            var u = MiniJson.Obj(d, "user");
            string id = First(MiniJson.Str(d, "userId"), MiniJson.Str(u, "userId"));
            string handle = First(MiniJson.Str(d, "uniqueId"), MiniJson.Str(u, "uniqueId"));
            string nick = First(MiniJson.Str(d, "nickname"), MiniJson.Str(u, "nickname"));
            if (string.IsNullOrEmpty(id) || id == "0")
            {
                if (string.IsNullOrEmpty(handle))
                {
                    user = default;
                    return false;
                }
                id = "@" + handle; // no numeric id in this event: the handle still keeps the viewer apart
            }
            // The nickname as TikTok shows it, unless the HUD fonts can't draw it (only emoji, Arabic / Hebrew drawn
            // reversed and unjoined, Chinese...): then the @handle, always plain letters, that the viewer knows too.
            string name = Readable(nick) ? nick.Trim() : !string.IsNullOrEmpty(handle) ? handle
                : !string.IsNullOrWhiteSpace(nick) ? nick.Trim() : id;
            user = new LiveUserInfo(Platform, id, name);
            if (!string.IsNullOrEmpty(handle)) user.handle = handle; // "duel @handle" (LiveRivalry)

            // tiktok-live-connector 2.x nests the relation to the creator in "userIdentity" and the fan club in
            // "user.fansClub.data": read as a fallback, in case the source ever sends that shape.
            var ident = MiniJson.Obj(d, "userIdentity") ?? MiniJson.Obj(u, "userIdentity");
            var fans = MiniJson.Obj(u, "fansClub");
            fans = MiniJson.Obj(fans, "data") ?? fans;

            bool? subscriber = MiniJson.Bool(d, "isSubscriber") ?? MiniJson.Bool(u, "isSubscriber") ?? MiniJson.Bool(ident, "isSubscriberOfAnchor");
            bool? moderator = MiniJson.Bool(d, "isModerator") ?? MiniJson.Bool(u, "isModerator") ?? MiniJson.Bool(ident, "isModeratorOfAnchor");
            int? followRole = MiniJson.Int(d, "followRole") ?? MiniJson.Int(u, "followRole");
            if (!followRole.HasValue && ident != null)
            {
                if (MiniJson.Bool(ident, "isMutualFollowingWithAnchor") == true) followRole = 2;
                else followRole = MiniJson.Bool(ident, "isFollowerOfAnchor") is bool f ? (f ? 1 : 0) : (int?)null;
            }
            int? level = MiniJson.Int(d, "teamMemberLevel") ?? MiniJson.Int(u, "teamMemberLevel") ?? MiniJson.Int(fans, "level");

            // Badges, when the summary fields are missing (badgeSceneType 1 = moderator, 4 / 7 = subscriber, 10 = fan club).
            var badges = MiniJson.List(d, "userBadges") ?? MiniJson.List(u, "userBadges");
            if (badges != null && (!subscriber.HasValue || !moderator.HasValue || !level.HasValue))
            {
                bool badgeSub = false, badgeMod = false;
                int badgeLevel = 0;
                foreach (var item in badges)
                {
                    if (!(item is Dictionary<string, object> b)) continue;
                    int scene = MiniJson.Int(b, "badgeSceneType") ?? -1;
                    string type = (MiniJson.Str(b, "type") ?? "").ToLowerInvariant();
                    if (scene == 1 || type.Contains("moderator")) badgeMod = true;
                    if (scene == 4 || scene == 7) badgeSub = true;
                    if (scene == 10) badgeLevel = Math.Max(1, MiniJson.Int(b, "level") ?? 1);
                }
                subscriber ??= badgeSub ? true : (bool?)null;
                moderator ??= badgeMod;
                level ??= badgeLevel > 0 ? badgeLevel : (int?)null;
            }

            if (subscriber == true) user.subscriber = true;
            if (moderator.HasValue) user.moderator = moderator.Value;
            if (followRole.HasValue) user.follower = followRole.Value >= 1; // 1 follower, 2 friend
            if (level.HasValue)
            {
                user.fanClub = level.Value > 0;
                if (level.Value > 0) user.fanClubLevel = level.Value;
            }
            return true;
        }

        static string First(string a, string b) => !string.IsNullOrEmpty(a) ? a : !string.IsNullOrEmpty(b) ? b : null;

        /// <summary>
        /// True when the nickname has a letter or digit the HUD fonts draw (Latin, Greek, Cyrillic, or the "fancy"
        /// mathematical letters ChatFilter maps back to plain ones) and no right-to-left script (Unity's text draws it
        /// reversed and unjoined). Thread-safe (no shared state): it runs on the socket thread.
        /// </summary>
        static bool Readable(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return false;
            bool any = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    int cp = char.ConvertToUtf32(c, s[i + 1]);
                    if ((cp >= 0x1D400 && cp <= 0x1D6A3) || (cp >= 0x1D7CE && cp <= 0x1D7FF)) any = true; // 𝐀 𝓐 𝔸 𝟏...
                    i++;
                    continue;
                }
                if ((c >= '֐' && c <= 'ࣿ') || (c >= 'יִ' && c <= '﷿') || (c >= 'ﹰ' && c <= '﻿')) return false;
                if (!char.IsLetterOrDigit(c)) continue;
                if (c < '֐' || (c >= 'ᴀ' && c <= '῿') || (c >= '０' && c <= 'ｚ')) any = true;
            }
            return any;
        }

        // ---------- Gifts ----------

        void OnGift(Dictionary<string, object> d, LiveUserInfo user, string msgId)
        {
            var details = MiniJson.Obj(d, "giftDetails");
            string giftId = First(MiniJson.Str(d, "giftId"), MiniJson.Str(details, "id")) ?? "?";
            string name = First(MiniJson.Str(d, "giftName"), First(MiniJson.Str(details, "giftName"), MiniJson.Str(details, "name")));
            if (string.IsNullOrWhiteSpace(name)) name = "Cadeau";
            int coins = Math.Max(0, MiniJson.Int(d, "diamondCount") ?? MiniJson.Int(details, "diamondCount") ?? 0);
            int type = MiniJson.Int(d, "giftType") ?? MiniJson.Int(details, "giftType") ?? 0;
            int count = Math.Max(1, MiniJson.Int(d, "repeatCount") ?? 1);
            bool end = MiniJson.Bool(d, "repeatEnd") ?? false;
            if (name.Equals(FanClubGift, StringComparison.OrdinalIgnoreCase)) user.fanClub = true;

            if (type != 1) // not streakable: counts at once
            {
                if (!Seen("gift", msgId)) sink.Gift(user, name, coins, count);
                return;
            }

            if (end && Seen("giftEnd", msgId)) return; // the same final event twice
            string key = user.userId + "|" + giftId + "|" + (MiniJson.Str(d, "groupId") ?? "");
            long now = Now;
            if (!combos.TryGetValue(key, out var c))
            {
                c = new Combo { open = true };
                combos[key] = c;
            }
            else if (!c.open)
            {
                if (count > c.sent) c.open = true;                    // it went on after the timeout closed it
                else if (end && count == c.sent) { c.at = now; return; } // the end of a combo already counted
                else { c.open = true; c.max = 0; c.sent = 0; }        // a new combo under the same key
            }
            if (count > c.max) c.max = count;
            c.at = now;
            c.user = user;
            c.name = name;
            c.coins = coins;
            if (end) Close(c);
        }

        void Close(Combo c)
        {
            int n = c.max - c.sent;
            c.sent = c.max;
            c.open = false;
            if (n > 0) sink.Gift(c.user, c.name, c.coins, n);
        }

        /// <summary>Closes the combos silent for 6 s (all of them when <paramref name="all"/>); forgets those closed a minute ago.</summary>
        void CloseCombos(bool all)
        {
            if (combos.Count == 0) return;
            long now = Now;
            scratch.Clear();
            foreach (var pair in combos)
            {
                var c = pair.Value;
                if (c.open && (all || now - c.at > ComboTimeoutMs)) Close(c);
                else if (!c.open && now - c.at > ComboMemoryMs) scratch.Add(pair.Key);
            }
            foreach (var key in scratch) combos.Remove(key);
        }

        // ---------- Likes, follows, shares, subs ----------

        void OnLike(Dictionary<string, object> d, LiveUserInfo user)
        {
            int? batch = MiniJson.Int(d, "likeCount") ?? MiniJson.Int(d, "count");
            long? total = MiniJson.Long(d, "totalLikeCount") ?? MiniJson.Long(d, "total");
            int count;
            if (batch.HasValue && batch.Value > 0) count = batch.Value;
            else if (total.HasValue && lastTotalLikes >= 0 && total.Value > lastTotalLikes)
                count = (int)Math.Min(100, total.Value - lastTotalLikes); // room total: a rough fallback, capped
            else count = 1; // a like event is at least one tap
            if (total.HasValue && total.Value > lastTotalLikes) lastTotalLikes = total.Value;
            sink.Like(user, count);
        }

        /// <summary>Once per viewer per session: a follow comes as "social" and "follow", and unfollow / refollow is not a new gift.</summary>
        void OnFollow(LiveUserInfo user)
        {
            if (followed.Count > 100000) followed.Clear();
            if (followed.Add(user.userId)) sink.Follow(user);
        }

        void OnShare(LiveUserInfo user)
        {
            if (Repeated(lastShare, user.userId, ShareRepeatMs)) return;
            sink.Share(user);
        }

        void OnSubscribe(Dictionary<string, object> d, LiveUserInfo user)
        {
            // subscribe, superFan and superFanJoin can all describe the same act: one per viewer per 10 s.
            if (Repeated(lastSub, user.userId, SubRepeatMs)) return;
            int months = Math.Max(1, MiniJson.Int(d, "subMonth") ?? 1);
            sink.Subscribe(user, months);
            sink.Gift(user, SubGiftName, subValue, 1);
        }

        bool Repeated(Dictionary<string, long> last, string id, long windowMs)
        {
            long now = Now;
            if (last.TryGetValue(id, out var t) && now - t < windowMs) return true;
            if (last.Count > 5000) last.Clear();
            last[id] = now;
            return false;
        }

        /// <summary>True when this message id was already handled in this category (the last 4096 are remembered).</summary>
        bool Seen(string category, string msgId)
        {
            if (string.IsNullOrEmpty(msgId) || msgId == "0") return false;
            string key = category + ":" + msgId;
            if (!seen.Add(key)) return true;
            seenOrder.Enqueue(key);
            if (seenOrder.Count > IdMemory) seen.Remove(seenOrder.Dequeue());
            return false;
        }
    }
}
