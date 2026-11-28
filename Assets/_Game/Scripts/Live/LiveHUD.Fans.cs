using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// The fans (owner, 27 Nov 2026): "que les gens qui s'abonnent soient mis en avant, que les gens qui mettent des
    /// cadeaux soient mis en avant ; et à la fin, dans la fiche du classement, les profils des top abonnés, des top non
    /// abonnés, différents classements, et un classement général".
    ///
    /// WHO IS WHO. One badge style everywhere (name tags in the arena, profile cards in COUPEZ): a gold pictogram at the
    /// left of the name, one per viewer, in this order:
    ///   SOUS CONTRAT   fan club, Super Fan / paying sub, or 300 coins over every live (LiveProfiles.UnderContract): the
    ///                  double ring (the double gold ring at their feet).
    ///   SOUTIEN        gave a gift in this live (LiveViewer.coinsThisLive > 0): the gift box.
    ///   NOUVEL ABONNÉ  followed the account during this live (LiveEvents.Followed): a person with a "+".
    ///   HABITUÉ+       presence rank 1-4 (3 lives or more, LiveProfiles): a star.
    /// "ABONNÉ" in the boards is the word of TikTok's French interface ("S'abonner" = follow): follows the account, or is
    /// in the fan club / a Super Fan (now or seen before), see <see cref="IsAbonne"/>. Fan club and Super Fans are also
    /// "sous contrat" (the double ring on their card).
    ///
    /// DURING THE FIGHT (LiveHUD.Tags): supporters' names carry the badge, contract and gifts add a gold rim; a gift in the
    /// last 20 s or a follow in the last 15 s puts the name first in line when the arena is crowded; the top givers of
    /// the live keep a quiet name tag while the arena has room (8 candidates or fewer).
    /// ARRIVALS (the ticker, through LiveHUD.Announce's ArrivalLine: one line every 3 s at most): a supporter back after 3
    /// minutes away ("lea_92 EST DE RETOUR · TOP SOUTIEN DU LIVE"), a past giver's first arrival tonight. The regulars'
    /// and the contract's first arrival stay LiveHUD.Announce's.
    /// INSCRIPTIONS: one ticker line 1.4 s in, "MERCI À NOS SOUTIENS · a · b · c" (top givers, then the contract).
    /// COUPEZ (page 3 of LiveHUD.Recap, "LE LIVE"): the CLASSEMENT GÉNÉRAL and one more board that turns every round:
    /// TOP ABONNÉS, TOP DONATEURS, TOP NON-ABONNÉS (with the "abonne-toi, fan club" hook). Three profile cards each: the
    /// place, the presence rank (LiveProfiles), the name in its color, the badge, the key number, the streak or lives.
    /// The general board's score is simply the KILLS SINCE THE LIVE STARTED (what the fight is about and what viewers
    /// already see in the round's top 3); ties go to the most MVPs, then to the most damage on the Patron.
    /// A 10 s COUPEZ has no room for a third page: <see cref="FansCoupezTime"/> stretches LiveRound's to 15 s.
    ///
    /// The live-wide numbers are kept here, from the round's recap at every round end (kills, damage on the Patron,
    /// rounds, MVPs) and from the live's events (gifts, follows, activity). Nothing new is written to disk.
    /// VOICE (later): <see cref="FanAnnounced"/> carries every supporter line as plain French text.
    /// </summary>
    public partial class LiveHUD
    {
        // ---------- Voice (later) ----------

        /// <summary>
        /// TODO voix : every supporter announcement (comebacks, a past giver's arrival, the inscriptions' thank-you line),
        /// as plain French text, for a text-to-speech later. Nothing listens yet. Main thread.
        /// </summary>
        public static event Action<string> FanAnnounced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFanStatics() => FanAnnounced = null;

        static void RaiseFanAnnounced(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try { FanAnnounced?.Invoke(text); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ---------- Tuning ----------

        const int SupportNone = 0, SupportContract = 1, SupportDonor = 2, SupportFollow = 3, SupportRegular = 4;
        /// <summary>COUPEZ is stretched to this for its third page (LiveRound's default is 10 s; LiveRound is not ours).</summary>
        const float FansCoupezTime = 15f;
        /// <summary>A gift / a follow this recent puts the name first in line during the fight.</summary>
        const float ActiveGiftSeconds = 20f, ActiveFollowSeconds = 15f;
        /// <summary>A supporter who comes back after this long away is announced, once every 10 minutes at most.</summary>
        const float ComebackAfter = 180f, ComebackRepeat = 600f;
        /// <summary>A past live's giver (coins over every live) has their first arrival tonight announced.</summary>
        const int PastDonorCoins = 100;
        /// <summary>The TOP DONATEURS cards show the coins given (false: "MERCI !" instead of the amount).</summary>
        const bool ShowDonorCoins = true;
        const int FanBoardSize = 3;

        // ---------- What we know about each viewer in this live ----------

        class FanStats
        {
            public LiveViewer viewer;
            public int kills, rounds, mvps, bestRound;
            public float damage;
            /// <summary>Time.unscaledTime of their last action, gift, follow, and of their last comeback line.</summary>
            public float lastActive = -1000f, lastGiftAt = -1000f, followedAt = -1000f, comebackAt = -1000f;
            public bool followedThisLive;
        }

        readonly Dictionary<string, FanStats> fans = new();
        readonly HashSet<string> pastDonorsAnnounced = new();
        readonly List<LiveViewer> topDonors = new(FanBoardSize + 1);
        float topDonorsAt = -10f;
        bool fansHooked, fanPhaseSeen;
        LivePhase fanPhase;
        float supportersLineAt = -1f;
        LiveRound coupezStretched, talliedFor;
        int talliedRound = -1, fanRounds;

        FanStats Fan(LiveViewer v)
        {
            if (v == null || string.IsNullOrEmpty(v.id)) return null;
            if (!fans.TryGetValue(v.id, out var s))
            {
                s = new FanStats { viewer = v };
                fans[v.id] = s;
            }
            return s;
        }

        FanStats PeekFan(LiveViewer v) => v != null && v.id != null && fans.TryGetValue(v.id, out var s) ? s : null;

        /// <summary>"Abonné" as TikTok's French interface says it: follows the account, or fan club / Super Fan (now or before).</summary>
        static bool IsAbonne(LiveViewer v)
        {
            if (v == null) return false;
            if (v.follower || v.fanClub || v.subscriber) return true;
            var p = LiveProfiles.Peek(v);
            return p != null && (p.fanClub || p.subscriber);
        }

        /// <summary>The viewer's badge (one, by priority): contract, gifts this live, a follow tonight, a presence rank.</summary>
        int SupportKind(LiveViewer v)
        {
            if (v == null) return SupportNone;
            if (LiveProfiles.UnderContract(v)) return SupportContract;
            if (v.coinsThisLive > 0) return SupportDonor;
            var s = PeekFan(v);
            if (s != null && s.followedThisLive) return SupportFollow;
            return LiveProfiles.RankIndex(LiveProfiles.Peek(v)) >= 1 ? SupportRegular : SupportNone;
        }

        /// <summary>Contract, gifts or a follow tonight: these go first in line for a name tag.</summary>
        bool IsPriorityFan(LiveViewer v)
        {
            int k = SupportKind(v);
            return k == SupportContract || k == SupportDonor || k == SupportFollow;
        }

        static Sprite SupportIcon(int kind)
        {
            switch (kind)
            {
                case SupportContract: return ContractIcon;
                case SupportDonor: return GiftIcon;
                case SupportFollow: return FollowIcon;
                case SupportRegular: return StarIcon;
                default: return null;
            }
        }

        /// <summary>The latest gift (20 s) or follow (15 s) of this viewer, or -1: the arena names them first.</summary>
        float ActiveFanSince(LiveViewer v, float now)
        {
            var s = PeekFan(v);
            if (s == null) return -1f;
            float at = -1f;
            if (now - s.lastGiftAt <= ActiveGiftSeconds) at = s.lastGiftAt;
            if (now - s.followedAt <= ActiveFollowSeconds) at = Mathf.Max(at, s.followedAt);
            return at;
        }

        /// <summary>The live's biggest givers, most first (refreshed once a second at most).</summary>
        List<LiveViewer> TopDonorsNow(float now)
        {
            if (now - topDonorsAt < 1f) return topDonors;
            topDonorsAt = now;
            topDonors.Clear();
            foreach (var v in LiveEvents.Viewers)
            {
                if (v == null || v.coinsThisLive <= 0) continue;
                int at = topDonors.Count;
                while (at > 0 && topDonors[at - 1].coinsThisLive < v.coinsThisLive) at--;
                if (at >= FanBoardSize) continue;
                topDonors.Insert(at, v);
                if (topDonors.Count > FanBoardSize) topDonors.RemoveAt(FanBoardSize);
            }
            return topDonors;
        }

        // ---------- Events ----------

        /// <summary>Hooks the live's events (BuildRecap calls it once). The HUD's OnDestroy is not ours: see <see cref="FansGone"/>.</summary>
        void BuildFans()
        {
            if (fansHooked) return;
            fansHooked = true;
            LiveEvents.Gifted += OnFanGifted;
            LiveEvents.Followed += OnFanFollowed;
            LiveEvents.Arrived += OnFanArrived;
            LiveEvents.Commented += OnFanCommented;
            LiveEvents.Liked += OnFanLiked;
        }

        void UnhookFans()
        {
            if (!fansHooked) return;
            fansHooked = false;
            LiveEvents.Gifted -= OnFanGifted;
            LiveEvents.Followed -= OnFanFollowed;
            LiveEvents.Arrived -= OnFanArrived;
            LiveEvents.Commented -= OnFanCommented;
            LiveEvents.Liked -= OnFanLiked;
        }

        /// <summary>The HUD was destroyed: the static events drop us at their next call.</summary>
        bool FansGone()
        {
            if (this) return false;
            UnhookFans();
            return true;
        }

        void OnFanGifted(LiveGift gift)
        {
            if (FansGone() || gift == null) return;
            var s = Fan(gift.viewer);
            if (s == null) return;
            s.lastGiftAt = s.lastActive = Time.unscaledTime;
            topDonorsAt = -10f;
        }

        void OnFanFollowed(LiveViewer v)
        {
            if (FansGone()) return;
            var s = Fan(v);
            if (s == null) return;
            s.followedAt = s.lastActive = Time.unscaledTime;
            s.followedThisLive = true;
        }

        void OnFanCommented(LiveViewer v, string text)
        {
            if (FansGone()) return;
            var s = Fan(v);
            if (s != null) s.lastActive = Time.unscaledTime;
        }

        void OnFanLiked(LiveViewer v, int count)
        {
            if (FansGone()) return;
            var s = Fan(v);
            if (s != null) s.lastActive = Time.unscaledTime;
        }

        /// <summary>
        /// Someone opens the live. Back after 3 minutes away and a supporter (contract, gifts tonight, Favori du public or
        /// more): "EST DE RETOUR". First time tonight and a past giver without contract nor rank: "SOUTIEN DU SHOW".
        /// (LiveHUD.Announce, which hears the event right after us, announces the regulars' and the contract's first arrival.)
        /// </summary>
        void OnFanArrived(LiveViewer v)
        {
            if (FansGone() || v == null) return;
            try
            {
                var s = Fan(v);
                if (s == null) return;
                float now = Time.unscaledTime;
                bool wasHere = s.lastActive > -999f;
                float away = now - s.lastActive;
                s.lastActive = now;
                if (wasHere)
                {
                    if (away < ComebackAfter || now - s.comebackAt < ComebackRepeat) return;
                    string what = ComebackWhat(v, now);
                    if (what == null) return;
                    s.comebackAt = now;
                    string name = SafeName(v), said = LiveCommentator.Spoken(v);
                    SupporterLine($"{name} EST DE RETOUR  ·  {what}", said != null ? $"{said} est de retour" : null, v);
                    return;
                }
                var p = LiveProfiles.Peek(v);
                if (p == null || p.totalCoins < PastDonorCoins) return;
                if (LiveProfiles.UnderContract(v) || LiveProfiles.RankIndex(p) >= 2) return; // LiveHUD.Announce says it
                if (!pastDonorsAnnounced.Add(v.id)) return;
                string who = SafeName(v), whoSaid = LiveCommentator.Spoken(v);
                SupporterLine($"{who}, SOUTIEN DU SHOW, est dans la salle", whoSaid != null ? $"{whoSaid}, soutien du show, est dans la salle" : null, v);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        string ComebackWhat(LiveViewer v, float now)
        {
            if (v.coinsThisLive > 0 && TopDonorsNow(now).Contains(v)) return "TOP SOUTIEN DU LIVE";
            if (LiveProfiles.UnderContract(v)) return "SOUS CONTRAT";
            if (v.coinsThisLive > 0) return "SOUTIEN DU LIVE";
            int rank = LiveProfiles.RankIndex(LiveProfiles.Peek(v));
            return rank >= 2 ? LiveProfiles.RankName(rank).ToUpperInvariant() : null;
        }

        /// <summary>A supporter's line on the ticker, in gold (LiveHUD.Announce's pace: one every 3 s), and for the voice.</summary>
        void SupporterLine(string text, string spoken, LiveViewer v)
        {
            ArrivalLine(text, BrandGold, v);
            RaiseFanAnnounced(spoken);
        }

        // ---------- Every frame (from UpdateRecap) ----------

        void UpdateFans(LiveRound round, float now)
        {
            if (!round) return;
            if (round != coupezStretched)
            {
                // Once per LiveRound: a value set by hand afterwards (the inspector, a test) is left alone.
                coupezStretched = round;
                if (round.coupezTime < FansCoupezTime) round.coupezTime = FansCoupezTime;
            }
            if (!fanPhaseSeen || round.Phase != fanPhase)
            {
                fanPhaseSeen = true;
                fanPhase = round.Phase;
                // After the stinger, once the menu is up.
                supportersLineAt = round.Phase == LivePhase.Inscriptions ? now + 1.4f : -1f;
            }
            if (supportersLineAt > 0f && now >= supportersLineAt)
            {
                supportersLineAt = -1f;
                SupportersLine(now);
            }
        }

        readonly List<LiveViewer> thanked = new(FanBoardSize);
        readonly List<string> spokenNames = new(FanBoardSize);

        /// <summary>"MERCI À NOS SOUTIENS · a · b · c": the live's top givers, then players under contract. Nothing when nobody.</summary>
        void SupportersLine(float now)
        {
            thanked.Clear();
            foreach (var v in TopDonorsNow(now))
                if (thanked.Count < FanBoardSize) thanked.Add(v);
            foreach (var c in Candidate.All)
            {
                if (thanked.Count >= FanBoardSize) break;
                if (!c || c.Viewer == null || thanked.Contains(c.Viewer) || !LiveProfiles.UnderContract(c.Viewer)) continue;
                thanked.Add(c.Viewer);
            }
            if (thanked.Count == 0) return;
            sb.Clear();
            sb.Append("MERCI À NOS SOUTIENS");
            foreach (var v in thanked) sb.Append("  ·  ").Append(Short(SafeName(v), 14));
            BandLine(sb.ToString(), BrandGold, 4f, "fans|soutiens", null, false, false);
            // The voice: the names as the commentator says them (LiveSpeech), the masked ones left out.
            spokenNames.Clear();
            foreach (var v in thanked)
                if (LiveCommentator.Spoken(v) is string said) spokenNames.Add(said);
            if (spokenNames.Count == 0) return;
            sb.Clear();
            sb.Append("Merci à nos soutiens : ");
            for (int i = 0; i < spokenNames.Count; i++) sb.Append(i == 0 ? "" : i == spokenNames.Count - 1 ? " et " : ", ").Append(spokenNames[i]);
            RaiseFanAnnounced(sb.ToString());
        }

        // ---------- Round end ----------

        /// <summary>The round's numbers join the live's (once per round: BeginRecap and the round's end event both call it).</summary>
        void TallyRound(LiveRound round)
        {
            if (!round || (round == talliedFor && round.Round == talliedRound)) return;
            talliedFor = round;
            talliedRound = round.Round;
            fanRounds++;
            var rec = round.Recap;
            if (rec.Count > 0)
            {
                foreach (var e in rec)
                    if (e != null && e.viewer != null) AddRound(e.viewer, e.kills, e.patronDamage, e.mvp);
                return;
            }
            foreach (var c in Candidate.All)
                if (c && c.Viewer != null) AddRound(c.Viewer, c.RoundKills, c.RoundPatronDamage, c == round.LastMvp);
        }

        void AddRound(LiveViewer v, int kills, float damage, bool mvp)
        {
            var s = Fan(v);
            if (s == null) return;
            kills = Mathf.Max(0, kills);
            s.kills += kills;
            s.damage += Mathf.Max(0f, damage);
            s.rounds++;
            if (mvp) s.mvps++;
            if (kills > s.bestRound) s.bestRound = kills;
        }

        // ---------- Boards (COUPEZ, page 3) ----------

        enum FanBoardKind { General, Abonnes, Donateurs, NonAbonnes }

        /// <summary>The second board turns every round, in this order (a board with nobody, or the general board's three again, is skipped).</summary>
        static readonly FanBoardKind[] FanRotation = { FanBoardKind.Abonnes, FanBoardKind.Donateurs, FanBoardKind.NonAbonnes };

        struct FanEntry
        {
            public LiveViewer viewer;
            public int value;
            public float tie;
        }

        class FanCard
        {
            public RectTransform root, badge;
            public CanvasGroup group;
            public Image badgeImage;
            public Text rank, name, value, stat;
        }

        class FanSlot
        {
            public RectTransform root, label;
            public CanvasGroup labelGroup;
            public Image tagPlate;
            /// <summary>The caption's dark plate: its words were drawn straight over the arena (28/11 pass).</summary>
            public RectTransform captionPlate;
            public Text tag, caption;
            public readonly FanCard[] cards = new FanCard[FanBoardSize];
            public int count;
        }

        RectTransform page3, fanHookRoot;
        CanvasGroup page3Group, fanHookGroup;
        readonly FanSlot[] fanSlots = new FanSlot[2];
        readonly List<FanEntry> fanBoardA = new(FanBoardSize + 1), fanBoardB = new(FanBoardSize + 1);
        int fanTurn, fanTurnNext;
        bool fanHookOn;
        float fanCardHeight = 160f, fanSlotStep = 228f;

        const float FanCardGap = 18f, FanLabelHeight = 42f, FanHookHeight = 40f;
        static float FanCardWidth => (ContentWidth - 2f * FanCardGap) / 3f;

        float FanSlotTop(int i) => recapPageTop + i * fanSlotStep;

        /// <summary>Page 3 of COUPEZ: two board slots (a caps label and three profile cards each) and the fan club hook.</summary>
        void BuildFanPage()
        {
            page3 = UIKit.Rect("Page Le Live", recapRoot);
            UIKit.Stretch(page3);
            page3Group = page3.gameObject.AddComponent<CanvasGroup>();

            // Two boards and the hook share what is left above y 1000 (TikTok's gift combos).
            float room = LeftSafeBottom - recapPageTop;
            fanCardHeight = Mathf.Clamp((room - FanHookHeight - 2f * (FanLabelHeight + Space.XS + FanCardGap)) / 2f, 140f, 170f);
            fanSlotStep = FanLabelHeight + Space.XS + fanCardHeight + FanCardGap;
            for (int i = 0; i < 2; i++) fanSlots[i] = MakeFanSlot(i);

            fanHookRoot = UIKit.Rect("Fan Club Hook", page3);
            Box(fanHookRoot, Margin, FanSlotTop(1) + FanLabelHeight + Space.XS + fanCardHeight + 6f, ContentWidth, FanHookHeight);
            fanHookGroup = fanHookRoot.gameObject.AddComponent<CanvasGroup>();
            // A night plate under the line: its cyan words were drawn straight over the arena (28/11 pass).
            var hookPlate = UIKit.Rect("Plate", fanHookRoot);
            UIKit.Stretch(hookPlate);
            Solid(hookPlate, NightSolid, 10f);
            var hookIcon = Icon(fanHookRoot, ContractIcon, RegenCyan, UIKit.Left, new Vector2(CardPad, 0f), 32f);
            hookIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
            var hook = TxtAt(fanHookRoot, "ABONNE-TOI  ·  FAN CLUB : TON PERSO TE SUIT AU PROCHAIN LIVE", UIKit.Heading, 28, RegenCyan,
                TextAnchor.MiddleLeft, CardPad + 44f, 0f, ContentWidth - CardPad * 2f - 44f, FanHookHeight, false, true);
            BestFit(hook, TextSize.Min, 28);
            hook.supportRichText = false;
            fanHookRoot.gameObject.SetActive(false);
            page3.gameObject.SetActive(false);
        }

        FanSlot MakeFanSlot(int i)
        {
            var s = new FanSlot { root = UIKit.Rect("Board " + (i + 1), page3) };
            UIKit.Stretch(s.root);
            float top = FanSlotTop(i);
            s.label = UIKit.Rect("Label", s.root);
            Box(s.label, Margin, top, ContentWidth, FanLabelHeight);
            s.labelGroup = s.label.gameObject.AddComponent<CanvasGroup>();
            s.tag = Tag(s.label, "CLASSEMENT GÉNÉRAL", BrandGold, GoldInk, 0f, 0f, FanLabelHeight, TextSize.Label);
            s.tagPlate = s.tag.transform.parent.GetComponent<Image>();
            // The caption sits on a night plate fitted to its words (FitCaption), at the right of the label row.
            s.captionPlate = UIKit.Rect("Caption Plate", s.label);
            s.captionPlate.anchorMin = s.captionPlate.anchorMax = s.captionPlate.pivot = new Vector2(1f, 0.5f);
            s.captionPlate.anchoredPosition = Vector2.zero;
            s.captionPlate.sizeDelta = new Vector2(10f, FanLabelHeight);
            Solid(s.captionPlate, NightSolid, 10f);
            s.caption = TxtAt(s.label, "", UIKit.BodyBold, TextSize.Label, Caption, TextAnchor.MiddleRight, 400f, 0f, ContentWidth - 400f,
                FanLabelHeight, false, false);
            BestFit(s.caption, TextSize.Min, TextSize.Label);
            s.caption.supportRichText = false;
            s.caption.rectTransform.anchoredPosition -= new Vector2(CaptionInset, 0f); // inside its plate
            for (int k = 0; k < FanBoardSize; k++) s.cards[k] = MakeFanCard(s.root, k, top + FanLabelHeight + Space.XS);
            s.root.gameObject.SetActive(false);
            return s;
        }

        const float CaptionInset = 14f;

        /// <summary>The caption's plate hugs its words (14 units of air each side), its right edge on the grid line.</summary>
        void FitCaption(FanSlot s)
        {
            if (!s.captionPlate) return;
            float room = ContentWidth - 400f;
            float width = Mathf.Min(room, s.caption.preferredWidth) + 2f * CaptionInset;
            s.captionPlate.sizeDelta = new Vector2(width, FanLabelHeight);
            s.captionPlate.anchoredPosition = Vector2.zero;
            SetActive(s.captionPlate, !string.IsNullOrEmpty(s.caption.text));
        }

        /// <summary>
        /// A profile card, read top-down: the place medal and the presence rank (the badge in the corner), the name big in
        /// its color, the key number huge with its unit, the streak or the lives on the right.
        /// </summary>
        FanCard MakeFanCard(RectTransform parent, int k, float top)
        {
            float w = FanCardWidth, h = fanCardHeight;
            var c = new FanCard { root = UIKit.Rect("Card " + (k + 1), parent) };
            Box(c.root, Margin + k * (w + FanCardGap), top, w, h);
            CenterPivot(c.root); // pops from its middle
            c.group = c.root.gameObject.AddComponent<CanvasGroup>();
            var plate = Card(c.root, k == 0 ? Raised : NightSolid, PlaceColors[k], Accent.Top, CardRadius, 5f);
            var wash = UIKit.Rect("Wash", plate);
            UIKit.Stretch(wash, 2f);
            UIKit.Image(wash, WithAlpha(PlaceColors[k], k == 0 ? 0.16f : 0.1f), UIKit.FadeUpSprite).raycastTarget = false;

            const float pad = 18f, row0 = 16f, medal = 36f;
            var disc = Child(c.root, "Medal", pad, row0, medal, medal);
            UIKit.Image(disc, PlaceColors[k], UIKit.Circle).raycastTarget = false;
            var place = Txt(disc, (k + 1).ToString(), UIKit.Display, TextSize.Min, GoldInk, TextAnchor.MiddleCenter, false, false);
            UIKit.Stretch(place.rectTransform);
            c.rank = TxtAt(c.root, "", UIKit.BodyBold, TextSize.Label, Caption, TextAnchor.MiddleLeft, pad + medal + 10f, row0, w - pad * 2f - medal - 10f - 44f,
                medal, false, false);
            BestFit(c.rank, 20, TextSize.Label);
            c.rank.supportRichText = false;
            c.badge = Child(c.root, "Badge", w - pad - 34f, row0 + 1f, 34f, 34f);
            c.badgeImage = UIKit.Image(c.badge, BrandGold, ContractIcon);
            c.badgeImage.preserveAspect = true;
            c.badgeImage.raycastTarget = false;

            float nameTop = row0 + medal + 4f, nameH = Mathf.Max(44f, h * 0.31f);
            c.name = TxtAt(c.root, "", UIKit.Display, 42, UIKit.Ink, TextAnchor.MiddleLeft, pad, nameTop, w - pad * 2f, nameH, true);
            BestFit(c.name, 28, 42);
            c.name.supportRichText = false;
            float valueTop = nameTop + nameH, valueH = h - valueTop - 8f;
            c.value = TxtAt(c.root, "", UIKit.Display, 48, UIKit.Ink, TextAnchor.MiddleLeft, pad, valueTop, w - pad * 2f, valueH, true);
            c.value.horizontalOverflow = HorizontalWrapMode.Overflow;
            c.stat = TxtAt(c.root, "", UIKit.Display, TextSize.Min, Caption, TextAnchor.MiddleRight, w - pad - 120f, valueTop + 4f, 120f, valueH - 4f, true, false);
            c.stat.horizontalOverflow = HorizontalWrapMode.Overflow;
            c.stat.supportRichText = false;
            c.root.gameObject.SetActive(false);
            return c;
        }

        /// <summary>
        /// Fills page 3 for the round that just ended: the general board (from round 2), then the next board of the
        /// rotation that has somebody (and is not the general board's three again). False when there is nothing to show,
        /// or no room for a third page (a COUPEZ under 14.5 s). Called again if LiveRound refills its recap: same choice.
        /// </summary>
        bool FillFanBoards(LiveRound round)
        {
            fanHookOn = false;
            SetActive(fanHookRoot, false);
            bool room = round && round.coupezTime >= FansCoupezTime - 0.5f;
            fanBoardA.Clear();
            fanBoardB.Clear();
            // After one round the general board is the podium again: it comes from the second round on.
            if (room && fanRounds > 1) CollectBoard(FanBoardKind.General, fanBoardA);

            bool second = false;
            var secondKind = FanBoardKind.General;
            fanTurnNext = fanTurn;
            for (int k = 0; room && k < FanRotation.Length; k++)
            {
                int at = (fanTurn + k) % FanRotation.Length;
                var kind = FanRotation[at];
                CollectBoard(kind, fanBoardB);
                if (fanBoardB.Count == 0) continue;
                if (kind != FanBoardKind.Donateurs && SameViewers(fanBoardA, fanBoardB)) continue;
                second = true;
                secondKind = kind;
                fanTurnNext = (at + 1) % FanRotation.Length;
                break;
            }
            if (!second) fanBoardB.Clear();

            int slot = 0;
            if (fanBoardA.Count > 0) FillFanSlot(fanSlots[slot++], FanBoardKind.General, fanBoardA);
            if (second)
            {
                FillFanSlot(fanSlots[slot], secondKind, fanBoardB);
                if (secondKind == FanBoardKind.NonAbonnes)
                {
                    fanHookOn = true;
                    SetTop(fanHookRoot, FanSlotTop(slot) + FanLabelHeight + Space.XS + fanCardHeight + 6f);
                    SetActive(fanHookRoot, true);
                    fanHookGroup.alpha = 0f;
                }
                slot++;
            }
            for (int i = slot; i < 2; i++)
            {
                fanSlots[i].count = 0;
                SetActive(fanSlots[i].root, false);
            }
            return slot > 0;
        }

        /// <summary>COUPEZ is over: the next round shows the next board of the rotation.</summary>
        void CommitFanBoards() => fanTurn = fanTurnNext;

        /// <summary>The best three of a board. Kills boards: viewers with at least one kill this live; givers: any coin.</summary>
        void CollectBoard(FanBoardKind kind, List<FanEntry> into)
        {
            into.Clear();
            if (kind == FanBoardKind.Donateurs)
            {
                foreach (var v in LiveEvents.Viewers)
                {
                    if (v == null || v.coinsThisLive <= 0) continue;
                    var s = PeekFan(v);
                    InsertBest(into, new FanEntry { viewer = v, value = v.coinsThisLive, tie = s != null ? s.kills : 0 });
                }
                return;
            }
            foreach (var s in fans.Values)
            {
                if (s.viewer == null || s.kills <= 0) continue;
                if (kind == FanBoardKind.Abonnes && !IsAbonne(s.viewer)) continue;
                if (kind == FanBoardKind.NonAbonnes && IsAbonne(s.viewer)) continue;
                InsertBest(into, new FanEntry { viewer = s.viewer, value = s.kills, tie = s.mvps * 1000000f + s.damage });
            }
        }

        static void InsertBest(List<FanEntry> list, FanEntry e)
        {
            int at = list.Count;
            while (at > 0 && Better(e, list[at - 1])) at--;
            if (at >= FanBoardSize) return;
            list.Insert(at, e);
            if (list.Count > FanBoardSize) list.RemoveAt(FanBoardSize);
        }

        static bool Better(FanEntry a, FanEntry b) => a.value != b.value ? a.value > b.value : a.tie > b.tie;

        static bool SameViewers(List<FanEntry> a, List<FanEntry> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i].viewer != b[i].viewer) return false;
            return true;
        }

        static string BoardTitle(FanBoardKind kind)
        {
            switch (kind)
            {
                case FanBoardKind.Abonnes: return "TOP ABONNÉS";
                case FanBoardKind.Donateurs: return "TOP DONATEURS";
                case FanBoardKind.NonAbonnes: return "TOP NON-ABONNÉS";
                default: return "CLASSEMENT GÉNÉRAL";
            }
        }

        /// <summary>One color = one meaning (Docs/ModeLive.md 16.1): the show's gold, the contract's cyan, the chat's mint.</summary>
        static Color BoardColor(FanBoardKind kind)
        {
            switch (kind)
            {
                case FanBoardKind.Abonnes: return RegenCyan;
                case FanBoardKind.NonAbonnes: return Mint;
                default: return BrandGold;
            }
        }

        string BoardCaption(FanBoardKind kind)
        {
            switch (kind)
            {
                case FanBoardKind.Abonnes: return "ABONNÉS ET FAN CLUB  ·  TUÉS DU LIVE";
                case FanBoardKind.Donateurs: return "MERCI POUR VOS CADEAUX";
                case FanBoardKind.NonAbonnes: return "PAS ENCORE ABONNÉS  ·  TUÉS DU LIVE";
                default: return fanRounds > 1 ? $"TUÉS DU LIVE  ·  {fanRounds} MANCHES" : "TUÉS DU LIVE  ·  1 MANCHE";
            }
        }

        void FillFanSlot(FanSlot s, FanBoardKind kind, List<FanEntry> list)
        {
            s.count = Mathf.Min(list.Count, FanBoardSize);
            SetActive(s.root, s.count > 0);
            if (s.count == 0) return;
            s.tagPlate.color = BoardColor(kind);
            s.tag.text = BoardTitle(kind);
            FitTag(s.tag);
            s.caption.text = BoardCaption(kind);
            FitCaption(s);
            s.labelGroup.alpha = 0f;

            // Fewer than three: the cards gather in the middle.
            float w = FanCardWidth, total = s.count * w + (s.count - 1) * FanCardGap, left = 540f - total * 0.5f;
            for (int k = 0; k < FanBoardSize; k++)
            {
                var card = s.cards[k];
                bool on = k < s.count;
                SetActive(card.root, on);
                if (!on) continue;
                var p = card.root.anchoredPosition;
                card.root.anchoredPosition = new Vector2(left + k * (w + FanCardGap) + w * 0.5f - 540f, p.y);
                FillFanCard(card, kind, list[k]);
            }
        }

        void FillFanCard(FanCard c, FanBoardKind kind, FanEntry e)
        {
            var v = e.viewer;
            c.name.text = Short(SafeName(v), 16);
            c.name.color = ViewerColor(v);

            // The presence rank (Docs/ModeLive.md 7): HABITUÉ and up, else the viewer's first lives.
            var p = LiveProfiles.Peek(v);
            int rank = LiveProfiles.RankIndex(p);
            int lives = p != null ? Mathf.Max(1, p.lives) : 1, streak = p != null ? p.streak : 0;
            if (rank >= 1)
            {
                c.rank.text = LiveProfiles.RankName(rank).ToUpperInvariant();
                c.rank.color = rank >= 3 ? BrandGold : UIKit.Ink;
            }
            else
            {
                c.rank.text = lives <= 1 ? "1ER LIVE" : $"{lives}E LIVE";
                c.rank.color = lives <= 1 ? Mint : UIKit.Ink;
            }

            int support = SupportKind(v);
            var icon = SupportIcon(support);
            SetActive(c.badge, icon != null);
            if (icon) c.badgeImage.sprite = icon;

            string unit = "<size=" + TextSize.Label + "><color=#" + Hex(Caption) + ">";
            if (kind == FanBoardKind.Donateurs)
            {
                c.value.text = ShowDonorCoins
                    ? Thousands(e.value) + unit + (e.value > 1 ? " PIÈCES" : " PIÈCE") + "</color></size>"
                    : "MERCI !";
                c.value.color = BrandGold;
                c.stat.text = "";
            }
            else
            {
                c.value.text = e.value + unit + (e.value > 1 ? " TUÉS" : " TUÉ") + "</color></size>";
                c.value.color = UIKit.Ink;
                if (streak >= 2)
                {
                    c.stat.text = $"SÉRIE {streak}";
                    c.stat.color = BrandGold;
                }
                else
                {
                    c.stat.text = rank >= 1 ? $"{lives} LIVES" : "";
                    c.stat.color = Caption;
                }
            }
            c.root.localScale = Vector3.zero;
            c.group.alpha = 0f;
        }

        /// <summary>Page 3's entrance: the first board's label, its cards one by one, then the second board, then the hook.</summary>
        void UpdateFanPage(float t3, float alpha)
        {
            page3Group.alpha = alpha;
            SetActive(page3, alpha > 0f);
            if (alpha <= 0f) return;
            for (int i = 0; i < 2; i++)
            {
                var s = fanSlots[i];
                if (s.count == 0) continue;
                float st = t3 - 0.6f * i;
                s.labelGroup.alpha = EaseOutCubic(st / 0.3f);
                for (int k = 0; k < s.count; k++) Pop(s.cards[k].root, s.cards[k].group, st - 0.12f - 0.1f * k, 0.7f);
            }
            if (fanHookOn) fanHookGroup.alpha = Mathf.Clamp01((t3 - 1.4f) / 0.3f);
        }

        // ---------- Pictograms (drawn like LiveHUD.Icons') ----------

        static Sprite followIcon, starIcon;
        /// <summary>A person with a "+": followed the account tonight.</summary>
        static Sprite FollowIcon => followIcon ? followIcon : followIcon = PaintIcon(FollowShape);
        /// <summary>A star: a regular (Habitué and up).</summary>
        static Sprite StarIcon => starIcon ? starIcon : starIcon = PaintIcon(StarShape);

        static readonly Vector2[] StarPoints = MakeStar(0.92f, 0.4f);

        static Vector2[] MakeStar(float outer, float inner)
        {
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float r = i % 2 == 0 ? outer : inner;
                pts[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r - 0.06f);
            }
            return pts;
        }

        static float StarShape(Vector2 p) => SdPoly(p, StarPoints);

        static float FollowShape(Vector2 p)
        {
            float head = SdCircle(p, -0.2f, 0.36f, 0.27f);
            float body = SdBox(p, -0.2f, -0.5f, 0.32f, 0.16f) - 0.2f;
            float plus = Mathf.Min(SdBox(p, 0.64f, 0.06f, 0.25f, 0.08f), SdBox(p, 0.64f, 0.06f, 0.08f, 0.25f));
            return Mathf.Min(Mathf.Min(head, body), plus);
        }
    }
}
