using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// Names over the candidates, during the fight only (Docs/ModeLive.md 12.1 "j'écris, mon perso s'allume").
    /// Names are NOT drawn over everyone: only
    /// - the ones who just wrote or got pinged (gift, follow, weapon switch): name, weapon level, big boost, and their
    ///   message in a speech bubble: the candidate "speaks". 7 at most, the latest first;
    /// - the round's leader (MVP, gold) and the crowned one (gold pill, crown);
    /// - the ones whose viewer is tapping hard (Candidate.LikeHeat): a pink "x1,6" and a beating heart by the name, so a
    ///   viewer finds themselves just by tapping, and sees what the taps buy. 4 at most, the hottest first;
    /// - the latest K.O. (version 6): "lea_92 K.O." and a red bubble "ÉCRIS POUR TE RELEVER" (mint "DEBOUT DANS 6 s"
    ///   once they wrote and wait for their comeback). 5 at most, falls of the last 25 s first.
    /// Moderation (<see cref="ChatFilter"/>), at display time: a blocked message shows no bubble (the name still lights
    /// up), an offensive name is masked everywhere, and each viewer waits <see cref="BubbleCooldown"/> seconds between two
    /// bubbles of their own words, so one spammer cannot hold a bubble forever. Lines the game itself puts in the bubble
    /// (a gift's name, "POMPE !") don't count against the cooldown.
    /// </summary>
    public partial class LiveHUD
    {
        const int MaxSpotlit = 7, MaxLikeTags = 4, MaxDownTags = 5;
        const int MaxTags = MaxSpotlit + 2 + MaxLikeTags + MaxDownTags;
        /// <summary>A K.O. keeps its "ÉCRIS POUR TE RELEVER" tag this long after the fall (a waiting comeback keeps it longer).</summary>
        const float DownTagSeconds = 25f;
        const string KoCall = "ÉCRIS POUR TE RELEVER";
        /// <summary>"DEBOUT DANS 6 s", built once (the tag compares texts by reference).</summary>
        static readonly string[] ComebackLines = BuildComebackLines();

        static string[] BuildComebackLines()
        {
            var lines = new string[(int)Candidate.ChatReviveCooldown + 2];
            for (int i = 0; i < lines.Length; i++) lines[i] = $"DEBOUT DANS {Mathf.Max(1, i)} s";
            return lines;
        }
        const float BubbleSeconds = 4.5f, BubbleCooldown = 9f, BlockedCooldown = 3f;
        /// <summary>Tap heat above which the boost shows (LikeBoost 1.15 with the 2x ceiling).</summary>
        const float LikeShowHeat = 0.15f;
        const float BubbleMaxWidth = 540f, NamePillHeight = 48f, BubbleOneLine = 52f, BubbleTwoLines = 92f, TailHeight = 14f;

        static readonly Color PillColor = new(0.02f, 0.03f, 0.045f, 0.78f);
        static readonly Color CrownPillColor = new(0.17f, 0.12f, 0.02f, 0.9f);
        static readonly Color LikePillColor = new(0.22f, 0.03f, 0.1f, 0.84f);
        static readonly Color BubbleColor = new(0.97f, 0.97f, 0.95f, 0.97f);
        /// <summary>The big boosts worth a word on a name tag, by priority (Frenzy is too common to say).</summary>
        static readonly string[] BuffWords = { "GÉANT", "BOUCLIER", "RAGE" };
        static readonly string[] BuffHex = { "FF9E40", "7FE3F0", "FF5A4E" };

        RectTransform nameLayer;
        Canvas canvasComponent;

        class NameTag
        {
            public RectTransform root, namePill, bubblePill, bar, crown, heart;
            public Image pill, rim, fill, bubbleBg, tail;
            public Text name, bubble;
            /// <summary>The candidate this tag follows (null = free).</summary>
            public Candidate who;
            public string shownName, shownBubble;
            public int key = int.MinValue;
            /// <summary>What the bubble says: 0 the viewer's chat, 1 "ÉCRIS POUR TE RELEVER" (red), 2 "DEBOUT DANS" (mint).</summary>
            public int bubbleKind;
            public float spotUntil, height = NamePillHeight + 14f, halfWidth;
            public Vector2 at;
            public bool placed;
        }

        /// <summary>One candidate's chat as the HUD shows it: the moderated text, until when, and when the next may come.</summary>
        class ChatState
        {
            public string seen, text;
            public float until, nextAllowed;
        }

        readonly List<NameTag> tags = new(MaxTags);
        readonly List<Candidate> shown = new(MaxTags + 1);
        readonly Dictionary<Candidate, ChatState> chats = new();
        readonly List<Candidate> chatSweep = new(8);
        float nextChatSweep;
        bool tagsHidden;

        sealed class SpotlightOrder : IComparer<Candidate>
        {
            public int Compare(Candidate a, Candidate b) => b.SpotlightUntil.CompareTo(a.SpotlightUntil);
        }

        static readonly SpotlightOrder BySpotlight = new();

        // ---------- Build ----------

        void BuildTags()
        {
            nameLayer = UIKit.Rect("Names", canvas);
            UIKit.Stretch(nameLayer);
            for (int i = 0; i < MaxTags; i++) tags.Add(MakeTag());
        }

        /// <summary>Above a head, bottom up: a small health bar, the name on a dark pill, the message in a white bubble.</summary>
        NameTag MakeTag()
        {
            var tag = new NameTag { root = UIKit.Rect("Tag", nameLayer) };
            tag.root.anchorMin = tag.root.anchorMax = UIKit.Center;
            tag.root.pivot = UIKit.Bottom;
            tag.root.sizeDelta = new Vector2(BubbleMaxWidth, 200f);

            tag.bar = UIKit.Rect("Bar", tag.root);
            UIKit.Place(tag.bar, UIKit.Bottom, Vector2.zero, new Vector2(84f, 10f));
            UIKit.Image(tag.bar, new Color(0f, 0f, 0f, 0.7f)).raycastTarget = false;
            tag.fill = UIKit.Fill(tag.bar, UIKit.Safe, 1.5f);

            tag.namePill = UIKit.Rect("Name", tag.root);
            UIKit.Place(tag.namePill, UIKit.Bottom, new Vector2(0f, 14f), new Vector2(200f, NamePillHeight));
            tag.pill = Solid(tag.namePill, PillColor, 14f);
            var rim = UIKit.Rect("Rim", tag.namePill);
            UIKit.Stretch(rim);
            tag.rim = UIKit.Image(rim, BrandGold, UIKit.RoundLineSprite);
            tag.rim.type = Image.Type.Sliced;
            tag.rim.pixelsPerUnitMultiplier = 16f / 14f;
            tag.rim.raycastTarget = false;
            tag.rim.enabled = false;

            // The crowned one: a gold crown at the left of the name.
            tag.crown = UIKit.Rect("Crown", tag.namePill);
            tag.crown.anchorMin = tag.crown.anchorMax = tag.crown.pivot = UIKit.Left;
            tag.crown.anchoredPosition = new Vector2(10f, 1f);
            tag.crown.sizeDelta = new Vector2(36f, 36f);
            var crown = UIKit.Image(tag.crown, UIKit.Gold, CrownIcon);
            crown.preserveAspect = true;
            crown.raycastTarget = false;
            tag.crown.gameObject.SetActive(false);

            // Tapping hard: a pink heart at the right of "x1,6".
            tag.heart = UIKit.Rect("Heart", tag.namePill);
            tag.heart.anchorMin = tag.heart.anchorMax = UIKit.Right;
            tag.heart.pivot = UIKit.Center;
            tag.heart.anchoredPosition = new Vector2(-26f, 1f);
            tag.heart.sizeDelta = new Vector2(34f, 34f);
            var heart = UIKit.Image(tag.heart, LikeColor, HeartIcon);
            heart.preserveAspect = true;
            heart.raycastTarget = false;
            tag.heart.gameObject.SetActive(false);

            tag.name = Txt(tag.namePill, "", UIKit.Heading, 33, UIKit.Ink, TextAnchor.MiddleCenter);
            UIKit.Stretch(tag.name.rectTransform);
            tag.name.horizontalOverflow = HorizontalWrapMode.Overflow;

            // The speech bubble: white, dark words, two lines at most, a small tail pointing at the name.
            tag.bubblePill = UIKit.Rect("Bubble", tag.root);
            UIKit.Place(tag.bubblePill, UIKit.Bottom, new Vector2(0f, 14f + NamePillHeight + TailHeight), new Vector2(200f, BubbleOneLine));
            tag.bubbleBg = Solid(tag.bubblePill, BubbleColor, 16f);
            var tail = UIKit.Rect("Tail", tag.bubblePill);
            UIKit.Place(tail, UIKit.Bottom, new Vector2(0f, -TailHeight + 1f), new Vector2(26f, TailHeight));
            tail.localRotation = Quaternion.Euler(0f, 0f, 180f);
            tail.pivot = UIKit.Center;
            tail.anchoredPosition = new Vector2(0f, -TailHeight * 0.5f + 1f);
            tag.tail = UIKit.Image(tail, BubbleColor, UIKit.Triangle);
            tag.tail.raycastTarget = false;
            tag.bubble = Txt(tag.bubblePill, "", UIKit.BodyBold, 33, GoldInk, TextAnchor.MiddleCenter, false, false);
            UIKit.Stretch(tag.bubble.rectTransform);
            tag.bubble.rectTransform.offsetMin = new Vector2(16f, 4f);
            tag.bubble.rectTransform.offsetMax = new Vector2(-16f, -4f);
            tag.bubble.horizontalOverflow = HorizontalWrapMode.Wrap;
            tag.bubble.verticalOverflow = VerticalWrapMode.Truncate;
            tag.bubble.supportRichText = false; // the chat's words, as typed
            tag.bubble.GetComponent<Shadow>().enabled = false;
            tag.bubblePill.gameObject.SetActive(false);
            tag.root.gameObject.SetActive(false);
            return tag;
        }

        // ---------- Every frame ----------

        void UpdateTags(LiveRound round, float now, bool fighting)
        {
            if (!fighting)
            {
                // The menus cover the band: no names under them.
                if (tagsHidden) return;
                tagsHidden = true;
                foreach (var tag in tags)
                {
                    tag.who = null;
                    SetActive(tag.root, false);
                }
                return;
            }
            tagsHidden = false;
            float time = Time.time; // the spotlight and the chat cooldowns run on game time, like Candidate.Spotlit
            SweepChats(now);

            // Who gets a name: the latest chat messages first, then the crowned one (always), the round's leader, and
            // the hottest tappers.
            shown.Clear();
            foreach (var c in Candidate.All)
                if (c && c.Viewer != null && c.Spotlit) shown.Add(c);
            if (shown.Count > 1) shown.Sort(BySpotlight);
            if (shown.Count > MaxSpotlit) shown.RemoveRange(MaxSpotlit, shown.Count - MaxSpotlit);
            var crowned = round.Crowned;
            if (!crowned || crowned.Viewer == null) crowned = null;
            if (crowned && !shown.Contains(crowned)) shown.Add(crowned);
            var leader = round.Fighting ? round.Leader : null;
            if (!leader || leader.Viewer == null) leader = null;
            if (leader && !shown.Contains(leader)) shown.Add(leader);
            AddTappers();
            AddDowned(time);

            // A candidate keeps the tag it already has: its text is not rebuilt each time someone else writes.
            foreach (var tag in tags)
                if (!tag.who || !shown.Contains(tag.who)) tag.who = null;
            foreach (var c in shown)
            {
                if (TagOf(c) != null) continue;
                var free = FreeTag();
                if (free == null) break;
                free.who = c;
                free.key = int.MinValue;
                free.shownName = free.shownBubble = null;
                free.spotUntil = c.SpotlightUntil;
                free.root.SetAsLastSibling(); // the newest on top
            }

            float top = nameLayer.rect.height * 0.5f - HudBottom;
            foreach (var tag in tags)
            {
                var c = tag.who;
                if (!c || !Project(c.Position + Vector3.up * (c.Down ? 1.5f : 2.3f), out Vector2 at))
                {
                    SetActive(tag.root, false);
                    continue;
                }
                SetActive(tag.root, true);
                tag.placed = false;
                if (c.SpotlightUntil > tag.spotUntil + 0.01f)
                {
                    tag.spotUntil = c.SpotlightUntil;
                    tag.root.SetAsLastSibling(); // they just wrote again: on top
                }

                bool down = c.Down, isCrowned = c == crowned, lead = c == leader, spot = c.Spotlit;
                float heat = down ? 0f : c.LikeHeat;
                int boost = heat > LikeShowHeat ? Mathf.Clamp(Mathf.RoundToInt(c.LikeBoost * 10f), 10, 99) : 0;
                int buff = down || !spot ? -1 : BigBuff(c);
                int tier = Mathf.Clamp(c.WeaponTier, 0, TierHex.Length - 1);
                int level = spot ? Mathf.Clamp(c.WeaponLevel, 0, 999) : 0;
                int key = (down ? 1 : 0) | (isCrowned ? 2 : 0) | (lead ? 4 : 0) | (spot ? 8 : 0) | ((buff + 1) << 4) | (tier << 7)
                          | (boost << 10) | (level << 17);
                if (key != tag.key || !ReferenceEquals(tag.shownName, c.Viewer.name))
                {
                    tag.key = key;
                    tag.shownName = c.Viewer.name;
                    RedrawTag(tag, c, down, isCrowned, lead, spot, level, tier, buff, boost);
                }
                if (boost > 0)
                {
                    float beat = 1f + 0.22f * heat * (0.5f + 0.5f * Mathf.Sin(now * 9f));
                    tag.heart.localScale = new Vector3(beat, beat, 1f);
                }

                // K.O.: the call to write (or the comeback's countdown) instead of the chat bubble.
                int kind = 0;
                string say;
                if (down)
                {
                    kind = c.ChatRevivePending ? 2 : 1;
                    say = kind == 2 ? ComebackLines[Mathf.Clamp(Mathf.CeilToInt(c.ChatReviveIn), 1, ComebackLines.Length - 1)] : KoCall;
                }
                else say = spot ? BubbleText(c, time) : null;
                bool bubble = say != null;
                SetActive(tag.bubblePill, bubble);
                if (bubble && (!ReferenceEquals(tag.shownBubble, say) || tag.bubbleKind != kind))
                {
                    tag.shownBubble = say;
                    if (tag.bubbleKind != kind) ColorBubble(tag, kind);
                    FitBubble(tag, say);
                }
                tag.height = 14f + NamePillHeight + (bubble ? TailHeight + tag.bubblePill.sizeDelta.y : 0f);

                // A tag never climbs into the HUD: its top stays under HudBottom.
                at.y = Mathf.Min(at.y, top - tag.height);
                // Nor past the sides of the picture: a name cut in half is no name.
                float half = Mathf.Max(tag.namePill.sizeDelta.x, bubble ? tag.bubblePill.sizeDelta.x : 0f) * 0.5f + 10f;
                float side = nameLayer.rect.width * 0.5f - half;
                if (side > 0f) at.x = Mathf.Clamp(at.x, -side, side);
                tag.at = at;
                tag.halfWidth = half;
                tag.placed = true;

                SetActive(tag.bar, !down);
                if (!down)
                {
                    float hp = c.HealthFraction;
                    tag.fill.fillAmount = hp;
                    tag.fill.color = hp > 0.35f ? UIKit.Safe : UIKit.Blood;
                }
            }
            SpreadTags(top);
        }

        /// <summary>
        /// Names never sit on top of each other: in a fixed order (the newest speaker first), a tag that overlaps one
        /// already placed moves to the nearest free spot just above or below the tags it crosses (never into the HUD).
        /// </summary>
        void SpreadTags(float top)
        {
            placedTags.Clear();
            foreach (var tag in tags)
                if (tag.placed && tag.root.gameObject.activeSelf) placedTags.Add(tag);
            placedTags.Sort(BySpeech);
            for (int i = 0; i < placedTags.Count; i++)
            {
                var a = placedTags[i];
                float limit = top - a.height, want = Mathf.Min(a.at.y, limit), y = want;
                if (Overlapping(a, a.at.x, want, i) != null)
                {
                    // The free spot closest to where it wants to be: just above or just below one of the tags it
                    // crosses, under the HUD, clear of every tag already placed.
                    float bestCost = float.MaxValue;
                    for (int j = 0; j < i; j++)
                    {
                        var b = placedTags[j];
                        if (Mathf.Abs(a.at.x - b.at.x) >= a.halfWidth + b.halfWidth - 14f) continue;
                        for (int side = 0; side < 2; side++)
                        {
                            float cand = side == 0 ? b.at.y + b.height - 6f : b.at.y + 6f - a.height;
                            if (cand > limit || Overlapping(a, a.at.x, cand, i) != null) continue;
                            float cost = Mathf.Abs(cand - want);
                            if (cost >= bestCost) continue;
                            bestCost = cost;
                            y = cand;
                        }
                    }
                }
                a.at = new Vector2(a.at.x, y);
                a.root.anchoredPosition = a.at;
            }
        }

        /// <summary>The first already-placed tag (index below <paramref name="count"/>) that a tag at (x, y) would cover.</summary>
        NameTag Overlapping(NameTag a, float x, float y, int count)
        {
            for (int j = 0; j < count; j++)
            {
                var b = placedTags[j];
                if (Mathf.Abs(x - b.at.x) >= a.halfWidth + b.halfWidth - 14f) continue;
                // Vertical spans (the pivot is the tag's bottom), a few units of slack at both ends.
                float aBottom = y + 4f, aTop = y + a.height - 4f, bBottom = b.at.y + 4f, bTop = b.at.y + b.height - 4f;
                if (aBottom >= bTop || aTop <= bBottom) continue;
                return b;
            }
            return null;
        }

        readonly List<NameTag> placedTags = new(MaxTags);

        sealed class SpeechOrder : IComparer<NameTag>
        {
            public int Compare(NameTag a, NameTag b) => b.spotUntil.CompareTo(a.spotUntil);
        }

        static readonly SpeechOrder BySpeech = new();

        /// <summary>The viewers tapping hardest (not already named) get a tag too, up to <see cref="MaxLikeTags"/>.</summary>
        void AddTappers()
        {
            for (int k = 0; k < MaxLikeTags; k++)
            {
                Candidate best = null;
                float bestHeat = LikeShowHeat;
                foreach (var c in Candidate.All)
                {
                    if (!c || c.Viewer == null || c.Down) continue;
                    float heat = c.LikeHeat;
                    if (heat <= bestHeat || shown.Contains(c)) continue;
                    best = c;
                    bestHeat = heat;
                }
                if (!best) return;
                shown.Add(best);
            }
        }

        /// <summary>
        /// "MVP lea_92  NIV 7  GÉANT  x1,6 ♥": the name, the weapon level in its aura color, the big boost if one runs,
        /// the tap boost in pink (the heart is an icon at the pill's right end).
        /// </summary>
        void RedrawTag(NameTag tag, Candidate c, bool down, bool isCrowned, bool lead, bool spot, int level, int tier, int buff, int boost)
        {
            string name = Plain(Short(SafeName(c.Viewer), 16));
            if (down) tag.name.text = name + "  <color=#" + Hex(Danger) + ">K.O.</color>";
            else
            {
                sb.Clear();
                if (lead) sb.Append("MVP  ");
                sb.Append(name);
                if (spot)
                {
                    sb.Append("  <color=#").Append(TierHex[tier]).Append(">NIV ").Append(level).Append("</color>");
                    if (buff >= 0) sb.Append("  <color=#").Append(BuffHex[buff]).Append('>').Append(BuffWords[buff]).Append("</color>");
                }
                if (boost > 0)
                {
                    sb.Append("  <color=#").Append(LikeHex).Append(">x").Append(boost / 10);
                    if (boost % 10 != 0) sb.Append(',').Append(boost % 10);
                    sb.Append("</color>");
                }
                tag.name.text = sb.ToString();
            }
            bool likeOnly = boost > 0 && !spot && !isCrowned && !lead;
            tag.name.color = down ? Caption : isCrowned || lead ? BrandGold : ViewerColor(c.Viewer);
            tag.pill.color = isCrowned ? CrownPillColor : likeOnly ? LikePillColor : PillColor;
            tag.rim.enabled = isCrowned || boost > 0 || down;
            tag.rim.color = down ? Danger : isCrowned ? BrandGold : LikeColor;
            SetActive(tag.crown, isCrowned);
            SetActive(tag.heart, boost > 0);
            float left = isCrowned ? 50f : 16f, right = boost > 0 ? 48f : 16f;
            tag.name.rectTransform.offsetMin = new Vector2(left, 0f);
            tag.name.rectTransform.offsetMax = new Vector2(-right, 0f);
            FitPill(tag.namePill, tag.name, left + right, 520f);
        }

        /// <summary>
        /// The latest K.O. get a tag too (not already named), up to <see cref="MaxDownTags"/>: the falls of the last
        /// <see cref="DownTagSeconds"/> s, the newest first, and anyone whose comeback is on its way.
        /// </summary>
        void AddDowned(float time)
        {
            for (int k = 0; k < MaxDownTags; k++)
            {
                Candidate best = null;
                foreach (var c in Candidate.All)
                {
                    if (!c || c.Viewer == null || !c.Down || shown.Contains(c)) continue;
                    if (!c.ChatRevivePending && time - c.DownSince > DownTagSeconds) continue;
                    if (!best || c.DownSince > best.DownSince) best = c;
                }
                if (!best) return;
                shown.Add(best);
            }
        }

        /// <summary>The bubble's colors: white for the viewer's words, red for the call to write, mint for a comeback on its way.</summary>
        static void ColorBubble(NameTag tag, int kind)
        {
            tag.bubbleKind = kind;
            Color bg = kind == 1 ? Danger : kind == 2 ? Mint : BubbleColor;
            tag.bubbleBg.color = bg;
            tag.tail.color = bg;
            tag.bubble.color = kind == 1 ? Color.white : GoldInk;
            tag.bubble.font = kind == 0 ? UIKit.BodyBold : UIKit.Display;
        }

        /// <summary>One line when it fits, else two (cut beyond): the bubble grows with the message, never past 540.</summary>
        static void FitBubble(NameTag tag, string text)
        {
            tag.bubble.text = text;
            float single = tag.bubble.preferredWidth;
            var size = tag.bubblePill.sizeDelta;
            if (single + 34f <= BubbleMaxWidth)
            {
                size.x = single + 34f;
                size.y = BubbleOneLine;
                tag.bubblePill.sizeDelta = size;
                return;
            }
            size.x = BubbleMaxWidth;
            size.y = BubbleTwoLines;
            tag.bubblePill.sizeDelta = size;
        }

        /// <summary>
        /// The moderated text this candidate is saying now, or null. A new message from the viewer goes through
        /// <see cref="ChatFilter.Bubble"/> and the per-viewer cooldown; a line from the game shows as it is (cleaned).
        /// </summary>
        string BubbleText(Candidate c, float time)
        {
            if (!chats.TryGetValue(c, out var st))
            {
                st = new ChatState();
                chats[c] = st;
            }
            string raw = c.Bubble;
            if (!ReferenceEquals(st.seen, raw))
            {
                st.seen = raw;
                NewBubble(c, st, raw, time);
            }
            return time < st.until && st.text != null ? st.text : null;
        }

        static void NewBubble(Candidate c, ChatState st, string raw, float time)
        {
            if (string.IsNullOrEmpty(raw))
            {
                // A ping without words (a join, the MVP): the name lights up, no bubble (the candidate cleared its own).
                st.until = 0f;
                return;
            }
            if (!IsChatLine(c.Viewer, raw))
            {
                // The game's own words (a gift's name, "POMPE !", "suit le compte"): no cooldown, still cleaned.
                st.text = ChatFilter.Bubble(raw);
                st.until = time + BubbleSeconds;
                return;
            }
            if (time < st.nextAllowed) return; // too soon after their last bubble: the name lights up, no bubble
            // The full message, not the candidate's cut copy: a bad word past the cut still blocks it.
            string text = ChatFilter.Bubble(c.Viewer.lastComment);
            if (text == null)
            {
                st.nextAllowed = time + BlockedCooldown;
                return;
            }
            st.text = text;
            st.until = time + BubbleSeconds;
            st.nextAllowed = time + BubbleCooldown;
        }

        /// <summary>The bubble is the viewer's last chat message (whole, or cut with an ellipsis by Candidate.Ping).</summary>
        static bool IsChatLine(LiveViewer viewer, string raw)
        {
            string last = viewer != null ? viewer.lastComment : null;
            if (string.IsNullOrEmpty(last)) return false;
            if (raw == last) return true;
            string head;
            if (raw.EndsWith("…", System.StringComparison.Ordinal)) head = raw.Substring(0, raw.Length - 1);
            else if (raw.EndsWith("...", System.StringComparison.Ordinal)) head = raw.Substring(0, raw.Length - 3);
            else return false;
            return head.Length > 0 && last.StartsWith(head, System.StringComparison.Ordinal);
        }

        /// <summary>Forgets the chat state of candidates that left the arena (every few seconds).</summary>
        void SweepChats(float now)
        {
            if (now < nextChatSweep) return;
            nextChatSweep = now + 3f;
            chatSweep.Clear();
            foreach (var c in chats.Keys)
                if (!c) chatSweep.Add(c);
            foreach (var c in chatSweep) chats.Remove(c);
        }

        static int BigBuff(Candidate c)
        {
            if (c.HasBuff(LiveBuff.Giant)) return 0;
            if (c.HasBuff(LiveBuff.Shield)) return 1;
            if (c.HasBuff(LiveBuff.Rage)) return 2;
            return -1;
        }

        NameTag TagOf(Candidate c)
        {
            foreach (var t in tags)
                if (t.who == c) return t;
            return null;
        }

        NameTag FreeTag()
        {
            foreach (var t in tags)
                if (!t.who) return t;
            return null;
        }

        /// <summary>World point to a position on the name layer (false when behind the camera).</summary>
        bool Project(Vector3 world, out Vector2 local)
        {
            local = Vector2.zero;
            if (!cam) cam = CameraFollow.Instance ? CameraFollow.Instance.GetComponent<Camera>() : Camera.main;
            if (!cam) return false;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0f) return false;
            // Overlay canvas: no camera. A canvas switched to camera space (screenshots, a capture setup) needs its own.
            if (!canvasComponent && canvas) canvasComponent = canvas.GetComponent<Canvas>();
            var uiCam = canvasComponent && canvasComponent.renderMode != RenderMode.ScreenSpaceOverlay ? canvasComponent.worldCamera : null;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(nameLayer, sp, uiCam, out local);
        }
    }
}
