using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// Names over the candidates, during the fight only (Docs/ModeLive.md 12.1 "j'écris, mon perso s'allume").
    /// Names are NOT drawn over everyone. In this order of priority (the first ones keep their name when the arena is full):
    /// - the crowned one (gold pill, crown) and the round's leader (MVP, gold);
    /// - at the same rank, the latest K.O. (version 6, the rule "écrire relève son perso"): "lea_92 K.O." and a red bubble
    ///   "ÉCRIS POUR TE RELEVER" (mint "DEBOUT DANS 6 s" once they wrote and wait for their comeback), falls of the last
    ///   25 s first, 5 at most. They are never cut by the arena's budget, their call never counts against the bubbles,
    ///   and the Patron's footprint only slides them aside: a K.O. always sees how to get back up;
    /// - the supporters who just acted (LiveHUD.Fans): a gift in the last 20 s, a follow in the last 15 s;
    /// - the ones who just wrote or got pinged (gift, follow, weapon switch), supporters first: name, weapon level, big
    ///   boost, and their message in a speech bubble: the candidate "speaks";
    /// - the ones whose viewer is tapping hard (Candidate.LikeHeat): a pink "x1,6" and a beating heart by the name;
    /// - with room to spare (8 candidates or fewer), the live's top givers keep a quiet name.
    /// How many: the arena decides (owner's test with 24 candidates: ten names and four bubbles buried the Patron). Up to
    /// 8 candidates: 10 names, 4 chat bubbles; then fewer; over 15 candidates: 5 names, 2 chat bubbles, plus the K.O.
    /// (<see cref="TagBudget"/>).
    /// Finding your own candidate (owner, 27/11, Docs/ModeLive.md 17.1), on top of that and never cut by it:
    /// - the first <see cref="IntroSeconds"/> of every SHOW, and always in a small arena (8 or fewer): EVERY name (past
    ///   12 candidates the introduction names them in two halves of 2.5 s, neighbours in different halves: IntroPart);
    /// - an action (writing, a gift, a ping) lights the name for at least <see cref="FreshSeconds"/>, full arena or not;
    /// - the roll call: 2 names turn over the candidates named least recently, so a viewer who only watches sees
    ///   their name come up regularly;
    /// - tapping likes: the name and its beating heart for <see cref="TapShowSeconds"/>, then a rest of <see cref="TapGap"/>;
    /// A tag is the NAME, big (40): the level and the buff word only for the MVP / the crowned one (owner: "illisible").
    /// - past 15 candidates, never more than <see cref="HardNameCap"/> names at once (8 from 9 to 15), the K.O. not counted.
    /// Supporters wear ONE badge at the left of their name (LiveHUD.Fans): the double ring = sous contrat, the gift = gave
    /// tonight, a person "+" = followed tonight, a star = a regular; contract and gifts also get a gold rim.
    /// The Patron's phase: no name or bubble over him (<see cref="AvoidPatron"/>): a tag on his footprint drops its chat
    /// bubble, then slides sideways out of it (200 units at most), else fades out while he stands there (a K.O. only
    /// slides, with its call: it never fades).
    /// Moderation (<see cref="ChatFilter"/>), at display time: a blocked message shows no bubble (the name still lights
    /// up), an offensive name is masked everywhere, and each viewer waits <see cref="BubbleCooldown"/> seconds between two
    /// bubbles of their own words, so one spammer cannot hold a bubble forever. Lines the game itself puts in the bubble
    /// (a gift's name, "POMPE !") don't count against the cooldown.
    /// </summary>
    public partial class LiveHUD
    {
        const int MaxSpotlit = 7, MaxLikeTags = 4, MaxDownTags = 5, MaxRestingFans = 2;
        /// <summary>Enough tags for every candidate at once (the show's introduction, a small arena) and the K.O.</summary>
        const int MaxTags = 30;

        // ---------- Finding your own candidate (owner, 27/11: "le spectateur doit pouvoir repérer son perso à chaque
        // fois, sinon ils vont pas rester"; Docs/ModeLive.md 17.1) ----------

        /// <summary>The first seconds of every SHOW: every candidate's name, gliding in, no chat bubble (the K.O.'s call stays).</summary>
        const float IntroSeconds = 4f;
        /// <summary>Writing, a gift or a ping: the name is on for at least this long, even in a full arena.</summary>
        const float FreshSeconds = 2.5f;
        /// <summary>Tapping likes: the name (with "x1,6") is on this long, then rests TapGap before it may come back.</summary>
        const float TapShowSeconds = 2.5f, TapGap = 7f;
        /// <summary>The roll call: names that turn over the candidates named least recently, this long each.</summary>
        const float RollSeconds = 2.5f;
        /// <summary>Most names at once past <see cref="CrowdFull"/> (the K.O. not counted), whatever asks for one.</summary>
        const int HardNameCap = 7;

        /// <summary>When each candidate last had its name on screen (game time).</summary>
        readonly Dictionary<Candidate, float> lastNamed = new();
        /// <summary>The latest spotlight seen per candidate, and when it started (a new comment restarts it).</summary>
        readonly Dictionary<Candidate, float> seenSpot = new(), spotStart = new();
        /// <summary>Tapping windows: shown until, and not again before.</summary>
        readonly Dictionary<Candidate, float> tapUntil = new(), tapNext = new();
        readonly List<Candidate> roll = new(4);
        readonly List<float> rollUntil = new(4);
        /// <summary>Up to this many candidates the arena has room; past <see cref="CrowdFull"/> it keeps 5 names and 2 bubbles.</summary>
        const int CrowdRoomy = 8, CrowdFull = 15;
        /// <summary>A K.O. keeps its "ÉCRIS POUR TE RELEVER" tag this long after the fall (a waiting comeback keeps it longer).</summary>
        const float DownTagSeconds = 25f;
        const string KoCall = "ÉCRIS POUR TE RELEVER";
        /// <summary>How far a name may slide sideways to clear the Patron (further, it fades out while he stands there).</summary>
        const float PatronShiftMax = 200f;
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
        const float BubbleMaxWidth = 540f, NamePillHeight = 56f, BubbleOneLine = 52f, BubbleTwoLines = 92f, TailHeight = 14f;
        const float TagIcon = 34f, TagIconGap = 6f;

        static readonly Color PillColor = new(0.02f, 0.03f, 0.045f, 0.78f);
        static readonly Color CrownPillColor = new(0.17f, 0.12f, 0.02f, 0.9f);
        static readonly Color LikePillColor = new(0.22f, 0.03f, 0.1f, 0.84f);
        static readonly Color BubbleColor = new(0.97f, 0.97f, 0.95f, 0.97f);
        /// <summary>The supporters' rim: the show's gold, quieter than the crowned one's.</summary>
        static readonly Color FanRimColor = new(0.965f, 0.77f, 0.27f, 0.7f);
        /// <summary>The big boosts worth a word on a name tag, by priority (Frenzy is too common to say).</summary>
        static readonly string[] BuffWords = { "GÉANT", "BOUCLIER", "RAGE" };
        static readonly string[] BuffHex = { "FF9E40", "7FE3F0", "FF5A4E" };

        RectTransform nameLayer;
        Canvas canvasComponent;

        class NameTag
        {
            public RectTransform root, namePill, bubblePill, bar, crown, heart, badge;
            public Image pill, rim, fill, bubbleBg, tail, badgeImage;
            public Text name, bubble;
            public CanvasGroup group;
            /// <summary>The candidate this tag follows (null = free).</summary>
            public Candidate who;
            public string shownName, shownBubble;
            public int key = int.MinValue;
            /// <summary>What the bubble says: 0 the viewer's chat, 1 "ÉCRIS POUR TE RELEVER" (red), 2 "DEBOUT DANS" (mint).</summary>
            public int bubbleKind;
            public float spotUntil, height = NamePillHeight + 14f, halfWidth;
            public Vector2 at;
            /// <summary>Where it is drawn: glides toward <see cref="at"/> (stacking and the Patron's avoidance can move the
            /// target by a whole row in one frame; the owner found the jumping names unreadable). Snaps when it (re)appears.</summary>
            public Vector2 shown;
            /// <summary>
            /// Where its candidate's head is (the name layer), and how far from it the tag is drawn. Only that offset
            /// glides (stacking, the Patron's avoidance): the name follows its walking candidate exactly, so two names
            /// placed apart are drawn apart (the whole position used to glide, and names walking up the band at the show's
            /// start were drawn over each other while they caught up, owner 28/11).
            /// </summary>
            public Vector2 anchor, offset;
            public bool snap = true;
            /// <summary>Placed this frame; covering the Patron with nowhere to go (it fades out).</summary>
            public bool placed, blocked;
        }

        /// <summary>One candidate's chat as the HUD shows it: the moderated text, until when, and when the next may come.</summary>
        class ChatState
        {
            public string seen, text;
            public float until, nextAllowed;
        }

        readonly List<NameTag> tags = new(MaxTags);
        readonly List<Candidate> shown = new(MaxTags + 1);
        /// <summary>What each named candidate says this frame (same index as <see cref="shown"/>; null = no bubble), and its kind.</summary>
        readonly List<string> shownSay = new(MaxTags + 1);
        readonly List<int> shownKind = new(MaxTags + 1);
        readonly List<Candidate> spotScratch = new(32);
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
            tag.group = tag.root.gameObject.AddComponent<CanvasGroup>();
            tag.group.blocksRaycasts = false;
            tag.group.interactable = false;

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

            // A supporter: their badge (LiveHUD.Fans) at the left of the name, after the crown if they wear it.
            tag.badge = UIKit.Rect("Badge", tag.namePill);
            tag.badge.anchorMin = tag.badge.anchorMax = tag.badge.pivot = UIKit.Left;
            tag.badge.anchoredPosition = new Vector2(12f, 1f);
            tag.badge.sizeDelta = new Vector2(TagIcon, TagIcon);
            tag.badgeImage = UIKit.Image(tag.badge, BrandGold, ContractIcon);
            tag.badgeImage.preserveAspect = true;
            tag.badgeImage.raycastTarget = false;
            tag.badge.gameObject.SetActive(false);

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

            tag.name = Txt(tag.namePill, "", UIKit.Heading, 40, UIKit.Ink, TextAnchor.MiddleCenter);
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

        /// <summary>
        /// How much the arena can take, from how many candidates are in it: names (the K.O. not counted: they always get
        /// theirs), chat bubbles (the K.O.'s call not counted), and the caps of each kind (just wrote, tapping, supporters
        /// who just acted).
        /// </summary>
        static void TagBudget(int crowd, out int names, out int bubbles, out int spot, out int taps, out int active)
        {
            if (crowd <= CrowdRoomy)
            {
                names = 10;
                bubbles = 4;
                spot = MaxSpotlit;
                taps = MaxLikeTags;
                active = 3;
                return;
            }
            if (crowd <= CrowdFull)
            {
                float k = (crowd - CrowdRoomy - 1) / (float)(CrowdFull - CrowdRoomy - 1);
                names = Mathf.RoundToInt(Mathf.Lerp(9f, 6f, k));
                bubbles = 3;
                spot = 5;
                taps = 2;
                active = 2;
                return;
            }
            names = 5;
            bubbles = 2;
            spot = 3;
            taps = 1;
            active = 2;
        }

        /// <summary>
        /// Cuts the list to the arena's budget: the K.O. all stay (the rule of version 6), the others keep their place in
        /// the order of priority until <paramref name="cap"/> names.
        /// </summary>
        void TrimShown(int cap)
        {
            int others = 0;
            for (int i = 0; i < shown.Count; i++)
            {
                if (shown[i].Down) continue;
                if (others++ < cap) continue;
                shown.RemoveAt(i);
                i--;
            }
        }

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

            // Who gets a name, by priority (the list is cut at the arena's budget).
            int crowd = Candidate.All.Count;
            TagBudget(crowd, out int nameCap, out int bubbleCap, out int spotCap, out _, out int activeCap);
            shown.Clear();
            var crowned = round.Crowned;
            if (!crowned || crowned.Viewer == null) crowned = null;
            if (crowned) shown.Add(crowned);
            var leader = round.Fighting ? round.Leader : null;
            if (!leader || leader.Viewer == null) leader = null;
            if (leader && !shown.Contains(leader)) shown.Add(leader);
            // The MVP's rank: never cut (TrimShown). A full arena keeps its 3 latest falls (the set's monitor lists them all).
            AddDowned(time, crowd > CrowdFull ? 3 : MaxDownTags);
            AddActiveFans(activeCap, now);
            AddSpotlit(spotCap);
            if (crowd <= CrowdRoomy) AddRestingFans(MaxRestingFans, now);
            TrimShown(nameCap);

            // Finding your own candidate (17.1). On top of the priorities above, never cut by them:
            TrackSpotlights(time);
            int introPart = IntroPart(round);
            bool intro = introPart >= 0;
            if (intro)
            {
                // The show's introduction: everyone's name, in two halves when the arena is full (IntroPart).
                AddIntroGroup(introPart);
            }
            else if (crowd <= CrowdRoomy)
            {
                // A small arena: everyone's name.
                AddEveryone();
            }
            else
            {
                AddFresh(time);                                     // you just wrote or gave: your name, at once
                AddRollCall(time, 2);                               // and everyone's turn comes, without doing anything
                AddTapWindows(time, crowd > CrowdFull ? 2 : 3);     // tapping: your name for a moment, then a rest
                // Owner, 27/11 evening, ~13 names at 0.35 zoom: "c'est illisible". 7 names at most in a full arena.
                CapNames(crowd > CrowdFull ? HardNameCap : HardNameCap + 1);
            }
            for (int i = 0; i < shown.Count; i++) lastNamed[shown[i]] = time;

            // What each one says: the K.O.'s call always, the chat's bubbles in the order of priority up to the budget.
            shownSay.Clear();
            shownKind.Clear();
            int bubbles = 0;
            foreach (var c in shown)
            {
                int kind = 0;
                string say;
                if (c.Down)
                {
                    kind = c.ChatRevivePending ? 2 : 1;
                    // Owner, 27/11: no big red bubble in the middle of the arena. With the set's monitor (LiveScreen: the
                    // K.O. list, "ÉCRIS POUR REVENIR", "DEBOUT 3 s"), the K.O. keeps only its name and "K.O." over it.
                    say = LiveScreen.Pit ? null
                        : kind == 2 ? ComebackLines[Mathf.Clamp(Mathf.CeilToInt(c.ChatReviveIn), 1, ComebackLines.Length - 1)] : KoCall;
                }
                else
                {
                    // The introduction is names only (the K.O.'s call above still shows).
                    say = c.Spotlit && !intro ? BubbleText(c, time) : null;
                    if (say != null)
                    {
                        if (bubbles >= bubbleCap) say = null;
                        else bubbles++;
                    }
                }
                shownSay.Add(say);
                shownKind.Add(kind);
            }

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
                free.group.alpha = 0f; // fades in
                free.snap = true; // a new name appears where it belongs, no glide from its last owner
                free.root.SetAsLastSibling(); // the newest on top
            }

            float top = nameLayer.rect.height * 0.5f - HudBottom;
            foreach (var tag in tags)
            {
                var c = tag.who;
                tag.placed = false;
                if (!c || !Project(c.Position + Vector3.up * (c.Down ? 1.5f : 2.3f), out Vector2 at))
                {
                    SetActive(tag.root, false);
                    tag.snap = true;
                    continue;
                }
                SetActive(tag.root, true);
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
                int support = down ? SupportNone : SupportKind(c.Viewer);
                int key = (down ? 1 : 0) | (isCrowned ? 2 : 0) | (lead ? 4 : 0) | (spot ? 8 : 0) | ((buff + 1) << 4) | (tier << 7)
                          | (boost << 10) | (level << 17) | (support << 27);
                if (key != tag.key || !ReferenceEquals(tag.shownName, c.Viewer.name))
                {
                    tag.key = key;
                    tag.shownName = c.Viewer.name;
                    RedrawTag(tag, c, down, isCrowned, lead, spot, level, tier, buff, boost, support);
                }
                if (boost > 0)
                {
                    // The likes' heart beats softly (it was 22 % at 1.4 Hz on every tapper's name: a vibrating crowd).
                    float beat = 1f + 0.07f * heat * (0.5f + 0.5f * Mathf.Sin(now * 4f));
                    tag.heart.localScale = new Vector3(beat, beat, 1f);
                }

                // K.O.: the call to write (or the comeback's countdown) instead of the chat bubble.
                int index = shown.IndexOf(c);
                string say = index >= 0 ? shownSay[index] : null;
                int kind = index >= 0 ? shownKind[index] : 0;
                bool bubble = say != null;
                SetActive(tag.bubblePill, bubble);
                if (bubble && (!ReferenceEquals(tag.shownBubble, say) || tag.bubbleKind != kind))
                {
                    tag.shownBubble = say;
                    if (tag.bubbleKind != kind) ColorBubble(tag, kind);
                    FitBubble(tag, say);
                }
                tag.height = 14f + NamePillHeight + (bubble ? TailHeight + tag.bubblePill.sizeDelta.y : 0f);

                tag.anchor = at;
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
            // The Patron's footprint first (bubbles dropped, names slid aside or faded), then no name on another one, the
            // Patron's footprint still kept clear (B1, 28/11: a name slid off the Patron used to land on another name).
            bool patronOn = AvoidPatron(round, out Rect patronZone);
            SpreadTags(top, patronOn, patronZone);

            // New tags fade in; a tag stuck on the Patron fades out while he is there. Every tag GLIDES to its place
            // around its candidate (a quarter second for a jump of a row): text that jumps can't be read.
            // In the order of priority: a glide that would cross a name already drawn catches up at once (a short hop
            // rather than one name drawn over another).
            float dt = Time.unscaledDeltaTime;
            float follow = 1f - Mathf.Exp(-14f * dt);
            for (int i = 0; i < placedTags.Count; i++)
            {
                var tag = placedTags[i];
                Vector2 offset = tag.at - tag.anchor;
                tag.offset = tag.snap ? offset : Vector2.Lerp(tag.offset, offset, follow);
                if (DrawnOverlap(tag, i)) tag.offset = Vector2.Lerp(tag.offset, offset, 0.6f);
                if (DrawnOverlap(tag, i)) tag.offset = offset;
                tag.shown = tag.anchor + tag.offset;
            }
            foreach (var tag in tags)
            {
                if (!tag.placed) continue;
                if (!placedTags.Contains(tag))
                {
                    Vector2 offset = tag.at - tag.anchor;
                    tag.offset = tag.snap ? offset : Vector2.Lerp(tag.offset, offset, follow);
                    tag.shown = tag.anchor + tag.offset;
                }
                tag.snap = false;
                tag.root.anchoredPosition = tag.shown;
                float target = tag.blocked ? 0f : 1f, a = tag.group.alpha;
                if (!Mathf.Approximately(a, target)) tag.group.alpha = Mathf.MoveTowards(a, target, dt * (target > a ? 8f : 6f));
            }
        }

        /// <summary>Between two stacked tags (name-layer units): one never touches the other's pill, nor its health bar.</summary>
        const float TagGap = 4f, TagSideSlack = 8f;

        /// <summary>The pill of <paramref name="a"/>, drawn at its anchor + offset, covers a pill drawn before it (index below <paramref name="count"/>).</summary>
        bool DrawnOverlap(NameTag a, int count)
        {
            Vector2 p = a.anchor + a.offset;
            float aHalf = a.namePill.sizeDelta.x * 0.5f;
            for (int j = 0; j < count; j++)
            {
                var b = placedTags[j];
                float bHalf = b.namePill.sizeDelta.x * 0.5f;
                if (Mathf.Abs(p.x - b.shown.x) >= aHalf + bHalf) continue;
                float aBottom = p.y + 14f, aTop = p.y + a.height, bBottom = b.shown.y + 14f, bTop = b.shown.y + b.height;
                if (aBottom >= bTop || aTop <= bBottom) continue;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Names never sit on top of each other: in a fixed order (the newest speaker first), a tag that overlaps one
        /// already placed moves to the nearest free spot just above or below the tags it crosses (never into the HUD, never
        /// past the bottom of the picture, never onto the Patron in his phase). "Nearest" also weighs where it is drawn
        /// now: a tag keeps its side of a neighbour instead of hopping over it every frame while the crowd walks (the
        /// glide made those hops visible as names sliding through each other, owner 28/11). No free spot at all: the name
        /// fades out (a K.O. stays: version 6's rule).
        /// </summary>
        void SpreadTags(float top, bool patronOn, Rect patronZone)
        {
            placedTags.Clear();
            foreach (var tag in tags)
                if (tag.placed && !tag.blocked && tag.root.gameObject.activeSelf) placedTags.Add(tag);
            placedTags.Sort(BySpeech);
            float floor = -nameLayer.rect.height * 0.5f + 8f;
            for (int i = 0; i < placedTags.Count; i++)
            {
                var a = placedTags[i];
                bool ko = a.who && a.who.Down;
                bool avoid = patronOn && !ko && Candidate.All.Count > CrowdRoomy;
                float limit = top - a.height, want = Mathf.Clamp(a.at.y, floor, limit), y = want;
                if (!FreeSpot(a, want, i, avoid, patronZone))
                {
                    // Where it is drawn now (a gliding tag stays on its side), then just above or below each tag it crosses.
                    float drawn = a.snap ? want : a.anchor.y + a.offset.y;
                    float bestCost = float.MaxValue;
                    bool found = false;
                    for (int j = -1; j < i; j++)
                    {
                        for (int side = 0; side < 2; side++)
                        {
                            float cand;
                            if (j < 0)
                            {
                                if (side == 1) continue;
                                cand = drawn;
                            }
                            else
                            {
                                var b = placedTags[j];
                                if (Mathf.Abs(a.at.x - b.at.x) >= a.halfWidth + b.halfWidth - TagSideSlack) continue;
                                cand = side == 0 ? b.at.y + b.height + TagGap : b.at.y - TagGap - a.height;
                            }
                            if (cand > limit || cand < floor || !FreeSpot(a, cand, i, avoid, patronZone)) continue;
                            float cost = Mathf.Abs(cand - want) + 0.5f * Mathf.Abs(cand - drawn);
                            if (cost >= bestCost) continue;
                            bestCost = cost;
                            y = cand;
                            found = true;
                        }
                    }
                    if (!found && !ko)
                    {
                        a.blocked = true;
                        placedTags.RemoveAt(i--);
                        continue;
                    }
                }
                a.at = new Vector2(a.at.x, y);
                a.root.anchoredPosition = a.at;
            }
        }

        /// <summary>A tag at height <paramref name="y"/> covers no tag placed before it (and not the Patron, when asked).</summary>
        bool FreeSpot(NameTag a, float y, int count, bool avoidPatron, Rect patronZone) =>
            Overlapping(a, a.at.x, y, count) == null && !(avoidPatron && Covers(a.at.x, y, a.halfWidth, a.height, patronZone));

        /// <summary>The first already-placed tag (index below <paramref name="count"/>) that a tag at (x, y) would cover.</summary>
        NameTag Overlapping(NameTag a, float x, float y, int count)
        {
            for (int j = 0; j < count; j++)
            {
                var b = placedTags[j];
                // The half widths carry 10 units of air on each side of the pills: side by side, 12 units between two pills.
                if (Mathf.Abs(x - b.at.x) >= a.halfWidth + b.halfWidth - TagSideSlack) continue;
                // Vertical spans (the pivot is the tag's bottom: its health bar, then the pill), 1 unit of slack.
                float aBottom = y + 1f, aTop = y + a.height - 1f, bBottom = b.at.y + 1f, bTop = b.at.y + b.height - 1f;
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

        // ---------- The Patron's footprint ----------

        /// <summary>
        /// The Patron's phase: no name or bubble over him (24 candidates and a chatty live buried him under ten names and
        /// four bubbles). A tag that covers his footprint drops its chat bubble first; if its name still covers him it
        /// slides sideways out of the way (<see cref="PatronShiftMax"/> at most, so it stays by its candidate); else it
        /// fades out while he stands there. A K.O. keeps its call ("ÉCRIS POUR TE RELEVER"): it slides aside whole if it
        /// can, and stays put if it can't (the rule of version 6 comes before the view of the Patron). Runs BEFORE
        /// <see cref="SpreadTags"/>, which then keeps the slid names off each other and off his footprint (returned).
        /// </summary>
        bool AvoidPatron(LiveRound round, out Rect zone)
        {
            bool on = PatronFootprint(round, out zone);
            float screenHalf = nameLayer.rect.width * 0.5f;
            foreach (var tag in tags)
            {
                tag.blocked = false;
                if (!on || !tag.placed || !tag.root.gameObject.activeSelf) continue;
                if (!Covers(tag.at.x, tag.at.y, tag.halfWidth, tag.height, zone)) continue;
                if (tag.who && tag.who.Down)
                {
                    float ko = tag.halfWidth;
                    bool koLeft = tag.at.x - (zone.xMin - ko - 6f) <= zone.xMax + ko + 6f - tag.at.x;
                    if (!TrySlide(tag, koLeft ? zone.xMin - ko - 6f : zone.xMax + ko + 6f, ko, screenHalf, zone)
                        && !TrySlide(tag, koLeft ? zone.xMax + ko + 6f : zone.xMin - ko - 6f, ko, screenHalf, zone)
                        && LiveScreen.Pit && Candidate.All.Count > CrowdRoomy)
                        tag.blocked = true; // the set's monitor lists every K.O. (17.2): a full arena keeps the Patron in sight
                    continue;
                }
                float nameHalf = tag.namePill.sizeDelta.x * 0.5f + 10f, nameHeight = 14f + NamePillHeight;
                if (tag.bubblePill.gameObject.activeSelf)
                {
                    tag.bubblePill.gameObject.SetActive(false);
                    tag.halfWidth = nameHalf;
                    tag.height = nameHeight;
                    if (!Covers(tag.at.x, tag.at.y, nameHalf, nameHeight, zone)) continue;
                }
                // The nearer side first, then the other one.
                float toLeft = zone.xMin - nameHalf - 6f, toRight = zone.xMax + nameHalf + 6f;
                bool leftFirst = tag.at.x - toLeft <= toRight - tag.at.x;
                if (TrySlide(tag, leftFirst ? toLeft : toRight, nameHalf, screenHalf, zone)) continue;
                if (TrySlide(tag, leftFirst ? toRight : toLeft, nameHalf, screenHalf, zone)) continue;
                // A small arena keeps every name, even over the edge of the Patron: with a few players, each name is the
                // whole point (with 2 players, one name hidden for the whole fight).
                if (Candidate.All.Count > CrowdRoomy) tag.blocked = true;
            }
            return on;
        }

        /// <summary>
        /// Slides a tag sideways to <paramref name="x"/>, kept inside the picture: refused when that is too far from its
        /// candidate or still on the Patron (<paramref name="zone"/>). A slide stopped by the edge of the picture used to be
        /// refused outright, 1 px short (28/11: two players, both names gone for the whole fight).
        /// </summary>
        static bool TrySlide(NameTag tag, float x, float half, float screenHalf, Rect zone)
        {
            float edge = screenHalf - half;
            if (edge > 0f) x = Mathf.Clamp(x, -edge, edge);
            if (Mathf.Abs(x - tag.at.x) > PatronShiftMax || Covers(x, tag.at.y, half, tag.height, zone)) return false;
            tag.at = new Vector2(x, tag.at.y);
            tag.root.anchoredPosition = tag.at;
            return true;
        }

        static bool Covers(float x, float y, float half, float height, Rect zone) =>
            x + half > zone.xMin && x - half < zone.xMax && y + height > zone.yMin && y < zone.yMax;

        static readonly Vector3[] footprint = new Vector3[9];

        /// <summary>
        /// The Patron on the name layer, his phase only: his body as LiveRound measured it (the same column his zone keeps
        /// in the picture, LiveArena.PatronZone) and his gold ring, a little padding around.
        /// </summary>
        bool PatronFootprint(LiveRound round, out Rect zone)
        {
            zone = default;
            if (!round || round.Phase != LivePhase.Patron || !round.PatronAlive) return false;
            var boss = round.Patron;
            if (!cam && !Project(boss.transform.position, out _)) return false;
            Vector3 p = boss.transform.position;
            // His body without the reach of his arms (that is for keeping him in the picture): his torso, plates and head.
            float half = Mathf.Max(round.PatronBodyRadius * 0.85f, boss.Radius), height = round.PatronBodyHeight;
            Vector3 right = cam.transform.right, fwd = cam.transform.forward;
            right.y = 0f;
            fwd.y = 0f;
            right = right.sqrMagnitude > 0.001f ? right.normalized : Vector3.right;
            fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
            Vector3 up = Vector3.up * height, shoulders = Vector3.up * height * 0.82f;
            footprint[0] = p - right * half;
            footprint[1] = p + right * half;
            footprint[2] = p - fwd * half;
            footprint[3] = p + fwd * half;
            footprint[4] = p + shoulders - right * half - fwd * half;
            footprint[5] = p + shoulders + right * half - fwd * half;
            footprint[6] = p + shoulders + fwd * half;
            footprint[7] = p + up + fwd * half * 0.45f;
            footprint[8] = p + up;
            float xMin = float.MaxValue, xMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
            foreach (var w in footprint)
            {
                if (!Project(w, out Vector2 s)) return false;
                xMin = Mathf.Min(xMin, s.x);
                xMax = Mathf.Max(xMax, s.x);
                yMin = Mathf.Min(yMin, s.y);
                yMax = Mathf.Max(yMax, s.y);
            }
            const float pad = 14f;
            zone = Rect.MinMaxRect(xMin - pad, yMin - pad, xMax + pad, yMax + pad);
            return true;
        }

        // ---------- Who gets a name ----------

        /// <summary>The supporters who just gave or followed (LiveHUD.Fans), the most recent first, up to <paramref name="cap"/>.</summary>
        void AddActiveFans(int cap, float now)
        {
            for (int k = 0; k < cap; k++)
            {
                Candidate best = null;
                float bestAt = 0f;
                foreach (var c in Candidate.All)
                {
                    // The K.O. are AddDowned's (all of them stay: they must not come in through here).
                    if (!c || c.Viewer == null || c.Down || shown.Contains(c)) continue;
                    float at = ActiveFanSince(c.Viewer, now);
                    if (at < 0f || (best && at <= bestAt)) continue;
                    best = c;
                    bestAt = at;
                }
                if (!best) return;
                shown.Add(best);
            }
        }

        /// <summary>The ones who just wrote or got pinged, newest first, supporters before the others, up to <paramref name="cap"/>.</summary>
        void AddSpotlit(int cap)
        {
            spotScratch.Clear();
            foreach (var c in Candidate.All)
                if (c && c.Viewer != null && c.Spotlit && !c.Down && !shown.Contains(c)) spotScratch.Add(c);
            if (spotScratch.Count > 1) spotScratch.Sort(BySpotlight);
            int added = 0;
            for (int pass = 0; pass < 2 && added < cap; pass++)
                foreach (var c in spotScratch)
                {
                    if (added >= cap) break;
                    if (IsPriorityFan(c.Viewer) != (pass == 0) || shown.Contains(c)) continue;
                    shown.Add(c);
                    added++;
                }
        }

        // ---------- Finding your own candidate (17.1) ----------

        /// <summary>Notes when each spotlight started (a candidate's SpotlightUntil moving forward = it just acted again).</summary>
        void TrackSpotlights(float time)
        {
            foreach (var c in Candidate.All)
            {
                if (!c) continue;
                float until = c.SpotlightUntil;
                if (seenSpot.TryGetValue(c, out float seen) && until <= seen + 0.01f) continue;
                seenSpot[c] = until;
                if (until > time) spotStart[c] = time;
            }
            // Candidates gone (end of the live, retired): forget them now and then.
            if (lastNamed.Count > 64) Forget(lastNamed);
            if (seenSpot.Count > 64)
            {
                Forget(seenSpot);
                Forget(spotStart);
                Forget(tapUntil);
                Forget(tapNext);
            }
        }

        static readonly List<Candidate> forgetScratch = new(16);

        static void Forget(Dictionary<Candidate, float> map)
        {
            forgetScratch.Clear();
            foreach (var key in map.Keys)
                if (!key) forgetScratch.Add(key);
            foreach (var key in forgetScratch) map.Remove(key);
        }

        /// <summary>A small arena: every standing candidate gets a quiet name.</summary>
        void AddEveryone()
        {
            foreach (var c in Candidate.All)
                if (c && c.Viewer != null && !c.Down && !shown.Contains(c)) shown.Add(c);
        }

        // ---------- The show's introduction (owner, 28/11: "les noms se chevauchent" with 24 candidates) ----------

        /// <summary>
        /// Past this many candidates the introduction names them in two halves: 24 pills of ~250 px in a band 1080 wide
        /// and 650 tall piled up (Captures/v1/ShowStart_r2.png), 12 fit.
        /// </summary>
        const int IntroOneGroup = 12;
        /// <summary>Each half's turn (the first one starts under the show's stinger, 0.75 s, so it gets that much more).</summary>
        const float IntroGroupSeconds = 2.5f, IntroStinger = 0.8f;
        /// <summary>Two pills closer than this (name-layer units, ~the picture's pixels) never share a half.</summary>
        const float IntroNearX = 330f, IntroNearY = 110f;

        readonly Dictionary<Candidate, int> introGroup = new();
        readonly List<Candidate> introOrder = new(32);
        readonly int[] introCount = new int[2];
        int introRound = -1, introGroups = 1;

        /// <summary>
        /// Which part of the show's introduction is on: -1 = none (the show is past it, or another phase), 0 = the first
        /// half (or everyone, with 12 candidates or fewer), 1 = the second half. With one group: the first
        /// <see cref="IntroSeconds"/> of the show (4 s); with two: 3.3 s each, so each name is up 2.5 s after the stinger.
        /// </summary>
        int IntroPart(LiveRound round)
        {
            if (round.Phase != LivePhase.Show) return -1;
            float elapsed = round.showTime - round.TimeLeft;
            if (introRound != round.Round)
            {
                introRound = round.Round;
                SplitIntro();
            }
            if (introGroups <= 1) return elapsed < IntroSeconds ? 0 : -1;
            float first = IntroStinger + IntroGroupSeconds;
            if (elapsed < first) return 0;
            return elapsed < first + IntroGroupSeconds ? 1 : -1;
        }

        /// <summary>
        /// The two halves of the introduction, from where the candidates are going (LiveRound.BeginShow gave them their
        /// spots over the band; they are still walking up from the line-up): candidates whose pills would be side by side
        /// go to different halves (a greedy split, top to bottom, left to right, so neighbours alternate).
        /// </summary>
        void SplitIntro()
        {
            introGroup.Clear();
            introOrder.Clear();
            introCount[0] = introCount[1] = 0;
            foreach (var c in Candidate.All)
                if (c && c.Viewer != null) introOrder.Add(c);
            introGroups = introOrder.Count > IntroOneGroup ? 2 : 1;
            if (introGroups == 1)
            {
                foreach (var c in introOrder) introGroup[c] = 0;
                return;
            }
            introOrder.Sort(ByHomeOnScreen);
            foreach (var c in introOrder) AssignIntro(c);
        }

        void AssignIntro(Candidate c)
        {
            if (!HomeOnScreen(c, out Vector2 at))
            {
                int g0 = introCount[0] <= introCount[1] ? 0 : 1;
                introGroup[c] = g0;
                introCount[g0]++;
                return;
            }
            int near0 = 0, near1 = 0;
            foreach (var pair in introGroup)
            {
                if (!pair.Key || !HomeOnScreen(pair.Key, out Vector2 other)) continue;
                if (Mathf.Abs(other.x - at.x) >= IntroNearX || Mathf.Abs(other.y - at.y) >= IntroNearY) continue;
                if (pair.Value == 0) near0++;
                else near1++;
            }
            int g = near0 < near1 ? 0 : near1 < near0 ? 1 : introCount[0] <= introCount[1] ? 0 : 1;
            introGroup[c] = g;
            introCount[g]++;
        }

        bool HomeOnScreen(Candidate c, out Vector2 at) => Project(c.Home + Vector3.up * 2.3f, out at);

        sealed class HomeOrder : IComparer<Candidate>
        {
            public LiveHUD hud;

            public int Compare(Candidate a, Candidate b)
            {
                bool ha = hud.HomeOnScreen(a, out Vector2 pa), hb = hud.HomeOnScreen(b, out Vector2 pb);
                if (ha != hb) return ha ? -1 : 1;
                // Rows from the top (bands of ~one pill), then left to right.
                int ra = Mathf.FloorToInt(-pa.y / IntroNearY), rb = Mathf.FloorToInt(-pb.y / IntroNearY);
                if (ra != rb) return ra.CompareTo(rb);
                return pa.x.CompareTo(pb.x);
            }
        }

        HomeOrder homeOrder;
        HomeOrder ByHomeOnScreen => homeOrder ??= new HomeOrder { hud = this };

        /// <summary>This half of the introduction (a candidate who came in since is put in the half with fewer neighbours).</summary>
        void AddIntroGroup(int part)
        {
            foreach (var c in Candidate.All)
            {
                if (!c || c.Viewer == null || c.Down || shown.Contains(c)) continue;
                if (!introGroup.TryGetValue(c, out int g))
                {
                    if (introGroups > 1) AssignIntro(c);
                    else introGroup[c] = 0;
                    g = introGroup[c];
                }
                if (introGroups <= 1 || g == part) shown.Add(c);
            }
        }

        /// <summary>
        /// Whoever just acted (wrote, gave, got pinged) in the last <see cref="FreshSeconds"/>: their name, even past the
        /// arena's budget (the chat bubble stays on the budget). "J'écris, mon perso s'allume", every time.
        /// </summary>
        void AddFresh(float time)
        {
            foreach (var c in Candidate.All)
            {
                if (!c || c.Viewer == null || c.Down || !c.Spotlit || shown.Contains(c)) continue;
                if (spotStart.TryGetValue(c, out float at) && time - at < FreshSeconds) shown.Add(c);
            }
        }

        /// <summary>
        /// The roll call: <paramref name="slots"/> names that turn over the candidates named least recently,
        /// <see cref="RollSeconds"/> each, so a viewer who only watches still sees their name come up regularly
        /// (24 candidates, 3 slots: about every 20 s).
        /// </summary>
        void AddRollCall(float time, int slots)
        {
            for (int i = roll.Count - 1; i >= 0; i--)
            {
                var c = roll[i];
                if (c && !c.Down && c.Viewer != null && time < rollUntil[i]) continue;
                roll.RemoveAt(i);
                rollUntil.RemoveAt(i);
            }
            while (roll.Count < slots)
            {
                Candidate best = null;
                float bestAt = float.MaxValue;
                foreach (var c in Candidate.All)
                {
                    if (!c || c.Viewer == null || c.Down || shown.Contains(c) || roll.Contains(c)) continue;
                    float at = lastNamed.TryGetValue(c, out float t) ? t : float.MinValue;
                    if (at >= bestAt) continue;
                    best = c;
                    bestAt = at;
                }
                if (!best) break;
                roll.Add(best);
                rollUntil.Add(time + RollSeconds);
            }
            foreach (var c in roll)
                if (!shown.Contains(c)) shown.Add(c);
        }

        /// <summary>
        /// Tapping likes lights the name with its "x1,6" for <see cref="TapShowSeconds"/>, then it rests <see cref="TapGap"/>
        /// (a tapper who never stops would keep a name forever: at 24 tappers, 24 names). Up to <paramref name="cap"/> at
        /// once, those named least recently first.
        /// </summary>
        void AddTapWindows(float time, int cap)
        {
            int open = 0;
            foreach (var c in Candidate.All)
            {
                if (!c || c.Viewer == null || c.Down) continue;
                if (tapUntil.TryGetValue(c, out float until) && time < until)
                {
                    open++;
                    if (!shown.Contains(c)) shown.Add(c);
                }
            }
            while (open < cap)
            {
                Candidate best = null;
                float bestAt = float.MaxValue;
                foreach (var c in Candidate.All)
                {
                    if (!c || c.Viewer == null || c.Down || c.LikeHeat <= LikeShowHeat) continue;
                    if (tapNext.TryGetValue(c, out float next) && time < next) continue;
                    float at = lastNamed.TryGetValue(c, out float t) ? t : float.MinValue;
                    if (at >= bestAt) continue;
                    best = c;
                    bestAt = at;
                }
                if (!best) break;
                tapUntil[best] = time + TapShowSeconds;
                tapNext[best] = time + TapShowSeconds + TapGap;
                if (!shown.Contains(best)) shown.Add(best);
                open++;
            }
        }

        /// <summary>At most <paramref name="cap"/> names past the K.O. (the list is in priority order: the last ones go).</summary>
        void CapNames(int cap) => TrimShown(cap);

        /// <summary>With room to spare: the live's top givers keep a quiet name over their candidate.</summary>
        void AddRestingFans(int cap, float now)
        {
            int added = 0;
            foreach (var v in TopDonorsNow(now))
            {
                if (added >= cap) return;
                var c = Candidate.Of(v);
                if (!c || c.Down || shown.Contains(c)) continue;
                shown.Add(c);
                added++;
            }
        }

        /// <summary>
        /// "MVP lea_92  NIV 7  GÉANT  x1,6 ♥": the name, the weapon level in its aura color, the big boost if one runs,
        /// the tap boost in pink (the heart is an icon at the pill's right end). The crown and the supporter's badge sit
        /// at its left.
        /// </summary>
        void RedrawTag(NameTag tag, Candidate c, bool down, bool isCrowned, bool lead, bool spot, int level, int tier, int buff, int boost, int support)
        {
            // Owner, 27/11 evening ("c'est illisible") : a tag is THE NAME, big. The level and the buff word only for the
            // MVP / the crowned one; the likes show as the beating heart (no "x1,6" number on every tag).
            string name = Plain(Short(SafeName(c.Viewer), 14));
            if (down) tag.name.text = name + "  <color=#" + Hex(Danger) + ">K.O.</color>";
            else tag.name.text = TagText(name, lead, spot && (lead || isCrowned), spot && (lead || isCrowned) && buff >= 0, tier, level, buff);
            bool likeOnly = boost > 0 && !spot && !isCrowned && !lead;
            bool fanRim = support == SupportContract || support == SupportDonor;
            tag.name.color = down ? Caption : isCrowned || lead ? BrandGold : ViewerColor(c.Viewer);
            tag.pill.color = isCrowned ? CrownPillColor : likeOnly ? LikePillColor : PillColor;
            tag.rim.enabled = isCrowned || boost > 0 || down || fanRim;
            tag.rim.color = down ? Danger : isCrowned ? BrandGold : boost > 0 ? LikeColor : FanRimColor;
            SetActive(tag.crown, isCrowned);
            SetActive(tag.heart, boost > 0);

            var icon = SupportIcon(support);
            bool badge = icon != null;
            SetActive(tag.badge, badge);
            float left = isCrowned ? 50f : 16f;
            if (badge)
            {
                tag.badgeImage.sprite = icon;
                float x = isCrowned ? 50f : 12f;
                tag.badge.anchoredPosition = new Vector2(x, 1f);
                left = x + TagIcon + TagIconGap;
            }
            float right = boost > 0 ? 52f : 18f;
            tag.name.rectTransform.offsetMin = new Vector2(left, 0f);
            tag.name.rectTransform.offsetMax = new Vector2(-right, 0f);
            // B2 (28/11): "MVP zoedu13 NIV 20 RAGE" overflowed its 560 pill (the badge over the M, the heart over the E).
            // Too long: the buff word goes, then the level, then "MVP" (the gold name still says it); the name stays whole.
            if (!down && tag.name.preferredWidth + left + right > TagPillMax)
            {
                bool level0 = spot && (lead || isCrowned), buff0 = level0 && buff >= 0;
                for (int step = 0; step < 3 && tag.name.preferredWidth + left + right > TagPillMax; step++)
                {
                    if (buff0) buff0 = false;
                    else if (level0) level0 = false;
                    else lead = false;
                    tag.name.text = TagText(name, lead, level0, buff0, tier, level, buff);
                }
            }
            FitPill(tag.namePill, tag.name, left + right, TagPillMax);
        }

        /// <summary>The widest a name pill may be (a 14-character name, a badge and the heart fit).</summary>
        const float TagPillMax = 560f;

        /// <summary>"MVP  lea_92  NIV 7  GÉANT": the name, then the pieces asked for, in their colors.</summary>
        string TagText(string name, bool mvp, bool showLevel, bool showBuff, int tier, int level, int buff)
        {
            sb.Clear();
            if (mvp) sb.Append("MVP  ");
            sb.Append(name);
            if (showLevel) sb.Append("  <color=#").Append(TierHex[tier]).Append(">NIV ").Append(level).Append("</color>");
            if (showBuff && buff >= 0) sb.Append("  <color=#").Append(BuffHex[buff]).Append('>').Append(BuffWords[buff]).Append("</color>");
            return sb.ToString();
        }

        /// <summary>
        /// EVERY K.O. sees its name over its candidate (owner, 27/11: "plus de 5 K.O., on ne sait pas qui est K.O."):
        /// up to <paramref name="cap"/> at once; beyond that they take turns in pages of <paramref name="cap"/> every
        /// <see cref="KoPageSeconds"/> s (the set's monitor pages its K.O. list the same way), the ones who have not written
        /// yet first, then in order of their fall (stable, so a page does not reshuffle).
        /// </summary>
        void AddDowned(float time, int cap)
        {
            downs.Clear();
            foreach (var c in Candidate.All)
                if (c && c.Viewer != null && c.Down && !shown.Contains(c)) downs.Add(c);
            if (downs.Count == 0) return;
            if (downs.Count <= cap)
            {
                shown.AddRange(downs);
                return;
            }
            downs.Sort(ByKoOrder);
            int pages = (downs.Count + cap - 1) / cap;
            int page = Mathf.FloorToInt(time / KoPageSeconds) % pages;
            for (int i = page * cap; i < Mathf.Min(downs.Count, page * cap + cap); i++) shown.Add(downs[i]);
        }

        const float KoPageSeconds = 2.5f;
        readonly List<Candidate> downs = new(32);

        sealed class KoOrder : IComparer<Candidate>
        {
            public int Compare(Candidate a, Candidate b)
            {
                // Not written yet (they must be told) before a comeback already on its way; then by fall time.
                int wa = a.ChatRevivePending ? 1 : 0, wb = b.ChatRevivePending ? 1 : 0;
                if (wa != wb) return wa.CompareTo(wb);
                return a.DownSince.CompareTo(b.DownSince);
            }
        }

        static readonly KoOrder ByKoOrder = new();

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
