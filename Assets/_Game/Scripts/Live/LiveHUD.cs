using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// The live screen, version 5 (Docs/ModeLive.md 12.1, 14.2-14.4, 14.7). The stream is watched ON A PHONE under
    /// TikTok's own interface. The owner: "des petits menus, pour que les gens se repèrent vite", "moins de trucs à
    /// l'écran". So the screen has three views, one per moment of the round, each a clean "menu":
    ///   INSCRIPTIONS  a menu: round and countdown, how to join, the INSCRITS list (it grows as people join), how to pick
    ///                 a weapon, the gifts and what tapping does (LiveHUD.Menu).
    ///   LE SHOW / LE PATRON  a compact fight HUD above the candidates' band: scoreboard, the Patron's bar, the audimat,
    ///                 the round's top 3, the Patron's lines. Names only over the candidates who just wrote (with their
    ///                 moderated message), tap hard (likes boost), lead or wear the crown (LiveHUD.Tags).
    ///   COUPEZ        a recap menu, in two pages: the podium and the awards, then the stats table (LiveHUD.Recap).
    /// Shared by all three: the ticker strip under TikTok's bar (teaching lines, arrivals, small gifts) and the alert
    /// overlay over the top of the HUD (big gifts, "LE PUBLIC EN VEUT PLUS", the round's banners), never over the fight.
    ///
    /// Map of the 1080x1920 canvas (y from the top):
    ///   0-280      TikTok's top bar. Only the operator's connection chip, in the corner.
    ///   280-328    the ticker strip (every phase).
    ///   284-424    the alert card, a few seconds at a time (covers the strip and the scoreboard only; the strip steps
    ///              aside meanwhile). Never over the Patron's bar.
    ///   332-604    fight: scoreboard 332-416, Patron bar, the forecast / K.O. row (LiveHUD.Stakes), audimat, top 3,
    ///              the Patron's line, 8-16 px apart (LayoutFight): ends above 610.
    ///   634-1286   the candidates' band (LiveArena 33-67 %): only name tags and speech bubbles during the fight.
    ///   332-1000   inscriptions and COUPEZ menus (left column ends at 1000, right column at 1040).
    ///   1000+ left, 1140+ everywhere: TikTok's gift combos, comments and input bar. Nothing of ours.
    ///   x > 960 from y 1100 to 1700: TikTok's buttons column (likes, comments, share). Nothing of ours either.
    /// Every card sits on the same grid (LiveHUD.Style: 48 px side margins, 16 px between cards, 24 px inside), the
    /// ticker strip alone runs edge to edge (its content on the grid too).
    /// Text is only rebuilt when the value behind it changes; the other live systems may still return defaults.
    /// The look (colors, type, plates, tags, motion, the stinger between two moments) is the SURVIS broadcast design
    /// system: LiveHUD.Style.cs, Docs/ModeLive.md 16. The arena around it is the TV set of LiveStage.
    /// </summary>
    public partial class LiveHUD : MonoBehaviour
    {
        // ---------- Layout (canvas units, y from the top of the 1080x1920 reference) ----------

        /// <summary>TikTok draws the channel's name and the viewer count over y 0-280.</summary>
        const float HudTop = 280f;
        const float StripHeight = 48f;
        /// <summary>Top of the scoreboard and of the menus' header card (under the strip).</summary>
        const float BlockTop = 332f;
        /// <summary>The fight HUD ends above this: the candidates' band starts at y 634.</summary>
        const float HudBottom = 610f;
        /// <summary>TikTok's gift combos cover the left side from here; its comments everything from 1140.</summary>
        const float LeftSafeBottom = 1000f;

        const float BoardLeft = Margin, BoardWidth = ContentWidth, BoardHeight = 84f;
        const float PatronBarHeight = 40f, AudimatHeight = 28f, Top3Height = 44f, TauntHeight = 40f;
        /// <summary>
        /// The fight HUD's rows share the room left above <see cref="FightBottom"/>: 16 px between them when there is room
        /// (the show), never less than 8 (the Patron's fight with everything on).
        /// </summary>
        const float FightBottom = 604f, FightGapMax = Space.S, FightGapMin = Space.XS;

        // ---------- Colors (the design system's tokens are in LiveHUD.Style.cs) ----------

        /// <summary>Dark band behind the ticker: words read over any fight.</summary>
        static readonly Color StripColor = new(0.03f, 0.04f, 0.058f, 0.92f);
        static readonly Color RowShade = new(1f, 1f, 1f, 0.045f);
        static readonly Color WeaponColor = UIKit.Hex(0x7FE3F0);
        /// <summary>Pink: the likes (the audimat, the tap boost).</summary>
        static readonly Color LikeColor = UIKit.Hex(0xFF4F7B);
        static readonly Color ChatColor = UIKit.Safe;
        static readonly Color PatronColor = UIKit.Hex(0xFF6A5E);
        /// <summary>Gold, silver, bronze.</summary>
        static readonly Color[] PlaceColors = { UIKit.Gold, UIKit.Hex(0xC9D1D9), UIKit.Hex(0xD08A4E) };
        /// <summary>Weapon tier colors, the same as the aura at the candidate's feet (Docs/ModeLive.md 14.1): 0 none .. 5 gold.</summary>
        static readonly string[] TierHex = { "C9CED3", "FFFFFF", "5FD08A", "6EC6FF", "D59CFF", "F4C84A" };
        static readonly string LikeHex = ColorUtility.ToHtmlStringRGB(UIKit.Hex(0xFF4F7B));

        RectTransform canvas;
        Camera cam;
        LiveRound hookedRound;
        LiveGifts hookedGifts;
        readonly System.Text.StringBuilder sb = new(128);
        LivePhase lastPhase;
        bool phaseSeen;

        void Awake()
        {
            Build();
            // Static events: hooked at once, so nothing that happens before the first frame is missed.
            LiveEvents.Gifted += OnGifted;
            LiveEvents.Arrived += OnArrived;
            LiveEvents.ConnectionChanged += OnConnection;
            LiveProfiles.RankedUp += OnRankedUp;
            LiveCommentator.Prompted += OnVoicePrompt;
        }

        void OnDestroy()
        {
            LiveEvents.Gifted -= OnGifted;
            LiveEvents.Arrived -= OnArrived;
            LiveEvents.ConnectionChanged -= OnConnection;
            LiveProfiles.RankedUp -= OnRankedUp;
            LiveCommentator.Prompted -= OnVoicePrompt;
            Unhook();
            if (hookedGifts) hookedGifts.Alert -= OnGiftAlert;
            hookedGifts = null;
        }

        /// <summary>LiveRound and LiveGifts are hooked lazily: either may come later, or be replaced.</summary>
        void Hook(LiveRound round)
        {
            if (round != hookedRound)
            {
                Unhook();
                hookedRound = round;
                if (round)
                {
                    round.Announced += ShowBanner;
                    round.Said += ShowTaunt;
                    round.CalledOut += ShowCallout;
                    round.RoundEnded += OnRoundEnded;
                }
            }
            var gifts = LiveGifts.Instance;
            if (gifts != hookedGifts)
            {
                if (hookedGifts) hookedGifts.Alert -= OnGiftAlert;
                hookedGifts = gifts;
                if (gifts) gifts.Alert += OnGiftAlert;
            }
        }

        void Unhook()
        {
            if (hookedRound)
            {
                hookedRound.Announced -= ShowBanner;
                hookedRound.Said -= ShowTaunt;
                hookedRound.CalledOut -= ShowCallout;
                hookedRound.RoundEnded -= OnRoundEnded;
            }
            hookedRound = null;
        }

        // ---------- Build ----------

        void Build()
        {
            canvas = UIKit.Canvas("Live HUD Canvas", transform, 12);
            // Back to front: the names stay under every panel.
            BuildTags();
            BuildFight();
            BuildMenu();
            BuildRecap();
            BuildStrip();
            BuildBig();
            BuildStinger();
            BuildConnection();
        }

        // ---------- Fight HUD: scoreboard, Patron bar, audimat, top 3, the Patron's line ----------

        RectTransform fightRoot, board, patronBar, chatBox, patronBox, tauntRoot, calloutRoot;
        CanvasGroup fightGroup;
        Text chatScore, phaseLabel, clock, patronScore, patronBarLabel, patronBarPercent;
        Image patronFill, patronTrail;
        Text taunt, callout;
        CanvasGroup tauntGroup, calloutGroup;
        float tauntUntil, calloutUntil, clockPulse, chatScoreAt = -10f, patronScoreAt = -10f, trailShown = 1f, trailHoldUntil;
        int shownChat = -1, shownPatronWins = -1, shownSecs = -1, shownPhaseKey = -1, shownBossLevel = -1, shownBossPercent = -1;
        int fightLayoutKey = -1;

        const float WingWidth = 328f, ScoreBoxWidth = 88f, BoardGap = Space.XS;

        void BuildFight()
        {
            fightRoot = UIKit.Rect("Fight HUD", canvas);
            UIKit.Stretch(fightRoot);
            fightGroup = fightRoot.gameObject.AddComponent<CanvasGroup>();
            fightGroup.alpha = 0f;
            fightGroup.blocksRaycasts = false;

            // The scorebug: [LE CHAT | score] [phase / clock] [score | LE PATRON], on the grid (48 to 1032).
            board = UIKit.Rect("Scoreboard", fightRoot);
            Box(board, BoardLeft, BlockTop, BoardWidth, BoardHeight);
            SoftShadow(board, 16f, 0.4f, 6f);

            var chatWing = Child(board, "Chat", 0f, 0f, WingWidth, BoardHeight);
            Glass(chatWing, Night, Mint, Accent.Left, 12f, 6f);
            float nameRoom = WingWidth - ScoreBoxWidth - CardPad - Space.S - 8f;
            var chatName = TxtAt(chatWing, "LE CHAT", UIKit.Display, 36, Mint, TextAnchor.MiddleLeft, CardPad, 0f, nameRoom, BoardHeight, true);
            BestFit(chatName, 28, 36);
            chatBox = Child(chatWing, "Score", WingWidth - ScoreBoxWidth - 8f, 8f, ScoreBoxWidth, BoardHeight - 16f);
            CenterPivot(chatBox);
            Solid(chatBox, Mint, 10f);
            chatScore = Txt(chatBox, "0", UIKit.Display, 54, GoldInk, TextAnchor.MiddleCenter, false, false);
            UIKit.Stretch(chatScore.rectTransform);

            float midW = BoardWidth - WingWidth * 2f - BoardGap * 2f;
            var mid = Child(board, "Clock", WingWidth + BoardGap, 0f, midW, BoardHeight);
            Glass(mid, Raised, BrandGold, Accent.Bottom, 12f, 4f);
            phaseLabel = TxtAt(mid, "", UIKit.Display, TextSize.Min, BrandGold, TextAnchor.MiddleCenter, 8f, 4f, midW - 16f, 30f, true, false);
            BestFit(phaseLabel, 20, TextSize.Min);
            clock = TxtAt(mid, "", UIKit.Display, 52, UIKit.Ink, TextAnchor.MiddleCenter, 0f, 28f, midW, 54f);
            CenterPivot(clock.rectTransform);

            var patronWing = Child(board, "Patron", BoardWidth - WingWidth, 0f, WingWidth, BoardHeight);
            Glass(patronWing, Night, BrandGold, Accent.None, 12f);
            var rightAccent = Child(patronWing, "Accent", WingWidth - 6f, 12f, 6f, BoardHeight - 24f);
            UIKit.Image(rightAccent, BrandGold).raycastTarget = false;
            patronBox = Child(patronWing, "Score", 8f, 8f, ScoreBoxWidth, BoardHeight - 16f);
            CenterPivot(patronBox);
            Solid(patronBox, BrandGold, 10f);
            patronScore = Txt(patronBox, "0", UIKit.Display, 54, GoldInk, TextAnchor.MiddleCenter, false, false);
            UIKit.Stretch(patronScore.rectTransform);
            var patronName = TxtAt(patronWing, "LE PATRON", UIKit.Display, 36, BrandGold, TextAnchor.MiddleRight, ScoreBoxWidth + Space.S + 8f, 0f,
                nameRoom, BoardHeight, true);
            BestFit(patronName, 28, 36);

            // The Patron's health, in his phase: a gold tag with his level, then the bar (a white trail shows each hit).
            patronBar = UIKit.Rect("Patron Bar", fightRoot);
            Box(patronBar, BoardLeft, 0f, BoardWidth, PatronBarHeight);
            var levelTag = Child(patronBar, "Level", 0f, 0f, 272f, PatronBarHeight);
            SlantPlate(levelTag, BrandGold);
            patronBarLabel = Txt(levelTag, "LE PATRON", UIKit.Display, TextSize.Label, GoldInk, TextAnchor.MiddleCenter, true, false);
            UIKit.Stretch(patronBarLabel.rectTransform);
            BestFit(patronBarLabel, 20, TextSize.Label);
            var track = Child(patronBar, "Track", 256f, 5f, BoardWidth - 256f, PatronBarHeight - 10f);
            Solid(track, new Color(0.02f, 0.025f, 0.035f, 0.9f), 8f);
            patronTrail = UIKit.Fill(track, new Color(1f, 0.96f, 0.86f, 0.9f), 4f);
            patronFill = UIKit.Fill(track, BrandGold, 4f);
            for (int i = 1; i < 4; i++)
            {
                var tick = UIKit.Rect("Tick", track);
                tick.anchorMin = new Vector2(i * 0.25f, 0f);
                tick.anchorMax = new Vector2(i * 0.25f, 1f);
                tick.sizeDelta = new Vector2(3f, -8f);
                UIKit.Image(tick, new Color(0f, 0f, 0f, 0.45f)).raycastTarget = false;
            }
            var rim = UIKit.Rect("Rim", track);
            UIKit.Stretch(rim);
            var rimImg = UIKit.Image(rim, WithAlpha(BrandGold, 0.6f), UIKit.RoundLineSprite);
            rimImg.type = Image.Type.Sliced;
            rimImg.pixelsPerUnitMultiplier = 2f;
            rimImg.raycastTarget = false;
            patronBarPercent = Txt(track, "", UIKit.Display, TextSize.Label, UIKit.Ink, TextAnchor.MiddleRight, false, true);
            UIKit.Stretch(patronBarPercent.rectTransform);
            patronBarPercent.rectTransform.offsetMax = new Vector2(-Space.S, 0f);
            var pctOutline = patronBarPercent.gameObject.AddComponent<UnityEngine.UI.Outline>();
            pctOutline.effectColor = new Color(0f, 0f, 0f, 0.7f);
            pctOutline.effectDistance = new Vector2(2f, -2f);
            patronBar.gameObject.SetActive(false);

            BuildForecast(fightRoot);
            BuildAudimat(fightRoot);
            BuildTop3(fightRoot);
            top3Group = top3Root.gameObject.AddComponent<CanvasGroup>();

            // The Patron's lines as a lower third: a gold "LE PATRON" tag, the quote on a plate that fades out to the right.
            tauntRoot = UIKit.Rect("Taunt", fightRoot);
            Box(tauntRoot, BoardLeft, 0f, BoardWidth, TauntHeight);
            var quotePlate = Child(tauntRoot, "Plate", 120f, 2f, BoardWidth - 120f, TauntHeight - 4f);
            UIKit.Image(quotePlate, new Color(Night.r, Night.g, Night.b, 0.94f), UIKit.FadeRightSprite).raycastTarget = false;
            var who = Tag(tauntRoot, Tracked("LE PATRON"), BrandGold, GoldInk, 0f, 2f, TauntHeight - 4f, TextSize.Min);
            float tagW = ((RectTransform)who.transform.parent).sizeDelta.x;
            taunt = TxtAt(tauntRoot, "", UIKit.BodyBold, 30, UIKit.Ink, TextAnchor.MiddleLeft, tagW + Space.S, 0f, BoardWidth - tagW - CardPad - Space.S,
                TauntHeight, true);
            BestFit(taunt, TextSize.Min, 30);
            taunt.supportRichText = false;
            tauntGroup = tauntRoot.gameObject.AddComponent<CanvasGroup>();
            tauntGroup.alpha = 0f;

            // The Patron's attack callouts ("LARGAGE !"): a red slanted alert, centered, sized to its word.
            calloutRoot = UIKit.Rect("Callout", fightRoot);
            Box(calloutRoot, 340f, 0f, 400f, CalloutHeight);
            SlantPlate(calloutRoot, Danger);
            callout = Txt(calloutRoot, "", UIKit.Display, 36, Color.white, TextAnchor.MiddleCenter, true, false);
            UIKit.Stretch(callout.rectTransform);
            callout.horizontalOverflow = HorizontalWrapMode.Overflow;
            calloutGroup = calloutRoot.gameObject.AddComponent<CanvasGroup>();
            calloutGroup.alpha = 0f;

            fightRows = new[] { patronBar, forecastRoot, audimatRoot, top3Root, tauntRoot, calloutRoot };
            fightRoot.gameObject.SetActive(false);
        }

        const float CalloutHeight = 46f;
        /// <summary>The rows under the scoreboard, in order: <see cref="fightRowTop"/> holds where each one goes.</summary>
        RectTransform[] fightRows;
        readonly float[] fightRowTop = new float[6];
        const int RowBar = 0, RowForecast = 1, RowAudimat = 2, RowTop3 = 3, RowTaunt = 4, RowCallout = 5;

        /// <summary>A placed rect gets a centered pivot (it pops and beats from its middle) without moving.</summary>
        static void CenterPivot(RectTransform r)
        {
            var size = r.sizeDelta;
            var p = r.pivot;
            r.pivot = UIKit.Center;
            r.anchoredPosition += new Vector2((0.5f - p.x) * size.x, (0.5f - p.y) * size.y);
        }

        /// <summary>
        /// Stacks the rows under the scoreboard: the ones that are off take no room, the others share the room left above
        /// y 604 (16 px between rows in the show, 8-10 in the Patron's fight with everything on). The Patron's phase adds his
        /// bar and the forecast: there the Patron's lines go to the ticker while a top 3 shows, and his attack callouts take
        /// the top 3's place for a moment, so the block always ends above the candidates' band. Rows glide to their new
        /// place (<see cref="GlideFightRows"/>) instead of jumping when one comes or goes.
        /// </summary>
        void LayoutFight(bool boss, bool forecast, bool audimat, bool top3)
        {
            int key = (boss ? 1 : 0) | (audimat ? 2 : 0) | (top3 ? 4 : 0) | (forecast ? 8 : 0);
            if (key == fightLayoutKey) return;
            fightLayoutKey = key;
            calloutOverTop3 = top3 && boss && forecast;
            bool tauntRow = !calloutOverTop3;

            int rows = 0;
            float used = BoardHeight;
            if (boss) { used += PatronBarHeight; rows++; }
            if (forecast) { used += ForecastHeight; rows++; }
            if (audimat) { used += AudimatHeight; rows++; }
            if (top3) { used += Top3Height; rows++; }
            if (tauntRow) { used += TauntHeight; rows++; }
            float gap = rows == 0 ? FightGapMax : Mathf.Clamp((FightBottom - BlockTop - used) / rows, FightGapMin, FightGapMax);

            float y = BlockTop + BoardHeight + gap;
            PlaceFightRow(RowBar, boss, ref y, PatronBarHeight, gap);
            PlaceFightRow(RowForecast, forecast, ref y, ForecastHeight, gap);
            PlaceFightRow(RowAudimat, audimat, ref y, AudimatHeight, gap);
            float top3Y = y;
            PlaceFightRow(RowTop3, top3, ref y, Top3Height, gap);
            fightRowTop[RowTaunt] = y;
            fightRowTop[RowCallout] = calloutOverTop3 ? top3Y + (Top3Height - CalloutHeight) * 0.5f : y + (TauntHeight - CalloutHeight) * 0.5f;
        }

        void PlaceFightRow(int row, bool on, ref float y, float height, float gap)
        {
            var r = fightRows[row];
            bool was = r.gameObject.activeSelf;
            r.gameObject.SetActive(on);
            if (!on) return;
            fightRowTop[row] = y;
            // A row that just appeared starts at its place (only the rows already there glide).
            if (!was) SetTop(r, y);
            y += height + gap;
        }

        /// <summary>Each row eases toward its place (about 0.2 s).</summary>
        void GlideFightRows()
        {
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 16f);
            for (int i = 0; i < fightRows.Length; i++)
            {
                var r = fightRows[i];
                if (!r || !r.gameObject.activeSelf) continue;
                float y = -r.anchoredPosition.y, target = fightRowTop[i];
                if (Mathf.Abs(y - target) < 0.25f)
                {
                    if (!Mathf.Approximately(y, target)) SetTop(r, target);
                    continue;
                }
                SetTop(r, Mathf.Lerp(y, target, k));
            }
        }

        /// <summary>The Patron's phase with a top 3: his callouts take the top 3's row for a moment (it fades under them).</summary>
        bool calloutOverTop3;
        CanvasGroup top3Group;

        void UpdateFight(LiveRound round, float now, bool on)
        {
            FadeView(fightRoot.gameObject, fightGroup, on, 5f);
            if (!fightRoot.gameObject.activeSelf) return;

            if (round.ChatWins != shownChat)
            {
                if (shownChat >= 0) chatScoreAt = now;
                shownChat = round.ChatWins;
                chatScore.text = shownChat.ToString();
            }
            if (round.PatronWins != shownPatronWins)
            {
                if (shownPatronWins >= 0) patronScoreAt = now;
                shownPatronWins = round.PatronWins;
                patronScore.text = shownPatronWins.ToString();
            }
            SetScale(chatBox, Beat(now - chatScoreAt, 0.22f));
            SetScale(patronBox, Beat(now - patronScoreAt, 0.22f));

            int phaseKey = (int)round.Phase * 4 + (round.Paused ? 1 : 0) + (round.ManualPatron ? 2 : 0);
            if (phaseKey != shownPhaseKey)
            {
                shownPhaseKey = phaseKey;
                // Short caps labels, letter-spaced: one idea, readable on a phone.
                string name = round.Phase == LivePhase.Patron ? (round.ManualPatron ? "PATRON EN DIRECT" : "LE PATRON EST LÀ") : "LE SHOW";
                phaseLabel.text = Tracked(round.Paused ? "PAUSE" : name);
                phaseLabel.color = round.Paused || round.ManualPatron ? Danger : BrandGold;
            }

            int secs = Mathf.Max(0, Mathf.CeilToInt(round.TimeLeft));
            bool hurry = round.Phase == LivePhase.Patron && secs <= 10 && round.Fighting;
            if (secs != shownSecs)
            {
                shownSecs = secs;
                clock.text = UIKit.FormatTime(secs);
                clock.color = hurry ? Danger : UIKit.Ink;
                if (hurry) clockPulse = now;
            }
            // The Patron's last 10 seconds: the clock turns red and nods once a second (small: text that jumps can't be read).
            SetScale(clock.rectTransform, hurry ? Beat(now - clockPulse, 0.05f) : 1f);

            bool boss = round.Phase == LivePhase.Patron && round.PatronAlive;
            if (boss)
            {
                float hp = round.Patron.HealthFraction;
                patronFill.fillAmount = hp;
                // The trail holds a moment after a hit, then catches up: every hit is seen.
                if (hp > trailShown) trailShown = hp;
                else if (trailShown > hp + 0.002f)
                {
                    if (trailHoldUntil <= 0f) trailHoldUntil = now + 0.35f;
                    if (now >= trailHoldUntil) trailShown = Mathf.MoveTowards(trailShown, hp, Time.unscaledDeltaTime * 0.4f);
                }
                else trailHoldUntil = 0f;
                patronTrail.fillAmount = trailShown;
                if (round.PatronLevel != shownBossLevel)
                {
                    shownBossLevel = round.PatronLevel;
                    patronBarLabel.text = $"PATRON  NIV. {shownBossLevel}";
                }
                int percent = Mathf.CeilToInt(hp * 100f);
                if (percent != shownBossPercent)
                {
                    shownBossPercent = percent;
                    patronBarPercent.text = percent + " %";
                }
            }
            else
            {
                trailShown = 1f;
                trailHoldUntil = 0f;
            }

            UpdateTop3(round, now);
            UpdateAudimat(now);
            int down = round.DownCount;
            LayoutFight(boss, ForecastVisible(round, boss, down), AudimatVisible(round), top3Count > 0);
            GlideFightRows();
            UpdateForecast(round, now, boss, down);

            float cl = calloutUntil - now, tl = tauntUntil - now;
            float calloutAlpha = cl <= 0f ? 0f : Mathf.Clamp01(cl / 0.4f);
            calloutGroup.alpha = calloutAlpha;
            SetScale(calloutRoot, cl > 0f ? Mathf.LerpUnclamped(0.6f, 1f, EaseOutBack(Mathf.Clamp01((1.6f - cl) / 0.25f))) : 1f);
            // B8 (28/11, final check): what the callout covers (his line, the top 3) comes back only once it is gone. The
            // cross-fade of its last 0.4 s drew the two texts over each other ("LA8GA2E!" on the top 3).
            float uncovered = cl > 0f ? 0f : Mathf.Clamp01(-cl / 0.25f);
            tauntGroup.alpha = tl <= 0f ? 0f : Mathf.Clamp01(tl / 0.6f) * uncovered * Mathf.Clamp01((4.5f - tl) / 0.25f);
            if (calloutOverTop3) tauntGroup.alpha = 0f; // his lines are on the ticker meanwhile (ShowTaunt)
            if (top3Group) top3Group.alpha = calloutOverTop3 ? uncovered : 1f;
        }

        // ---------- Events from the round ----------

        /// <summary>
        /// The round's banners. Inscriptions: the menu already shows the round ("MANCHE 3"). COUPEZ: the result becomes
        /// the recap's title. Anything else ("QUE LE SHOW COMMENCE !", "LE PATRON ARRIVE", admin texts) plays in the alert
        /// overlay over the top of the HUD, before the waiting gift alerts: never in the middle of the fight.
        /// </summary>
        void ShowBanner(string title, Color color, string subtitle, float seconds)
        {
            if (string.IsNullOrEmpty(title)) return;
            var round = LiveRound.Instance;
            if (round && round.Phase == LivePhase.Coupez && !recapTitleSet)
            {
                SetRecapTitle(title, color);
                return;
            }
            if (round && round.Phase == LivePhase.Inscriptions && title.StartsWith("MANCHE", System.StringComparison.Ordinal)) return;
            EnqueueBig(new BigItem
            {
                line1 = title, line2 = subtitle ?? "", line3 = "", color = UiColor(color), dark = true,
                seconds = Mathf.Clamp(seconds, 1.2f, 3f),
            }, true);
        }

        /// <summary>
        /// The Patron speaks: his line in the fight HUD, or on the ticker when a menu is up (or when his fight's HUD has no
        /// room left for it: his bar, the forecast and a top 3).
        /// </summary>
        void ShowTaunt(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            var round = LiveRound.Instance;
            if (round && (!round.Fighting || calloutOverTop3))
            {
                BandLine("« " + line + " »", BrandGold, 4f, "taunt", null, true, false);
                return;
            }
            taunt.text = $"« {line} »";
            tauntUntil = Time.unscaledTime + 4.5f;
        }

        void ShowCallout(string text)
        {
            callout.text = text;
            var size = calloutRoot.sizeDelta;
            size.x = callout.preferredWidth + 90f;
            calloutRoot.sizeDelta = size;
            calloutRoot.anchoredPosition = new Vector2(0f, calloutRoot.anchoredPosition.y);
            calloutUntil = Time.unscaledTime + 1.6f;
        }

        // ---------- Every frame ----------

        void LateUpdate()
        {
            if (!canvas) return;
            float now = Time.unscaledTime;
            var round = LiveRound.Instance;
            Hook(round);
            UpdateConnection(now);
            if (!round) return;

            if (!phaseSeen || round.Phase != lastPhase)
            {
                bool first = !phaseSeen;
                var previous = lastPhase;
                lastPhase = round.Phase;
                phaseSeen = true;
                if (round.Phase == LivePhase.Inscriptions) OpenMenu(now);
                if (round.Phase == LivePhase.Coupez) BeginRecap(round, now);
                else if (!first && previous == LivePhase.Coupez) EndRecap();
                // A broadcast "stinger" between two moments of the show (not on the very first frame).
                if (!first) PlayStinger(round.Phase, now);
            }

            UpdateFight(round, now, round.Fighting);
            UpdateMenu(round, now, round.Phase == LivePhase.Inscriptions);
            UpdateRecap(round, now);
            UpdateStrip(round, now);
            UpdateBig(now);
            UpdateTags(round, now, round.Fighting);
            UpdateShines(now);
            UpdateStinger(now);
        }

        // ---------- Helpers ----------

        /// <summary>
        /// Places a rect by its top-left corner in the 1080-wide layout, anchored to the top center of its parent
        /// (so the layout stays centered if the window is wider than 9:16).
        /// </summary>
        static void Box(RectTransform r, float left, float top, float width, float height)
        {
            r.anchorMin = r.anchorMax = r.pivot = UIKit.Top;
            r.anchoredPosition = new Vector2(left + width * 0.5f - 540f, -top);
            r.sizeDelta = new Vector2(width, height);
        }

        /// <summary>A child placed by its top-left corner inside its parent (x right, y down).</summary>
        static RectTransform Child(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var r = UIKit.Rect(name, parent);
            UIKit.Place(r, UIKit.TopLeft, new Vector2(x, -y), new Vector2(w, h));
            return r;
        }

        /// <summary>A bold label placed by its top-left corner inside its parent.</summary>
        static Text Lbl(RectTransform parent, string text, int size, Color color, TextAnchor align, float x, float y, float w, float h,
            FontStyle style = FontStyle.Bold)
        {
            var t = UIKit.Label(parent, text, size, color, align, style);
            UIKit.Place(t.rectTransform, UIKit.TopLeft, new Vector2(x, -y), new Vector2(w, h));
            return t;
        }

        /// <summary>Moves a top-pivoted rect to this y from the top of its parent.</summary>
        static void SetTop(RectTransform r, float top)
        {
            var p = r.anchoredPosition;
            p.y = -top;
            r.anchoredPosition = p;
        }

        /// <summary>Long texts shrink instead of spilling (best fit needs a truncating height to work).</summary>
        static void BestFit(Text t, int min, int max)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = max;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        static void FitPill(RectTransform pill, Text text, float padding, float max = 480f)
        {
            var size = pill.sizeDelta;
            size.x = Mathf.Min(max, text.preferredWidth + padding);
            pill.sizeDelta = size;
        }

        /// <summary>Fades a view in or out; inactive once invisible.</summary>
        static void FadeView(GameObject go, CanvasGroup g, bool on, float speed)
        {
            if (!on && !go.activeSelf) return;
            if (on && !go.activeSelf)
            {
                g.alpha = 0f;
                go.SetActive(true);
            }
            float target = on ? 1f : 0f;
            if (!Mathf.Approximately(g.alpha, target)) g.alpha = Mathf.MoveTowards(g.alpha, target, Time.unscaledDeltaTime * speed);
            if (!on && g.alpha <= 0f) go.SetActive(false);
        }

        static void SetActive(Component c, bool on)
        {
            if (c && c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
        }

        /// <summary>A viewer's name as the HUD may show it (moderated, see <see cref="ChatFilter.Name"/>).</summary>
        static string SafeName(LiveViewer v) => v == null ? "" : ChatFilter.Name(v.name);

        /// <summary>Viewer names go into rich text: a "&lt;" in a name must not open a tag.</summary>
        static string Plain(string s) => string.IsNullOrEmpty(s) ? "" : s.IndexOf('<') < 0 ? s : s.Replace('<', '‹');

        /// <summary>Cuts a long name ("lea_92_officiel" -> "lea_92_offi…"): TikTok names go up to 24 characters.</summary>
        static string Short(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= max ? s : s.Substring(0, max - 1) + "…";
        }

        /// <summary>"12450" -> "12 450" (no culture: the build may run with any system language).</summary>
        static string Thousands(int n)
        {
            if (n < 1000) return n.ToString();
            string s = n.ToString();
            var chars = new System.Text.StringBuilder(s.Length + 3);
            int lead = s.Length % 3;
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && (i - lead) % 3 == 0) chars.Append(' ');
                chars.Append(s[i]);
            }
            return chars.ToString();
        }

        /// <summary>LiveRound and the gifts use HDR colors (above 1) for the 3D effects: back into 0-1 for the interface.</summary>
        static Color UiColor(Color c)
        {
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (m > 1f)
            {
                c.r /= m;
                c.g /= m;
                c.b /= m;
            }
            c.a = 1f;
            return c;
        }

        static bool Unset(Color c) => c.a < 0.02f && c.r + c.g + c.b < 0.02f;

        static Color ViewerColor(LiveViewer v) => v == null || Unset(v.color) ? UIKit.Ink : UiColor(v.color);

        /// <summary>Dark text on light colors, light text on dark ones.</summary>
        static Color TextOn(Color background) => UIKit.Luma(background) > 0.5f ? UIKit.Bg : UIKit.Ink;

        static Color Darken(Color c, float k, float alpha) => new(c.r * k, c.g * k, c.b * k, alpha);

        static Color Lighten(Color c, float k) => new(c.r + (1f - c.r) * k, c.g + (1f - c.g) * k, c.b + (1f - c.b) * k, 1f);

        static Color WithAlpha(Color c, float a) => new(c.r, c.g, c.b, a);

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float t = x - 1f;
            return 1f + c3 * t * t * t + c1 * t * t;
        }

        /// <summary>Pops a block in: fades in fast, scales from <paramref name="from"/> with a small overshoot.</summary>
        static void Pop(RectTransform r, CanvasGroup g, float t, float from)
        {
            float k = Mathf.Clamp01(t / 0.32f);
            if (g) g.alpha = Mathf.Clamp01(t / 0.12f);
            float s = t <= 0f ? from : Mathf.LerpUnclamped(from, 1f, EaseOutBack(k));
            if (Mathf.Approximately(r.localScale.x, s)) return;
            r.localScale = new Vector3(s, s, 1f);
        }
    }
}
