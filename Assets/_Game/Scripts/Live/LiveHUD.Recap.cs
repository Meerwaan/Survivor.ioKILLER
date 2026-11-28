using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// COUPEZ (Docs/ModeLive.md 14.4, 16): a results menu, "bien écrit, qu'on puisse lire", in up to three pages. LiveHUD.Fans
    /// stretches LiveRound's COUPEZ to 15 s for the third page; the pages share the time evenly (about 4.6 s each; with a
    /// 10 s COUPEZ the third page is left out). Every card sits on the grid (48 side margins, LiveHUD.Style).
    ///   header    LiveHUD.Menu's card: "COUPEZ !" tag, the result big ("LE CHAT GAGNE !"), the score and the next
    ///             Patron's level, the ring "SUITE". Everything below starts under it, wherever it ends.
    ///   tabs      a segmented control, PODIUM | CLASSEMENT | LE LIVE: the page shown is lit, so viewers know more comes.
    ///   page 1    the podium, popping 3rd, 2nd, 1st: medal, name big in its color, kills huge, weapon and level; the two
    ///             free awards (DERNIER DEBOUT, MEILLEUR NOUVEAU) so anyone can be named; NOUVEAU RECORD.
    ///   page 2    the round's table, places 1-6: rank, name (crown = MVP, gold rings = under contract), kills, damage to
    ///             the Patron, weapon level in its tier color, standing or K.O.; then the sponsors and, for the best-placed
    ///             viewer without a contract, what they would have kept (14.6).
    ///   page 3    LE LIVE (LiveHUD.Fans): the CLASSEMENT GÉNÉRAL of the live and one more board that turns every round
    ///             (TOP ABONNÉS, TOP DONATEURS, TOP NON-ABONNÉS), three profile cards each.
    /// Everything ends above y 1000 (TikTok's gift combos). The clock is the round's own: a pause holds the pages.
    /// Built once per round from <see cref="LiveRound.Recap"/> (or from the candidates when the recap is empty).
    /// </summary>
    public partial class LiveHUD
    {
        const float TabWidth = 236f, TabsHeight = 44f;
        /// <summary>Seconds into COUPEZ when the first page comes in; the last half second is its fade-out.</summary>
        const float RecapIntro = 0.5f, RecapOutro = 0.6f;
        const float PodiumHeight = 240f, PodiumDrop = 30f, AwardHeight = 100f, RecordHeight = 56f;
        const float TableHeader = 40f, SponsorsHeight = 56f, ContractHeight = 76f;
        const int TableRows = 6;
        const int PodiumPage = 0, TablePage = 1, LivePage = 2;

        static float PodiumWidth => (ContentWidth - 2f * CardGap) / 3f;
        static float AwardWidth => (ContentWidth - CardGap) * 0.5f;

        /// <summary>Podium slots: 1st in the middle and higher, 2nd on the left, 3rd on the right.</summary>
        static float PodiumLeft(int i) => Margin + (i == 0 ? 1 : i == 1 ? 0 : 2) * (PodiumWidth + CardGap);
        /// <summary>When each place pops in, after the page: 3rd, then 2nd, then 1st.</summary>
        static readonly float[] PodiumDelay = { 0.9f, 0.55f, 0.2f };
        /// <summary>Table columns (left edge, width) across the 984 of the grid: #, JOUEUR, TUÉS, DÉGÂTS, ARME, FIN.</summary>
        static readonly float[] ColLeft = { 0f, 60f, 404f, 534f, 714f, 864f };
        static readonly float[] ColWidth = { 60f, 344f, 130f, 180f, 150f, 120f };

        class PodiumSlot
        {
            public RectTransform root;
            public CanvasGroup group;
            public Text name, kills, weapon;
        }

        class AwardCard
        {
            public RectTransform root;
            public CanvasGroup group;
            public Text title, name;
        }

        class TableLine
        {
            public RectTransform root, crown, contract, weaponIcon;
            public CanvasGroup group;
            public Image weaponImage, bar;
            public Text rank, name, kills, damage, weapon, state;
        }

        struct RecapRow
        {
            public LiveViewer viewer;
            public int kills, damage, weaponLevel, tier;
            public string family;
            public bool contract, mvp, standing;
        }

        RectTransform recapRoot, page1, page2, recordRoot, sponsorsRoot, contractRoot, tabsRoot;
        CanvasGroup recapGroup, page1Group, page2Group, recordGroup, sponsorsGroup, contractGroup;
        HeaderCard recapHeader;
        readonly Image[] tabs = new Image[3];
        readonly Text[] tabTexts = new Text[3];
        Text recordText, sponsorsText, contractText, contractHint, noKills;
        readonly PodiumSlot[] podium = new PodiumSlot[3];
        readonly AwardCard[] awards = new AwardCard[2];
        readonly TableLine[] table = new TableLine[TableRows];
        readonly List<RecapRow> recapRows = new(TableRows + 1);
        /// <summary>The pages of this COUPEZ, in order (page ids), and how many.</summary>
        readonly int[] recapPages = new int[3];
        int recapPageCount = 1, awardCount, shownPage = -1;
        bool recapActive, recapDirty, recapTitleSet, hasPage2, hasPage3, hasRecord, hasSponsors, hasContract;
        float recapStart = -100f, tabsTop = 448f, recapPageTop = 502f, awardsTop = 786f, tableRow = 48f;

        // ---------- Build ----------

        void BuildRecap()
        {
            recapRoot = UIKit.Rect("Recap", canvas);
            UIKit.Stretch(recapRoot);
            recapGroup = recapRoot.gameObject.AddComponent<CanvasGroup>();
            recapGroup.blocksRaycasts = false;
            recapHeader = MakeHeader(recapRoot, "SUITE", "COUPEZ !");

            // The pages start under the header card, wherever its builder puts it (centered pivot or not).
            var hr = recapHeader.root;
            float headerBottom = -hr.anchoredPosition.y + hr.sizeDelta.y * hr.pivot.y;
            if (headerBottom < 400f || headerBottom > 540f) headerBottom = 438f;
            tabsTop = headerBottom + Space.XS + 2f;
            recapPageTop = tabsTop + TabsHeight + Space.XS + 2f;
            float room = LeftSafeBottom - recapPageTop;

            // The segmented control: which page is up (the tabs of the pages that exist are laid out per round).
            tabsRoot = UIKit.Rect("Tabs", recapRoot);
            Box(tabsRoot, 540f - TabWidth * 1.5f - 6f, tabsTop, TabWidth * 3f + 12f, TabsHeight);
            Solid(tabsRoot, new Color(0.02f, 0.03f, 0.045f, 0.92f), 22f);
            string[] labels = { "PODIUM", "CLASSEMENT", "LE LIVE" };
            for (int i = 0; i < 3; i++) tabs[i] = MakeTab(labels[i], 6f + i * TabWidth, TabWidth, out tabTexts[i]);

            // Page 1: the podium, the awards, the record.
            page1 = UIKit.Rect("Page Podium", recapRoot);
            UIKit.Stretch(page1);
            page1Group = page1.gameObject.AddComponent<CanvasGroup>();
            awardsTop = recapPageTop + PodiumHeight + PodiumDrop + Space.S;
            for (int i = 0; i < 3; i++) podium[i] = MakePodium(i);
            for (int i = 0; i < 2; i++) awards[i] = MakeAward(i);
            noKills = Txt(page1, "AUCUN TUÉ CETTE MANCHE", UIKit.Display, 46, Caption, TextAnchor.MiddleCenter, true, true);
            Box(noKills.rectTransform, Margin, recapPageTop + 70f, ContentWidth, 80f);
            recordRoot = UIKit.Rect("Record", page1);
            Box(recordRoot, Margin, awardsTop + AwardHeight + Space.S, ContentWidth, RecordHeight);
            Solid(recordRoot, BrandGold, 12f);
            var recordShade = UIKit.Rect("Shade", recordRoot);
            UIKit.Stretch(recordShade);
            UIKit.Image(recordShade, WithAlpha(BrandGoldDeep, 0.5f), UIKit.FadeUpSprite).raycastTarget = false;
            recordGroup = recordRoot.gameObject.AddComponent<CanvasGroup>();
            recordText = Txt(recordRoot, "", UIKit.Display, 40, GoldInk, TextAnchor.MiddleCenter, true, false);
            UIKit.Stretch(recordText.rectTransform);
            BestFit(recordText, 28, 40);
            AddShine(recordRoot, 2.6f, 0.3f, 0.6f);

            // Page 2: the table, the sponsors, the contract nudge, sharing the room left above y 1000.
            page2 = UIKit.Rect("Page Classement", recapRoot);
            UIKit.Stretch(page2);
            page2Group = page2.gameObject.AddComponent<CanvasGroup>();
            float tableRoom = room - TableHeader - SponsorsHeight - ContractHeight - 3f * Space.S;
            tableRow = Mathf.Clamp(Mathf.Floor(tableRoom / TableRows), 42f, 50f);
            BuildTable();
            float under = recapPageTop + TableHeader + TableRows * tableRow + Space.S;
            sponsorsRoot = UIKit.Rect("Sponsors", page2);
            Box(sponsorsRoot, Margin, under, ContentWidth, SponsorsHeight);
            Glass(sponsorsRoot, NightSolid, BrandGold, Accent.Left, 12f, 6f);
            sponsorsGroup = sponsorsRoot.gameObject.AddComponent<CanvasGroup>();
            var sponsorTag = Tag(sponsorsRoot, "MERCI AUX SPONSORS", BrandGold, GoldInk, CardPad, 11f, SponsorsHeight - 22f, TextSize.Min);
            float sponsorTagW = ((RectTransform)sponsorTag.transform.parent).sizeDelta.x;
            sponsorsText = TxtAt(sponsorsRoot, "", UIKit.Heading, 34, UIKit.Ink, TextAnchor.MiddleCenter, CardPad + sponsorTagW + Space.S, 0f,
                ContentWidth - sponsorTagW - CardPad * 2f - Space.S, SponsorsHeight);
            BestFit(sponsorsText, TextSize.Min, 34);
            contractRoot = UIKit.Rect("Contract", page2);
            Box(contractRoot, Margin, under + SponsorsHeight + Space.S, ContentWidth, ContractHeight);
            Glass(contractRoot, NightSolid, RegenCyan, Accent.Left, 12f, 6f);
            contractGroup = contractRoot.gameObject.AddComponent<CanvasGroup>();
            Icon(contractRoot, ContractIcon, RegenCyan, UIKit.Left, new Vector2(CardPad, 0f), 40f);
            contractText = TxtAt(contractRoot, "", UIKit.Heading, 32, RegenCyan, TextAnchor.MiddleLeft, CardPad + 56f, 6f, ContentWidth - CardPad * 2f - 56f, 36f);
            BestFit(contractText, TextSize.Min, 32);
            contractText.supportRichText = false;
            contractHint = TxtAt(contractRoot, "Rejoins le fan club : ton perso et ses niveaux t'attendent au prochain live", UIKit.BodyBold, TextSize.Min,
                Caption, TextAnchor.MiddleLeft, CardPad + 57f, 42f, ContentWidth - CardPad * 2f - 57f, 28f, false, false);
            BestFit(contractHint, 20, TextSize.Min);

            // Page 3: the live's boards (LiveHUD.Fans), and the live's events it keeps count of.
            BuildFanPage();
            BuildFans();

            recapRoot.gameObject.SetActive(false);
        }

        Image MakeTab(string label, float left, float width, out Text text)
        {
            var r = Child(tabsRoot, "Tab " + label, left, 4f, width, TabsHeight - 8f);
            var img = Solid(r, BrandGold, 18f);
            text = Txt(r, label, UIKit.Display, TextSize.Label, Caption, TextAnchor.MiddleCenter, true, false);
            UIKit.Stretch(text.rectTransform);
            return img;
        }

        PodiumSlot MakePodium(int i)
        {
            float w = PodiumWidth;
            var s = new PodiumSlot { root = UIKit.Rect("Place " + (i + 1), page1) };
            // Centered pivot: the place pops (scales) from its middle.
            s.root.anchorMin = s.root.anchorMax = UIKit.Top;
            s.root.pivot = UIKit.Center;
            s.root.sizeDelta = new Vector2(w, PodiumHeight);
            float drop = i == 0 ? 0f : PodiumDrop;
            s.root.anchoredPosition = new Vector2(PodiumLeft(i) + w * 0.5f - 540f, -(recapPageTop + drop + PodiumHeight * 0.5f));
            s.group = s.root.gameObject.AddComponent<CanvasGroup>();
            var plate = Card(s.root, i == 0 ? Raised : NightSolid, PlaceColors[i], Accent.Top, CardRadius, 6f);
            // The podium's color rises from the bottom of each card: gold, silver, bronze.
            var wash = UIKit.Rect("Wash", plate);
            UIKit.Stretch(wash, 2f);
            UIKit.Image(wash, WithAlpha(PlaceColors[i], i == 0 ? 0.2f : 0.12f), UIKit.FadeUpSprite).raycastTarget = false;

            var medal = Child(s.root, "Medal", w * 0.5f - 29f, 16f, 58f, 58f);
            UIKit.Image(medal, PlaceColors[i], UIKit.Circle).raycastTarget = false;
            if (i == 0) Icon(medal, CrownIcon, GoldInk, UIKit.Center, new Vector2(0f, 2f), 38f);
            else
            {
                var place = Txt(medal, (i + 1).ToString(), UIKit.Display, 36, GoldInk, TextAnchor.MiddleCenter, false, false);
                UIKit.Stretch(place.rectTransform);
            }

            s.name = TxtAt(s.root, "", UIKit.Display, 42, UIKit.Ink, TextAnchor.MiddleCenter, CardPad * 0.5f, 78f, w - CardPad, 52f, true);
            s.name.supportRichText = false;
            BestFit(s.name, 28, 42);
            s.kills = TxtAt(s.root, "", UIKit.Display, 72, UIKit.Ink, TextAnchor.MiddleCenter, 0f, 128f, w, 72f);
            s.weapon = TxtAt(s.root, "", UIKit.Heading, 28, Caption, TextAnchor.MiddleCenter, CardPad * 0.5f, 198f, w - CardPad, 34f, false, false);
            BestFit(s.weapon, TextSize.Min, 28);
            if (i == 0) AddShine(plate, 3.6f, 1.1f, 0.18f);
            s.root.gameObject.SetActive(false);
            return s;
        }

        AwardCard MakeAward(int i)
        {
            var a = new AwardCard { root = UIKit.Rect("Award " + (i + 1), page1) };
            Box(a.root, Margin, awardsTop, AwardWidth, AwardHeight);
            Card(a.root, NightSolid, BrandGold, Accent.Left, 12f, 6f);
            a.group = a.root.gameObject.AddComponent<CanvasGroup>();
            a.title = Tag(a.root, "PRIX", BrandGold, GoldInk, CardPad, 12f, 32f, TextSize.Min);
            a.name = TxtAt(a.root, "", UIKit.Display, 44, UIKit.Ink, TextAnchor.MiddleLeft, CardPad, 46f, AwardWidth - CardPad * 2f, 50f, true);
            a.name.supportRichText = false;
            BestFit(a.name, 28, 44);
            a.root.gameObject.SetActive(false);
            return a;
        }

        void BuildTable()
        {
            var header = UIKit.Rect("Table Header", page2);
            Box(header, Margin, recapPageTop, ContentWidth, TableHeader);
            Solid(header, NightSolid, 8f);
            string[] titles = { "#", "JOUEUR", "TUÉS", "DÉGÂTS PATRON", "ARME", "FIN" };
            for (int c = 0; c < titles.Length; c++)
            {
                var t = TxtAt(header, titles[c], UIKit.Display, TextSize.Min, new Color(0.74f, 0.79f, 0.85f), c == 1 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter,
                    ColLeft[c] + (c == 1 ? 14f : 0f), 0f, ColWidth[c] - (c == 1 ? 14f : 0f), TableHeader - 4f, true, false);
                BestFit(t, 20, TextSize.Min);
            }
            var rule = Child(header, "Rule", 0f, TableHeader - 2f, ContentWidth, 2f);
            UIKit.Image(rule, WithAlpha(BrandGold, 0.6f)).raycastTarget = false;

            float h = tableRow - 4f;
            for (int i = 0; i < TableRows; i++)
            {
                var line = new TableLine { root = UIKit.Rect("Row " + (i + 1), page2) };
                Box(line.root, Margin, recapPageTop + TableHeader + i * tableRow + 2f, ContentWidth, h);
                Solid(line.root, i % 2 == 0 ? NightSolid : new Color(0.07f, 0.085f, 0.11f, 0.95f), 8f);
                var bar = Child(line.root, "Place", 0f, 7f, 5f, h - 14f);
                line.bar = UIKit.Image(bar, i < 3 ? PlaceColors[i] : Color.clear);
                line.bar.raycastTarget = false;
                line.group = line.root.gameObject.AddComponent<CanvasGroup>();
                line.rank = TxtAt(line.root, "", UIKit.Display, 34, UIKit.Ink, TextAnchor.MiddleCenter, ColLeft[0], 0f, ColWidth[0], h, true);
                line.crown = Child(line.root, "Crown", ColLeft[1] + 8f, h * 0.5f - 17f, 34f, 34f);
                var crown = UIKit.Image(line.crown, BrandGold, CrownIcon);
                crown.preserveAspect = true;
                crown.raycastTarget = false;
                line.name = TxtAt(line.root, "", UIKit.Heading, 36, UIKit.Ink, TextAnchor.MiddleLeft, ColLeft[1] + 12f, 0f, ColWidth[1] - 56f, h);
                line.name.supportRichText = false;
                BestFit(line.name, TextSize.Min, 36);
                line.contract = Child(line.root, "Contract", ColLeft[1] + ColWidth[1] - 40f, h * 0.5f - 16f, 32f, 32f);
                var contract = UIKit.Image(line.contract, BrandGold, ContractIcon);
                contract.preserveAspect = true;
                contract.raycastTarget = false;
                line.kills = TxtAt(line.root, "", UIKit.Display, 40, UIKit.Ink, TextAnchor.MiddleCenter, ColLeft[2], 0f, ColWidth[2], h);
                line.damage = TxtAt(line.root, "", UIKit.Heading, 34, UIKit.Ink, TextAnchor.MiddleCenter, ColLeft[3], 0f, ColWidth[3], h);
                BestFit(line.damage, TextSize.Min, 34);
                line.weaponIcon = Child(line.root, "Weapon", ColLeft[4] + 4f, h * 0.5f - 15f, 30f, 30f);
                line.weaponImage = UIKit.Image(line.weaponIcon, WeaponColor);
                line.weaponImage.preserveAspect = true;
                line.weaponImage.raycastTarget = false;
                line.weapon = TxtAt(line.root, "", UIKit.Display, 30, UIKit.Ink, TextAnchor.MiddleCenter, ColLeft[4] + 34f, 0f, ColWidth[4] - 36f, h);
                BestFit(line.weapon, TextSize.Min, 30);
                line.state = TxtAt(line.root, "", UIKit.Display, 26, UIKit.Ink, TextAnchor.MiddleCenter, ColLeft[5], 0f, ColWidth[5] - 6f, h, true);
                BestFit(line.state, 20, 26);
                line.root.gameObject.SetActive(false);
                table[i] = line;
            }
        }

        // ---------- Round flow ----------

        void BeginRecap(LiveRound round, float now)
        {
            recapActive = true;
            recapStart = now;
            recapDirty = false;
            shownPage = -1;
            recapHeader.shownSecs = int.MinValue;
            if (!recapTitleSet)
                SetRecapTitle(round.LastChatWon ? "LE CHAT GAGNE !" : "LE PATRON GAGNE", round.LastChatWon ? UIKit.Safe : UIKit.Blood);
            recapHeader.score.text = ScoreLine(round);
            recapHeader.info.text = $"PROCHAIN PATRON : NIVEAU {round.PatronLevel}";
            TallyRound(round);
            FillRecap(round);
        }

        void EndRecap()
        {
            recapActive = false;
            recapTitleSet = false;
            recapRoot.gameObject.SetActive(false);
            CommitFanBoards();
        }

        /// <summary>The round's result banner becomes the recap's title (LiveRound says it as COUPEZ starts).</summary>
        void SetRecapTitle(string title, Color color)
        {
            recapTitleSet = true;
            recapHeader.title.text = title;
            var c = UiColor(color);
            // The chat's win in its mint; a loss in the danger red, lifted so it reads big on the dark card.
            if (UIKit.Luma(c) > 0.45f && c.g > c.r) c = Mint;
            recapHeader.title.color = UIKit.Luma(c) < 0.35f ? Lighten(c, 0.3f) : c;
        }

        /// <summary>LiveRound fills its recap before this event: rebuild with it (the timing of the animation stays).</summary>
        void OnRoundEnded(bool chatWon)
        {
            if (hookedRound) TallyRound(hookedRound);
            if (recapActive) recapDirty = true;
        }

        /// <summary>1 while the recap holds, down to 0 over COUPEZ's last half second.</summary>
        float RecapFadeOut(LiveRound round) =>
            round.Phase == LivePhase.Coupez ? Mathf.Clamp01((round.TimeLeft - 0.15f) / 0.45f) : 0f;

        void FillRecap(LiveRound round)
        {
            recapRows.Clear();
            var rec = round.Recap;
            for (int i = 0; i < rec.Count && recapRows.Count < TableRows; i++)
            {
                var e = rec[i];
                if (e == null || e.viewer == null) continue;
                recapRows.Add(new RecapRow
                {
                    viewer = e.viewer, kills = e.kills, damage = Mathf.RoundToInt(e.patronDamage), weaponLevel = e.weaponLevel,
                    tier = e.weaponTier, family = e.weaponFamily, contract = e.contract, mvp = e.mvp, standing = e.standing,
                });
            }
            if (recapRows.Count == 0) RecapFromCandidates(round);

            // Page 1: the podium, the awards, the record.
            int withKills = 0;
            foreach (var r in recapRows)
                if (r.kills > 0) withKills++;
            for (int i = 0; i < 3; i++)
            {
                var s = podium[i];
                bool on = i < recapRows.Count && recapRows[i].kills > 0;
                s.root.gameObject.SetActive(on);
                if (!on) continue;
                var r = recapRows[i];
                s.name.text = Short(SafeName(r.viewer), 16);
                s.name.color = ViewerColor(r.viewer);
                s.kills.text = r.kills + "<size=30><color=#" + Hex(Caption) + (r.kills == 1 ? "> TUÉ" : "> TUÉS") + "</color></size>";
                s.weapon.text = WeaponText(r.family, r.weaponLevel, r.tier);
                s.root.localScale = Vector3.zero;
                s.group.alpha = 0f;
            }
            noKills.gameObject.SetActive(withKills == 0);

            awardCount = 0;
            AddAward("DERNIER DEBOUT", round.LastStanding);
            AddAward("MEILLEUR NOUVEAU", round.BestRookie);
            for (int i = awardCount; i < 2; i++) awards[i].root.gameObject.SetActive(false);
            if (awardCount == 1) Box(awards[0].root, 540f - AwardWidth * 0.5f, awardsTop, AwardWidth, AwardHeight);

            hasRecord = round.NewRecord && round.RecordLevel > 0;
            recordRoot.gameObject.SetActive(hasRecord);
            if (hasRecord)
            {
                recordText.text = $"NOUVEAU RECORD  ·  PATRON NIVEAU {round.RecordLevel}";
                SetTop(recordRoot, awardCount > 0 ? awardsTop + AwardHeight + Space.S : awardsTop);
            }

            // Page 2: the table, the sponsors, the contract nudge.
            for (int i = 0; i < TableRows; i++)
            {
                var line = table[i];
                bool on = i < recapRows.Count;
                line.root.gameObject.SetActive(on);
                if (on) FillTableLine(line, i, recapRows[i]);
            }
            string sponsors = SponsorsLine();
            hasSponsors = sponsors != null;
            sponsorsRoot.gameObject.SetActive(hasSponsors);
            if (hasSponsors) sponsorsText.text = sponsors;
            string contract = ContractLine();
            hasContract = contract != null;
            contractRoot.gameObject.SetActive(hasContract);
            if (hasContract) contractText.text = contract;
            hasPage2 = recapRows.Count > 0 || hasSponsors || hasContract;

            // Page 3: the live's boards.
            hasPage3 = FillFanBoards(round);

            // The control shows the pages that exist, side by side.
            recapPageCount = 0;
            recapPages[recapPageCount++] = PodiumPage;
            if (hasPage2) recapPages[recapPageCount++] = TablePage;
            if (hasPage3) recapPages[recapPageCount++] = LivePage;
            for (int i = 0; i < 3; i++) SetActive(tabs[i], false);
            for (int s = 0; s < recapPageCount; s++)
            {
                var tab = tabs[recapPages[s]];
                SetActive(tab, true);
                ((RectTransform)tab.transform).anchoredPosition = new Vector2(6f + s * TabWidth, -4f);
            }
            tabsRoot.sizeDelta = new Vector2(recapPageCount * TabWidth + 12f, TabsHeight);
            shownPage = -1;
        }

        void AddAward(string title, LiveViewer v)
        {
            if (v == null || string.IsNullOrEmpty(v.name) || awardCount >= 2) return;
            var a = awards[awardCount];
            Box(a.root, awardCount == 0 ? Margin : Margin + AwardWidth + CardGap, awardsTop, AwardWidth, AwardHeight);
            a.root.gameObject.SetActive(true);
            a.title.text = title;
            FitTag(a.title);
            a.name.text = Short(SafeName(v), 18);
            a.name.color = ViewerColor(v);
            awardCount++;
        }

        void FillTableLine(TableLine line, int i, RecapRow r)
        {
            float h = tableRow - 4f;
            line.rank.text = (i + 1).ToString();
            line.rank.color = i < 3 ? PlaceColors[i] : UIKit.Ink;
            SetActive(line.crown, r.mvp);
            SetActive(line.contract, r.contract);
            var nameRect = line.name.rectTransform;
            float left = ColLeft[1] + (r.mvp ? 50f : 12f);
            nameRect.anchoredPosition = new Vector2(left, nameRect.anchoredPosition.y);
            nameRect.sizeDelta = new Vector2(ColLeft[1] + ColWidth[1] - left - (r.contract ? 46f : 8f), h);
            line.name.text = SafeName(r.viewer);
            line.name.color = ViewerColor(r.viewer);
            line.kills.text = r.kills.ToString();
            line.damage.text = r.damage > 0 ? Thousands(r.damage) : "—";
            line.damage.color = r.damage > 0 ? UIKit.Ink : Caption;
            line.weaponImage.sprite = FamilyIcon(r.family);
            SetActive(line.weaponIcon, line.weaponImage.sprite);
            line.weapon.text = "NIV " + Mathf.Max(1, r.weaponLevel);
            line.weapon.color = TierUiColor(r.tier);
            line.state.text = r.standing ? "DEBOUT" : "K.O.";
            line.state.color = r.standing ? Mint : Danger;
            line.group.alpha = 0f;
        }

        /// <summary>The round's recap is empty (another system not ready yet): rank the candidates by this round's kills.</summary>
        void RecapFromCandidates(LiveRound round)
        {
            foreach (var c in Candidate.All)
            {
                if (!c || c.Viewer == null || c.RoundKills <= 0) continue;
                var row = new RecapRow
                {
                    viewer = c.Viewer, kills = c.RoundKills, damage = Mathf.RoundToInt(c.RoundPatronDamage), weaponLevel = c.WeaponLevel,
                    tier = c.WeaponTier, family = c.WeaponFamily, contract = c.UnderContract, mvp = c == round.LastMvp, standing = !c.Down,
                };
                int at = recapRows.Count;
                while (at > 0 && recapRows[at - 1].kills < row.kills) at--;
                if (at >= TableRows) continue;
                recapRows.Insert(at, row);
                if (recapRows.Count > TableRows) recapRows.RemoveAt(TableRows);
            }
        }

        string SponsorsLine()
        {
            var gifts = LiveGifts.Instance;
            if (!gifts) return null;
            var donors = gifts.TopDonors(3);
            if (donors == null || donors.Count == 0) return null;
            sb.Clear();
            int n = 0;
            foreach (var d in donors)
            {
                if (d == null) continue;
                if (n++ > 0) sb.Append("   ·   ");
                sb.Append(Short(SafeName(d), 14));
            }
            return n > 0 ? sb.ToString() : null;
        }

        /// <summary>The fan club nudge (Docs/ModeLive.md 14.6), for the best-placed viewer of the table without a contract.</summary>
        string ContractLine()
        {
            foreach (var r in recapRows)
            {
                if (r.contract || LiveProfiles.UnderContract(r.viewer)) continue;
                int keep = LiveProfiles.WouldKeepLevels(r.viewer, SponsorLevelsOf(r.viewer));
                if (keep <= 0) continue;
                return $"@{Short(SafeName(r.viewer), 16)}, sous contrat tu aurais gardé +{keep} niveau{(keep > 1 ? "x" : "")}";
            }
            return null;
        }

        static int SponsorLevelsOf(LiveViewer v)
        {
            var round = LiveRound.Instance;
            if (round)
                foreach (var r in round.Recap)
                    if (r != null && r.viewer == v) return r.sponsorLevels;
            var c = Candidate.Of(v);
            return c ? c.SponsorLevels : 0;
        }

        /// <summary>"POMPE · NIV 12", the level in its tier's color.</summary>
        static string WeaponText(string family, int level, int tier)
        {
            string name = Candidate.FamilyTitle(family);
            if (string.IsNullOrEmpty(name)) name = "ARME";
            return $"{name}  ·  <color=#{TierHex[Mathf.Clamp(tier, 0, TierHex.Length - 1)]}>NIV {Mathf.Max(1, level)}</color>";
        }

        static Color TierUiColor(int tier)
        {
            ColorUtility.TryParseHtmlString("#" + TierHex[Mathf.Clamp(tier, 0, TierHex.Length - 1)], out var c);
            return c;
        }

        // ---------- Every frame ----------

        void UpdateRecap(LiveRound round, float now)
        {
            UpdateFans(round, now);
            if (!recapActive)
            {
                if (recapRoot.gameObject.activeSelf) recapRoot.gameObject.SetActive(false);
                return;
            }
            if (recapDirty)
            {
                recapDirty = false;
                FillRecap(round);
            }
            float fade = RecapFadeOut(round);
            bool on = fade > 0f;
            if (recapRoot.gameObject.activeSelf != on) recapRoot.gameObject.SetActive(on);
            if (!on) return;
            recapGroup.alpha = Mathf.Clamp01((now - recapStart) / 0.25f) * fade;

            // The round's clock: a pause holds the pages.
            float t = Mathf.Max(0f, round.coupezTime - round.TimeLeft);
            Pop(recapHeader.root, null, now - recapStart, 0.6f);
            int secs = Mathf.Max(0, Mathf.CeilToInt(round.TimeLeft));
            SetCountdown(recapHeader, round.Paused ? "PAUSE" : "SUITE", secs, Mathf.Clamp01(round.TimeLeft / Mathf.Max(1f, round.coupezTime)), now);

            // The pages share COUPEZ evenly; the next one cross-fades in over a quarter second.
            float span = Mathf.Max(3.5f, (round.coupezTime - RecapIntro - RecapOutro) / Mathf.Max(1, recapPageCount));
            float a1 = 0f, a2 = 0f, a3 = 0f, t1 = 0f, t2 = 0f, t3 = 0f;
            int current = 0;
            for (int s = 0; s < recapPageCount; s++)
            {
                float start = RecapIntro + s * span;
                float end = s + 1 < recapPageCount ? start + span : float.MaxValue;
                if (t >= start && s > 0) current = s;
                float a = t < end ? Mathf.Clamp01((t - start) / 0.25f) : Mathf.Clamp01(1f - (t - end) / 0.25f);
                switch (recapPages[s])
                {
                    case PodiumPage: a1 = a; t1 = t - start; break;
                    case TablePage: a2 = a; t2 = t - start; break;
                    default: a3 = a; t3 = t - start; break;
                }
            }
            page1Group.alpha = a1;
            page2Group.alpha = a2;
            SetActive(page1, a1 > 0f);
            SetActive(page2, a2 > 0f);
            UpdateFanPage(t3, a3);

            int page = recapPages[current];
            if (page != shownPage)
            {
                shownPage = page;
                for (int i = 0; i < 3; i++) SetTab(tabs[i], tabTexts[i], i == page);
            }

            if (a1 > 0f)
            {
                for (int i = 0; i < 3; i++)
                    if (podium[i].root.gameObject.activeSelf) Pop(podium[i].root, podium[i].group, t1 - PodiumDelay[i], i == 0 ? 0.4f : 0.6f);
                for (int i = 0; i < awardCount; i++)
                {
                    float k = EaseOutCubic((t1 - 1.3f - 0.2f * i) / 0.35f);
                    awards[i].group.alpha = k;
                    awards[i].root.localScale = Vector3.one;
                }
                if (hasRecord) recordGroup.alpha = Mathf.Clamp01((t1 - 1.8f) / 0.3f);
            }
            if (a2 > 0f)
            {
                for (int i = 0; i < TableRows; i++)
                {
                    if (!table[i].root.gameObject.activeSelf) continue;
                    float k = EaseOutCubic((t2 - 0.06f * i) / 0.25f);
                    table[i].group.alpha = k;
                    var p = table[i].root.anchoredPosition;
                    table[i].root.anchoredPosition = new Vector2(Mathf.Lerp(60f, 0f, k), p.y);
                }
                sponsorsGroup.alpha = Mathf.Clamp01((t2 - 0.6f) / 0.3f);
                contractGroup.alpha = Mathf.Clamp01((t2 - 0.9f) / 0.3f);
            }
        }

        static void SetTab(Image tab, Text text, bool active)
        {
            tab.color = active ? BrandGold : new Color(0f, 0f, 0f, 0f);
            text.color = active ? GoldInk : Caption;
        }
    }
}
