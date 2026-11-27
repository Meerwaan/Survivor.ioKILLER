using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// The ticker: ONE slim strip right under TikTok's bar, in every phase, so a newcomer learns the game in a few
    /// seconds (Docs/ModeLive.md 1 and 14.2). It turns every 3 s: during the fight one gift tier per slot ("100+ PIÈCES
    /// · FRAPPE ORBITALE · laser + rage pour tous"), how to join, how to change weapon, what tapping and the audimat do,
    /// and the stakes of version 6 (writing brings a K.O. back and heals, without likes and messages the Patron wins);
    /// during the inscriptions the stakes, the comeback, the tap boost and the crown; during COUPEZ how to join.
    /// Short news borrow it for 2-4 s, one at a time, from a small queue: a gift ("lea_92 · Rose x12 · BOOST"), a follow,
    /// a share, a regular's arrival, the Patron's line when no fight HUD is up. The same gift again counts up in place.
    /// </summary>
    public partial class LiveHUD
    {
        const float StripSlot = 3.2f;
        const int BandQueueMax = 4;

        const string JoinLine = "ÉCRIS DANS LE CHAT POUR JOUER   ·   FAIS TOMBER LE PATRON";
        /// <summary>The likes boost (Candidate.LikeBoost): "the more you tap, the more your candidate shoots".</summary>
        const string TapLine = "TAPOTE L'ÉCRAN = TON PERSO TIRE PLUS VITE (JUSQU'À x2)";
        const string AudimatLine = "LES LIKES REMPLISSENT L'AUDIMAT   ·   PLEIN = TOUT LE CHAT SE RELÈVE";
        const string KillsLine = "PLUS TU TUES, PLUS TON ARME MONTE   ·   LE MEILLEUR PORTE LA COURONNE";
        // Version 6: the chat makes the win (Docs/ModeLive.md 17).
        const string ReviveLine = "K.O. ? ÉCRIS DANS LE CHAT   ·   TU TE RELÈVES";
        const string HealLine = "ÉCRIS PENDANT LE COMBAT   ·   TON PERSO SE SOIGNE";
        const string StakeLine = "SANS VOS LIKES ET VOS MESSAGES, LE PATRON GAGNE";

        static string weaponLine;
        /// <summary>"ÉCRIS revolver / pompe / machette / tesla POUR CHANGER D'ARME": the words a viewer can type.</summary>
        static string WeaponLine => weaponLine ??= "ÉCRIS  " + string.Join(" / ", Candidate.Families) + "  POUR CHANGER D'ARME";

        RectTransform stripRoot;
        Image stripBg;
        Text stripText;
        CanvasGroup stripGroup;
        readonly List<string> stripLines = new(16);
        readonly List<Color> stripColors = new(16);
        int stripKey = -1, stripIndex = -1;
        float stripSlotStart, stripSlotEnd;

        /// <summary>One piece of news waiting for the strip.</summary>
        class BandItem
        {
            public string key, text, what;
            public Color color;
            public float seconds;
            public LiveViewer viewer;
            /// <summary>The Patron's line: gold italic on the dark strip (else white on the color, darkened).</summary>
            public bool italic;
            /// <summary>A gift line (a like / follow line of the same viewer in the same frame gives way to it).</summary>
            public bool gift;
            public int frame, count, tier;
        }

        readonly List<BandItem> bandQueue = new(BandQueueMax + 1);
        readonly Stack<BandItem> bandPool = new();
        BandItem bandNow;
        float bandStart, bandUntil;
        bool bandDirty;

        // ---------- Build ----------

        /// <summary>The show's channel bug ("SURVIS" on a gold slant, a blinking red dot) at the left of the ticker.</summary>
        Image liveDot;

        void BuildStrip()
        {
            stripRoot = UIKit.Rect("Strip", canvas);
            Box(stripRoot, 0f, HudTop, 1080f, StripHeight);
            stripBg = UIKit.Image(stripRoot, StripColor);
            stripBg.raycastTarget = false;
            var rule = Child(stripRoot, "Rule", 0f, StripHeight - 2f, 1080f, 2f);
            UIKit.Image(rule, WithAlpha(BrandGold, 0.5f)).raycastTarget = false;

            var bug = Child(stripRoot, "Bug", 10f, 5f, 176f, StripHeight - 10f);
            SlantPlate(bug, BrandGold);
            var logo = Txt(bug, "SURVIS", UIKit.Display, 30, GoldInk, TextAnchor.MiddleCenter, true, false);
            UIKit.Stretch(logo.rectTransform);
            AddShine(bug, 6f, 1.5f, 0.45f);
            var dot = Child(stripRoot, "Live", 194f, StripHeight * 0.5f - 8f, 16f, 16f);
            liveDot = UIKit.Image(dot, Danger, UIKit.Circle);
            liveDot.raycastTarget = false;

            stripText = UIKit.Label(stripRoot, "", 40, BrandGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            var r = stripText.rectTransform;
            UIKit.Stretch(r);
            r.offsetMin = new Vector2(222f, 0f);
            r.offsetMax = new Vector2(-18f, 0f);
            stripText.font = UIKit.Heading;
            stripText.fontSize = 36;
            stripText.supportRichText = false; // viewer names go through it
            BestFit(stripText, 24, 36);
            stripGroup = stripText.gameObject.AddComponent<CanvasGroup>();
        }

        // ---------- News ----------

        /// <summary>
        /// Queues a line for the strip. A line with the same <paramref name="key"/> as one waiting or showing replaces its
        /// text instead (a new Patron line, the same gift again). When the queue is full the oldest waiting line goes.
        /// </summary>
        BandItem BandLine(string text, Color color, float seconds, string key, LiveViewer viewer, bool italic, bool front)
        {
            var same = key != null ? FindBand(key) : null;
            if (same != null)
            {
                same.text = text;
                same.color = color;
                same.frame = Time.frameCount;
                RefreshBand(same);
                return same;
            }
            var item = bandPool.Count > 0 ? bandPool.Pop() : new BandItem();
            item.key = key;
            item.text = text;
            item.what = null;
            item.color = color;
            item.seconds = seconds;
            item.viewer = viewer;
            item.italic = italic;
            item.gift = false;
            item.frame = Time.frameCount;
            item.count = 1;
            item.tier = -1;
            if (front) bandQueue.Insert(0, item);
            else bandQueue.Add(item);
            if (bandQueue.Count > BandQueueMax)
            {
                int drop = front ? bandQueue.Count - 1 : 0;
                bandPool.Push(bandQueue[drop]);
                bandQueue.RemoveAt(drop);
            }
            return item;
        }

        BandItem FindBand(string key)
        {
            if (bandNow != null && bandNow.key == key) return bandNow;
            foreach (var b in bandQueue)
                if (b.key == key) return b;
            return null;
        }

        /// <summary>A line changed: redrawn if it is on screen (and held a little longer), else it waits with its new text.</summary>
        void RefreshBand(BandItem item)
        {
            if (item != bandNow) return;
            bandDirty = true;
            bandUntil = Mathf.Max(bandUntil, Time.unscaledTime + 1.5f);
        }

        /// <summary>A gift line replaces the like / follow line the gifts system raised for the same viewer this frame.</summary>
        void DropSameFrameAlerts(LiveViewer viewer)
        {
            for (int i = bandQueue.Count - 1; i >= 0; i--)
            {
                var b = bandQueue[i];
                if (b.gift || b.italic || b.viewer != viewer || b.frame != Time.frameCount) continue;
                bandPool.Push(b);
                bandQueue.RemoveAt(i);
            }
        }

        bool GiftLineThisFrame(LiveViewer viewer)
        {
            if (viewer == null) return false;
            if (bandNow != null && bandNow.gift && bandNow.viewer == viewer && bandNow.frame == Time.frameCount) return true;
            foreach (var b in bandQueue)
                if (b.gift && b.viewer == viewer && b.frame == Time.frameCount) return true;
            return false;
        }

        // ---------- Every frame ----------

        void UpdateStrip(LiveRound round, float now)
        {
            if (liveDot)
            {
                var dc = liveDot.color;
                dc.a = Mathf.Repeat(now, 1.2f) < 0.85f ? 1f : 0.2f;
                liveDot.color = dc;
            }
            if (bandNow != null && now >= bandUntil)
            {
                bandPool.Push(bandNow);
                bandNow = null;
                stripBg.color = StripColor;
                stripText.fontStyle = FontStyle.Normal;
                stripSlotEnd = 0f; // the rotation picks up again
            }
            if (bandNow == null && bandQueue.Count > 0)
            {
                bandNow = bandQueue[0];
                bandQueue.RemoveAt(0);
                bandStart = now;
                // A burst of news: each one a bit shorter, so the queue keeps up with the live.
                bandUntil = now + bandNow.seconds * (bandQueue.Count >= 2 ? 0.7f : 1f);
                bandDirty = true;
            }
            if (bandNow != null)
            {
                if (bandDirty)
                {
                    bandDirty = false;
                    stripText.text = bandNow.text;
                    stripText.fontStyle = bandNow.italic ? FontStyle.Italic : FontStyle.Normal;
                    stripText.color = bandNow.italic ? bandNow.color : UIKit.Ink;
                    stripBg.color = bandNow.italic ? StripColor : Darken(bandNow.color, 0.42f, 0.94f);
                }
                stripGroup.alpha = Mathf.Clamp01((now - bandStart) / 0.15f) * Mathf.Clamp01((bandUntil - now) / 0.25f);
                return;
            }

            int mode = round.Phase == LivePhase.Inscriptions ? 0 : round.Fighting ? 1 : 2;
            bool gifts = LiveGifts.Instance;
            int key = mode * 1000 + LiveGifts.Tiers.Count * 2 + (gifts ? 1 : 0);
            if (key != stripKey)
            {
                stripKey = key;
                BuildStripLines(mode, gifts);
                stripIndex = -1;
                stripSlotEnd = 0f;
            }
            if (stripLines.Count == 0) return;
            if (now >= stripSlotEnd)
            {
                stripIndex = (stripIndex + 1) % stripLines.Count;
                stripSlotStart = now;
                stripSlotEnd = now + StripSlot;
                if (!ReferenceEquals(stripText.text, stripLines[stripIndex])) stripText.text = stripLines[stripIndex];
                stripText.color = stripColors[stripIndex];
            }
            // A short dip between two lines, so the change is seen as a change.
            stripGroup.alpha = stripLines.Count < 2 ? 1f : Mathf.Clamp01((now - stripSlotStart) / 0.2f) * Mathf.Clamp01((stripSlotEnd - now) / 0.2f);
        }

        /// <summary>
        /// Inscriptions: the tap boost and the crown (the menu shows the rest). COUPEZ: how to join.
        /// Fight: one tier per slot, the join line every fourth slot, the weapon, the tap boost and the audimat between.
        /// </summary>
        void BuildStripLines(int mode, bool gifts)
        {
            stripLines.Clear();
            stripColors.Clear();
            if (mode == 2)
            {
                AddStrip(JoinLine, UIKit.Gold);
                return;
            }
            if (mode == 0)
            {
                AddStrip(StakeLine, LikeColor);
                AddStrip(ReviveLine, Mint);
                string top = TopOfLiveLine();
                if (top != null) AddStrip(top, UIKit.Gold);
                AddStrip(TapLine, LikeColor);
                AddStrip(KillsLine, UIKit.Gold);
                return;
            }
            AddStrip(JoinLine, UIKit.Gold);
            AddStrip(ReviveLine, Mint);
            var tiers = LiveGifts.Tiers;
            int since = 1;
            for (int i = 0; i < tiers.Count; i++)
            {
                var t = tiers[i];
                if (t == null) continue;
                AddRotating(TierLine(t), TierColor(i), ref since);
                if (i == 0)
                {
                    AddRotating(TapLine, LikeColor, ref since);
                    AddRotating(StakeLine, LikeColor, ref since);
                }
                if (i == 1)
                {
                    AddRotating(HealLine, Mint, ref since);
                    AddRotating(WeaponLine, WeaponColor, ref since);
                }
                if (i == 2) AddRotating(ReviveLine, Mint, ref since);
                if (i == 3 && gifts) AddRotating(AudimatLine, LikeColor, ref since);
            }
            if (tiers.Count < 1) AddRotating(TapLine, LikeColor, ref since);
            if (tiers.Count < 2) AddRotating(WeaponLine, WeaponColor, ref since);
            if (tiers.Count < 4 && gifts) AddRotating(AudimatLine, LikeColor, ref since);
        }

        void AddRotating(string line, Color color, ref int since)
        {
            if (since == 3)
            {
                AddStrip(JoinLine, UIKit.Gold);
                since = 0;
            }
            AddStrip(line, color);
            since++;
        }

        void AddStrip(string line, Color color)
        {
            stripLines.Add(line);
            stripColors.Add(color);
        }

        /// <summary>
        /// "TOP DU LIVE : lina_ 239 · chloe.off 150 · theo_fr 107": the live's best killers (Docs/ModeLive.md 14.4),
        /// built when the inscriptions start (the kills don't move until the show). Null while nobody has a kill.
        /// </summary>
        string TopOfLiveLine()
        {
            Candidate a = null, b = null, c = null;
            foreach (var x in Candidate.All)
            {
                if (!x || x.Viewer == null || x.LiveKills <= 0) continue;
                if (!a || x.LiveKills > a.LiveKills)
                {
                    c = b;
                    b = a;
                    a = x;
                }
                else if (!b || x.LiveKills > b.LiveKills)
                {
                    c = b;
                    b = x;
                }
                else if (!c || x.LiveKills > c.LiveKills) c = x;
            }
            if (!a) return null;
            sb.Clear();
            sb.Append("TOP DU LIVE :   ");
            AppendTop(a, false);
            if (b) AppendTop(b, true);
            if (c) AppendTop(c, true);
            return sb.ToString();
        }

        void AppendTop(Candidate x, bool separator)
        {
            if (separator) sb.Append("   ·   ");
            sb.Append(Short(SafeName(x.Viewer), 12)).Append(' ').Append(x.LiveKills);
        }

        /// <summary>"100+ PIÈCES · FRAPPE ORBITALE · laser + rage pour tous".</summary>
        static string TierLine(LiveGifts.Tier t)
        {
            string head = t.minCoins + "+ PIÈCES   ·   " + (t.title ?? "");
            return string.IsNullOrEmpty(t.legend) ? head : head + "   ·   " + t.legend;
        }

        /// <summary>Fallbacks when a tier has no color yet (the gifts system sets them).</summary>
        static readonly Color[] FallbackTierColors = { UIKit.Ink, UIKit.Safe, UIKit.Hex(0x6EC6FF), UIKit.Hex(0xD59CFF), UIKit.Gold };

        /// <summary>A tier's color for the interface (the same in the menu, the strip and the big alerts).</summary>
        static Color TierColor(int tier)
        {
            var tiers = LiveGifts.Tiers;
            if (tier >= 0 && tier < tiers.Count && tiers[tier] != null && !Unset(tiers[tier].color)) return UiColor(tiers[tier].color);
            if (tier < 0) return UIKit.Ink;
            return FallbackTierColors[Mathf.Min(tier, FallbackTierColors.Length - 1)];
        }
    }
}
