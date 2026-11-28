using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// Where TikTok draws over the live's 1080x1920 picture (Docs/ModeLive.md 14.7 and 17.2), top-left origin, in picture
    /// pixels. Estimates, to measure on a real live: change them here and everything placed with them follows. Anything
    /// that must be read goes outside these rectangles (<see cref="IsSafe"/>).
    /// </summary>
    public static class LiveSafeZone
    {
        public const float Width = 1080f, Height = 1920f;

        /// <summary>The channel's name, the viewers and the close button.</summary>
        public static readonly Rect Header = new(0f, 0f, 1080f, 280f);
        /// <summary>The gift combo banners, on the left.</summary>
        public static readonly Rect GiftCombos = new(0f, 1000f, 540f, 200f);
        /// <summary>The chat: the left 70 % of the bottom.</summary>
        public static readonly Rect Comments = new(0f, 1150f, 756f, 600f);
        /// <summary>The input bar and the gift / share buttons.</summary>
        public static readonly Rect Input = new(0f, 1750f, 1080f, 170f);

        public static readonly Rect[] Covered = { Header, GiftCombos, Comments, Input };

        /// <summary>The set's monitor: the right third of the pit, right of the comments, above the input bar.</summary>
        public static readonly Rect PitMonitor = new(758f, 1414f, 314f, 332f);

        public static bool IsSafe(Rect r)
        {
            foreach (var c in Covered)
                if (c.Overlaps(r))
                    return false;
            return true;
        }
    }

    /// <summary>
    /// A monitor of the TV set (owner, 27/11: "un écran intégré au décor qui affiche les infos de la partie, bien intégré,
    /// dans les zones safe, un maximum d'infos utiles", Docs/ModeLive.md 17.2). A 3D frame on a stand in the pit, facing
    /// the camera, and a world-space canvas whose units are the picture's pixels: what is drawn on it is as sharp as the
    /// HUD, but it belongs to the set (no floating card). It shows, by priority:
    ///   1. a MOMENT for a few seconds: a big gift (thank you + effect), a VIP arrival, the audimat full;
    ///   2. during a fight, the K.O. who must write to get back up (their names in their colors, "DEBOUT 3 s" once they did);
    ///   3. otherwise: how to join (ÉCRIS DANS LE CHAT), how many play and wait.
    /// Another monitor elsewhere in the set: <see cref="Build"/> with another rectangle of <see cref="LiveSafeZone"/>.
    /// </summary>
    public class LiveScreen : MonoBehaviour
    {
        /// <summary>The pit's monitor (null outside the live).</summary>
        public static LiveScreen Pit { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Pit = null;

        // ---------- Look ----------

        static readonly Color ScreenBg = new(0.025f, 0.035f, 0.06f, 1f);
        static readonly Color Dark = new(0.06f, 0.045f, 0.02f, 1f);
        static readonly Color Gold = new(0.965f, 0.77f, 0.27f, 1f);
        static readonly Color Mint = new(0.31f, 0.86f, 0.56f, 1f);
        static readonly Color Red = new(1f, 0.29f, 0.24f, 1f);
        static readonly Color Cyan = new(0.235f, 0.8f, 0.87f, 1f);
        static readonly Color Ink = new(0.9f, 0.915f, 0.925f, 1f);
        static readonly Color Caption = new(0.56f, 0.6f, 0.66f, 1f);

        /// <summary>
        /// Readable on a phone (owner, 27/11: "illisible" at phone size): every line at least 40 picture pixels (the
        /// stream is 1080 wide), one short piece of information per line, names cut to <see cref="NameMax"/> characters.
        /// </summary>
        const float HeaderHeight = 62f, Pad = 12f, RowHeight = 58f;
        const int KoRows = 4, NameMax = 10, MinText = 38;
        /// <summary>Height of the monitor's center above the pit floor (meters): in front of the pit's props.</summary>
        const float CenterHeight = 1.45f;

        Camera cam;
        Rect picture;
        RectTransform canvas;
        Transform bezel, stand;
        Vector3 placedPos;
        Quaternion placedRot;
        float placedFov, placedAspect;

        Image headerBar, scan;
        Text header;
        GameObject koPage, momentPage, idlePage;
        readonly Text[] koNames = new Text[KoRows];
        Text momentName, momentLine1, momentLine2;
        Text idleBig, idleSmall, idleCount;

        class Shown
        {
            public string header, name, line1, line2;
            public Color color, nameColor;
            public float seconds;
        }

        readonly List<Shown> moments = new(6);
        Shown current;
        float currentUntil;
        int shownKey = int.MinValue;
        readonly List<Candidate> downScratch = new(24);

        // ---------- Build ----------

        /// <summary>
        /// A monitor standing in the set, placed so that it covers <paramref name="pictureRect"/> of the 1080x1920
        /// picture (top-left origin; keep it inside <see cref="LiveSafeZone"/>). <paramref name="frame"/> = the set's
        /// dark lit material for the frame and the stand (null: a plain dark one).
        /// </summary>
        public static LiveScreen Build(Transform parent, Camera camera, Rect pictureRect, Material frame, bool pit = true)
        {
            var go = new GameObject("Set Monitor");
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<LiveScreen>();
            s.cam = camera;
            s.picture = pictureRect;
            s.BuildBody(frame);
            s.BuildPicture();
            s.Place();
            if (pit) Pit = s;
            return s;
        }

        void OnDestroy()
        {
            if (Pit == this) Pit = null;
        }

        void BuildBody(Material frame)
        {
            bezel = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            bezel.name = "Bezel";
            bezel.SetParent(transform, false);
            Destroy(bezel.GetComponent<Collider>());
            stand = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            stand.name = "Stand";
            stand.SetParent(transform, false);
            Destroy(stand.GetComponent<Collider>());
            if (frame)
            {
                bezel.GetComponent<Renderer>().sharedMaterial = frame;
                stand.GetComponent<Renderer>().sharedMaterial = frame;
            }
            else
            {
                bezel.GetComponent<Renderer>().material.color = new Color(0.06f, 0.065f, 0.075f);
                stand.GetComponent<Renderer>().material.color = new Color(0.06f, 0.065f, 0.075f);
            }
        }

        void BuildPicture()
        {
            var go = new GameObject("Picture", typeof(Canvas));
            go.transform.SetParent(transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            canvas = (RectTransform)go.transform;
            canvas.sizeDelta = picture.size;
            float w = picture.width, h = picture.height;

            UIKit.Image(Stretched("Bg", canvas), ScreenBg).raycastTarget = false;
            // A soft glow from the bottom: a lit panel, not a poster.
            UIKit.Image(Stretched("Glow", canvas), new Color(1f, 1f, 1f, 0.05f), UIKit.FadeUpSprite).raycastTarget = false;

            // The header: a band of the page's color, the words in dark ink (white on red).
            var bar = UIKit.Rect("Header", canvas);
            UIKit.Place(bar, UIKit.Top, Vector2.zero, new Vector2(w, HeaderHeight));
            headerBar = UIKit.Image(bar, Gold);
            headerBar.raycastTarget = false;
            header = Line(bar, 42, UIKit.Display, Dark, TextAnchor.MiddleCenter, 36);
            Stretch(header.rectTransform, Pad, 2f);

            float body = h - HeaderHeight, inner = w - Pad * 2f;

            // K.O.: one name per row, the newest first, in the viewer's color ("3 s" in mint once they wrote).
            koPage = UIKit.Rect("KO", canvas).gameObject;
            var ko = (RectTransform)koPage.transform;
            UIKit.Place(ko, UIKit.Bottom, Vector2.zero, new Vector2(w, body));
            for (int i = 0; i < KoRows; i++)
            {
                koNames[i] = Line(ko, 44, UIKit.Heading, Ink, TextAnchor.MiddleCenter, MinText);
                UIKit.Place(koNames[i].rectTransform, UIKit.Top, new Vector2(0f, -Pad - RowHeight * i), new Vector2(inner, RowHeight));
            }

            // A moment: the name big, the title in the page's color, one short line.
            momentPage = UIKit.Rect("Moment", canvas).gameObject;
            var mo = (RectTransform)momentPage.transform;
            UIKit.Place(mo, UIKit.Bottom, Vector2.zero, new Vector2(w, body));
            // The name: one line (a viewer, cut to 12) or two (a title such as "LE PUBLIC EN VEUT PLUS").
            momentName = Line(mo, 56, UIKit.Display, Ink, TextAnchor.MiddleCenter, MinText);
            UIKit.Place(momentName.rectTransform, UIKit.Top, new Vector2(0f, -Pad), new Vector2(inner, 104f));
            momentLine1 = Line(mo, 46, UIKit.Heading, Ink, TextAnchor.MiddleCenter, 36);
            UIKit.Place(momentLine1.rectTransform, UIKit.Top, new Vector2(0f, -Pad - 108f), new Vector2(inner, 56f));
            momentLine2 = Line(mo, 44, UIKit.Heading, Gold, TextAnchor.MiddleCenter, 36);
            UIKit.Place(momentLine2.rectTransform, UIKit.Top, new Vector2(0f, -Pad - 166f), new Vector2(inner, 56f));

            // Nothing going on: how to join, how many play.
            idlePage = UIKit.Rect("Idle", canvas).gameObject;
            var id = (RectTransform)idlePage.transform;
            UIKit.Place(id, UIKit.Bottom, Vector2.zero, new Vector2(w, body));
            idleBig = Line(id, 84, UIKit.Display, Gold, TextAnchor.MiddleCenter, 60);
            idleBig.text = "ÉCRIS";
            UIKit.Place(idleBig.rectTransform, UIKit.Top, new Vector2(0f, -Pad), new Vector2(inner, 100f));
            idleSmall = Line(id, 48, UIKit.Heading, Ink, TextAnchor.MiddleCenter, 40);
            idleSmall.text = LiveRound.JoinByWeapon ? "TON ARME" : "POUR JOUER"; // version 8: sign up by naming a weapon
            UIKit.Place(idleSmall.rectTransform, UIKit.Top, new Vector2(0f, -Pad - 104f), new Vector2(inner, 64f));
            idleCount = Line(id, 42, UIKit.Heading, Caption, TextAnchor.MiddleCenter, MinText);
            UIKit.Place(idleCount.rectTransform, UIKit.Top, new Vector2(0f, -Pad - 176f), new Vector2(inner, 60f));

            // Scanlines rolling slowly over everything (the back LED wall does the same). Clipped to the picture: the
            // band rolls in from below and out at the top, and was drawn past the frame (owner, 28/11: "un truc gris qui
            // dépasse et remonte").
            var scanClip = Stretched("Scan Clip", canvas);
            scanClip.gameObject.AddComponent<RectMask2D>();
            var scanRect = UIKit.Rect("Scan", scanClip);
            UIKit.Place(scanRect, UIKit.Center, Vector2.zero, new Vector2(w, h * 0.45f));
            scan = UIKit.Image(scanRect, new Color(1f, 1f, 1f, 0.035f), UIKit.FadeUpSprite);
            scan.raycastTarget = false;

            ShowPage(2);
        }

        static RectTransform Stretched(string name, RectTransform parent)
        {
            var r = UIKit.Rect(name, parent);
            UIKit.Stretch(r);
            return r;
        }

        static void Stretch(RectTransform r, float x, float y)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(x, y);
            r.offsetMax = new Vector2(-x, -y);
        }

        /// <summary>A line that shrinks to fit (names up to 24 characters) and never wraps out of its box.</summary>
        static Text Line(Transform parent, int size, Font font, Color color, TextAnchor anchor, int min)
        {
            var t = UIKit.Label(parent, "", size, color, anchor, FontStyle.Normal);
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = size;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.supportRichText = false; // viewers' names, as typed
            var shadow = t.GetComponent<Shadow>();
            if (shadow) shadow.enabled = false;
            return t;
        }

        // ---------- Placement: the picture rectangle, seen by the live's camera ----------

        void LateUpdate()
        {
            if (!cam) cam = CameraFollow.Instance ? CameraFollow.Instance.GetComponent<Camera>() : Camera.main;
            if (!cam) return;
            var t = cam.transform;
            if (t.position != placedPos || t.rotation != placedRot || !Mathf.Approximately(cam.fieldOfView, placedFov)
                || !Mathf.Approximately(cam.aspect, placedAspect))
                Place();
        }

        /// <summary>
        /// Puts the monitor where the camera sees <see cref="picture"/>: on the ray through the rectangle's center, at
        /// <see cref="CenterHeight"/> above the floor, facing the camera, sized so its picture covers the rectangle.
        /// The frame sits behind it, the stand goes down to the floor.
        /// </summary>
        void Place()
        {
            if (!cam) cam = CameraFollow.Instance ? CameraFollow.Instance.GetComponent<Camera>() : Camera.main;
            if (!cam || !canvas) return;
            var t = cam.transform;
            placedPos = t.position;
            placedRot = t.rotation;
            placedFov = cam.fieldOfView;
            placedAspect = cam.aspect;

            // The picture is 1080x1920 whatever the window: work in viewport units.
            Vector2 center = picture.center;
            var ray = cam.ViewportPointToRay(new Vector3(center.x / LiveSafeZone.Width, 1f - center.y / LiveSafeZone.Height, 0f));
            if (Mathf.Abs(ray.direction.y) < 0.01f) return;
            float along = (CenterHeight - ray.origin.y) / ray.direction.y;
            if (along <= 0.5f) along = 8f; // camera below the height (never in the live): somewhere in front
            Vector3 p = ray.origin + ray.direction * along;

            // World size of one picture pixel at that depth.
            float depth = Vector3.Dot(p - t.position, t.forward);
            float worldHeight = 2f * depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float perPixel = worldHeight / LiveSafeZone.Height;
            // The window may not be 9:16: the picture's width follows its aspect.
            float aspectFix = (LiveSafeZone.Width / LiveSafeZone.Height) / Mathf.Max(0.01f, cam.aspect);

            canvas.position = p;
            canvas.rotation = t.rotation;
            canvas.localScale = new Vector3(perPixel / aspectFix, perPixel, perPixel);
            float w = picture.width * perPixel / aspectFix, h = picture.height * perPixel;

            const float rim = 0.07f, thick = 0.09f;
            bezel.SetPositionAndRotation(p + t.forward * (thick * 0.5f + 0.005f), t.rotation);
            bezel.localScale = new Vector3(w + rim * 2f, h + rim * 2f, thick);

            // The stand: from under the frame's lower edge straight down to the floor, turned toward the camera.
            Vector3 low = p - t.up * (h * 0.5f + rim) + t.forward * thick;
            float height = Mathf.Max(0.05f, low.y);
            Vector3 flat = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            var yaw = flat.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flat) : Quaternion.identity;
            stand.SetPositionAndRotation(new Vector3(low.x, height * 0.5f, low.z), yaw);
            stand.localScale = new Vector3(Mathf.Min(0.35f, w * 0.25f), height, 0.12f);
        }

        // ---------- Moments ----------

        /// <summary>
        /// Shows a moment for <paramref name="seconds"/> (after the ones already waiting, 4 at most): a header in
        /// <paramref name="color"/>, the name big, a title in the color, a line of detail. True when the monitor took it.
        /// </summary>
        public bool Moment(string headerText, Color color, string name, Color nameColor, string line1, string line2, float seconds)
        {
            if (!isActiveAndEnabled) return false;
            if (moments.Count >= 4) moments.RemoveAt(0); // the oldest waiting one gives way: a burst of gifts stays current
            moments.Add(new Shown
            {
                header = headerText ?? "",
                color = Opaque(color),
                name = name ?? "",
                nameColor = Opaque(nameColor),
                line1 = line1 ?? "",
                line2 = line2 ?? "",
                seconds = Mathf.Clamp(seconds, 2.5f, 6f),
            });
            return true;
        }

        static Color Opaque(Color c)
        {
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (m > 1f) c = new Color(c.r / m, c.g / m, c.b / m);
            c.a = 1f;
            return c;
        }

        // ---------- Every frame ----------

        void Update()
        {
            float now = Time.unscaledTime;
            // From just under the picture to just over it (band 0.45 h tall), clipped by its RectMask2D.
            if (scan) scan.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Repeat(now * 40f, picture.height * 1.45f) - picture.height * 0.725f);

            // A moment, while it lasts (when several wait, each is a little shorter).
            if (current != null && now >= currentUntil) current = null;
            if (current == null && moments.Count > 0)
            {
                current = moments[0];
                moments.RemoveAt(0);
                currentUntil = now + current.seconds * (moments.Count >= 2 ? 0.7f : 1f);
                shownKey = int.MinValue;
            }
            if (current != null)
            {
                if (shownKey != -1)
                {
                    shownKey = -1;
                    ShowPage(1);
                    SetHeader(current.header, current.color);
                    // One short piece of information per line: a viewer's name (no space) is cut to 12, the lines to 16.
                    momentName.text = current.name.IndexOf(' ') < 0 ? Cut(current.name, 12) : TwoLines(current.name);
                    momentName.color = current.nameColor;
                    momentLine1.text = Shorten(current.line1, LineMax);
                    momentLine2.text = Shorten(current.line2, LineMax);
                    momentLine2.color = current.color;
                }
                return;
            }

            var round = LiveRound.Instance;
            if (round && round.Fighting && ShowDowned(round)) return;
            ShowIdle(round);
        }

        /// <summary>Seconds each page of K.O. names stays up when they don't all fit (owner: "+5 K.O. on sait pas qui").</summary>
        const float KoPageSeconds = 2.5f;

        /// <summary>
        /// The K.O. of the fight, EVERY one of them: 4 names a page, the pages turn every <see cref="KoPageSeconds"/>
        /// ("12 K.O. · 1/3"). Those who still have to write come first (newest first), those who wrote after ("3 s").
        /// False when nobody is down.
        /// </summary>
        bool ShowDowned(LiveRound round)
        {
            downScratch.Clear();
            foreach (var c in Candidate.All)
                if (c && c.Down && c.Viewer != null) downScratch.Add(c);
            if (downScratch.Count == 0) return false;
            downScratch.Sort((a, b) => a.ChatRevivePending != b.ChatRevivePending
                ? (a.ChatRevivePending ? 1 : -1)
                : b.DownSince.CompareTo(a.DownSince));

            int total = downScratch.Count;
            int pages = (total + KoRows - 1) / KoRows;
            int pageIndex = pages > 1 ? Mathf.FloorToInt(Time.unscaledTime / KoPageSeconds) % pages : 0;
            int first = pageIndex * KoRows, rows = Mathf.Min(KoRows, total - first);

            // Redraw only when something changed (page, names, comebacks, seconds).
            int key = total * 7919 + pageIndex * 104729;
            for (int i = 0; i < rows; i++)
            {
                var c = downScratch[first + i];
                key = key * 31 + c.GetHashCode();
                key = key * 31 + (c.ChatRevivePending ? 1 + Mathf.CeilToInt(c.ChatReviveIn) : 0);
            }
            key ^= 0x55AA;
            if (key == shownKey) return true;
            shownKey = key;

            ShowPage(0);
            // One short call: "K.O. ? ÉCRIS !"; with pages, which one ("12 K.O. · 1/3"). The strip at the top says the rest.
            string head = pages > 1 ? total + " K.O. · " + (pageIndex + 1) + "/" + pages
                : total == 1 ? "K.O. ? ÉCRIS !" : total + " K.O. · ÉCRIVEZ";
            SetHeader(head, Red);
            for (int i = 0; i < KoRows; i++)
            {
                bool on = i < rows;
                koNames[i].gameObject.SetActive(on);
                if (!on) continue;
                var c = downScratch[first + i];
                string name = Cut(ChatFilter.Name(c.Viewer.name), NameMax);
                if (c.ChatRevivePending)
                {
                    // They wrote: back in a few seconds, in the chat's mint.
                    koNames[i].text = name + "  " + Mathf.Max(1, Mathf.CeilToInt(c.ChatReviveIn)) + " s";
                    koNames[i].color = Mint;
                }
                else
                {
                    koNames[i].text = name;
                    koNames[i].color = Opaque(c.Viewer.color.a < 0.02f ? Ink : c.Viewer.color);
                }
            }
            return true;
        }

        /// <summary>"nael2k8_officiel" -> "nael2k8_o…": one line, never a word broken in two.</summary>
        /// <summary>
        /// A title for the name's two-line box: short = one line; longer = split at the space nearest the middle
        /// ("LE PUBLIC" / "EN VEUT PLUS"), each half cut to 14. Never a word broken in two.
        /// </summary>
        static string TwoLines(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= 12) return s ?? "";
            int mid = s.Length / 2, best = -1;
            for (int i = 0; i < s.Length; i++)
                if (s[i] == ' ' && (best < 0 || Mathf.Abs(i - mid) < Mathf.Abs(best - mid)))
                    best = i;
            if (best < 0) return Cut(s, 12);
            return Cut(s.Substring(0, best).Trim(), 14) + "\n" + Cut(s.Substring(best + 1).Trim(), 14);
        }

        /// <summary>Characters a 40 px line holds on the monitor (≈ 290 picture pixels wide).</summary>
        const int LineMax = 13;

        /// <summary>
        /// One monitor line: as is when it fits; else without its leading article ("LA STAR DU SOIR" -> "STAR DU SOIR");
        /// else cut after a whole word with "…" ("GUERRE DES A…" read as a mistake, 28/11); a single word too long is cut.
        /// </summary>
        static string Shorten(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s ?? "";
            foreach (var article in Articles)
                if (s.StartsWith(article, System.StringComparison.OrdinalIgnoreCase) && s.Length - article.Length <= max)
                    return s.Substring(article.Length);
            int space = s.LastIndexOf(' ', Mathf.Min(s.Length - 1, max - 1));
            if (space > 0) return s.Substring(0, space).TrimEnd(' ', '·', ',', ':') + "…";
            return Cut(s, max);
        }

        static readonly string[] Articles = { "LA ", "LE ", "LES ", "L'", "UN ", "UNE " };

        static string Cut(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= max ? s : s.Substring(0, max - 1) + "…";
        }

        void ShowIdle(LiveRound round)
        {
            int playing = Candidate.All.Count, waiting = round ? round.Waiting : 0, number = round ? round.Round : 0;
            // B5 (28/11): during COUPEZ "ÉCRIS TON ARME" is for the NEXT round: its number, not the one that just ended.
            if (round && round.Phase == LivePhase.Coupez && number > 0) number++;
            // Every number in full (the round used to be capped at 15 and "waiting * 16" could reach it): from round 16
            // the header stayed on "MANCHE 15" whenever nothing else redrew the monitor.
            // Exact, and negative so it never meets a K.O. page's key (positive) nor -1 / int.MinValue.
            int key = -2 - (Mathf.Clamp(playing, 0, 63) + 64 * (Mathf.Clamp(waiting, 0, 1023) + 1024 * Mathf.Clamp(number, 0, 16383)));
            if (key == shownKey) return;
            shownKey = key;
            ShowPage(2);
            SetHeader(number > 0 ? "MANCHE " + number : "EN DIRECT", Cyan);
            // "106 EN ATTENTE" no longer fits the line at its smallest size (it showed "106 EN"): a shorter wording from 100 on.
            idleCount.text = waiting > 0 ? (waiting < 100 ? waiting + " EN ATTENTE" : waiting + " ATTENDENT") : playing + " EN JEU";
        }

        void SetHeader(string text, Color color)
        {
            header.text = text;
            headerBar.color = color;
            float luma = 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;
            header.color = luma > 0.5f ? Dark : Color.white;
        }

        int page = -1;

        void ShowPage(int which)
        {
            if (page == which) return;
            page = which;
            koPage.SetActive(which == 0);
            momentPage.SetActive(which == 1);
            idlePage.SetActive(which == 2);
        }
    }
}
