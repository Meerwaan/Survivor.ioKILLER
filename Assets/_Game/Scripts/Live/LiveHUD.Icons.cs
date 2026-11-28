using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// The live's few pictograms (Unicode emoji don't render in the UI fonts, and IconPainter has no crown, heart or gift):
    /// drawn once in code the same way as IconPainter (a signed distance shape, a dark outline, a soft shadow), but with a
    /// pure white fill so the Image color tints them (gold crown, pink heart).
    /// </summary>
    public partial class LiveHUD
    {
        const int IconPixels = 96;

        static Sprite crownIcon, heartIcon, giftIcon, contractIcon, chatIcon, tapIcon, tieIcon, aimIcon;

        /// <summary>A speech bubble with three dots: "write in the chat".</summary>
        static Sprite ChatIcon => chatIcon ? chatIcon : chatIcon = PaintIcon(ChatShape);
        /// <summary>A touch point with two ripples: "tap the screen".</summary>
        static Sprite TapIcon => tapIcon ? tapIcon : tapIcon = PaintIcon(TapShape);
        /// <summary>A necktie: the Patron (a CEO), the one the chat must beat.</summary>
        static Sprite TieIcon => tieIcon ? tieIcon : tieIcon = PaintIcon(TieShape);
        /// <summary>A crosshair: kills.</summary>
        static Sprite AimIcon => aimIcon ? aimIcon : aimIcon = PaintIcon(AimShape);

        static readonly Vector2[] ChatTail = { new(-0.52f, -0.28f), new(-0.08f, -0.28f), new(-0.66f, -0.86f) };
        static readonly Vector2[] TieKnot = { new(-0.2f, 0.78f), new(0.2f, 0.78f), new(0.12f, 0.46f), new(-0.12f, 0.46f) };
        static readonly Vector2[] TieBlade = { new(-0.12f, 0.4f), new(0.12f, 0.4f), new(0.3f, -0.52f), new(0f, -0.86f), new(-0.3f, -0.52f) };

        static float ChatShape(Vector2 p)
        {
            float body = SdBox(p, 0f, 0.14f, 0.62f, 0.34f) - 0.24f;
            float shape = Mathf.Min(body, SdPoly(p, ChatTail));
            float dots = Mathf.Min(SdCircle(p, -0.38f, 0.14f, 0.12f), Mathf.Min(SdCircle(p, 0f, 0.14f, 0.12f), SdCircle(p, 0.38f, 0.14f, 0.12f)));
            return Mathf.Max(shape, -dots);
        }

        /// <summary>A hand, index finger up, with two tap marks above the fingertip (the old dot + arcs read as "wifi").</summary>
        static float TapShape(Vector2 p)
        {
            var tip = new Vector2(-0.14f, 0.42f);
            float finger = SdSeg(p, new Vector2(-0.14f, -0.25f), tip, 0.13f);
            float palm = SdBox(p, 0.1f, -0.52f, 0.22f, 0.18f) - 0.13f;
            float knuckles = Mathf.Min(SdCircle(p, 0.1f, -0.24f, 0.13f), SdCircle(p, 0.32f, -0.28f, 0.12f));
            float thumb = SdSeg(p, new Vector2(-0.2f, -0.55f), new Vector2(-0.42f, -0.32f), 0.1f);
            float hand = Mathf.Min(Mathf.Min(finger, palm), Mathf.Min(knuckles, thumb));
            // tap marks: two short arcs in a cone above the fingertip
            var d = p - tip;
            float cone = Mathf.Abs(d.x) - d.y * 0.9f;
            float r = d.magnitude;
            float mark1 = Mathf.Max(Mathf.Abs(r - 0.27f) - 0.05f, cone);
            float mark2 = Mathf.Max(Mathf.Abs(r - 0.45f) - 0.045f, cone);
            return Mathf.Min(hand, Mathf.Min(mark1, mark2));
        }

        /// <summary>Distance to a capsule (segment a-b, radius r).</summary>
        static float SdSeg(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var pa = p - a;
            var ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        static float TieShape(Vector2 p) => Mathf.Min(SdPoly(p, TieKnot), SdPoly(p, TieBlade));

        static float AimShape(Vector2 p)
        {
            float ring = Mathf.Abs(p.magnitude - 0.56f) - 0.09f;
            float h = SdBox(p, 0f, 0f, 0.92f, 0.06f), v = SdBox(p, 0f, 0f, 0.06f, 0.92f);
            float gap = SdCircle(p, 0f, 0f, 0.26f);
            float cross = Mathf.Max(Mathf.Min(h, v), -gap);
            return Mathf.Min(Mathf.Min(ring, cross), SdCircle(p, 0f, 0f, 0.1f));
        }

        /// <summary>The crown: the round's best killer wears it next round.</summary>
        static Sprite CrownIcon => crownIcon ? crownIcon : crownIcon = PaintIcon(CrownShape);
        /// <summary>The audimat and the tap boost (the likes).</summary>
        static Sprite HeartIcon => heartIcon ? heartIcon : heartIcon = PaintIcon(HeartShape);
        static Sprite GiftIcon => giftIcon ? giftIcon : giftIcon = PaintIcon(GiftShape);
        /// <summary>"Sous contrat": two rings, like the double gold ring at the candidate's feet (Docs/ModeLive.md 14.6).</summary>
        static Sprite ContractIcon => contractIcon ? contractIcon : contractIcon = PaintIcon(ContractShape);

        delegate float IconShape(Vector2 p);

        static Sprite PaintIcon(IconShape f)
        {
            var tex = new Texture2D(IconPixels, IconPixels, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Live Icon" };
            var px = new Color32[IconPixels * IconPixels];
            float pix = 2f / IconPixels;
            const float outline = 0.07f;
            var shadowOffset = new Vector2(0.03f, -0.06f);
            var edge = new Color(0.06f, 0.06f, 0.07f, 1f);
            for (int y = 0; y < IconPixels; y++)
            for (int x = 0; x < IconPixels; x++)
            {
                var p = new Vector2((x + 0.5f) / IconPixels * 2f - 1f, (y + 0.5f) / IconPixels * 2f - 1f);
                float d = f(p);
                float fill = Mathf.Clamp01(0.5f - d / pix);
                float rim = Mathf.Clamp01(0.5f - (d - outline) / pix);
                float shadow = Mathf.Clamp01(0.5f - (f(p - shadowOffset) - outline) / (pix * 3f)) * 0.45f;
                Color c = new(0f, 0f, 0f, shadow);
                c = Over(c, edge, rim);
                c = Over(c, Color.white, fill);
                px[y * IconPixels + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, IconPixels, IconPixels), new Vector2(0.5f, 0.5f), 100f);
        }

        static Color Over(Color under, Color top, float a)
        {
            float outA = a + under.a * (1f - a);
            if (outA <= 0.0001f) return new Color(0f, 0f, 0f, 0f);
            Color c = (top * a + under * under.a * (1f - a)) / outA;
            c.a = outA;
            return c;
        }

        // ---------- Shapes (-1..1, negative inside) ----------

        static readonly Vector2[] CrownPoints =
        {
            new(-0.82f, -0.4f), new(0.82f, -0.4f), new(0.9f, 0.42f), new(0.45f, 0.02f), new(0f, 0.6f), new(-0.45f, 0.02f), new(-0.9f, 0.42f),
        };

        static readonly Vector2[] HeartTip = { new(-0.66f, 0.12f), new(0.66f, 0.12f), new(0f, -0.75f) };

        static float CrownShape(Vector2 p)
        {
            float body = SdPoly(p, CrownPoints);
            float band = SdBox(p, 0f, -0.56f, 0.84f, 0.12f);
            float gems = Mathf.Min(SdCircle(p, -0.9f, 0.5f, 0.13f), Mathf.Min(SdCircle(p, 0f, 0.7f, 0.14f), SdCircle(p, 0.9f, 0.5f, 0.13f)));
            // A thin slit between the band and the points (the outline draws it dark).
            float slit = SdBox(p, 0f, -0.4f, 0.95f, 0.025f);
            return Mathf.Max(Mathf.Min(Mathf.Min(body, band), gems), -slit);
        }

        static float HeartShape(Vector2 p)
        {
            var q = p - new Vector2(0f, -0.02f);
            float a = SdCircle(q, -0.3f, 0.22f, 0.38f), b = SdCircle(q, 0.3f, 0.22f, 0.38f);
            return Mathf.Min(Mathf.Min(a, b), SdPoly(q, HeartTip));
        }

        static float GiftShape(Vector2 p)
        {
            float box = SdBox(p, 0f, -0.32f, 0.66f, 0.42f);
            float lid = SdBox(p, 0f, 0.2f, 0.78f, 0.14f);
            float bows = Mathf.Min(Mathf.Abs(SdCircle(p, -0.24f, 0.52f, 0.17f)) - 0.07f, Mathf.Abs(SdCircle(p, 0.24f, 0.52f, 0.17f)) - 0.07f);
            float shape = Mathf.Min(Mathf.Min(box, lid), bows);
            // The ribbon: a gap down the middle and one between the lid and the box (drawn dark by the outline).
            float ribbon = Mathf.Min(SdBox(p, 0f, -0.1f, 0.05f, 0.7f), SdBox(p, 0f, 0.04f, 0.9f, 0.025f));
            return Mathf.Max(shape, -ribbon);
        }

        static float ContractShape(Vector2 p)
        {
            float r = p.magnitude;
            float outer = Mathf.Abs(r - 0.7f) - 0.11f, inner = Mathf.Abs(r - 0.36f) - 0.1f;
            return Mathf.Min(outer, inner);
        }

        static float SdCircle(Vector2 p, float cx, float cy, float r) => (p - new Vector2(cx, cy)).magnitude - r;

        static float SdBox(Vector2 p, float cx, float cy, float hx, float hy)
        {
            float dx = Mathf.Abs(p.x - cx) - hx, dy = Mathf.Abs(p.y - cy) - hy;
            return new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude + Mathf.Min(Mathf.Max(dx, dy), 0f);
        }

        /// <summary>Any simple polygon, points in order (Inigo Quilez's sdPolygon, as in IconPainter).</summary>
        static float SdPoly(Vector2 p, Vector2[] v)
        {
            float d = Vector2.Dot(p - v[0], p - v[0]);
            float s = 1f;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                var e = v[j] - v[i];
                var w = p - v[i];
                var b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, Vector2.Dot(b, b));
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        }
    }
}
