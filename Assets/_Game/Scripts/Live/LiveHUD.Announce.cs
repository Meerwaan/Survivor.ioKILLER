using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// "Revenir se voit" (Docs/ModeLive.md 7): a regular's arrival is announced ("lea_92, FAVORI DU PUBLIC, est dans la
    /// salle"), a new rank too ("lea_92 devient HABITUÉ !"). They borrow the ticker strip for 3 s, at most one every 3 s
    /// (the extras are dropped: a burst of arrivals must not flood the screen); a Légende du show gets the alert overlay.
    /// Plus the operator's connection chip in the top-left corner, under TikTok's own bar (phones don't see it there):
    /// "TikTok connecté" for 6 s, "Twitch déconnecté, reconnexion…" in red for as long as it lasts.
    /// </summary>
    public partial class LiveHUD
    {
        const float ArrivalLineTime = 3f, ConnectedShowTime = 6f;

        /// <summary>Fallback rank names (LiveProfiles.RankName gives the real ones).</summary>
        static readonly string[] RankNames = { "", "HABITUÉ", "FAVORI DU PUBLIC", "VÉTÉRAN", "LÉGENDE DU SHOW" };
        static readonly Color[] RankColors = { UIKit.Ink, UIKit.Hex(0xC9CED3), UIKit.Accent, UIKit.Hex(0xB08CFF), UIKit.Gold };

        readonly HashSet<string> announcedArrivals = new();
        float nextArrivalLine;

        /// <summary>
        /// A viewer opens the live (before any comment): Favori du public and above, or anyone under contract, is announced
        /// once per live. <see cref="LiveProfiles.Peek"/>: an unknown viewer is not created just by passing by.
        /// </summary>
        void OnArrived(LiveViewer v)
        {
            if (v == null || string.IsNullOrEmpty(v.id) || announcedArrivals.Contains(v.id)) return;
            var profile = LiveProfiles.Peek(v);
            int rank = profile != null ? Mathf.Clamp(LiveProfiles.RankIndex(profile), 0, 4) : 0;
            bool contract = LiveProfiles.UnderContract(v);
            if (rank < 2 && !contract) return;
            announcedArrivals.Add(v.id);
            string what = rank >= 2 ? RankTitle(rank) : "SOUS CONTRAT";
            string name = SafeName(v);
            if (rank >= 4)
            {
                // The set's monitor welcomes the regulars (17.2), the strip says it too; the card is the fallback.
                if (MonitorMoment("ARRIVÉE", RankColors[rank], v, name, "", what, 4f))
                {
                    ArrivalLine($"{name}, {what}, est dans la salle", RankColors[rank], v);
                    return;
                }
                EnqueueBig(new BigItem { line1 = name, line2 = what, line3 = "est dans la salle", color = RankColors[rank], seconds = 3f, who = name }, false);
                return;
            }
            ArrivalLine($"{name}, {what}, est dans la salle", rank >= 2 ? RankColors[rank] : UIKit.Gold, v);
        }

        void OnRankedUp(LiveViewer v, int rank)
        {
            if (v == null || rank < 1) return;
            rank = Mathf.Clamp(rank, 1, 4);
            string what = RankTitle(rank);
            string name = SafeName(v);
            if (rank >= 4)
            {
                if (MonitorMoment("BRAVO !", RankColors[rank], v, name, "DEVIENT", what, 4f))
                {
                    ArrivalLine($"{name} devient {what} !", RankColors[rank], v);
                    return;
                }
                EnqueueBig(new BigItem { line1 = name, line2 = "DEVIENT " + what + " !", line3 = "", color = RankColors[rank], seconds = 3f, who = name }, false);
                return;
            }
            ArrivalLine($"{name} devient {what} !", RankColors[rank], v);
        }

        /// <summary>One arrival or rank line every 3 s at most: the extras are dropped.</summary>
        void ArrivalLine(string text, Color color, LiveViewer v)
        {
            float now = Time.unscaledTime;
            if (now < nextArrivalLine) return;
            nextArrivalLine = now + ArrivalLineTime;
            BandLine(text, color, ArrivalLineTime, null, v, false, false);
        }

        static string RankTitle(int rank)
        {
            string name = LiveProfiles.RankName(rank);
            return string.IsNullOrEmpty(name) ? RankNames[Mathf.Clamp(rank, 0, 4)] : name.ToUpperInvariant();
        }

        // ---------- Connection chip ----------

        class Link
        {
            public string platform;
            public bool connected, visible;
            public float since;
        }

        readonly List<Link> links = new(3);
        RectTransform connRoot;
        Text connText;
        bool connDirty;
        float connNextCheck;

        void BuildConnection()
        {
            connRoot = UIKit.Rect("Connection", canvas);
            connRoot.anchorMin = connRoot.anchorMax = connRoot.pivot = UIKit.TopLeft;
            connRoot.anchoredPosition = new Vector2(14f, -12f);
            connRoot.sizeDelta = new Vector2(400f, 42f);
            Solid(connRoot, new Color(0.02f, 0.03f, 0.045f, 0.85f), 12f);
            connText = UIKit.Label(connRoot, "", 32, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Stretch(connText.rectTransform);
            connText.rectTransform.offsetMin = new Vector2(14f, 0f);
            connText.rectTransform.offsetMax = new Vector2(-14f, 0f);
            connText.horizontalOverflow = HorizontalWrapMode.Overflow;
            connText.verticalOverflow = VerticalWrapMode.Overflow;
            connRoot.gameObject.SetActive(false);
        }

        void OnConnection(string platform, bool connected, string message)
        {
            if (string.IsNullOrEmpty(platform)) platform = "?";
            Link link = null;
            foreach (var l in links)
                if (l.platform == platform) link = l;
            if (link == null)
            {
                link = new Link { platform = platform };
                links.Add(link);
            }
            link.connected = connected;
            link.since = Time.unscaledTime;
            connDirty = true;
        }

        void UpdateConnection(float now)
        {
            if (now >= connNextCheck)
            {
                connNextCheck = now + 0.5f;
                foreach (var l in links)
                    if (Visible(l, now) != l.visible) connDirty = true;
            }
            if (!connDirty) return;
            connDirty = false;

            sb.Clear();
            int lines = 0;
            foreach (var l in links)
            {
                l.visible = Visible(l, now);
                if (!l.visible) continue;
                if (lines++ > 0) sb.Append('\n');
                sb.Append("<color=#").Append(l.connected ? "5FD08A" : "FF5A4E").Append('>').Append(PlatformName(l.platform))
                    .Append(l.connected ? " connecté" : " déconnecté, reconnexion…").Append("</color>");
            }
            bool on = lines > 0;
            connRoot.gameObject.SetActive(on);
            if (!on) return;
            connText.text = sb.ToString();
            connRoot.sizeDelta = new Vector2(connText.preferredWidth + 30f, 6f + 38f * lines);
        }

        /// <summary>Connected: shown 6 s, then gone. Disconnected: shown until it comes back.</summary>
        static bool Visible(Link l, float now) => !l.connected || now - l.since < ConnectedShowTime;

        static string PlatformName(string platform)
        {
            switch (platform)
            {
                case "tiktok": return "TikTok";
                case "twitch": return "Twitch";
                case "sim": return "Simulateur";
                default: return platform;
            }
        }
    }
}
