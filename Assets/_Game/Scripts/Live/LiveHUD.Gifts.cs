using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// What the viewers pay or tap for, on screen (Docs/ModeLive.md 14.2-14.3):
    /// - every gift below the big tiers, and the small alerts (likes, follows, shares): a line on the ticker strip in the
    ///   tier's color ("lea_92 · Rose x12 · BOOST : ton arme +1, tir x2"), repeats counted up in place. Their candidate
    ///   lights up too (the gifts system pings it): the giver is seen over their own character.
    /// - big alerts (<see cref="LiveGifts.GiftAlert.big"/>) and the round's banners: the alert card, ~2.5 s, one at a
    ///   time, "ENSUITE : pseudo" in its corner when more wait. A card on the grid (48 px margins) over the strip and the
    ///   scoreboard (y 284-424), never over the Patron's bar nor the candidates' band, so the spectacle itself (laser,
    ///   bombs) and the damage it does stay in plain sight. The strip steps aside meanwhile.
    /// - the AUDIMAT gauge in the fight HUD (the likes), pulsing near full.
    /// </summary>
    public partial class LiveHUD
    {
        const float BigTop = HudTop + 4f, BigHeight = 140f;
        const int BigQueueMax = 6;
        const float GiftLineSeconds = 2.6f, AlertLineSeconds = 2.6f;

        // ---------- Gift and alert lines ----------

        /// <summary>Every gift gets a line in its tier's color, unless a big alert will name the giver anyway.</summary>
        void OnGifted(LiveGift gift)
        {
            if (gift == null || gift.viewer == null) return;
            int tier = LiveGifts.TierOf(gift.TotalCoins);
            // A big gift's card names the giver; with the set's monitor there is no card: the strip carries its line too.
            if (tier >= LiveGifts.TierOrbital && !LiveScreen.Pit) return;
            // The gifts system may have thanked this gift with a line of its own a moment ago (same frame): ours replaces it.
            DropSameFrameAlerts(gift.viewer);
            string what = Short(string.IsNullOrEmpty(gift.giftName) ? "Cadeau" : gift.giftName, 16);
            string key = "g|" + gift.viewer.id + "|" + what;
            int count = Mathf.Max(1, gift.count);
            var same = FindBand(key);
            if (same != null)
            {
                // The same viewer sends the same thing again: one line that counts up ("lea_92 · Rose x12").
                same.count += count;
                same.frame = Time.frameCount;
                same.text = GiftLine(same.viewer, same.what, same.count, same.tier);
                RefreshBand(same);
                return;
            }
            var item = BandLine(GiftLine(gift.viewer, what, count, tier), TierColor(tier), GiftLineSeconds, key, gift.viewer, false, false);
            item.gift = true;
            item.what = what;
            item.count = count;
            item.tier = tier;
        }

        /// <summary>"lea_92 · Rose x12 · BOOST : ton arme +1, tir x2".</summary>
        string GiftLine(LiveViewer viewer, string what, int count, int tier)
        {
            sb.Clear();
            sb.Append(Short(SafeName(viewer), 14)).Append("  ·  ").Append(what);
            if (count > 1) sb.Append(" x").Append(count);
            var tiers = LiveGifts.Tiers;
            if (tier >= 0 && tier < tiers.Count && tiers[tier] != null)
            {
                sb.Append("  ·  ").Append(tiers[tier].title);
                if (!string.IsNullOrEmpty(tiers[tier].legend)) sb.Append(" : ").Append(tiers[tier].legend);
            }
            return sb.ToString();
        }

        void OnGiftAlert(LiveGifts.GiftAlert alert)
        {
            if (alert == null) return;
            if (alert.big)
            {
                // Owner, 27/11: announcements belong to the set, not to a card pasted over the scoreboard. The set's
                // monitor thanks the giver (or shows the audimat), the strip carries the line; the card is the fallback.
                if (MonitorAlert(alert)) return;
                EnqueueBig(FromAlert(alert), false);
                return;
            }
            // Small gift alerts already have their line (from LiveEvents.Gifted, with the gift's name and combo).
            if (alert.tier >= 0 || GiftLineThisFrame(alert.viewer)) return;
            string title = alert.title ?? "", sub = alert.subtitle ?? "";
            if (alert.viewer != null)
            {
                title = MaskName(title, alert.viewer);
                sub = MaskName(sub, alert.viewer);
            }
            string text = sub.Length > 0 ? title + "   ·   " + sub : title;
            if (text.Length == 0) return;
            var color = Unset(alert.color) ? UIKit.Ink : UiColor(alert.color);
            BandLine(text, color, AlertLineSeconds, "a|" + (alert.viewer != null ? alert.viewer.id : "") + "|" + alert.title, alert.viewer, false, false);
        }

        /// <summary>
        /// A big alert on the set's monitor (LiveScreen, Docs/ModeLive.md 17.2): a gift = "MERCI !" in the tier's color, the
        /// giver's name in their color, the effect, the gift; the audimat and the like = "EN DIRECT", the title, the
        /// detail. Its line goes on the strip too (a gift's comes from <see cref="OnGifted"/>). False = no monitor.
        /// </summary>
        bool MonitorAlert(LiveGifts.GiftAlert a)
        {
            if (!LiveScreen.Pit) return false;
            var item = FromAlert(a);
            bool named = a.viewer != null && !string.IsNullOrEmpty(a.viewer.name);
            float seconds = item.seconds + 1.5f;
            // The monitor takes one short piece per line (owner: readable on a phone): the subtitle's short bits only.
            ShortBits(a.subtitle, a.viewer);
            string bit0 = monitorBits.Count > 0 ? monitorBits[0] : "", bit1 = monitorBits.Count > 1 ? monitorBits[1] : "";
            string title = MaskName(a.title ?? "", a.viewer);
            if (named && a.tier >= 0) MonitorMoment("MERCI !", item.color, a.viewer, SafeName(a.viewer), bit0, title, seconds); // gift, then effect
            else if (named) MonitorMoment("BRAVO !", item.color, a.viewer, SafeName(a.viewer), bit0, title, seconds);
            else MonitorMoment("EN DIRECT", item.color, null, title, bit0, bit1, seconds);
            if (a.tier < 0)
            {
                string text = string.IsNullOrEmpty(item.line2) ? item.line1 : item.line1 + "   ·   " + item.line2;
                if (named && !string.IsNullOrEmpty(item.line3)) text += "   ·   " + item.line3;
                BandLine(text, item.color, AlertLineSeconds, "m|" + (named ? a.viewer.id : "") + "|" + a.title, a.viewer, false, false);
            }
            return true;
        }

        readonly List<string> monitorBits = new(4);

        /// <summary>
        /// The pieces of an alert's subtitle ("lea · Galaxie · arme +3") short enough for one monitor line (16 characters),
        /// without the viewer's own name (it has its own line).
        /// </summary>
        void ShortBits(string subtitle, LiveViewer viewer)
        {
            monitorBits.Clear();
            if (string.IsNullOrEmpty(subtitle)) return;
            string raw = viewer != null ? viewer.name : null, safe = viewer != null ? SafeName(viewer) : null;
            foreach (var piece in subtitle.Split('·'))
            {
                string p = piece.Trim();
                if (p.Length == 0 || p.Length > 16 || p == raw || p == safe) continue;
                monitorBits.Add(p);
            }
        }

        /// <summary>A moment on the set's monitor (false = no monitor: the caller uses the card).</summary>
        static bool MonitorMoment(string header, Color color, LiveViewer v, string name, string line1, string line2, float seconds)
        {
            var screen = LiveScreen.Pit;
            return screen && screen.Moment(header, color, name, v != null ? ViewerColor(v) : UIKit.Ink, line1, line2, seconds);
        }

        /// <summary>The viewer's name inside a system text, swapped for its moderated version when they differ.</summary>
        static string MaskName(string text, LiveViewer viewer)
        {
            if (string.IsNullOrEmpty(text) || viewer == null || string.IsNullOrEmpty(viewer.name)) return text ?? "";
            string safe = SafeName(viewer);
            return safe == viewer.name ? text : text.Replace(viewer.name, safe);
        }

        // ---------- The alert overlay ----------

        class BigItem
        {
            public string line1, line2, line3, who;
            public Color color;
            public float seconds;
            /// <summary>A banner: dark band, the title in its color (a gift alert is the tier's color, dark words).</summary>
            public bool dark;
        }

        readonly List<BigItem> bigQueue = new(BigQueueMax + 1);
        BigItem bigNow;
        float bigStart, bigUntil;
        RectTransform bigRoot, nextRoot;
        Image bigBg, bigFlash, bigRim;
        Text bigLine1, bigLine2, bigLine3, nextText;
        CanvasGroup bigGroup;
        string shownNext = "";

        /// <summary>The alert's color wash, edges, the gift badge on the left and the shine that crosses it once.</summary>
        Image bigWash, bigTopEdge, bigBottomEdge, bigBadgePlate, bigBadgeIcon;
        RectTransform bigBadge, bigShine, bigText;

        /// <summary>Where the text starts: after the badge (a gift, an arrival), or centered on the card (a banner).</summary>
        const float BigBadgeRoom = 196f;

        /// <summary>
        /// The alert card, a breaking-news plate on the grid (48 to 1032): an opaque dark card washed with the tier's color
        /// from the left, a colored edge on top and a rim, a slanted badge with the gift icon along its left side, the
        /// giver's name huge (italic), the effect in the tier's color with the details after it. It slides in from the
        /// left with a flash and a shine, and leaves to the right.
        /// </summary>
        void BuildBig()
        {
            bigRoot = UIKit.Rect("Alert", canvas);
            bigRoot.anchorMin = bigRoot.anchorMax = UIKit.Top;
            bigRoot.pivot = UIKit.Center;
            bigRoot.sizeDelta = new Vector2(ContentWidth, BigHeight);
            bigRoot.anchoredPosition = new Vector2(0f, -(BigTop + BigHeight * 0.5f));
            bigGroup = bigRoot.gameObject.AddComponent<CanvasGroup>();
            bigGroup.blocksRaycasts = false;
            SoftShadow(bigRoot, 24f, 0.6f, 10f);

            // Fully opaque: in linear color space even a 4 % leak of the white scoreboard under it reads as a ghost.
            // The plate's rounded shape clips everything inside it (wash, badge, shine, flash).
            var plate = UIKit.Rect("Plate", bigRoot);
            UIKit.Stretch(plate);
            bigBg = Solid(plate, new Color(0.025f, 0.03f, 0.045f, 1f), CardRadius);
            plate.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var wash = UIKit.Rect("Wash", plate);
            UIKit.Stretch(wash);
            bigWash = UIKit.Image(wash, Color.white, UIKit.FadeRightSprite);
            bigWash.raycastTarget = false;
            bigTopEdge = EdgeBar(plate, true, 5f);
            bigBottomEdge = EdgeBar(plate, false, 2f);

            // The badge: a slanted block in the tier's color, cut by the card's left edge.
            bigBadge = UIKit.Rect("Badge", plate);
            UIKit.Place(bigBadge, UIKit.Left, Vector2.zero, new Vector2(200f, BigHeight));
            bigBadge.pivot = UIKit.Center;
            // Its left slant falls just outside the card at the top: no dark sliver in the corner.
            bigBadge.anchoredPosition = new Vector2(56f, 0f);
            bigBadgePlate = SlantPlate(bigBadge, Color.white);
            var iconRect = UIKit.Rect("Gift", bigBadge);
            UIKit.Place(iconRect, UIKit.Center, new Vector2(12f, 0f), new Vector2(72f, 72f));
            bigBadgeIcon = UIKit.Image(iconRect, GoldInk, GiftIcon);
            bigBadgeIcon.preserveAspect = true;
            bigBadgeIcon.raycastTarget = false;

            // Two rows of text: the name (or a banner's title) huge, then the effect and its details on one line.
            bigText = UIKit.Rect("Text", plate);
            UIKit.Stretch(bigText);
            bigLine1 = Txt(bigText, "", UIKit.Display, 58, UIKit.Ink, TextAnchor.MiddleLeft, true, true);
            TopRow(bigLine1.rectTransform, 16f, 66f);
            BestFit(bigLine1, 40, 58);
            bigLine1.supportRichText = false;
            bigLine2 = Txt(bigText, "", UIKit.Display, 32, UIKit.Ink, TextAnchor.MiddleLeft, false, true);
            TopRow(bigLine2.rectTransform, 84f, 40f);
            BestFit(bigLine2, TextSize.Min, 32);
            bigLine2.supportRichText = false;
            bigLine3 = Txt(bigText, "", UIKit.BodyBold, 26, UIKit.Ink, TextAnchor.MiddleLeft, false, true);
            UIKit.Place(bigLine3.rectTransform, UIKit.TopLeft, new Vector2(0f, -84f), new Vector2(300f, 40f));
            bigLine3.horizontalOverflow = HorizontalWrapMode.Overflow;
            bigLine3.supportRichText = false;

            bigShine = UIKit.Rect("Shine", plate);
            bigShine.anchorMin = new Vector2(0f, 0f);
            bigShine.anchorMax = new Vector2(0f, 1f);
            bigShine.sizeDelta = new Vector2(260f, 0f);
            UIKit.Image(bigShine, new Color(1f, 1f, 1f, 0.2f), UIKit.ShineSprite).raycastTarget = false;

            var flash = UIKit.Rect("Flash", plate);
            UIKit.Stretch(flash);
            bigFlash = UIKit.Image(flash, new Color(1f, 1f, 1f, 0f));
            bigFlash.raycastTarget = false;

            // A rim in the accent color over the plate's edge.
            var rim = UIKit.Rect("Rim", bigRoot);
            UIKit.Stretch(rim);
            bigRim = UIKit.Image(rim, Color.white, UIKit.RoundLineSprite);
            bigRim.type = Image.Type.Sliced;
            bigRim.pixelsPerUnitMultiplier = 16f / CardRadius;
            bigRim.raycastTarget = false;

            // "ENSUITE : pseudo", a dark pill in the card's bottom-right corner (inside: it never covers the HUD).
            nextRoot = UIKit.Rect("Next", plate);
            UIKit.Place(nextRoot, new Vector2(1f, 0f), new Vector2(-Space.S, Space.S), new Vector2(240f, 34f));
            Solid(nextRoot, new Color(0f, 0f, 0f, 0.55f), 17f);
            nextText = Txt(nextRoot, "", UIKit.Display, TextSize.Min, BrandGold, TextAnchor.MiddleCenter, true, false);
            UIKit.Stretch(nextText.rectTransform);
            nextText.horizontalOverflow = HorizontalWrapMode.Overflow;
            nextText.supportRichText = false;
            nextRoot.gameObject.SetActive(false);
            bigRoot.gameObject.SetActive(false);
        }

        /// <summary>A text row across the text block (its width follows the block), placed by its top.</summary>
        static void TopRow(RectTransform r, float top, float height)
        {
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.sizeDelta = new Vector2(0f, height);
            r.anchoredPosition = new Vector2(0f, -top);
        }

        static Image EdgeBar(RectTransform parent, bool top, float size)
        {
            var e = UIKit.Rect(top ? "Edge Top" : "Edge Bottom", parent);
            e.anchorMin = new Vector2(0f, top ? 1f : 0f);
            e.anchorMax = new Vector2(1f, top ? 1f : 0f);
            e.pivot = new Vector2(0.5f, top ? 1f : 0f);
            e.sizeDelta = new Vector2(0f, size);
            e.anchoredPosition = Vector2.zero;
            var img = UIKit.Image(e, Color.white);
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// A giver: their name huge, then the effect and the combo ("FRAPPE ORBITALE  x10"), then the alert's subtitle
        /// without the name it starts with. No giver ("LE PUBLIC EN VEUT PLUS"): the title huge, the subtitle under it.
        /// </summary>
        static BigItem FromAlert(LiveGifts.GiftAlert a)
        {
            var item = new BigItem
            {
                color = Unset(a.color) ? (a.tier >= 0 ? TierColor(a.tier) : UIKit.Gold) : UiColor(a.color),
                seconds = Mathf.Clamp(a.seconds > 0f ? a.seconds : 2.5f, 1.5f, 5f),
            };
            string title = a.title ?? "", sub = a.subtitle ?? "";
            if (a.viewer != null && !string.IsNullOrEmpty(a.viewer.name))
            {
                string safe = SafeName(a.viewer);
                item.who = safe;
                item.line1 = safe;
                item.line2 = a.count > 1 ? MaskName(title, a.viewer) + "  x" + a.count : MaskName(title, a.viewer);
                item.line3 = MaskName(TrimSubtitle(sub, a.viewer.name, a.count), a.viewer);
            }
            else
            {
                item.line1 = title;
                item.line2 = sub;
                item.line3 = "";
            }
            return item;
        }

        /// <summary>"lea_92 · Donut x3 · ton candidat devient géant" -> "Donut · ton candidat devient géant" (name and combo are already shown).</summary>
        static string TrimSubtitle(string sub, string name, int count)
        {
            if (string.IsNullOrEmpty(sub)) return "";
            if (sub.StartsWith(name, System.StringComparison.Ordinal))
                sub = sub.Substring(name.Length).TrimStart(' ', '·', ',', ':', '-', '–');
            if (count > 1)
            {
                string combo = " x" + count;
                int at = sub.IndexOf(combo, System.StringComparison.Ordinal);
                if (at >= 0) sub = sub.Remove(at, combo.Length);
            }
            return sub;
        }

        /// <summary>
        /// One thing at a time: the queue plays them in order (a burst beyond the cap is dropped). The round's banners go
        /// first (<paramref name="front"/>): "LE PATRON ARRIVE" must not wait behind three gifts.
        /// </summary>
        void EnqueueBig(BigItem item, bool front)
        {
            if (item == null) return;
            if (front)
            {
                bigQueue.Insert(0, item);
                if (bigQueue.Count > BigQueueMax) bigQueue.RemoveAt(bigQueue.Count - 1);
                // A gift alert on screen bows out quickly; another banner finishes (they are short).
                if (bigNow != null && !bigNow.dark) bigUntil = Mathf.Min(bigUntil, Time.unscaledTime + 0.3f);
                return;
            }
            if (bigQueue.Count >= BigQueueMax) return;
            bigQueue.Add(item);
        }

        void ShowBig(BigItem item)
        {
            var c = item.color;
            // A gift (or an arrival): its color on the wash, the edges and the badge; the name in white.
            // A banner of the round (dark): a quieter wash, the title in its color, no badge, centered.
            // A white or grey banner takes the show's gold for its wash and edges (a grey wash only looks dirty).
            bool badge = !item.dark;
            float sat = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            var accent = sat < 0.2f ? BrandGold : c;
            bigWash.color = WithAlpha(accent, item.dark ? 0.28f : 0.45f);
            bigTopEdge.color = accent;
            bigBottomEdge.color = WithAlpha(accent, 0.5f);
            bigRim.color = WithAlpha(accent, 0.55f);
            bigBadge.gameObject.SetActive(badge);
            if (badge) bigBadgePlate.color = c;
            bigBadgeIcon.color = TextOn(c) == UIKit.Bg ? GoldInk : UIKit.Ink;
            // The text block: after the badge, left-aligned; or centered with the card's padding on both sides.
            const float side = CardPad + Space.XS;
            bigText.offsetMin = new Vector2(badge ? BigBadgeRoom : side, 0f);
            bigText.offsetMax = new Vector2(-side, 0f);
            var align = badge ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            bigLine1.alignment = bigLine2.alignment = align;
            bigLine1.color = item.dark ? (UIKit.Luma(c) < 0.35f ? Lighten(c, 0.3f) : c) : UIKit.Ink;
            // Gift: the effect in the tier's color (Roboto Black), the details after it. Banner: the subtitle in Inter.
            bigLine2.font = badge ? UIKit.Display : UIKit.BodyBold;
            bigLine2.color = item.dark ? UIKit.Ink : Lighten(c, 0.25f);
            bigLine3.color = new Color(1f, 1f, 1f, 0.85f);
            // A banner with only a title sits in the middle of the card.
            bool single = string.IsNullOrEmpty(item.line2) && string.IsNullOrEmpty(item.line3);
            SetTop(bigLine1.rectTransform, single ? (BigHeight - 66f) * 0.5f : 16f);
            LayoutBigText();
        }

        /// <summary>
        /// Fits the alert's lines on one line each (smaller type down to the floor, then "…"), the details after the
        /// effect, everything clear of the "ENSUITE" pill.
        /// </summary>
        void LayoutBigText()
        {
            var item = bigNow;
            if (item == null) return;
            bool badge = !item.dark;
            float block = bigText.rect.width;
            float pill = nextRoot.gameObject.activeSelf ? nextRoot.sizeDelta.x + Space.S : 0f;
            FitOneLine(bigLine1, item.line1 ?? "", block, 58, 40);

            // Row 2 keeps clear of the pill (on its right only when left-aligned, on both sides when centered).
            var r2 = bigLine2.rectTransform;
            r2.offsetMin = new Vector2(badge ? 0f : pill, r2.offsetMin.y);
            r2.offsetMax = new Vector2(-pill, r2.offsetMax.y);
            float room = block - pill * (badge ? 1f : 2f);
            string line3 = badge ? item.line3 ?? "" : "";
            string line2 = item.line2 ?? "";
            if (!badge && !string.IsNullOrEmpty(item.line3)) line2 = line2.Length > 0 ? line2 + "  ·  " + item.line3 : item.line3;
            FitOneLine(bigLine2, line2, room, badge ? 32 : 30, TextSize.Min);
            bool details = line3.Length > 0;
            if (details)
            {
                float used = line2.Length > 0 ? Mathf.Min(room, bigLine2.preferredWidth) + Space.S : 0f;
                float left = room - used;
                if (left >= 160f)
                {
                    bigLine3.rectTransform.anchoredPosition = new Vector2(used, -84f);
                    bigLine3.rectTransform.sizeDelta = new Vector2(left, 40f);
                    FitOneLine(bigLine3, line3, left, 26, TextSize.Min);
                }
                else details = false;
            }
            if (bigLine3.gameObject.activeSelf != details) bigLine3.gameObject.SetActive(details);
        }

        /// <summary>One line, never wrapped: the size steps down to <paramref name="min"/>, then the end is cut with "…".</summary>
        static void FitOneLine(Text t, string text, float room, int max, int min)
        {
            t.resizeTextForBestFit = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            // A 58 px Roboto Black line is ~68 px tall: in a 66 px row "Truncate" hid the WHOLE title (empty alert card).
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = text;
            t.fontSize = max;
            while (t.fontSize > min && t.preferredWidth > room) t.fontSize = Mathf.Max(min, t.fontSize - 2);
            if (t.preferredWidth <= room) return;
            for (int n = text.Length - 1; n > 1 && t.preferredWidth > room; n--) t.text = text.Substring(0, n).TrimEnd(' ', '·', ',', ':') + "…";
        }

        void UpdateBig(float now)
        {
            if (bigNow != null && now >= bigUntil) bigNow = null;
            if (bigNow == null && bigQueue.Count > 0)
            {
                bigNow = bigQueue[0];
                bigQueue.RemoveAt(0);
                bigStart = now;
                // A burst of big gifts: each one a bit shorter, so the queue keeps up with the live.
                bigUntil = now + bigNow.seconds * (bigQueue.Count >= 2 ? 0.7f : 1f);
                ShowBig(bigNow);
            }

            bool on = bigNow != null;
            if (bigRoot.gameObject.activeSelf != on) bigRoot.gameObject.SetActive(on);
            if (on)
            {
                float t = now - bigStart;
                // Slides in from the left (ease-out), the text follows a beat later, a flash and one shine pass.
                float slide = EaseOutCubic(t / 0.3f);
                // It leaves the way it came, wiped off to the right (an opaque plate, never a see-through ghost of
                // the HUD under it), and only fades in its last frames.
                float left = bigUntil - now;
                float exit = 1f - Mathf.Clamp01(left / 0.3f);
                bigRoot.anchoredPosition = new Vector2(Mathf.Lerp(-1080f, 0f, slide) + exit * exit * 1080f, bigRoot.anchoredPosition.y);
                bigText.anchoredPosition = new Vector2(Mathf.Lerp(80f, 0f, EaseOutCubic((t - 0.08f) / 0.35f)), 0f);
                bigGroup.alpha = Mathf.Clamp01(left / 0.08f);
                bigFlash.color = new Color(1f, 1f, 1f, bigNow.dark ? 0.1f * (1f - Mathf.Clamp01(t / 0.3f)) : 0.4f * (1f - Mathf.Clamp01(t / 0.4f)));
                bigShine.anchoredPosition = new Vector2(Mathf.Lerp(-200f, ContentWidth + 200f, EaseOutCubic((t - 0.2f) / 0.8f)), 0f);
                if (bigBadge.gameObject.activeSelf) SetScale(bigBadge, Mathf.LerpUnclamped(0.5f, 1f, EaseOutBack(Mathf.Clamp01((t - 0.1f) / 0.3f))));
            }

            // "ENSUITE : pseudo": the next spectacle waiting its turn (the gifts system's queue, else ours).
            string next = "";
            if (on)
            {
                var gifts = LiveGifts.Instance;
                if (gifts && gifts.QueuedSpectacles > 0 && !string.IsNullOrEmpty(gifts.NextSpectacle)) next = ChatFilter.Name(gifts.NextSpectacle);
                else if (bigQueue.Count > 0 && !string.IsNullOrEmpty(bigQueue[0].who)) next = bigQueue[0].who;
            }
            if (!string.Equals(next, shownNext))
            {
                shownNext = next;
                bool show = next.Length > 0;
                nextRoot.gameObject.SetActive(show);
                if (show)
                {
                    nextText.text = "ENSUITE : " + Short(next, 14);
                    nextRoot.sizeDelta = new Vector2(nextText.preferredWidth + 32f, 34f);
                }
                // The second row makes room for the pill (or takes it back).
                LayoutBigText();
            }
        }

        // ---------- Audimat ----------

        RectTransform audimatRoot, audimatHeart;
        Image audimatFill;
        float audimatShown;
        bool audimatHot;

        /// <summary>A heart and "AUDIMAT" on a small plate, then a pink bar: everyone's likes, filling toward "LE PUBLIC EN VEUT PLUS".</summary>
        void BuildAudimat(RectTransform parent)
        {
            audimatRoot = UIKit.Rect("Audimat", parent);
            Box(audimatRoot, BoardLeft, 0f, BoardWidth, AudimatHeight);
            // The label on a small plate (heart on the padding line), then the gauge across the rest of the grid.
            const float plateW = 200f;
            var plate = Child(audimatRoot, "Plate", 0f, 0f, plateW, AudimatHeight);
            Glass(plate, Night, LikeColor, Accent.None, 10f);
            audimatHeart = UIKit.Rect("Heart", plate);
            UIKit.Place(audimatHeart, UIKit.Left, Vector2.zero, new Vector2(24f, 24f));
            audimatHeart.pivot = UIKit.Center;
            audimatHeart.anchoredPosition = new Vector2(Space.S + 12f, 0f);
            var heart = UIKit.Image(audimatHeart, LikeColor, HeartIcon);
            heart.preserveAspect = true;
            heart.raycastTarget = false;
            TxtAt(plate, Tracked("AUDIMAT"), UIKit.Display, TextSize.Min, LikeColor, TextAnchor.MiddleLeft, Space.S + 32f, 0f, plateW - Space.S - 36f,
                AudimatHeight, true, false);
            var bar = Child(audimatRoot, "Bar", plateW + Space.XS, 7f, BoardWidth - plateW - Space.XS, AudimatHeight - 14f);
            Solid(bar, new Color(0.02f, 0.025f, 0.035f, 0.88f), 7f);
            audimatFill = UIKit.Fill(bar, LikeColor, 3f);
            audimatFill.fillAmount = 0f;
            var rim = UIKit.Rect("Rim", bar);
            UIKit.Stretch(rim);
            var rimImg = UIKit.Image(rim, WithAlpha(LikeColor, 0.45f), UIKit.RoundLineSprite);
            rimImg.type = Image.Type.Sliced;
            rimImg.pixelsPerUnitMultiplier = 2f;
            rimImg.raycastTarget = false;
            audimatRoot.gameObject.SetActive(false);
        }

        static bool AudimatVisible(LiveRound round) => LiveGifts.Instance && round.Fighting;

        void UpdateAudimat(float now)
        {
            if (!audimatRoot.gameObject.activeSelf) return;
            var gifts = LiveGifts.Instance;
            float target = gifts ? Mathf.Clamp01(gifts.Audimat01) : 0f;
            // Rises smoothly; when the crowd got its revive and the gauge empties, it drains fast.
            float speed = target >= audimatShown ? 0.8f : 2.5f;
            audimatShown = Mathf.MoveTowards(audimatShown, target, Time.unscaledDeltaTime * speed);
            audimatFill.fillAmount = audimatShown;

            bool hot = audimatShown >= 0.85f;
            if (!hot && !audimatHot) return;
            audimatHot = hot;
            // A slow glow, not a throb: the owner found the HUD's beating/vibrating text unreadable (2026-11-27).
            float pulse = hot ? 0.5f + 0.5f * Mathf.Sin(now * 3.5f) : 0f;
            float s = 1f + 0.06f * pulse;
            audimatHeart.localScale = new Vector3(s, s, 1f);
            audimatFill.color = Color.Lerp(LikeColor, Color.white, 0.35f * pulse);
        }
    }
}
