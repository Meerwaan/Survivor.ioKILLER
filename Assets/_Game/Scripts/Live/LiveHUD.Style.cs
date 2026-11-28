using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// SURVIS's broadcast design system (Docs/ModeLive.md 16): the tokens and the few components every live screen is
    /// made of, so the inscriptions, the fight HUD, the alerts and COUPEZ look like ONE show.
    ///   Palette   deep night glass (#0B0F15) for every plate, white ink, muted grey-blue for captions; GOLD = the show
    ///             and the Patron (the brand, phase tags, the Patron's side), MINT = the chat's team, PINK = the likes,
    ///             REGEN CYAN = the system (weapons, contract), RED = danger only (attacks, the last seconds, K.O.).
    ///   Type      Roboto Black (italic for titles and the logo: the sports-broadcast slant), Roboto Bold for names and
    ///             labels, Inter SemiBold for explanations. Exact sizes, no UIKit rescaling: hero 56-72, title 40-66,
    ///             key text 40+, captions 26-30 (never more than a line).
    ///   Plates    rounded glass (radius 10-14) with a 1 px light hairline on top and an accent bar in the role color;
    ///             slanted tags ("/  /") for phases and labels; solid score boxes; a draining ring for countdowns.
    ///   Motion    things slide or pop in with an ease-out (0.25-0.35 s), numbers pulse when they change, gold plates get
    ///             a shine that sweeps across every few seconds, the live dot blinks.
    ///   Space     (version 7, "un rendu pro, aéré, qu'on arrive à tout lire") a 48 px side margin: no card touches the
    ///             screen's edge; 16 px between cards, 24 px inside them; every card's text starts on the same left line
    ///             (margin + 24). At most three blocks per screen, one focal point per moment.
    /// </summary>
    public partial class LiveHUD
    {
        // ---------- Grid and type scale (shared with every live screen: use these, not raw numbers) ----------

        /// <summary>The spacing scale, in canvas units (1080 wide).</summary>
        static class Space
        {
            public const float XS = 8f, S = 16f, M = 24f, L = 32f, XL = 48f;
        }

        /// <summary>Side margin of every card: nothing of ours closer than this to the screen's left or right edge.</summary>
        const float Margin = Space.XL;
        /// <summary>Width of a full-width card (1080 minus both margins = 984).</summary>
        const float ContentWidth = 1080f - 2f * Margin;
        /// <summary>Inside a card: text and icons start this far from its edges.</summary>
        const float CardPad = Space.M;
        /// <summary>Between two cards (side by side or stacked).</summary>
        const float CardGap = Space.S;
        /// <summary>Corner radius of the cards (score boxes and chips use 8-10).</summary>
        const float CardRadius = 16f;

        /// <summary>
        /// Type sizes at 1080 wide (exact, no rescaling). Hero = the one call to action, Title = a screen's title (Roboto
        /// Black Italic), Heading = a card's big words, Body = sentences and names, Label = caps section labels (with
        /// <see cref="Tracked"/>), Min = the floor: nothing smaller on screen.
        /// </summary>
        static class TextSize
        {
            public const int Hero = 72, Title = 56, Heading = 40, Body = 32, Label = 26, Min = 24;
        }

        // ---------- Tokens ----------

        /// <summary>
        /// Glass plate over the arena (the fight HUD). The project renders in linear space, where a plate's alpha lets
        /// much more of the scene through than it looks on paper: 0.86 still reads as "glass" without ghosting.
        /// </summary>
        static readonly Color Night = new(0.04f, 0.055f, 0.078f, 0.86f);
        /// <summary>Glass plate of the menus (inscriptions, COUPEZ): a touch denser, they carry more text.</summary>
        static readonly Color NightSolid = new(0.035f, 0.047f, 0.066f, 0.9f);
        /// <summary>A raised element on a plate (the clock, a highlighted row).</summary>
        static readonly Color Raised = new(0.09f, 0.11f, 0.145f, 0.96f);
        static readonly Color Hairline = new(1f, 1f, 1f, 0.1f);
        /// <summary>The 1-2 px border around every glass plate.</summary>
        static readonly Color Rim = new(1f, 1f, 1f, 0.075f);
        static readonly Color Caption = UIKit.Hex(0x8E9AA8);
        static readonly Color BrandGold = UIKit.Hex(0xF6C445);
        static readonly Color BrandGoldDeep = UIKit.Hex(0xC48E1E);
        /// <summary>Dark ink on gold and on the score boxes.</summary>
        static readonly Color GoldInk = UIKit.Hex(0x16110A);
        static readonly Color Mint = UIKit.Hex(0x4FDB8F);
        static readonly Color RegenCyan = UIKit.Hex(0x3CCBDD);
        static readonly Color Danger = UIKit.Hex(0xFF4A3D);

        // ---------- Text ----------

        /// <summary>A label with an exact face and size (the menus are laid out on these sizes).</summary>
        static Text Txt(Transform parent, string text, Font font, int size, Color color, TextAnchor align, bool italic = false, bool shadow = true)
        {
            var t = UIKit.Label(parent, text, size, color, align, FontStyle.Bold);
            t.font = font;
            t.fontSize = size;
            t.fontStyle = italic ? FontStyle.Italic : FontStyle.Normal;
            t.color = color;
            var s = t.GetComponent<Shadow>();
            s.enabled = shadow;
            s.effectColor = new Color(0f, 0f, 0f, 0.6f);
            s.effectDistance = new Vector2(0f, -2f);
            var o = t.GetComponent<UnityEngine.UI.Outline>();
            if (o) o.enabled = false;
            return t;
        }

        /// <summary><see cref="Txt"/> placed by its top-left corner inside its parent.</summary>
        static Text TxtAt(RectTransform parent, string text, Font font, int size, Color color, TextAnchor align, float x, float y, float w, float h,
            bool italic = false, bool shadow = true)
        {
            var t = Txt(parent, text, font, size, color, align, italic, shadow);
            UIKit.Place(t.rectTransform, UIKit.TopLeft, new Vector2(x, -y), new Vector2(w, h));
            return t;
        }

        /// <summary>
        /// Letter spacing for caps labels ("I N S C R I T S"): UGUI's Text has none, so a hair space (U+200A, 0.1 em in
        /// Roboto and Inter) goes between the letters. Plain text only (no rich-text tags, no viewer names).
        /// </summary>
        static string Tracked(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length < 2) return s ?? "";
            var b = new System.Text.StringBuilder(s.Length * 2);
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0) b.Append(' ');
                b.Append(s[i]);
            }
            return b.ToString();
        }

        // ---------- Plates ----------

        enum Accent { None, Top, Left, Bottom }

        /// <summary>
        /// Rounded glass plate: the fill, a light hairline along the top, a 1-2 px rim all around, an accent bar in the
        /// role color. <paramref name="radius"/> in canvas units.
        /// </summary>
        static Image Glass(RectTransform r, Color fill, Color accent, Accent edge = Accent.None, float radius = 12f, float accentSize = 5f)
        {
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = UIKit.RoundSprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 16f / Mathf.Max(2f, radius);
            img.color = fill;
            img.raycastTarget = false;

            var rim = UIKit.Rect("Rim", r);
            UIKit.Stretch(rim);
            var rimImg = UIKit.Image(rim, Rim, UIKit.RoundLineSprite);
            rimImg.type = Image.Type.Sliced;
            rimImg.pixelsPerUnitMultiplier = 16f / Mathf.Max(2f, radius);
            rimImg.raycastTarget = false;

            var hair = UIKit.Rect("Hairline", r);
            hair.anchorMin = new Vector2(0f, 1f);
            hair.anchorMax = new Vector2(1f, 1f);
            hair.pivot = new Vector2(0.5f, 1f);
            hair.offsetMin = new Vector2(radius, -1.5f);
            hair.offsetMax = new Vector2(-radius, -0.5f);
            UIKit.Image(hair, Hairline).raycastTarget = false;

            if (edge != Accent.None)
            {
                var a = UIKit.Rect("Accent", r);
                switch (edge)
                {
                    case Accent.Top:
                        a.anchorMin = new Vector2(0f, 1f);
                        a.anchorMax = new Vector2(1f, 1f);
                        a.pivot = new Vector2(0.5f, 1f);
                        a.offsetMin = new Vector2(radius, -accentSize);
                        a.offsetMax = new Vector2(-radius, 0f);
                        break;
                    case Accent.Bottom:
                        a.anchorMin = new Vector2(0f, 0f);
                        a.anchorMax = new Vector2(1f, 0f);
                        a.pivot = new Vector2(0.5f, 0f);
                        a.offsetMin = new Vector2(radius, 0f);
                        a.offsetMax = new Vector2(-radius, accentSize);
                        break;
                    default:
                        a.anchorMin = new Vector2(0f, 0f);
                        a.anchorMax = new Vector2(0f, 1f);
                        a.pivot = new Vector2(0f, 0.5f);
                        a.offsetMin = new Vector2(0f, radius);
                        a.offsetMax = new Vector2(accentSize, -radius);
                        break;
                }
                UIKit.Image(a, accent).raycastTarget = false;
            }
            return img;
        }

        /// <summary>Solid rounded fill (score boxes, chips, pills).</summary>
        static Image Solid(RectTransform r, Color color, float radius = 10f)
        {
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = UIKit.RoundFlatSprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 16f / Mathf.Max(2f, radius);
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// A soft shadow under a card, as its FIRST child (so it moves and scales with it): a blurred dark rect a little
        /// bigger than the card and dropped a few units. It lifts the card off the busy arena.
        /// </summary>
        static Image SoftShadow(RectTransform card, float spread = 18f, float alpha = 0.4f, float drop = 8f)
        {
            var s = UIKit.Rect("Shadow", card);
            s.SetAsFirstSibling();
            s.anchorMin = Vector2.zero;
            s.anchorMax = Vector2.one;
            s.offsetMin = new Vector2(-spread, -spread - drop);
            s.offsetMax = new Vector2(spread, spread - drop);
            var img = UIKit.Image(s, new Color(0f, 0f, 0f, alpha), UIKit.GlowSprite);
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// The standard card: <paramref name="card"/> stays an empty container (pop, slide and fade it freely), with a soft
        /// shadow and a glass plate (fill, rim, hairline, accent bar) as its first children; everything added to the card
        /// afterwards draws on top. Returns the plate (to recolor it, or to give it a <see cref="AddShine"/>).
        /// </summary>
        static RectTransform Card(RectTransform card, Color fill, Color accent, Accent edge = Accent.Top, float radius = CardRadius,
            float accentSize = 4f, bool shadow = true)
        {
            if (shadow) SoftShadow(card);
            var plate = UIKit.Rect("Plate", card);
            UIKit.Stretch(plate);
            Glass(plate, fill, accent, edge, radius, accentSize);
            return plate;
        }

        /// <summary>Resizes a rect placed with <c>Box</c> while keeping its left edge where it is.</summary>
        static void SetBoxWidth(RectTransform r, float left, float width)
        {
            var size = r.sizeDelta;
            if (Mathf.Approximately(size.x, width)) return;
            size.x = width;
            r.sizeDelta = size;
            r.anchoredPosition = new Vector2(left + width * 0.5f - 540f, r.anchoredPosition.y);
        }

        /// <summary>Slanted plate ("/ /"), the show's tag shape. The slant follows the rect's height.</summary>
        static Image SlantPlate(RectTransform r, Color color, bool leanRight = true)
        {
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = leanRight ? UIKit.SlantSprite : UIKit.SlantLeftSprite;
            img.type = Image.Type.Sliced;
            float h = r.sizeDelta.y > 0f ? r.sizeDelta.y : 40f;
            img.pixelsPerUnitMultiplier = UIKit.SlantMultiplier(h);
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// A slanted tag with a word ("INSCRIPTIONS", "LE PATRON"): fill, dark or light ink, sized to its text.
        /// Placed by its top-left corner; returns the label (the tag is its parent).
        /// </summary>
        static Text Tag(RectTransform parent, string text, Color fill, Color ink, float x, float y, float height, int size, float minWidth = 0f)
        {
            var r = UIKit.Rect("Tag " + text, parent);
            UIKit.Place(r, UIKit.TopLeft, new Vector2(x, -y), new Vector2(100f, height));
            SlantPlate(r, fill);
            var t = Txt(r, text, UIKit.Display, size, ink, TextAnchor.MiddleCenter, true, false);
            UIKit.Stretch(t.rectTransform);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            FitTag(t, minWidth);
            return t;
        }

        /// <summary>Resizes a tag to its text (slant room on both ends).</summary>
        static void FitTag(Text t, float minWidth = 0f)
        {
            var r = (RectTransform)t.transform.parent;
            float h = r.sizeDelta.y;
            r.sizeDelta = new Vector2(Mathf.Max(minWidth, t.preferredWidth + h * 0.9f + 16f), h);
        }

        /// <summary>A pictogram (white SDF icon tinted <paramref name="color"/>) at a spot inside its parent.</summary>
        static Image Icon(RectTransform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 pos, float size)
        {
            var r = UIKit.Rect("Icon", parent);
            UIKit.Place(r, anchor, pos, new Vector2(size, size));
            var img = UIKit.Image(r, color, sprite);
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        // ---------- Countdown ring ----------

        /// <summary>The countdown: a dim track, a gold arc that drains, the seconds big, a small word above.</summary>
        class Ring
        {
            public RectTransform root;
            public Image track, arc;
            public Text label, number;
        }

        /// <summary>
        /// <paramref name="withLabel"/> false: the seconds alone, centered (a small ring has no room for a readable word;
        /// the label stays, hidden, so callers may still set it).
        /// </summary>
        static Ring MakeRing(RectTransform parent, Vector2 anchor, Vector2 pos, float size, bool withLabel = true)
        {
            var g = new Ring { root = UIKit.Rect("Countdown", parent) };
            UIKit.Place(g.root, anchor, pos, new Vector2(size, size));
            g.root.pivot = UIKit.Center;
            var disc = UIKit.Rect("Disc", g.root);
            UIKit.Stretch(disc, 4f);
            UIKit.Image(disc, new Color(0.02f, 0.025f, 0.035f, 0.95f), UIKit.Circle).raycastTarget = false;
            g.track = UIKit.Image(g.root, new Color(1f, 1f, 1f, 0.1f), UIKit.RingSprite);
            g.track.raycastTarget = false;
            var arc = UIKit.Rect("Arc", g.root);
            UIKit.Stretch(arc);
            g.arc = UIKit.Image(arc, BrandGold, UIKit.RingSprite);
            g.arc.type = Image.Type.Filled;
            g.arc.fillMethod = Image.FillMethod.Radial360;
            g.arc.fillOrigin = (int)Image.Origin360.Top;
            g.arc.fillClockwise = false;
            g.arc.raycastTarget = false;
            // The seconds in the middle, the word small under them (inside the ring).
            g.number = TxtAt(g.root, "", UIKit.Display, Mathf.RoundToInt(size * 0.46f), UIKit.Ink, TextAnchor.MiddleCenter, 0f, size * 0.14f,
                size, size * 0.52f);
            g.label = TxtAt(g.root, "", UIKit.BodyBold, Mathf.RoundToInt(size * 0.15f), Caption, TextAnchor.MiddleCenter, size * 0.15f, size * 0.62f,
                size * 0.7f, size * 0.18f, false, false);
            BestFit(g.label, 10, Mathf.RoundToInt(size * 0.15f));
            if (!withLabel)
            {
                g.label.gameObject.SetActive(false);
                g.number.fontSize = Mathf.RoundToInt(size * 0.5f);
                UIKit.Place(g.number.rectTransform, UIKit.Center, new Vector2(0f, 1f), new Vector2(size, size * 0.6f));
            }
            return g;
        }

        // ---------- Shines ----------

        /// <summary>A shine sweeping across a plate every <see cref="period"/> seconds (the plate masks it).</summary>
        class Shine
        {
            public RectTransform plate, band;
            public float period, offset;
        }

        readonly List<Shine> shines = new(8);

        /// <summary>
        /// Adds a sweeping shine to a plate: the plate gets a Mask (its own shape clips the band), the band a soft
        /// diagonal white sprite.
        /// </summary>
        void AddShine(RectTransform plate, float period, float offset, float alpha = 0.32f)
        {
            if (!plate.GetComponent<Mask>())
            {
                var m = plate.gameObject.AddComponent<Mask>();
                m.showMaskGraphic = true;
            }
            var band = UIKit.Rect("Shine", plate);
            band.anchorMin = new Vector2(0f, 0f);
            band.anchorMax = new Vector2(0f, 1f);
            band.pivot = new Vector2(0.5f, 0.5f);
            band.sizeDelta = new Vector2(160f, 0f);
            band.anchoredPosition = new Vector2(-200f, 0f);
            var img = UIKit.Image(band, new Color(1f, 1f, 1f, alpha), UIKit.ShineSprite);
            img.raycastTarget = false;
            shines.Add(new Shine { plate = plate, band = band, period = period, offset = offset });
        }

        void UpdateShines(float now)
        {
            foreach (var s in shines)
            {
                if (!s.plate || !s.plate.gameObject.activeInHierarchy) continue;
                float w = s.plate.rect.width;
                float t = Mathf.Repeat(now + s.offset, s.period);
                // Crosses in 0.7 s, then rests until the next pass.
                float k = Mathf.Clamp01(t / 0.7f);
                k = 1f - (1f - k) * (1f - k);
                s.band.anchoredPosition = new Vector2(Mathf.Lerp(-120f, w + 120f, k), 0f);
            }
        }

        // ---------- Stinger ----------

        /// <summary>
        /// The transition between two moments of the round, as on TV: a slanted gold band carrying the logo and the
        /// moment's name sweeps across the screen in 0.7 s, a dark band on its heels. It crosses the whole picture only
        /// when nobody fights yet (inscriptions -> show, show -> Patron as he falls, the end).
        /// </summary>
        RectTransform stingerRoot, stingerGold, stingerDark;
        Text stingerWord;
        float stingerStart = -10f;
        const float StingerTime = 0.75f;

        void BuildStinger()
        {
            stingerRoot = UIKit.Rect("Stinger", canvas);
            UIKit.Stretch(stingerRoot);
            stingerDark = UIKit.Rect("Dark", stingerRoot);
            UIKit.Place(stingerDark, UIKit.Left, Vector2.zero, new Vector2(420f, 2300f));
            SlantPlate(stingerDark, new Color(0.03f, 0.04f, 0.06f, 1f)).pixelsPerUnitMultiplier = 17f / 320f;
            stingerGold = UIKit.Rect("Gold", stingerRoot);
            UIKit.Place(stingerGold, UIKit.Left, Vector2.zero, new Vector2(760f, 2300f));
            SlantPlate(stingerGold, BrandGold).pixelsPerUnitMultiplier = 17f / 320f;
            var logo = Txt(stingerGold, "SURVIS", UIKit.Display, 150, GoldInk, TextAnchor.MiddleCenter, true, false);
            UIKit.Place(logo.rectTransform, UIKit.Center, new Vector2(0f, 70f), new Vector2(760f, 170f));
            logo.horizontalOverflow = HorizontalWrapMode.Overflow;
            stingerWord = Txt(stingerGold, "", UIKit.Display, 52, GoldInk, TextAnchor.MiddleCenter, true, false);
            UIKit.Place(stingerWord.rectTransform, UIKit.Center, new Vector2(0f, -40f), new Vector2(760f, 64f));
            stingerWord.horizontalOverflow = HorizontalWrapMode.Overflow;
            stingerRoot.gameObject.SetActive(false);
        }

        void PlayStinger(LivePhase phase, float now)
        {
            switch (phase)
            {
                case LivePhase.Show: stingerWord.text = "LE SHOW COMMENCE"; break;
                case LivePhase.Patron: stingerWord.text = "LE PATRON ARRIVE"; break;
                case LivePhase.Coupez: stingerWord.text = "COUPEZ !"; break;
                default: stingerWord.text = "INSCRIPTIONS"; break;
            }
            stingerStart = now;
            stingerRoot.gameObject.SetActive(true);
        }

        void UpdateStinger(float now)
        {
            if (!stingerRoot.gameObject.activeSelf) return;
            float t = (now - stingerStart) / StingerTime;
            if (t >= 1f)
            {
                stingerRoot.gameObject.SetActive(false);
                return;
            }
            // Fast in, a breath in the middle, fast out: the logo is readable for a few frames.
            float k = t < 0.5f ? 0.5f * EaseOutCubic(t * 2f) : 0.5f + 0.5f * (1f - EaseOutCubic((1f - t) * 2f));
            float x = Mathf.Lerp(-900f, 1300f, k);
            stingerGold.anchoredPosition = new Vector2(x, 0f);
            stingerDark.anchoredPosition = new Vector2(x - 330f, 0f);
        }

        // ---------- Motion ----------

        static float EaseOutCubic(float x)
        {
            x = Mathf.Clamp01(x);
            float t = 1f - x;
            return 1f - t * t * t;
        }

        /// <summary>A beat for numbers that just changed: 1 + amount, back to 1 in 0.3 s.</summary>
        static float Beat(float since, float amount = 0.16f)
        {
            float k = Mathf.Clamp01(since / 0.3f);
            return 1f + amount * (1f - k) * (1f - k);
        }

        static void SetScale(Transform t, float s)
        {
            if (!Mathf.Approximately(t.localScale.x, s)) t.localScale = new Vector3(s, s, 1f);
        }
    }
}
