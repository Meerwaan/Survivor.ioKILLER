using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// The text burned into the promo clips (Docs/Promo.md): one big line at a time in the band TikTok's feed leaves
    /// free (under its top tabs, left of its buttons, above its description), and the end card with the rendezvous.
    /// Its own overlay canvas, above every live canvas, so the recorder (ScreenCapture) gets it with the rest.
    /// </summary>
    public class PromoCaptions : MonoBehaviour
    {
        // TikTok feed safe zone on a 1080x1920 picture: top tabs ~0-220, buttons on the right ~x 940+, description
        // and music from y ~1500 down. The line sits at y 300-560, x 60-930.
        const float LineTop = 300f, Left = 60f, Right = 150f;

        static readonly Color Gold = UIKit.Hex(0xF6C445);
        static readonly Color Mint = UIKit.Hex(0x4FDB8F);
        static readonly Color Plate = new(0.03f, 0.04f, 0.06f, 0.97f); // linear color space: 0.9 still lets ~30 % of the HUD show

        RectTransform root, line, endCard, demo;
        Text lineText, endBig, endHandle, endSlogan, demoText;
        Image linePlate;
        float lineSince = -1f, endSince = -1f;

        public static PromoCaptions Create(Transform parent)
        {
            var go = new GameObject("Promo Captions");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<PromoCaptions>();
            c.Build();
            return c;
        }

        void Build()
        {
            root = UIKit.Canvas("Promo Captions Canvas", transform, 900);
            Destroy(root.GetComponent<GraphicRaycaster>());

            // The line: dark plate, gold edge on the left, big white text.
            line = UIKit.Rect("Line", root);
            line.anchorMin = line.anchorMax = line.pivot = new Vector2(0f, 1f);
            line.anchoredPosition = new Vector2(Left, -LineTop);
            line.sizeDelta = new Vector2(1080f - Left - Right, 200f);
            linePlate = UIKit.Image(line, Plate);
            linePlate.sprite = null; // plain opaque quad (UIKit's square sprite came out see-through over the live HUD)
            var edge = UIKit.Rect("Edge", line);
            edge.anchorMin = new Vector2(0f, 0f);
            edge.anchorMax = new Vector2(0f, 1f);
            edge.pivot = new Vector2(0f, 0.5f);
            edge.sizeDelta = new Vector2(12f, 0f);
            edge.anchoredPosition = Vector2.zero;
            UIKit.Image(edge, Gold);
            lineText = MakeText(line, 76, Color.white, TextAnchor.MiddleLeft);
            var lt = (RectTransform)lineText.transform;
            UIKit.Stretch(lt);
            lt.offsetMin = new Vector2(44f, 18f);
            lt.offsetMax = new Vector2(-28f, -18f);
            line.gameObject.SetActive(false);

            // The end card: the whole picture dimmed, three centred lines.
            endCard = UIKit.Rect("End", root);
            UIKit.Stretch(endCard);
            UIKit.Image(endCard, new Color(0.02f, 0.025f, 0.04f, 0.96f)).sprite = null;
            endBig = MakeText(endCard, 104, Gold, TextAnchor.MiddleCenter);
            Place(endBig, 640f, 260f);
            endHandle = MakeText(endCard, 84, Color.white, TextAnchor.MiddleCenter);
            Place(endHandle, 880f, 130f);
            endSlogan = MakeText(endCard, 54, Mint, TextAnchor.MiddleCenter);
            Place(endSlogan, 1040f, 180f);
            endCard.gameObject.SetActive(false);

            // The demo tag, small, top-left under TikTok's tabs.
            demo = UIKit.Rect("Demo", root);
            demo.anchorMin = demo.anchorMax = demo.pivot = new Vector2(0f, 1f);
            demo.anchoredPosition = new Vector2(Left, -236f);
            demo.sizeDelta = new Vector2(440f, 48f);
            UIKit.Image(demo, new Color(0f, 0f, 0f, 0.6f)).sprite = null;
            demoText = MakeText(demo, 30, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleCenter);
            UIKit.Stretch((RectTransform)demoText.transform, 4f);
            demo.gameObject.SetActive(false);
        }

        static Text MakeText(RectTransform parent, int size, Color color, TextAnchor align)
        {
            var r = UIKit.Rect("Text", parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = UIKit.Display;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.RoundToInt(size * 0.6f);
            t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            var o = r.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.9f);
            o.effectDistance = new Vector2(3f, -3f);
            return t;
        }

        static void Place(Text t, float y, float height)
        {
            var r = (RectTransform)t.transform;
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.offsetMin = new Vector2(70f, 0f);
            r.offsetMax = new Vector2(-70f, 0f);
            r.sizeDelta = new Vector2(-140f, height);
            r.anchoredPosition = new Vector2(0f, -y);
        }

        /// <summary>Shows one line (replaces the current one). Empty or null hides it.</summary>
        public void Line(string text, bool big = false)
        {
            if (string.IsNullOrWhiteSpace(text)) { line.gameObject.SetActive(false); return; }
            lineText.text = text.Trim();
            lineText.resizeTextMaxSize = lineText.fontSize = big ? 80 : 66;
            line.sizeDelta = new Vector2(line.sizeDelta.x, big ? 230f : 180f);
            line.gameObject.SetActive(true);
            lineSince = Time.unscaledTime;
        }

        public void End(string big, string handle, string slogan)
        {
            Line(null);
            endBig.text = big;
            endHandle.text = handle;
            endSlogan.text = slogan;
            endCard.gameObject.SetActive(true);
            endSince = Time.unscaledTime;
        }

        public void Demo(bool on, string text)
        {
            demoText.text = text;
            demo.gameObject.SetActive(on && !string.IsNullOrEmpty(text));
        }

        public void Clear()
        {
            line.gameObject.SetActive(false);
            endCard.gameObject.SetActive(false);
            demo.gameObject.SetActive(false);
        }

        void Update()
        {
            // A short pop when a line appears (scale 0.9 -> 1 in 0.15 s), nothing that blinks.
            if (line.gameObject.activeSelf) line.localScale = Vector3.one * Pop(lineSince);
            if (endCard.gameObject.activeSelf)
            {
                float s = Pop(endSince);
                endBig.transform.localScale = endHandle.transform.localScale = endSlogan.transform.localScale = Vector3.one * s;
            }
        }

        static float Pop(float since)
        {
            float k = Mathf.Clamp01((Time.unscaledTime - since) / 0.15f);
            return Mathf.Lerp(0.9f, 1f, 1f - (1f - k) * (1f - k));
        }
    }
}
