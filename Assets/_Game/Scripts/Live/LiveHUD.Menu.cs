using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// INSCRIPTIONS: one menu that explains the game in 3 seconds, then lets a regular find themselves
    /// (Docs/ModeLive.md 4, 14.1-14.3, 16). The owner: "quand la manche commence et qu'ils se sont inscrits, un menu
    /// montre les inscrits, et il s'agrandit petit à petit s'il y a beaucoup de monde"; "que tout soit bien expliqué".
    ///   334-438   header: "INSCRIPTIONS" tag, MANCHE 3 big, the score and the Patron's level, the countdown ring.
    ///   446-534   the hero call to action, gold: "ÉCRIS DANS LE CHAT POUR JOUER" (a message = your fighter).
    ///   542-654   three tip cards: TAPOTE (pink, fires x2, without likes the Patron wins), RÉÉCRIS (mint, K.O.? a message
    ///             and you get back up), CADEAU (gold, super powers). Reading order = the game: write, tap, write again, gift.
    ///   662-~990  left: INSCRITS, every candidate of the coming round (name in their color, weapon icon, crown or
    ///             contract mark), then the waiting line dimmed. Few players = big rows with the weapon's name; more =
    ///             2 then 3 columns of smaller rows. New joiners pop in; a viewer who writes sees their row flash.
    ///   662-1028  right: the gift tiers (value chip + name) and how to pick a weapon (the 4 words).
    /// Nothing over the candidates' band matters here (nobody fights), and it all stays above TikTok's overlays.
    /// </summary>
    public partial class LiveHUD
    {
        const float MenuHeaderTop = 334f, MenuHeaderHeight = 104f;
        const float HeroTop = 446f, HeroHeight = 88f;
        const float TipsTop = 542f, TipsHeight = 112f;
        const float ListLeft = 16f, ListTop = 662f, ListWidth = 628f, ListHeader = 48f, ListPad = 10f;
        const float SideColLeft = 656f, SideColWidth = 408f;
        const float GiftsTop = 662f, GiftsHeader = 46f, GiftsRow = 42f;
        const int ListCells = 24;

        /// <summary>The list's densities: few players = big rows, many = more columns and smaller rows.</summary>
        struct ListMode
        {
            public int cols, rows, font;
            public float rowHeight;
            /// <summary>Room for the weapon's name next to the player's.</summary>
            public bool word;
        }

        static readonly ListMode[] ListModes =
        {
            new() { cols = 1, rows = 5, rowHeight = 52f, font = 40, word = true },
            new() { cols = 2, rows = 6, rowHeight = 44f, font = 34 },
            new() { cols = 3, rows = 7, rowHeight = 38f, font = 28 },
            new() { cols = 3, rows = 8, rowHeight = 33f, font = 25 },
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

        RectTransform menuRoot, heroRoot, listRoot, giftsRoot, weaponsRoot;
        readonly RectTransform[] tipCards = new RectTransform[3];
        CanvasGroup menuGroup, listGroup, sideGroup;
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
        bool menuSeeded, shownFull;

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
            BuildTips();
            BuildList();
            BuildSide();

            menuRoot.gameObject.SetActive(false);
        }

        HeaderCard MakeHeader(RectTransform parent, string ringLabel, string tag)
        {
            var h = new HeaderCard { root = UIKit.Rect("Header", parent) };
            Box(h.root, 16f, MenuHeaderTop, 1048f, MenuHeaderHeight);
            Glass(h.root, NightSolid, BrandGold, Accent.Top, 14f, 5f);
            // Centered pivot: the card pops from its middle when the menu opens.
            CenterPivot(h.root);

            h.tag = Tag(h.root, tag, BrandGold, GoldInk, 24f, 14f, 30f, 20);
            h.title = TxtAt(h.root, "", UIKit.Display, 60, UIKit.Ink, TextAnchor.MiddleLeft, 22f, 40f, 560f, 62f, true);
            h.title.horizontalOverflow = HorizontalWrapMode.Overflow;

            // The score and the Patron's level, right-aligned against the ring.
            h.score = TxtAt(h.root, "", UIKit.Display, 34, UIKit.Ink, TextAnchor.MiddleRight, 470f, 18f, 430f, 40f, true);
            BestFit(h.score, 22, 34);
            h.info = TxtAt(h.root, "", UIKit.BodyBold, 24, Caption, TextAnchor.MiddleRight, 470f, 60f, 430f, 30f, false, false);
            BestFit(h.info, 16, 24);

            h.ring = MakeRing(h.root, UIKit.TopRight, new Vector2(-68f, -MenuHeaderHeight * 0.5f), 94f);
            h.ring.label.text = ringLabel;
            return h;
        }

        /// <summary>The call to action: a gold plate, the chat icon, the one sentence a newcomer needs.</summary>
        void BuildHero()
        {
            heroRoot = UIKit.Rect("Join", menuRoot);
            Box(heroRoot, 16f, HeroTop, 1048f, HeroHeight);
            CenterPivot(heroRoot);
            Solid(heroRoot, BrandGold, 14f);
            var shade = UIKit.Rect("Shade", heroRoot);
            UIKit.Stretch(shade);
            UIKit.Image(shade, WithAlpha(BrandGoldDeep, 0.55f), UIKit.FadeUpSprite).raycastTarget = false;
            var disc = Child(heroRoot, "Icon", 16f, 10f, 68f, 68f);
            UIKit.Image(disc, GoldInk, UIKit.Circle).raycastTarget = false;
            Icon(disc, ChatIcon, BrandGold, UIKit.Center, new Vector2(0f, 2f), 44f);
            var num = Child(heroRoot, "Step", 62f, 56f, 28f, 28f);
            UIKit.Image(num, UIKit.Ink, UIKit.Circle).raycastTarget = false;
            var one = Txt(num, "1", UIKit.Display, 19, GoldInk, TextAnchor.MiddleCenter, false, false);
            UIKit.Stretch(one.rectTransform);
            var join = TxtAt(heroRoot, "ÉCRIS DANS LE CHAT POUR JOUER", UIKit.Display, 50, GoldInk, TextAnchor.MiddleLeft, 102f, 4f, 930f, 54f, false, false);
            BestFit(join, 34, 50);
            TxtAt(heroRoot, "un message  =  ton perso entre dans l'arène", UIKit.BodyBold, 28, WithAlpha(GoldInk, 0.85f), TextAnchor.MiddleLeft,
                104f, 52f, 930f, 32f, false, false);
            AddShine(heroRoot, 3.4f, 0.4f, 0.55f);
        }

        /// <summary>
        /// The three other things to know (version 6: what the viewers do decides the round): tap (and without likes the
        /// Patron wins), write again when K.O. (you get back up), gift (super powers for the whole chat).
        /// </summary>
        void BuildTips()
        {
            tipCards[0] = MakeTip(0, LikeColor, TapIcon, "TAPOTE", "tir x2 · sans likes,\nle Patron gagne");
            tipCards[1] = MakeTip(1, Mint, ChatIcon, "RÉÉCRIS", "K.O. ? un message\net tu te relèves");
            tipCards[2] = MakeTip(2, BrandGold, GiftIcon, "CADEAU", "super pouvoirs\npour tout le chat");
        }

        RectTransform MakeTip(int i, Color color, Sprite icon, string verb, string sub)
        {
            const float w = 340f, gap = 14f;
            var card = UIKit.Rect("Tip " + verb, menuRoot);
            Box(card, 16f + i * (w + gap), TipsTop, w, TipsHeight);
            CenterPivot(card);
            Glass(card, NightSolid, color, Accent.Left, 12f, 6f);
            var disc = Child(card, "Icon", 18f, 16f, 60f, 60f);
            UIKit.Image(disc, color, UIKit.Circle).raycastTarget = false;
            Icon(disc, icon, GoldInk, UIKit.Center, Vector2.zero, 38f);
            var num = Child(card, "Step", 58f, 58f, 28f, 28f);
            UIKit.Image(num, UIKit.Ink, UIKit.Circle).raycastTarget = false;
            var n = Txt(num, (i + 2).ToString(), UIKit.Display, 19, GoldInk, TextAnchor.MiddleCenter, false, false);
            UIKit.Stretch(n.rectTransform);
            var v = TxtAt(card, verb, UIKit.Display, 40, color, TextAnchor.MiddleLeft, 92f, 8f, w - 100f, 46f, true);
            BestFit(v, 28, 40);
            var s = TxtAt(card, sub, UIKit.BodyBold, 25, UIKit.Ink, TextAnchor.UpperLeft, 93f, 52f, w - 99f, 60f, false, false);
            s.lineSpacing = 0.95f;
            BestFit(s, 19, 25);
            return card;
        }

        void BuildList()
        {
            listRoot = UIKit.Rect("Inscrits", menuRoot);
            Box(listRoot, ListLeft, ListTop, ListWidth, ListHeader + 120f);
            Glass(listRoot, NightSolid, Mint, Accent.Top, 14f, 4f);
            listGroup = listRoot.gameObject.AddComponent<CanvasGroup>();
            listTitle = TxtAt(listRoot, "INSCRITS", UIKit.Display, 32, UIKit.Ink, TextAnchor.MiddleLeft, 20f, 4f, 200f, 44f, true);
            listCountPill = Child(listRoot, "Count", 176f, 9f, 64f, 34f);
            CenterPivot(listCountPill);
            Solid(listCountPill, Mint, 17f);
            listCount = Txt(listCountPill, "0", UIKit.Display, 26, GoldInk, TextAnchor.MiddleCenter, false, false);
            UIKit.Stretch(listCount.rectTransform);
            listWaiting = TxtAt(listRoot, "", UIKit.BodyBold, 24, Caption, TextAnchor.MiddleRight, ListWidth - 18f - 340f, 6f, 340f, 40f, false, false);
            BestFit(listWaiting, 16, 24);
            listEmpty = TxtAt(listRoot, "PERSONNE POUR L'INSTANT\n<size=28><color=#" + Hex(Caption) + ">Écris dans le chat : tu seras le premier !</color></size>",
                UIKit.Display, 38, UIKit.Ink, TextAnchor.MiddleCenter, ListPad, ListHeader, ListWidth - ListPad * 2f, 110f, false, true);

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
                cell.name = Txt(cell.root, "", UIKit.Heading, 38, UIKit.Ink, TextAnchor.MiddleLeft);
                cell.name.supportRichText = false;
                cell.word = Txt(cell.root, "", UIKit.Display, 24, WeaponColor, TextAnchor.MiddleRight, true, false);
                cell.word.supportRichText = false;
                BestFit(cell.word, 16, 24);
                cell.root.gameObject.SetActive(false);
                cells[i] = cell;
            }
        }

        /// <summary>The right column: the gift tiers (value + name), then how to pick a weapon.</summary>
        void BuildSide()
        {
            giftsRoot = UIKit.Rect("Gifts", menuRoot);
            Box(giftsRoot, SideColLeft, GiftsTop, SideColWidth, GiftsHeader + 6f);
            Glass(giftsRoot, NightSolid, BrandGold, Accent.Top, 14f, 4f);
            sideGroup = giftsRoot.gameObject.AddComponent<CanvasGroup>();
            Icon(giftsRoot, GiftIcon, BrandGold, UIKit.TopLeft, new Vector2(16f, -8f), 32f);
            TxtAt(giftsRoot, "CADEAUX", UIKit.Display, 30, UIKit.Ink, TextAnchor.MiddleLeft, 56f, 2f, 200f, 44f, true);
            TxtAt(giftsRoot, "valeur en pièces", UIKit.BodyBold, 22, Caption, TextAnchor.MiddleRight, SideColWidth - 214f, 4f, 196f, 40f, false, false);

            weaponsRoot = UIKit.Rect("Weapons", giftsRoot);
            UIKit.Place(weaponsRoot, UIKit.TopLeft, new Vector2(0f, -200f), new Vector2(SideColWidth, 104f));
            var rule = Child(weaponsRoot, "Rule", 16f, 0f, SideColWidth - 32f, 2f);
            UIKit.Image(rule, Hairline).raycastTarget = false;
            var title = TxtAt(weaponsRoot, "TON ARME : ÉCRIS SON NOM", UIKit.Display, 22, RegenCyan, TextAnchor.MiddleLeft, 16f, 6f, SideColWidth - 32f, 28f, true, false);
            BestFit(title, 16, 22);
            var families = Candidate.Families;
            for (int i = 0; i < families.Length && i < 4; i++)
            {
                float x = 14f + (i % 2) * 194f, y = 36f + (i / 2) * 34f;
                var cell = Child(weaponsRoot, families[i], x, y, 190f, 32f);
                var icon = Child(cell, "Icon", 0f, 1f, 30f, 30f);
                var img = UIKit.Image(icon, WeaponColor, FamilyIcon(families[i]));
                img.preserveAspect = true;
                img.raycastTarget = false;
                var word = TxtAt(cell, families[i], UIKit.Heading, 28, WeaponColor, TextAnchor.MiddleLeft, 38f, 0f, 150f, 32f, false, false);
                BestFit(word, 18, 28);
            }
        }

        /// <summary>One row per gift tier: a value chip in the tier's color, its name in white.</summary>
        void RefreshGiftRows()
        {
            var tiers = LiveGifts.Tiers;
            menuGiftTiers = tiers.Count;
            foreach (var r in giftRows) Destroy(r.gameObject);
            giftRows.Clear();
            int n = 0;
            for (int i = 0; i < tiers.Count && n < 5; i++)
            {
                var t = tiers[i];
                if (t == null) continue;
                var color = TierColor(i);
                var row = Child(giftsRoot, "Tier " + i, 12f, GiftsHeader + n * GiftsRow, SideColWidth - 24f, GiftsRow - 6f);
                var chip = Child(row, "Chip", 0f, 0f, 96f, GiftsRow - 6f);
                Solid(chip, color, 8f);
                var value = Txt(chip, t.minCoins + "+", UIKit.Display, 26, TextOn(color) == UIKit.Bg ? GoldInk : UIKit.Ink, TextAnchor.MiddleCenter, false, false);
                UIKit.Stretch(value.rectTransform);
                BestFit(value, 16, 26);
                var title = TxtAt(row, t.title ?? "", UIKit.Heading, 28, UIKit.Ink, TextAnchor.MiddleLeft, 108f, 0f, SideColWidth - 24f - 110f, GiftsRow - 6f);
                BestFit(title, 18, 28);
                title.supportRichText = false;
                giftRows.Add(row);
                n++;
            }
            float tiersEnd = GiftsHeader + n * GiftsRow + 4f;
            weaponsRoot.anchoredPosition = new Vector2(0f, -tiersEnd);
            giftsRoot.sizeDelta = new Vector2(SideColWidth, tiersEnd + 104f);
        }

        // ---------- Round flow ----------

        /// <summary>A new inscriptions phase: the menu pops in; everyone already there is "known" (only newcomers pop).</summary>
        void OpenMenu(float now)
        {
            menuOpenedAt = now;
            menuSeeded = false;
            menuNextScan = 0f;
            menuKnown.Clear();
            foreach (var cell in cells)
            {
                cell.viewer = null;
                cell.popAt = cell.flashAt = -10f;
            }
        }

        // ---------- Every frame ----------

        void UpdateMenu(LiveRound round, float now, bool on)
        {
            FadeView(menuRoot.gameObject, menuGroup, on, 5f);
            if (!on || !menuRoot.gameObject.activeSelf) return;

            // The entrance: the header pops, the hero slides in, the cards follow one by one, then the lists rise.
            float t = now - menuOpenedAt;
            Pop(menuHeader.root, null, t, 0.86f);
            float hero = EaseOutCubic((t - 0.08f) / 0.35f);
            heroRoot.anchoredPosition = new Vector2(Mathf.Lerp(-1100f, 0f, hero), heroRoot.anchoredPosition.y);
            if (hero >= 1f) SetScale(heroRoot, 1f + 0.012f * Mathf.Sin(now * 4.5f));
            for (int i = 0; i < tipCards.Length; i++) Pop(tipCards[i], null, t - 0.22f - 0.08f * i, 0.6f);
            float lists = EaseOutCubic((t - 0.4f) / 0.35f);
            listGroup.alpha = sideGroup.alpha = lists;

            UpdateMenuHeader(round, now);

            if (LiveGifts.Tiers.Count != menuGiftTiers) RefreshGiftRows();
            if (now >= menuNextScan)
            {
                menuNextScan = now + 0.2f;
                ScanMenu(round, now);
            }
            AnimateCells(now);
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
                menuHeader.info.text = $"PATRON NIVEAU {shownMenuLevel}" + (record > 0 ? $"   ·   RECORD NIV. {record}" : "");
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
                frac = Mathf.Clamp01(round.TimeLeft / Mathf.Max(1f, round.inscriptionsTime));
            }
            SetCountdown(menuHeader, label, secs, frac, now);
        }

        /// <summary>"CHAT 3 – 2 PATRON", the two scores in their team colors.</summary>
        static string ScoreLine(LiveRound round) =>
            $"<color=#{Hex(Mint)}>CHAT {round.ChatWins}</color>  –  <color=#{Hex(BrandGold)}>{round.PatronWins} PATRON</color>";

        /// <summary>The ring: the seconds big (the last 3 in red, each one beating), the arc draining; "…" while waiting.</summary>
        static void SetCountdown(HeaderCard h, string label, int secs, float frac, float now)
        {
            var g = h.ring;
            if (!ReferenceEquals(g.label.text, label) && g.label.text != label) g.label.text = label;
            bool hurry = secs >= 0 && secs <= 3;
            if (secs != h.shownSecs)
            {
                h.shownSecs = secs;
                g.number.text = secs < 0 ? "…" : secs.ToString();
                g.number.color = hurry ? Danger : UIKit.Ink;
                g.arc.color = hurry ? Danger : BrandGold;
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
            SetScale(g.root, Beat(now - h.pulseAt, hurry ? 0.16f : 0.06f));
        }

        /// <summary>
        /// Who plays the coming round: the crowned one first, then every candidate in arrival order (the list grows at
        /// its end), then the waiting line. Picks the density, then fills the cells.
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
                listCountPill.sizeDelta = new Vector2(Mathf.Max(52f, listCount.preferredWidth + 28f), 34f);
                // The title is italic: its last letter leans past its measured width.
                listCountPill.anchoredPosition = new Vector2(20f + listTitle.preferredWidth + 22f + listCountPill.sizeDelta.x * 0.5f, listCountPill.anchoredPosition.y);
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
            if (mode != listMode || rows != listRowsUsed)
            {
                listMode = mode;
                listRowsUsed = rows;
                LayoutCells(lm);
                float height = total == 0 ? ListHeader + 120f : ListHeader + rows * lm.rowHeight + ListPad;
                listRoot.sizeDelta = new Vector2(ListWidth, height);
            }
            SetActive(listEmpty, total == 0);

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
                    FillOverflow(cell, total - (capacity - 1), mode);
                    continue;
                }
                FillCell(cell, menuViewers[i], menuCandidates[i], crowned, mode, now);
            }
            menuSeeded = true;
        }

        /// <summary>Places the cells for a density (row-major: the list grows one row at a time).</summary>
        void LayoutCells(ListMode lm)
        {
            float inner = ListWidth - ListPad * 2f;
            float gap = lm.cols > 1 ? 8f : 0f;
            float w = (inner - gap * (lm.cols - 1)) / lm.cols, h = lm.rowHeight - 5f;
            float icon = h - 12f, mark = h - 14f;
            for (int i = 0; i < ListCells; i++)
            {
                var cell = cells[i];
                int col = i % lm.cols, row = i / lm.cols;
                float x = ListPad + col * (w + gap), y = ListHeader + row * lm.rowHeight;
                cell.root.sizeDelta = new Vector2(w, h);
                cell.root.anchoredPosition = new Vector2(x + w * 0.5f, -(y + h * 0.5f));
                UIKit.Place(cell.icon, UIKit.Left, new Vector2(8f, 0f), new Vector2(icon, icon));
                UIKit.Place(cell.mark, UIKit.Right, new Vector2(-6f, 0f), new Vector2(mark, mark));
                float wordWidth = lm.word ? 160f : 0f;
                float nameLeft = icon + 16f, nameRight = mark + 10f + wordWidth;
                UIKit.Place(cell.name.rectTransform, UIKit.Left, new Vector2(nameLeft, 0f), new Vector2(Mathf.Max(40f, w - nameLeft - nameRight), h));
                cell.name.fontSize = lm.font;
                BestFit(cell.name, Mathf.RoundToInt(lm.font * 0.65f), lm.font);
                UIKit.Place(cell.word.rectTransform, UIKit.Right, new Vector2(-(mark + 12f), 0f), new Vector2(wordWidth, h));
                cell.word.gameObject.SetActive(lm.word);
                cell.shownFlags = -1; // redraw with the new sizes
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

        void FillOverflow(MenuCell cell, int more, int mode)
        {
            cell.viewer = null;
            cell.shownName = null;
            cell.shownFamily = null;
            cell.shownFlags = -2;
            cell.popAt = cell.flashAt = -10f;
            cell.name.text = $"+{more} EN ATTENTE";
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
