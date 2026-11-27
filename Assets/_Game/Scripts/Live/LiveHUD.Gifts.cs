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
    /// - big alerts (<see cref="LiveGifts.GiftAlert.big"/>) and the round's banners: the alert overlay, ~2.5 s, one at a
    ///   time, "ENSUITE : pseudo" when more wait. It covers the strip and the scoreboard, never the candidates' band, so
    ///   the spectacle itself (laser, bombs) stays in plain sight.
    /// - the AUDIMAT gauge in the fight HUD (the likes), pulsing near full.
    /// </summary>
    public partial class LiveHUD
    {
        const float BigHeight = 146f;
        const int BigQueueMax = 6;
        const float GiftLineSeconds = 2.6f, AlertLineSeconds = 2.6f;

        // ---------- Gift and alert lines ----------

        /// <summary>Every gift gets a line in its tier's color, unless a big alert will name the giver anyway.</summary>
        void OnGifted(LiveGift gift)
        {
            if (gift == null || gift.viewer == null) return;
            int tier = LiveGifts.TierOf(gift.TotalCoins);
            if (tier >= LiveGifts.TierOrbital) return;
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
        Image bigBg, bigFlash;
        Text bigLine1, bigLine2, bigLine3, nextText;
        CanvasGroup bigGroup;
        string shownNext = "";

        /// <summary>The alert's color wash, edges, the gift badge on the left and the shine that crosses it once.</summary>
        Image bigWash, bigTopEdge, bigBottomEdge, bigBadgePlate, bigBadgeIcon;
        RectTransform bigBadge, bigShine, bigText;

        /// <summary>
        /// The alert overlay, a breaking-news banner: a dark plate washed with the tier's color from the left, a colored
        /// edge top and bottom, a slanted badge with the gift icon, the giver's name huge (italic), the effect in the
        /// tier's color, the details under it. It slides in from the left with a flash and a shine.
        /// </summary>
        void BuildBig()
        {
            bigRoot = UIKit.Rect("Alert", canvas);
            bigRoot.anchorMin = bigRoot.anchorMax = UIKit.Top;
            bigRoot.pivot = UIKit.Center;
            bigRoot.sizeDelta = new Vector2(1080f, BigHeight);
            bigRoot.anchoredPosition = new Vector2(0f, -(HudTop + BigHeight * 0.5f));
            bigGroup = bigRoot.gameObject.AddComponent<CanvasGroup>();
            bigGroup.blocksRaycasts = false;
            // Fully opaque: in linear color space even a 4 % leak of the white scoreboard under it reads as a ghost.
            bigBg = UIKit.Image(bigRoot, new Color(0.025f, 0.03f, 0.045f, 1f));
            bigBg.raycastTarget = false;
            bigRoot.gameObject.AddComponent<RectMask2D>();
            var wash = UIKit.Rect("Wash", bigRoot);
            UIKit.Stretch(wash);
            bigWash = UIKit.Image(wash, Color.white, UIKit.FadeRightSprite);
            bigWash.raycastTarget = false;
            bigTopEdge = EdgeBar(bigRoot, true, 6f);
            bigBottomEdge = EdgeBar(bigRoot, false, 3f);

            bigBadge = UIKit.Rect("Badge", bigRoot);
            UIKit.Place(bigBadge, UIKit.Left, new Vector2(-20f, 0f), new Vector2(220f, BigHeight - 18f));
            bigBadge.pivot = UIKit.Center;
            bigBadge.anchoredPosition = new Vector2(90f, 0f);
            bigBadgePlate = SlantPlate(bigBadge, Color.white);
            var iconRect = UIKit.Rect("Gift", bigBadge);
            UIKit.Place(iconRect, UIKit.Center, new Vector2(8f, 0f), new Vector2(84f, 84f));
            bigBadgeIcon = UIKit.Image(iconRect, GoldInk, GiftIcon);
            bigBadgeIcon.preserveAspect = true;
            bigBadgeIcon.raycastTarget = false;

            bigText = UIKit.Rect("Text", bigRoot);
            UIKit.Stretch(bigText);
            bigLine1 = Txt(bigText, "", UIKit.Display, 66, UIKit.Ink, TextAnchor.MiddleCenter, true, true);
            UIKit.Place(bigLine1.rectTransform, UIKit.Top, new Vector2(0f, -6f), new Vector2(1040f, 70f));
            BestFit(bigLine1, 40, 66);
            bigLine1.supportRichText = false;
            bigLine2 = Txt(bigText, "", UIKit.Display, 38, UIKit.Ink, TextAnchor.MiddleCenter, false, true);
            UIKit.Place(bigLine2.rectTransform, UIKit.Top, new Vector2(0f, -76f), new Vector2(1040f, 40f));
            BestFit(bigLine2, 24, 38);
            bigLine2.supportRichText = false;
            bigLine3 = Txt(bigText, "", UIKit.BodyBold, 28, UIKit.Ink, TextAnchor.MiddleCenter, false, true);
            UIKit.Place(bigLine3.rectTransform, UIKit.Top, new Vector2(0f, -114f), new Vector2(1040f, 30f));
            BestFit(bigLine3, 20, 28);
            bigLine3.supportRichText = false;

            bigShine = UIKit.Rect("Shine", bigRoot);
            bigShine.anchorMin = new Vector2(0f, 0f);
            bigShine.anchorMax = new Vector2(0f, 1f);
            bigShine.sizeDelta = new Vector2(260f, 0f);
            UIKit.Image(bigShine, new Color(1f, 1f, 1f, 0.22f), UIKit.ShineSprite).raycastTarget = false;

            var flash = UIKit.Rect("Flash", bigRoot);
            UIKit.Stretch(flash);
            bigFlash = UIKit.Image(flash, new Color(1f, 1f, 1f, 0f));
            bigFlash.raycastTarget = false;
            bigRoot.gameObject.SetActive(false);

            // "ENSUITE : pseudo", a tag hanging under the overlay's right end.
            nextRoot = UIKit.Rect("Next", canvas);
            nextRoot.anchorMin = nextRoot.anchorMax = UIKit.Top;
            nextRoot.pivot = UIKit.TopRight;
            nextRoot.anchoredPosition = new Vector2(540f - 12f, -(HudTop + BigHeight + 2f));
            nextRoot.sizeDelta = new Vector2(320f, 40f);
            SlantPlate(nextRoot, new Color(0.03f, 0.04f, 0.06f, 0.95f));
            nextText = Txt(nextRoot, "", UIKit.Display, 28, BrandGold, TextAnchor.MiddleCenter, true, false);
            UIKit.Stretch(nextText.rectTransform);
            nextText.horizontalOverflow = HorizontalWrapMode.Overflow;
            nextText.supportRichText = false;
            nextRoot.gameObject.SetActive(false);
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
            // A banner of the round (dark): a quieter wash, the title in its color, no badge.
            // A white or grey banner takes the show's gold for its wash and edges (a grey wash only looks dirty).
            bool badge = !item.dark;
            float sat = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            var accent = sat < 0.2f ? BrandGold : c;
            bigWash.color = WithAlpha(accent, item.dark ? 0.3f : 0.5f);
            bigTopEdge.color = accent;
            bigBottomEdge.color = WithAlpha(accent, 0.7f);
            bigBadge.gameObject.SetActive(badge);
            if (badge) bigBadgePlate.color = c;
            bigBadgeIcon.color = TextOn(c) == UIKit.Bg ? GoldInk : UIKit.Ink;
            // The text block sits right of the badge when there is one.
            bigText.offsetMin = new Vector2(badge ? 200f : 0f, 0f);
            bigText.offsetMax = Vector2.zero;
            float w = badge ? 860f : 1040f;
            foreach (var t in new[] { bigLine1, bigLine2, bigLine3 })
            {
                var size = t.rectTransform.sizeDelta;
                size.x = w;
                t.rectTransform.sizeDelta = size;
            }
            bigLine1.text = item.line1 ?? "";
            bigLine1.color = item.dark ? c : UIKit.Ink;
            bigLine2.text = item.line2 ?? "";
            bigLine2.color = item.dark ? UIKit.Ink : Lighten(c, 0.25f);
            bigLine3.text = item.line3 ?? "";
            bigLine3.color = new Color(1f, 1f, 1f, 0.88f);
            // A banner with only a title sits in the middle of the band.
            bool single = string.IsNullOrEmpty(item.line2) && string.IsNullOrEmpty(item.line3);
            SetTop(bigLine1.rectTransform, single ? 36f : 6f);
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
                bigText.anchoredPosition = new Vector2(Mathf.Lerp(120f, 0f, EaseOutCubic((t - 0.08f) / 0.35f)), 0f);
                bigGroup.alpha = Mathf.Clamp01(left / 0.08f);
                bigFlash.color = new Color(1f, 1f, 1f, bigNow.dark ? 0.12f * (1f - Mathf.Clamp01(t / 0.3f)) : 0.55f * (1f - Mathf.Clamp01(t / 0.45f)));
                bigShine.anchoredPosition = new Vector2(Mathf.Lerp(-200f, 1280f, EaseOutCubic((t - 0.2f) / 0.8f)), 0f);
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
                    nextText.text = "ENSUITE : " + Short(next, 16);
                    nextRoot.sizeDelta = new Vector2(nextText.preferredWidth + 40f, 40f);
                }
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
            var plate = Child(audimatRoot, "Plate", 0f, 0f, 196f, AudimatHeight);
            Glass(plate, Night, LikeColor, Accent.None, 10f);
            audimatHeart = UIKit.Rect("Heart", plate);
            UIKit.Place(audimatHeart, UIKit.Left, new Vector2(24f, 0f), new Vector2(28f, 28f));
            audimatHeart.pivot = UIKit.Center;
            audimatHeart.anchoredPosition = new Vector2(24f, 0f);
            var heart = UIKit.Image(audimatHeart, LikeColor, HeartIcon);
            heart.preserveAspect = true;
            heart.raycastTarget = false;
            TxtAt(plate, "AUDIMAT", UIKit.Display, 24, LikeColor, TextAnchor.MiddleLeft, 46f, 0f, 146f, AudimatHeight, true, false);
            var bar = Child(audimatRoot, "Bar", 206f, 6f, BoardWidth - 206f, AudimatHeight - 12f);
            Solid(bar, new Color(0.02f, 0.025f, 0.035f, 0.85f), 9f);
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
            float pulse = hot ? 0.5f + 0.5f * Mathf.Sin(now * 10f) : 0f;
            float s = 1f + 0.22f * pulse;
            audimatHeart.localScale = new Vector3(s, s, 1f);
            audimatFill.color = Color.Lerp(LikeColor, Color.white, 0.35f * pulse);
        }
    }
}
