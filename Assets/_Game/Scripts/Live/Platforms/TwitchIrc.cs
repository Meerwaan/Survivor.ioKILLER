using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Survivor
{
    /// <summary>
    /// Decodes Twitch chat (IRC with the IRCv3 tags and commands capabilities) into <see cref="ILiveSink"/> calls:
    /// messages, Bits, subs, gift subs, raids (Docs/ModeLive.md 14.5). The connection itself is <see cref="TwitchChat"/>;
    /// this class only reads lines and says what the connection must answer (PONG, reconnect).
    ///
    /// Values in TikTok coins: 1 Bit = 1 coin, a sub by its plan (LiveConfig rates). A mass gift ("submysterygift")
    /// counts once, for its giver, with its count; the N "subgift" notices that follow with the same
    /// community-gift-id only make their recipients subscribers. A lone gift sub counts for its giver.
    ///
    /// Not thread-safe: the connection's reading thread is its only user. Pure C# (no UnityEngine), tested outside the editor.
    /// </summary>
    public sealed class TwitchIrc
    {
        public const string Platform = "twitch";
        /// <summary>Platform name in LiveEvents.SetConnection.</summary>
        public const string ConnectionName = "Twitch";

        /// <summary>What the connection must do after a line.</summary>
        public enum Reply
        {
            None,
            /// <summary>Answer "PONG :payload".</summary>
            Pong,
            /// <summary>Twitch restarts the server: reconnect now.</summary>
            Reconnect,
            /// <summary>The channel is joined (our JOIN echoed, or its ROOMSTATE).</summary>
            Joined,
            /// <summary>A server notice worth a warning (payload = its text).</summary>
            Notice,
        }

        /// <summary>One parsed IRC line.</summary>
        public sealed class Message
        {
            public Dictionary<string, string> tags;
            public string prefix;
            public string command;
            /// <summary>Parameters before the trailing one (e.g. "#channel").</summary>
            public string middle;
            /// <summary>The trailing parameter (the chat text), null when absent.</summary>
            public string trailing;

            public string Tag(string key) => tags != null && tags.TryGetValue(key, out var v) ? v : null;
        }

        sealed class MassGift
        {
            public int remaining;
            public long at;
        }

        /// <summary>A mass gift's notices all arrive within seconds; ten minutes is a generous memory.</summary>
        const long MassGiftMemoryMs = 10 * 60 * 1000;

        readonly ILiveSink sink;
        readonly int prime, tier1, tier2, tier3;
        readonly Dictionary<string, MassGift> massGifts = new();
        readonly List<string> scratch = new();
        readonly Stopwatch clock = Stopwatch.StartNew();

        /// <summary>Our anonymous nick (justinfanNNNN), to spot the echo of our own JOIN.</summary>
        public string Nick { get; set; }

        public TwitchIrc(ILiveSink sink, int primeValue, int tier1Value, int tier2Value, int tier3Value)
        {
            this.sink = sink;
            prime = Math.Max(0, primeValue);
            tier1 = Math.Max(0, tier1Value);
            tier2 = Math.Max(0, tier2Value);
            tier3 = Math.Max(0, tier3Value);
        }

        /// <summary>Coins for a sub plan: "Prime", "1000", "2000", "3000" (anything else counts as tier 1).</summary>
        public int PlanValue(string plan)
        {
            if (string.IsNullOrEmpty(plan)) return tier1;
            if (plan.Equals("Prime", StringComparison.OrdinalIgnoreCase)) return prime;
            if (plan == "2000") return tier2;
            if (plan == "3000") return tier3;
            return tier1;
        }

        // ---------- Lines ----------

        /// <summary>Decodes one line from the server and returns what the connection must do.</summary>
        public Reply Handle(string line, out string payload)
        {
            payload = null;
            var m = Parse(line);
            if (m == null) return Reply.None;
            switch (m.command)
            {
                case "PING":
                    payload = m.trailing ?? m.middle ?? "tmi.twitch.tv";
                    return Reply.Pong;
                case "RECONNECT":
                    return Reply.Reconnect;
                case "JOIN":
                    return Nick != null && string.Equals(NickOf(m.prefix), Nick, StringComparison.OrdinalIgnoreCase) ? Reply.Joined : Reply.None;
                case "ROOMSTATE":
                    return Reply.Joined;
                case "NOTICE":
                    payload = m.trailing ?? "";
                    return Reply.Notice;
                case "CAP":
                    if (m.middle != null && m.middle.Contains("NAK"))
                    {
                        payload = "Twitch refuse les tags IRC : pseudos et Bits illisibles";
                        return Reply.Notice;
                    }
                    return Reply.None;
                case "PRIVMSG":
                    OnMessage(m);
                    return Reply.None;
                case "USERNOTICE":
                    OnUserNotice(m);
                    return Reply.None;
                default:
                    return Reply.None;
            }
        }

        /// <summary>
        /// "@tags :prefix COMMAND middle :trailing" (tags and prefix optional). Null for an empty or broken line.
        /// </summary>
        public static Message Parse(string line)
        {
            if (string.IsNullOrEmpty(line)) return null;
            var m = new Message();
            int i = 0, n = line.Length;
            if (line[0] == '@')
            {
                int sp = line.IndexOf(' ');
                if (sp < 0) return null;
                m.tags = ParseTags(line, 1, sp);
                i = sp + 1;
            }
            while (i < n && line[i] == ' ') i++;
            if (i < n && line[i] == ':')
            {
                int sp = line.IndexOf(' ', i);
                if (sp < 0) return null;
                m.prefix = line.Substring(i + 1, sp - i - 1);
                i = sp + 1;
            }
            while (i < n && line[i] == ' ') i++;
            if (i >= n) return null;

            int end = line.IndexOf(' ', i);
            if (end < 0)
            {
                m.command = line.Substring(i);
                return m;
            }
            m.command = line.Substring(i, end - i);
            string rest = line.Substring(end + 1);
            if (rest.StartsWith(":", StringComparison.Ordinal))
            {
                m.middle = "";
                m.trailing = rest.Substring(1);
            }
            else
            {
                int t = rest.IndexOf(" :", StringComparison.Ordinal);
                if (t >= 0)
                {
                    m.middle = rest.Substring(0, t);
                    m.trailing = rest.Substring(t + 2);
                }
                else m.middle = rest;
            }
            return m;
        }

        static Dictionary<string, string> ParseTags(string s, int start, int end)
        {
            var tags = new Dictionary<string, string>();
            int i = start;
            while (i < end)
            {
                int semi = s.IndexOf(';', i, end - i);
                if (semi < 0) semi = end;
                int eq = s.IndexOf('=', i, semi - i);
                if (eq < 0) tags[s.Substring(i, semi - i)] = "";
                else tags[s.Substring(i, eq - i)] = Unescape(s, eq + 1, semi);
                i = semi + 1;
            }
            return tags;
        }

        /// <summary>IRCv3 tag values: \s space, \: semicolon, \\ backslash, \r, \n; an unknown escape keeps its letter.</summary>
        public static string Unescape(string s, int start, int end)
        {
            if (s.IndexOf('\\', start, end - start) < 0) return s.Substring(start, end - start);
            var sb = new StringBuilder(end - start);
            for (int i = start; i < end; i++)
            {
                char c = s[i];
                if (c != '\\') { sb.Append(c); continue; }
                if (++i >= end) break; // a lone trailing backslash is dropped
                switch (s[i])
                {
                    case 's': sb.Append(' '); break;
                    case ':': sb.Append(';'); break;
                    case '\\': sb.Append('\\'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'n': sb.Append('\n'); break;
                    default: sb.Append(s[i]); break;
                }
            }
            return sb.ToString();
        }

        static string NickOf(string prefix)
        {
            if (string.IsNullOrEmpty(prefix)) return null;
            int bang = prefix.IndexOf('!');
            return bang < 0 ? prefix : prefix.Substring(0, bang);
        }

        // ---------- Users ----------

        /// <summary>
        /// The author of a message: id = tag user-id, name = display-name (fallback login). Badges subscriber / founder
        /// make a subscriber (and fan club: a Twitch sub is "sous contrat"), moderator / broadcaster a moderator.
        /// </summary>
        static LiveUserInfo UserOf(Message m, string login)
        {
            if (string.IsNullOrEmpty(login)) login = m.Tag("login");
            string id = m.Tag("user-id");
            if (string.IsNullOrEmpty(id)) id = string.IsNullOrEmpty(login) ? null : "login:" + login;
            string display = m.Tag("display-name");
            string name = !string.IsNullOrWhiteSpace(display) ? display.Trim() : !string.IsNullOrEmpty(login) ? login : id;
            var user = new LiveUserInfo(Platform, id, name);

            string badges = m.Tag("badges");
            bool sub = HasBadge(badges, "subscriber") || HasBadge(badges, "founder") || m.Tag("subscriber") == "1";
            if (sub)
            {
                user.subscriber = true; // never sent as false: a badge can lag behind a sub that just happened
                user.fanClub = true;
            }
            user.moderator = HasBadge(badges, "moderator") || HasBadge(badges, "broadcaster") || m.Tag("mod") == "1";
            return user;
        }

        /// <summary>"broadcaster/1,subscriber/12" contains the badge "subscriber".</summary>
        static bool HasBadge(string badges, string badge)
        {
            if (string.IsNullOrEmpty(badges)) return false;
            int i = 0;
            while (i < badges.Length)
            {
                int comma = badges.IndexOf(',', i);
                if (comma < 0) comma = badges.Length;
                int slash = badges.IndexOf('/', i, comma - i);
                int len = (slash < 0 ? comma : slash) - i;
                if (len == badge.Length && string.CompareOrdinal(badges, i, badge, 0, len) == 0) return true;
                i = comma + 1;
            }
            return false;
        }

        static int TagInt(Message m, string key)
        {
            string v = m.Tag(key);
            return !string.IsNullOrEmpty(v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
        }

        // ---------- Chat ----------

        void OnMessage(Message m)
        {
            var user = UserOf(m, NickOf(m.prefix));
            if (string.IsNullOrEmpty(user.userId)) return;
            string text = m.trailing ?? "";
            if (text.StartsWith("\u0001ACTION ", StringComparison.Ordinal)) text = text.Substring(8).TrimEnd('\u0001'); // "/me"

            int bits = TagInt(m, "bits");
            if (bits > 0)
            {
                text = StripCheers(text);
                if (text.Length == 0) text = "cheer";
            }
            sink.Comment(user, text);

            // Shared chat: messages from a partner channel show up here; their Bits went to that channel, not ours.
            string sourceRoom = m.Tag("source-room-id"), room = m.Tag("room-id");
            bool foreign = !string.IsNullOrEmpty(sourceRoom) && !string.IsNullOrEmpty(room) && sourceRoom != room;
            if (bits > 0 && !foreign) sink.Gift(user, "Bits", 1, bits);
        }

        /// <summary>
        /// Removes the cheermote words ("Cheer100", "Kappa50", "4Head10": letters then an amount) from a Bits message.
        /// Only called when the message carries Bits, so ordinary words with digits survive elsewhere.
        /// </summary>
        public static string StripCheers(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var words = text.Split(' ');
            var sb = new StringBuilder(text.Length);
            foreach (var w in words)
            {
                if (w.Length == 0 || IsCheermote(w)) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(w);
            }
            return sb.ToString();
        }

        static bool IsCheermote(string w)
        {
            int i = w.Length;
            while (i > 0 && w[i - 1] >= '0' && w[i - 1] <= '9') i--;
            if (i == w.Length || i == 0) return false; // no amount, or only digits
            bool letter = false;
            for (int k = 0; k < i; k++)
            {
                char c = w[k];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) letter = true;
                else if (!(c >= '0' && c <= '9')) return false;
            }
            return letter;
        }

        // ---------- Subs, gift subs, raids ----------

        void OnUserNotice(Message m)
        {
            var sender = UserOf(m, null);
            if (string.IsNullOrEmpty(sender.userId)) return;
            switch (m.Tag("msg-id"))
            {
                case "sub":
                case "resub":
                {
                    int months = Math.Max(1, Math.Max(TagInt(m, "msg-param-cumulative-months"), TagInt(m, "msg-param-months")));
                    // Subscribe first: the candidate then enters already "sous contrat" when the gift makes it join.
                    sink.Subscribe(sender, months);
                    sink.Gift(sender, "Abonnement", PlanValue(m.Tag("msg-param-sub-plan")), 1);
                    if (!string.IsNullOrWhiteSpace(m.trailing)) sink.Comment(sender, m.trailing); // the resub message
                    return;
                }
                case "submysterygift":
                case "anonsubmysterygift":
                    OnMassGift(m, sender);
                    return;
                case "subgift":
                case "anonsubgift":
                    OnSubGift(m, sender);
                    return;
                case "raid":
                {
                    string raider = m.Tag("msg-param-displayName");
                    if (!string.IsNullOrWhiteSpace(raider)) sender.name = raider.Trim();
                    sink.Raid(sender, Math.Max(0, TagInt(m, "msg-param-viewerCount")));
                    return;
                }
                default:
                    return; // announcements, upgrades, pay-forwards, shared chat notices...
            }
        }

        void OnMassGift(Message m, LiveUserInfo sender)
        {
            int count = Math.Max(1, TagInt(m, "msg-param-mass-gift-count"));
            string giftId = m.Tag("msg-param-community-gift-id");
            ForgetOldMassGifts();
            if (!string.IsNullOrEmpty(giftId))
            {
                if (massGifts.ContainsKey(giftId)) return; // the same notice twice
                massGifts[giftId] = new MassGift { remaining = count, at = clock.ElapsedMilliseconds };
            }
            sink.Gift(sender, "Abos offerts", PlanValue(m.Tag("msg-param-sub-plan")), count);
        }

        void OnSubGift(Message m, LiveUserInfo sender)
        {
            string giftId = m.Tag("msg-param-community-gift-id");
            if (!string.IsNullOrEmpty(giftId) && massGifts.TryGetValue(giftId, out var mass))
            {
                // Part of a mass gift: its value was counted with it.
                if (--mass.remaining <= 0) massGifts.Remove(giftId);
            }
            else sink.Gift(sender, "Abo offert", PlanValue(m.Tag("msg-param-sub-plan")), 1);

            string recipientId = m.Tag("msg-param-recipient-id");
            if (string.IsNullOrEmpty(recipientId)) return;
            string recipientName = m.Tag("msg-param-recipient-display-name");
            if (string.IsNullOrWhiteSpace(recipientName)) recipientName = m.Tag("msg-param-recipient-user-name");
            var recipient = new LiveUserInfo(Platform, recipientId, string.IsNullOrWhiteSpace(recipientName) ? recipientId : recipientName.Trim());
            sink.Subscribe(recipient, Math.Max(1, TagInt(m, "msg-param-months")));
        }

        void ForgetOldMassGifts()
        {
            if (massGifts.Count == 0) return;
            long now = clock.ElapsedMilliseconds;
            scratch.Clear();
            foreach (var pair in massGifts)
                if (now - pair.Value.at > MassGiftMemoryMs) scratch.Add(pair.Key);
            foreach (var key in scratch) massGifts.Remove(key);
        }
    }
}
