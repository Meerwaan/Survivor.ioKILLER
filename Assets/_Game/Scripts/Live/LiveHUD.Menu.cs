using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// INSCRIPTIONS (Docs/ModeLive.md 4, 14.1-14.3, 16). Version 7, the owner: "épuré, visible, qu'on arrive bien à tout
    /// lire, des marges, un rendu professionnel". Three blocks, ONE focal point (the call to action), on the grid of
    /// LiveHUD.Style (48 px side margins, 16 px between cards, 24 px inside them, every text on the same left line):
    ///   334-438   header card: "INSCRIPTIONS" tag, MANCHE 3 big, the score and the Patron's level, the countdown ring.
    ///   454-630   THE call to action, a gold card: "POUR JOUER" / "ÉCRIS DANS LE CHAT" huge / a message = your fighter.
    ///   646-1000  left: INSCRITS, every candidate of the coming round (name in their color, weapon icon, crown or
    ///             contract mark), then the waiting line dimmed. It grows: big rows with the weapon's name, then two
    ///             columns; past 12 names it widens to the whole grid in three columns ("il s'agrandit petit à petit").
    ///             New joiners pop in; a viewer who writes sees their row flash.
    ///   646-986   right, while the list is narrow: ONE info card that turns every 5 s (dots show where it is):
    ///             EN COMBAT (tap, write again when K.O., gift), CADEAUX (the tiers, value in coins), TON ARME (the 4
    ///             words). When the list takes the whole width, the card bows out and the gift tiers go to the ticker.
    /// Nothing over the candidates' band matters here (nobody fights), and it all stays above TikTok's overlays.
    /// </summary>
    public partial class LiveHUD
    {
        const float MenuHeaderTop = 334f, MenuHeaderHeight = 104f;
        /// <summary>Bottom of the header card (the recap hangs its tabs under it).</summary>
        const float MenuHeaderBottom = MenuHeaderTop + MenuHeaderHeight;
        const float HeroTop = MenuHeaderBottom + CardGap, HeroHeight = 176f;
        /// <summary>Top of the INSCRITS list and of the info card.</summary>
        const float LowerTop = HeroTop + HeroHeight + CardGap;
        const float ListNarrow = 576f, ListHeader = 64f, ListBottomPad = 14f;
        const float InfoLeft = Margin + ListNarrow + CardGap, InfoWidth = ContentWidth - ListNarrow - CardGap, InfoHeight = 352f;
        /// <summary>
        /// Seconds per page of the info card; where its pages' content starts (under their title); the EN COMBAT page's
        /// rows and its stakes line under them ("SANS VOUS, LE PATRON GAGNE").
        /// </summary>
        const float InfoPageTime = 5f, InfoTop = 76f, InfoRowStep = 68f, InfoStakeTop = 290f;
        const int ListCells = 24, InfoPages = 3;

        /// <summary>The list's densities: few players = big rows, many = more columns and smaller rows.</summary>
        struct ListMode
        {
            public int cols, rows, font;
            public float rowHeight;
            /// <summary>Room for the weapon's name next to the player's.</summary>
            public bool word;
            /// <summary>The list takes the whole grid width (the info card steps aside).</summary>
            public bool wide;
        }

        /// <summary>Each ends above y 1000 (LowerTop + header + rows + padding), names never under the type floor.</summary>
        static readonly ListMode[] ListModes =
        {
            new() { cols = 1, rows = 5, rowHeight = 55f, font = 36, word = true },
            new() { cols = 2, rows = 6, rowHeight = 46f, font = 32 },
            new() { cols = 3, rows = 7, rowHeight = 39f, font = 30, wide = true },
            new() { cols = 3, rows = 8, rowHeight = 34f, font = 27, wide = true },
        };

        /// <summary>The top of the inscriptions menu and of the recap: a phase tag, the title, the score, the countdown.</summary>
        class HeaderCard
        {
            public RectTransform root;
            public Ring ring;
            public Text tag, title, score, info;
            public int shownSecs = int.MinValue;
            public float pulseAt = -10f;
        }

        class MenuCell
        {
            public RectTransform root, icon, mark;
            public Image bg, iconImage, markImage;
            public Text name, word;
            public LiveViewer viewer;
            public string shownName, shownFamily;
            public int shownFlags = -1;
            public float popAt = -10f, flashAt = -10f, lastSpot;
            public Color flashColor;
        }

        RectTransform menuRoot, heroRoot, heroDisc, listRoot, infoRoot;
        CanvasGroup menuGroup, listGroup, infoGroup;
        HeaderCard menuHeader;
        Text listTitle, listCount, listWaiting, listEmpty;
        RectTransform listCountPill;
        readonly MenuCell[] cells = new MenuCell[ListCells];
        readonly List<LiveViewer> menuViewers = new(64);
        readonly List<Candidate> menuCandidates = new(64);
        readonly HashSet<LiveViewer> menuKnown = new();
        readonly List<RectTransform> giftRows = new(6);
        int listMode = -1, listRowsUsed = -1, menuGiftTiers = -1, shownInscrits = -1, shownWaiting = -1;
        int shownRound = -1, shownMenuChat = -1, shownMenuPatron = -1, shownMenuLevel = -1, shownMenuRecord = -1;
        float menuOpenedAt = -10f, menuNextScan, inscritsAt = -10f;
        float listWidthShown = ListNarrow, listWidthTarget = ListNarrow, listHeightShown, listHeightTarget;
        bool menuSeeded, shownFull, listWasEmpty;

        /// <summary>The info card: its pages, their dots, the accent bar that takes each page's color.</summary>
        readonly RectTransform[] infoPages = new RectTransform[InfoPages];
        readonly CanvasGroup[] infoPageGroups = new CanvasGroup[InfoPages];
        readonly RectTransform[] infoDots = new RectTransform[InfoPages];
        Image infoAccent;
        int infoPage;
        float infoPageAt, infoShown = 1f, infoBaseX;
        /// <summary>Each round's menu opens on the next page, so every page gets its turn over a live.</summary>
        static int infoFirstPage;

        /// <summary>The list is past two columns: it takes the whole width, the gift tiers go to the ticker.</summary>
        bool MenuWide => listWidthTarget > ListNarrow + 1f;

        static Sprite[] familyIcons;
        static Sprite hourglassIcon;

        // ---------- Build ----------

        void BuildMenu()
        {
            menuRoot = UIKit.Rect("Inscriptions Menu", canvas);
            UIKit.Stretch(menuRoot);
            menuGroup = menuRoot.gameObject.AddComponent<CanvasGroup>();
            menuGroup.alpha = 0f;
            menuGroup.blocksRaycasts = false;

            menuHeader = MakeHeader(menuRoot, "DÉPART", "INSCRIPTIONS");
            BuildHero();
            BuildList();
            BuildInfo();

            menuRoot.gameObject.SetActive(false);
        }

        /// <summary>
        /// The header card (the inscriptions and the recap): on the grid, the phase tag and the title on the padding line,
        /// the score right-aligned against the countdown ring. The ring shows its seconds alone (a word inside a ring
        /// this size would be under the type floor).
        /// </summary>
        HeaderCard MakeHeader(RectTransform parent, string ringLabel, string tag)
        {
            var h = new HeaderCard { root = UIKit.Rect("Header", parent) };
            Box(h.root, Margin, MenuHeaderTop, ContentWidth, MenuHeaderHeight);
            Card(h.root, NightSolid, BrandGold, Accent.Top);
            // Centered pivot: the card pops from its middle when the menu opens.
            CenterPivot(h.root);

            h.tag = Tag(h.root, Tracked(tag), BrandGold, GoldInk, CardPad, 14f, 30f, TextSize.Min);
            h.title = TxtAt(h.root, "", UIKit.Display, TextSize.Title, UIKit.Ink, TextAnchor.MiddleLeft, CardPad - 2f, 38f, 500f, 66f, true);
            BestFit(h.title, 40, TextSize.Title);

            const float ring = 88f, scoreWidth = 340f;
            float scoreRight = ContentWidth - CardPad - ring - CardPad;
            h.score = TxtAt(h.root, "", UIKit.Display, TextSize.Body, UIKit.Ink, TextAnchor.MiddleRight, scoreRight - scoreWidth, 18f, scoreWidth, 40f, true);
            BestFit(h.score, TextSize.Min, TextSize.Body);
            h.info = TxtAt(h.root, "", UIKit.Heading, TextSize.Min, Caption, TextAnchor.MiddleRight, scoreRight - scoreWidth, 60f, scoreWidth, 30f,
                false, false);
            BestFit(h.info, 20, TextSize.Min);

            h.ring = MakeRing(h.root, UIKit.TopRight, new Vector2(-(CardPad + ring * 0.5f), -MenuHeaderHeight * 0.5f), ring, false);
            h.ring.label.text = ringLabel;
            return h;
        }

        /// <summary>
        /// The focal point: a gold card, the chat bubble in a dark disc, "POUR JOUER" on a dark tag, "ÉCRIS DANS LE CHAT"
        /// as big as the screen allows, and what it does in one short line.
        /// </summary>
        void BuildHero()
        {
            heroRoot = UIKit.Rect("Join", menuRoot);
            Box(heroRoot, Margin, HeroTop, ContentWidth, HeroHeight);
            CenterPivot(heroRoot);
            SoftShadow(heroRoot, 22f, 0.45f, 10f);
            var plate = UIKit.Rect("Plate", heroRoot);
            UIKit.Stretch(plate);
            Solid(plate, BrandGold, CardRadius);
            var shade = UIKit.Rect("Shade", plate);
            UIKit.Stretch(shade);
            UIKit.Image(shade, WithAlpha(BrandGoldDeep, 0.5f), UIKit.FadeUpSprite).raycastTarget = false;
            AddShine(plate, 4.5f, 0.4f, 0.4f);

            const float disc = 104f;
            heroDisc = Child(heroRoot, "Icon", CardPad, (HeroHeight - disc) * 0.5f, disc, disc);
            CenterPivot(heroDisc);
            UIKit.Image(heroDisc, GoldInk, UIKit.Circle).raycastTarget = false;
            Icon(heroDisc, ChatIcon, BrandGold, UIKit.Center, new Vector2(0f, 3f), 62f);

            float x = CardPad + disc + CardPad, w = ContentWidth - x - CardPad;
            Tag(heroRoot, Tracked("POUR JOUER"), GoldInk, BrandGold, x, 24f, 32f, TextSize.Min);
            // Version 8: with the weapon rule on, the message that signs you up names your weapon.
            bool byWeapon = LiveRound.JoinByWeapon;
            var join = TxtAt(heroRoot, byWeapon ? "ÉCRIS TON ARME" : "ÉCRIS DANS LE CHAT", UIKit.Display, TextSize.Hero, GoldInk, TextAnchor.MiddleLeft,
                x - 3f, 52f, w, 86f, true, false);
            BestFit(join, 52, TextSize.Hero);
            var sub = TxtAt(heroRoot, byWeapon ? "pompe · revolver · machette · tesla" : "un message = ton perso entre dans l'arène", UIKit.BodyBold, 30,
                WithAlpha(GoldInk, 0.8f), TextAnchor.MiddleLeft,
                x, 130f, w, 40f, false, false);
            BestFit(sub, TextSize.Min, 30);
        }

        void BuildList()
        {
            listRoot = UIKit.Rect("Inscrits", menuRoot);
            Box(listRoot, Margin, LowerTop, ListNarrow, ListHeader + 120f);
            Card(listRoot, NightSolid, Mint, Accent.Top);
            listGroup = listRoot.gameObject.AddComponent<CanvasGroup>();
            listHeightShown = listHeightTarget = ListHeader + 120f;

            listTitle = TxtAt(listRoot, Tracked("INSCRITS"), UIKit.Display, 34, UIKit.Ink, TextAnchor.MiddleLeft, CardPad, 10f, 260f, 48f, true);
            listCountPill = Child(listRoot, "Count", 200f, 14f, 60f, 40f);
            CenterPivot(listCountPill);
            Solid(listCountPill, Mint, 20f);
            listCount = Txt(listCountPill, "0", UIKit.Display, 28, GoldInk, TextAnchor.MiddleCenter, false, false);
            UIKit.Stretch(listCount.rectTransform);
            // Right-aligned against the card's right padding, whatever the list's width.
            listWaiting = Txt(listRoot, "", UIKit.Heading, TextSize.Min, Caption, TextAnchor.MiddleRight, false, false);
            UIKit.Place(listWaiting.rectTransform, UIKit.TopRight, new Vector2(-CardPad, -14f), new Vector2(300f, 40f));
            BestFit(listWaiting, 20, TextSize.Min);
            listEmpty = Txt(listRoot, "PERSONNE POUR L'INSTANT\n<size=28><color=#" + Hex(Caption) + ">Sois le premier !</color></size>",
                UIKit.Display, 34, UIKit.Ink, TextAnchor.MiddleCenter, true, true);
            UIKit.Place(listEmpty.rectTransform, UIKit.Top, new Vector2(0f, -ListHeader), new Vector2(ListNarrow - CardPad * 2f, 110f));

            for (int i = 0; i < ListCells; i++)
            {
                var cell = new MenuCell { root = UIKit.Rect("Cell " + (i + 1), listRoot) };
                cell.root.anchorMin = cell.root.anchorMax = UIKit.TopLeft;
                cell.root.pivot = UIKit.Center;
                cell.bg = UIKit.Image(cell.root, RowShade, UIKit.RoundFlatSprite);
                cell.bg.type = Image.Type.Sliced;
                cell.bg.pixelsPerUnitMultiplier = 2f;
                cell.bg.raycastTarget = false;
                cell.icon = UIKit.Rect("Weapon", cell.root);
                cell.iconImage = UIKit.Image(cell.icon, WeaponColor);
                cell.iconImage.preserveAspect = true;
                cell.iconImage.raycastTarget = false;
                cell.mark = UIKit.Rect("Mark", cell.root);
                cell.markImage = UIKit.Image(cell.mark, BrandGold, CrownIcon);
                cell.markImage.preserveAspect = true;
                cell.markImage.raycastTarget = false;
                cell.name = Txt(cell.root, "", UIKit.Heading, 36, UIKit.Ink, TextAnchor.MiddleLeft);
                cell.name.supportRichText = false;
                cell.word = Txt(cell.root, "", UIKit.Display, TextSize.Min, WeaponColor, TextAnchor.MiddleRight, true, false);
                cell.word.supportRichText = false;
                cell.root.gameObject.SetActive(false);
                cells[i] = cell;
            }
        }

        // ---------- The info card ----------

        /// <summary>A page's color: the chat's mint for what you do, gold for the gifts, the system's cyan for the weapons.</summary>
        Color InfoColor(int page) => page == 0 ? Mint : page == 1 ? BrandGold : RegenCyan;

        void BuildInfo()
        {
            infoRoot = UIKit.Rect("Info", menuRoot);
            Box(infoRoot, InfoLeft, LowerTop, InfoWidth, InfoHeight);
            infoBaseX = infoRoot.anchoredPosition.x;
            Card(infoRoot, NightSolid, Mint, Accent.None);
            infoGroup = infoRoot.gameObject.AddComponent<CanvasGroup>();
            // Its own accent bar along the top: it takes the color of the page shown.
            var bar = UIKit.Rect("Accent", infoRoot);
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.offsetMin = new Vector2(CardRadius, -4f);
            bar.offsetMax = new Vector2(-CardRadius, 0f);
            infoAccent = UIKit.Image(bar, Mint);
            infoAccent.raycastTarget = false;

            for (int i = 0; i < InfoPages; i++)
            {
                var page = UIKit.Rect("Page " + (i + 1), infoRoot);
                UIKit.Stretch(page);
                infoPages[i] = page;
                infoPageGroups[i] = page.gameObject.AddComponent<CanvasGroup>();
                infoPageGroups[i].alpha = i == 0 ? 1f : 0f;
            }

            // EN COMBAT: what a viewer does once their fighter is in (version 6: the chat makes the win). Writing again
            // heals your fighter and gets it back up after a K.O.; without the chat's likes and messages, the Patron wins.
            var play = infoPages[0];
            InfoTitle(play, "EN COMBAT", Mint);
            InfoRow(play, 0, LikeColor, TapIcon, "TAPOTE", "ton perso tire x2");
            InfoRow(play, 1, Mint, ChatIcon, "RÉÉCRIS", "ça soigne, ça relève");
            InfoRow(play, 2, BrandGold, GiftIcon, "CADEAU", "ton perso plus fort"); // version 8: the giver first (it climbs the board)
            var stakeRule = Child(play, "Rule", CardPad, InfoStakeTop - 8f, InfoWidth - CardPad * 2f, 2f);
            UIKit.Image(stakeRule, Hairline).raycastTarget = false;
            var stake = TxtAt(play, "SANS VOUS, LE PATRON GAGNE", UIKit.Heading, TextSize.Min, Danger, TextAnchor.MiddleLeft, CardPad, InfoStakeTop,
                InfoWidth - CardPad * 2f, 32f, false, false);
            BestFit(stake, 20, TextSize.Min);

            // CADEAUX: the tiers' rows come from LiveGifts (RefreshGiftRows).
            var gifts = infoPages[1];
            InfoTitle(gifts, "CADEAUX", BrandGold);
            TxtAt(gifts, "en pièces", UIKit.Heading, TextSize.Min, Caption, TextAnchor.MiddleRight, InfoWidth - CardPad - 160f, 18f, 160f, 40f, false, false);

            // TON ARME: the four words.
            var arms = infoPages[2];
            InfoTitle(arms, "TON ARME", RegenCyan);
            var how = TxtAt(arms, "Dans le chat, écris :", UIKit.BodyBold, 26, WithAlpha(UIKit.Ink, 0.85f), TextAnchor.MiddleLeft, CardPad, 64f,
                InfoWidth - CardPad * 2f, 36f, false, false);
            BestFit(how, TextSize.Min, 26);
            var families = Candidate.Families;
            for (int i = 0; i < families.Length && i < 4; i++)
            {
                float y = 108f + i * 48f;
                var icon = Child(arms, families[i], CardPad, y + 6f, 36f, 36f);
                var img = UIKit.Image(icon, WeaponColor, FamilyIcon(families[i]));
                img.preserveAspect = true;
                img.raycastTarget = false;
                var word = TxtAt(arms, families[i], UIKit.Heading, TextSize.Body, WeaponColor, TextAnchor.MiddleLeft, CardPad + 36f + Space.S, y,
                    InfoWidth - CardPad * 2f - 52f, 48f, false, false);
                BestFit(word, TextSize.Min, TextSize.Body);
            }

            // The page dots, centered at the bottom: the lit one is a longer pill in the page's color.
            for (int i = 0; i < InfoPages; i++)
            {
                infoDots[i] = Child(infoRoot, "Dot " + (i + 1), 0f, InfoHeight - 22f, 8f, 8f);
                Solid(infoDots[i], Caption, 4f);
            }
            ShowInfoDots(0);
        }

        static void InfoTitle(RectTransform page, string title, Color color) =>
            TxtAt(page, Tracked(title), UIKit.Display, 28, color, TextAnchor.MiddleLeft, CardPad, 18f, InfoWidth - CardPad * 2f, 40f, true);

        /// <summary>One thing to do: an icon in its color, the verb big, what it does under it.</summary>
        static void InfoRow(RectTransform page, int i, Color color, Sprite icon, string verb, string sub)
        {
            float y = InfoTop + i * InfoRowStep, x = CardPad + 52f + Space.S, w = InfoWidth - x - CardPad;
            var disc = Child(page, "Icon " + verb, CardPad, y + 6f, 52f, 52f);
            UIKit.Image(disc, color, UIKit.Circle).raycastTarget = false;
            Icon(disc, icon, GoldInk, UIKit.Center, Vector2.zero, 32f);
            var v = TxtAt(page, verb, UIKit.Display, TextSize.Body, color, TextAnchor.MiddleLeft, x, y - 4f, w, 40f, true);
            BestFit(v, TextSize.Min, TextSize.Body);
            var s = TxtAt(page, sub, UIKit.BodyBold, 26, UIKit.Ink, TextAnchor.MiddleLeft, x, y + 30f, w, 34f, false, false);
            BestFit(s, TextSize.Min, 26);
        }

        void ShowInfoDots(int page)
        {
            const float dot = 8f, lit = 26f, gap = 8f;
            float total = lit + (InfoPages - 1) * (dot + gap);
            float x = (InfoWidth - total) * 0.5f;
            for (int i = 0; i < InfoPages; i++)
            {
                float w = i == page ? lit : dot;
                var d = infoDots[i];
                d.sizeDelta = new Vector2(w, dot);
                d.anchoredPosition = new Vector2(x, d.anchoredPosition.y);
                d.GetComponent<Image>().color = i == page ? InfoColor(page) : WithAlpha(Caption, 0.6f);
                x += w + gap;
            }
        }

        /// <summary>One row per gift tier on the CADEAUX page: a value chip in the tier's color, its name in white.</summary>
        void RefreshGiftRows()
        {
            var tiers = LiveGifts.Tiers;
            menuGiftTiers = tiers.Count;
            foreach (var r in giftRows) Destroy(r.gameObject);
            giftRows.Clear();
            int n = 0;
            const float rowH = 46f, chipW = 84f;
            for (int i = 0; i < tiers.Count && n < 5; i++)
            {
                var t = tiers[i];
                if (t == null) continue;
                var color = TierColor(i);
                var row = Child(infoPages[1], "Tier " + i, CardPad, InfoTop - 4f + n * rowH, InfoWidth - CardPad * 2f, rowH);
                var chip = Child(row, "Chip", 0f, 4f, chipW, rowH - 8f);
                Solid(chip, color, 8f);
                var value = Txt(chip, t.minCoins + "+", UIKit.Display, TextSize.Min, TextOn(color) == UIKit.Bg ? GoldInk : UIKit.Ink, TextAnchor.MiddleCenter,
                    false, false);
                UIKit.Stretch(value.rectTransform);
                var title = TxtAt(row, t.title ?? "", UIKit.Heading, 28, UIKit.Ink, TextAnchor.MiddleLeft, chipW + Space.S, 0f,
                    InfoWidth - CardPad * 2f - chipW - Space.S, rowH);
                BestFit(title, TextSize.Min, 28);
                title.supportRichText = false;
                giftRows.Add(row);
                n++;
            }
        }

        /// <summary>
        /// The card turns every 5 s (a soft crossfade, the new page rising a little), and steps aside while the list
        /// takes the whole width. The CADEAUX page is skipped while there are no tiers.
        /// </summary>
        void UpdateInfo(float now, float lower, float rise)
        {
            float target = MenuWide ? 0f : 1f;
            infoShown = Mathf.MoveTowards(infoShown, target, Time.unscaledDeltaTime * 4f);
            float alpha = lower * EaseOutCubic(infoShown);
            infoGroup.alpha = alpha;
            bool on = alpha > 0.001f;
            if (infoRoot.gameObject.activeSelf != on) infoRoot.gameObject.SetActive(on);
            if (!on) return;
            infoRoot.anchoredPosition = new Vector2(infoBaseX + (1f - infoShown) * Space.XL, -(LowerTop + rise));

            if (now - infoPageAt >= InfoPageTime)
            {
                int next = (infoPage + 1) % InfoPages;
                if (next == 1 && menuGiftTiers <= 0) next = 2;
                SetInfoPage(next, now, false);
            }
            float k = Time.unscaledDeltaTime * 4f;
            for (int i = 0; i < InfoPages; i++)
            {
                var g = infoPageGroups[i];
                float a = Mathf.MoveTowards(g.alpha, i == infoPage ? 1f : 0f, k);
                if (!Mathf.Approximately(a, g.alpha)) g.alpha = a;
                // The page coming in rises the last few units into place.
                float y = i == infoPage ? -(1f - EaseOutCubic(a)) * 10f : 0f;
                if (!Mathf.Approximately(infoPages[i].anchoredPosition.y, y)) infoPages[i].anchoredPosition = new Vector2(0f, y);
            }
            infoAccent.color = Color.Lerp(infoAccent.color, InfoColor(infoPage), 1f - Mathf.Exp(-Time.unscaledDeltaTime * 8f));
        }

        void SetInfoPage(int page, float now, bool instant)
        {
            infoPage = page;
            infoPageAt = now;
            ShowInfoDots(page);
            if (!instant) return;
            for (int i = 0; i < InfoPages; i++)
            {
                infoPageGroups[i].alpha = i == page ? 1f : 0f;
                infoPages[i].anchoredPosition = Vector2.zero;
            }
            infoAccent.color = InfoColor(page);
        }

        // ---------- Round flow ----------

        /// <summary>A new inscriptions phase: the menu pops in; everyone already there is "known" (only newcomers pop).</summary>
        void OpenMenu(float now)
        {
            menuOpenedAt = now;
            menuSeeded = false;
            menuNextScan = 0f;
            menuKnown.Clear();
            listMode = -1;
            foreach (var cell in cells)
            {
                cell.viewer = null;
                cell.popAt = cell.flashAt = -10f;
            }
            int first = infoFirstPage;
            if (first == 1 && LiveGifts.Tiers.Count == 0) first = 2;
            infoFirstPage = (first + 1) % InfoPages;
            SetInfoPage(first, now, true);
        }

        // ---------- Every frame ----------

        void UpdateMenu(LiveRound round, float now, bool on)
        {
            FadeView(menuRoot.gameObject, menuGroup, on, 5f);
            if (!on || !menuRoot.gameObject.activeSelf) return;

            // The entrance: the header pops, the call to action slides in, then the list and the card rise into place.
            float t = now - menuOpenedAt;
            Pop(menuHeader.root, null, t, 0.9f);
            float hero = EaseOutCubic((t - 0.08f) / 0.4f);
            heroRoot.anchoredPosition = new Vector2(Mathf.Lerp(-1100f, 0f, hero), heroRoot.anchoredPosition.y);
            // The chat bubble beats softly (once every 1.6 s): the eye goes to the call to action, the text stays still.
            float beat = hero >= 1f ? Mathf.Exp(-Mathf.Repeat(now - menuOpenedAt, 1.6f) * 7f) : 0f;
            SetScale(heroDisc, 1f + 0.07f * beat);
            float lower = EaseOutCubic((t - 0.3f) / 0.4f);
            float rise = (1f - lower) * Space.M;
            listGroup.alpha = lower;
            SetTop(listRoot, LowerTop + rise);

            UpdateMenuHeader(round, now);

            if (LiveGifts.Tiers.Count != menuGiftTiers) RefreshGiftRows();
            if (now >= menuNextScan)
            {
                menuNextScan = now + 0.2f;
                ScanMenu(round, now);
            }
            AnimateList();
            AnimateCells(now);
            UpdateInfo(now, lower, rise);
            SetScale(listCountPill, Beat(now - inscritsAt, 0.25f));
        }

        void UpdateMenuHeader(LiveRound round, float now)
        {
            if (round.Round != shownRound)
            {
                shownRound = round.Round;
                menuHeader.title.text = $"MANCHE {shownRound}";
            }
            int record = round.RecordLevel;
            if (round.ChatWins != shownMenuChat || round.PatronWins != shownMenuPatron || round.PatronLevel != shownMenuLevel || record != shownMenuRecord)
            {
                shownMenuChat = round.ChatWins;
                shownMenuPatron = round.PatronWins;
                shownMenuLevel = round.PatronLevel;
                shownMenuRecord = record;
                menuHeader.score.text = ScoreLine(round);
                menuHeader.info.text = $"PATRON NIV. {shownMenuLevel}" + (record > 0 ? $"  ·  RECORD NIV. {record}" : "");
            }

            string label;
            int secs;
            float frac;
            if (round.Total == 0)
            {
                // Nobody yet: the round waits for its first candidate.
                label = "EN ATTENTE";
                secs = -1;
                frac = 0.25f;
            }
            else
            {
                label = round.Paused ? "PAUSE" : "DÉPART";
                secs = Mathf.Max(0, Mathf.CeilToInt(round.TimeLeft));
                frac = Mathf.Clamp01(round.TimeLeft / Mathf.Max(1f, round.inscriptionsTime, round.firstJoinWindow));
            }
            SetCountdown(menuHeader, label, secs, frac, now);
        }

        /// <summary>"CHAT 3 – 2 PATRON", the two scores in their team colors.</summary>
        static string ScoreLine(LiveRound round) =>
            $"<color=#{Hex(Mint)}>CHAT {round.ChatWins}</color>  –  <color=#{Hex(BrandGold)}>{round.PatronWins} PATRON</color>";

        /// <summary>
        /// The ring: the seconds big (the last 3 in red, each one beating), the arc draining; "…" with a turning arc while
        /// waiting; all grey while paused ("PAUSE").
        /// </summary>
        static void SetCountdown(HeaderCard h, string label, int secs, float frac, float now)
        {
            var g = h.ring;
            if (!ReferenceEquals(g.label.text, label) && g.label.text != label) g.label.text = label;
            bool paused = label == "PAUSE";
            bool hurry = secs >= 0 && secs <= 3 && !paused;
            int key = paused ? -1000 - secs : secs;
            if (key != h.shownSecs)
            {
                h.shownSecs = key;
                g.number.text = secs < 0 ? "…" : secs.ToString();
                g.number.color = hurry ? Danger : paused ? Caption : UIKit.Ink;
                g.arc.color = hurry ? Danger : paused ? Caption : BrandGold;
                h.pulseAt = now;
            }
            if (secs < 0)
            {
                // Waiting: a quarter arc that turns.
                g.arc.fillAmount = 0.25f;
                g.arc.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -now * 140f);
            }
            else
            {
                g.arc.fillAmount = frac;
                g.arc.rectTransform.localRotation = Quaternion.identity;
            }
            // A small nod per second (it was up to 16 %): the countdown must read, not jump.
            SetScale(g.root, Beat(now - h.pulseAt, hurry ? 0.05f : 0.025f));
        }

        /// <summary>
        /// Who plays the coming round: the crowned one first, then every candidate in arrival order (the list grows at
        /// its end), then the waiting line. Picks the density (and the width), then fills the cells.
        /// </summary>
        void ScanMenu(LiveRound round, float now)
        {
            menuViewers.Clear();
            menuCandidates.Clear();
            var crowned = round.Crowned;
            if (crowned && crowned.Viewer != null)
            {
                menuViewers.Add(crowned.Viewer);
                menuCandidates.Add(crowned);
            }
            foreach (var c in Candidate.All)
            {
                if (!c || c.Viewer == null || c == crowned) continue;
                menuViewers.Add(c.Viewer);
                menuCandidates.Add(c);
            }
            int inscrits = menuViewers.Count;
            var queue = round.Queue;
            int waiting = queue != null ? queue.Count : 0;
            for (int i = 0; i < waiting; i++)
            {
                if (queue[i] == null) continue;
                menuViewers.Add(queue[i]);
                menuCandidates.Add(null);
            }

            // Header: the count, and the line outside when the arena is full.
            bool full = inscrits >= round.maxCandidates;
            if (inscrits != shownInscrits || waiting != shownWaiting || full != shownFull)
            {
                if (inscrits > shownInscrits && shownInscrits >= 0) inscritsAt = now;
                shownInscrits = inscrits;
                shownWaiting = waiting;
                shownFull = full;
                listCount.text = inscrits.ToString();
                listCountPill.sizeDelta = new Vector2(Mathf.Max(56f, listCount.preferredWidth + 32f), 40f);
                // The title is italic: its last letter leans past its measured width.
                listCountPill.anchoredPosition = new Vector2(CardPad + listTitle.preferredWidth + Space.S + listCountPill.sizeDelta.x * 0.5f,
                    listCountPill.anchoredPosition.y);
                listWaiting.text = waiting > 0 ? (full ? $"COMPLET  ·  {waiting} EN ATTENTE" : $"{waiting} EN ATTENTE") : full ? "COMPLET" : "";
            }

            int total = menuViewers.Count;
            int mode = ListModes.Length - 1;
            for (int m = 0; m < ListModes.Length; m++)
                if (total <= ListModes[m].cols * ListModes[m].rows)
                {
                    mode = m;
                    break;
                }
            var lm = ListModes[mode];
            int capacity = lm.cols * lm.rows;
            int shownCount = Mathf.Min(total, capacity);
            int rows = Mathf.Max(1, Mathf.CeilToInt(shownCount / (float)lm.cols));
            bool empty = total == 0;
            if (mode != listMode || rows != listRowsUsed || empty != listWasEmpty)
            {
                listMode = mode;
                listRowsUsed = rows;
                listWasEmpty = empty;
                listWidthTarget = lm.wide ? ContentWidth : ListNarrow;
                listHeightTarget = empty ? ListHeader + 120f : ListHeader + rows * lm.rowHeight + ListBottomPad;
                if (!menuSeeded)
                {
                    // The menu opens at its size; afterwards the card grows (AnimateList).
                    listWidthShown = listWidthTarget;
                    listHeightShown = listHeightTarget;
                    SetBoxWidth(listRoot, Margin, listWidthShown);
                    listRoot.sizeDelta = new Vector2(listWidthShown, listHeightShown);
                    infoShown = lm.wide ? 0f : 1f;
                }
                LayoutCells(lm, listWidthShown);
            }
            SetActive(listEmpty, empty);

            bool overflow = total > capacity;
            for (int i = 0; i < ListCells; i++)
            {
                var cell = cells[i];
                bool on = i < shownCount;
                SetActive(cell.root, on);
                if (!on)
                {
                    cell.viewer = null;
                    continue;
                }
                if (overflow && i == capacity - 1)
                {
                    // The hidden ones are the end of the list: the waiting line comes after the inscrits.
                    FillOverflow(cell, total - (capacity - 1), inscrits <= capacity - 1, mode);
                    continue;
                }
                FillCell(cell, menuViewers[i], menuCandidates[i], crowned, mode, now);
            }
            menuSeeded = true;
        }

        /// <summary>The card eases to its new width and height (about 0.25 s); the cells follow the width.</summary>
        void AnimateList()
        {
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 12f);
            bool widthMoved = false;
            if (!Mathf.Approximately(listWidthShown, listWidthTarget))
            {
                listWidthShown = Mathf.Abs(listWidthShown - listWidthTarget) < 0.5f ? listWidthTarget : Mathf.Lerp(listWidthShown, listWidthTarget, k);
                SetBoxWidth(listRoot, Margin, listWidthShown);
                widthMoved = true;
            }
            if (!Mathf.Approximately(listHeightShown, listHeightTarget))
            {
                listHeightShown = Mathf.Abs(listHeightShown - listHeightTarget) < 0.5f ? listHeightTarget : Mathf.Lerp(listHeightShown, listHeightTarget, k);
                listRoot.sizeDelta = new Vector2(listRoot.sizeDelta.x, listHeightShown);
            }
            if (widthMoved && listMode >= 0) LayoutCells(ListModes[listMode], listWidthShown);
        }

        /// <summary>
        /// Places the cells for a density and a card width (row-major: the list grows one row at a time). The cells sit
        /// 16 from the card's sides with their icon 8 further in, so icons line up with the title on the 24 padding line.
        /// </summary>
        void LayoutCells(ListMode lm, float width)
        {
            const float pad = Space.S, inset = Space.XS;
            float inner = width - pad * 2f;
            float gap = lm.cols > 1 ? 12f : 0f;
            float w = (inner - gap * (lm.cols - 1)) / lm.cols, h = lm.rowHeight - 6f;
            float icon = Mathf.Min(38f, h - 8f), mark = Mathf.Min(30f, h - 10f);
            float wordWidth = lm.word ? 170f : 0f;
            float nameLeft = inset + icon + 12f, nameRight = inset + mark + 10f + wordWidth;
            int minFont = Mathf.Max(TextSize.Min, Mathf.RoundToInt(lm.font * 0.75f));
            for (int i = 0; i < ListCells; i++)
            {
                var cell = cells[i];
                int col = i % lm.cols, row = i / lm.cols;
                float x = pad + col * (w + gap), y = ListHeader + row * lm.rowHeight;
                cell.root.sizeDelta = new Vector2(w, h);
                cell.root.anchoredPosition = new Vector2(x + w * 0.5f, -(y + h * 0.5f));
                UIKit.Place(cell.icon, UIKit.Left, new Vector2(inset, 0f), new Vector2(icon, icon));
                UIKit.Place(cell.mark, UIKit.Right, new Vector2(-inset, 0f), new Vector2(mark, mark));
                // A little taller than the cell: best fit measures line height, the name stays centered anyway.
                UIKit.Place(cell.name.rectTransform, UIKit.Left, new Vector2(nameLeft, 0f), new Vector2(Mathf.Max(40f, w - nameLeft - nameRight), h + 10f));
                if (cell.name.fontSize != lm.font || cell.name.resizeTextMaxSize != lm.font)
                {
                    cell.name.fontSize = lm.font;
                    BestFit(cell.name, minFont, lm.font);
                }
                UIKit.Place(cell.word.rectTransform, UIKit.Right, new Vector2(-(inset + mark + 12f), 0f), new Vector2(wordWidth, h));
                if (cell.word.gameObject.activeSelf != lm.word) cell.word.gameObject.SetActive(lm.word);
            }
        }

        void FillCell(MenuCell cell, LiveViewer v, Candidate c, Candidate crowned, int mode, float now)
        {
            bool waiting = !c;
            bool isNew = cell.viewer != v;
            if (isNew)
            {
                cell.viewer = v;
                cell.shownName = null;
                cell.shownFamily = null;
                cell.shownFlags = -1;
                cell.lastSpot = c ? c.SpotlightUntil : 0f;
                cell.flashAt = -10f;
                // Somebody who was not there when the menu opened: they pop in, in their color.
                if (menuKnown.Add(v) && menuSeeded)
                {
                    cell.popAt = now;
                    cell.flashAt = now;
                    cell.flashColor = ViewerColor(v);
                }
                else cell.popAt = -10f;
            }
            else if (c && c.SpotlightUntil > cell.lastSpot + 0.01f)
            {
                // They just wrote (or got a gift): their row lights up, that is how they find themselves.
                cell.lastSpot = c.SpotlightUntil;
                cell.flashAt = now;
                cell.flashColor = ViewerColor(v);
            }

            if (!ReferenceEquals(cell.shownName, v.name))
            {
                cell.shownName = v.name;
                cell.name.text = SafeName(v);
            }
            string family = c ? c.ChosenFamily : null;
            bool contract = c ? c.UnderContract : LiveProfiles.UnderContract(v);
            bool isCrowned = c && c == crowned;
            int flags = (waiting ? 1 : 0) | (isCrowned ? 2 : 0) | (contract ? 4 : 0) | (mode << 3);
            if (flags == cell.shownFlags && ReferenceEquals(family, cell.shownFamily)) return;
            cell.shownFlags = flags;
            cell.shownFamily = family;

            cell.name.color = waiting ? Caption : ViewerColor(v);
            cell.iconImage.sprite = waiting ? HourglassIcon : FamilyIcon(family);
            cell.iconImage.color = waiting ? Caption : WeaponColor;
            SetActive(cell.icon, cell.iconImage.sprite);
            cell.word.text = waiting ? "EN ATTENTE" : Candidate.FamilyTitle(family);
            cell.word.color = waiting ? Caption : WeaponColor;
            bool mark = isCrowned || contract;
            SetActive(cell.mark, mark);
            if (mark) cell.markImage.sprite = isCrowned ? CrownIcon : ContractIcon;
        }

        /// <summary>
        /// The last cell when there are more people than cells: "+5 AUTRES", or "+33 EN ATTENTE" when every one of them waits
        /// for a spot (they do not play this round: "AUTRES" read as 33 more inscrits).
        /// </summary>
        void FillOverflow(MenuCell cell, int more, bool allWaiting, int mode)
        {
            cell.viewer = null;
            cell.shownName = null;
            cell.shownFamily = null;
            cell.shownFlags = -2;
            cell.popAt = cell.flashAt = -10f;
            cell.name.text = allWaiting ? $"+{more} EN ATTENTE" : $"+{more} AUTRES";
            cell.name.color = Caption;
            SetActive(cell.icon, true);
            cell.iconImage.sprite = HourglassIcon;
            cell.iconImage.color = Caption;
            cell.word.text = "";
            SetActive(cell.mark, false);
        }

        /// <summary>Newcomers pop (scale with a small overshoot), a row that just wrote flashes in the viewer's color.</summary>
        void AnimateCells(float now)
        {
            foreach (var cell in cells)
            {
                if (!cell.root.gameObject.activeSelf) continue;
                float tp = now - cell.popAt;
                float s = tp < 0.45f ? Mathf.LerpUnclamped(0.35f, 1f, EaseOutBack(Mathf.Clamp01(tp / 0.35f))) : 1f;
                SetScale(cell.root, s);
                float tf = now - cell.flashAt;
                var bg = tf < 1.4f ? Color.Lerp(WithAlpha(cell.flashColor, 0.55f), RowShade, Mathf.Clamp01(tf / 1.4f)) : RowShade;
                if (cell.bg.color != bg) cell.bg.color = bg;
            }
        }

        // ---------- Icons ----------

        /// <summary>The weapon's pictogram (IconPainter), "pompe" drawn as the shotgun.</summary>
        static Sprite FamilyIcon(string family)
        {
            var families = Candidate.Families;
            if (familyIcons == null || familyIcons.Length != families.Length) familyIcons = new Sprite[families.Length];
            int i = System.Array.IndexOf(families, family);
            if (i < 0) return null;
            if (!familyIcons[i])
            {
                string key = family == "pompe" ? "fusil" : family;
                familyIcons[i] = IconPainter.For(key);
            }
            return familyIcons[i];
        }

        static Sprite HourglassIcon => hourglassIcon ? hourglassIcon : hourglassIcon = IconPainter.For("sablier");

        static void SetActive(RectTransform r, Sprite sprite) => SetActive(r, sprite != null);
    }
}
