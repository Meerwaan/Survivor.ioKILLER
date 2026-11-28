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
    /// Version 7: the band still runs edge to edge (a ticker), its content sits on the 48 px grid; every line is one idea,
    /// short enough to stay big on a phone; it steps aside (and waits) while an alert card is up.
    /// </summary>
    public partial class LiveHUD
    {
        const float StripSlot = 3.2f;
        const int BandQueueMax = 4;

        /// <summary>Version 8: with the weapon rule on (survis_config.json inscriptionParArme), a viewer signs up by naming a weapon.</summary>
        static string JoinLine => LiveRound.JoinByWeapon ? "POUR JOUER, ÉCRIS TON ARME" : "ÉCRIS DANS LE CHAT POUR JOUER";
        /// <summary>The likes boost (Candidate.LikeBoost): "the more you tap, the more your candidate shoots".</summary>
        const string TapLine = "TAPOTE L'ÉCRAN : TON PERSO TIRE x2";
        const string AudimatLine = "AUDIMAT PLEIN = TOUT LE CHAT SE RELÈVE";
        const string KillsLine = "LE MEILLEUR TUEUR PORTE LA COURONNE";
        // Version 6: the chat makes the win (Docs/ModeLive.md 18).
        const string ReviveLine = "K.O. ? ÉCRIS : TU TE RELÈVES";
        const string HealLine = "ÉCRIS PENDANT LE COMBAT : TU TE SOIGNES";
        const string StakeLine = "SANS LIKES NI MESSAGES, LE PATRON GAGNE";

        static string weaponLine;
        /// <summary>"TON ARME : ÉCRIS revolver · pompe · machette · tesla": the words a viewer can type.</summary>
        static string WeaponLine => weaponLine ??= "TON ARME : ÉCRIS " + string.Join(" · ", Candidate.Families);

        RectTransform stripRoot;
        Image stripBg;
        Text stripText;
        CanvasGroup stripGroup, stripRootGroup;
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
            stripRootGroup = stripRoot.gameObject.AddComponent<CanvasGroup>();
            stripRootGroup.blocksRaycasts = false;
            stripBg = UIKit.Image(stripRoot, StripColor);
            stripBg.raycastTarget = false;
            var rule = Child(stripRoot, "Rule", 0f, StripHeight - 2f, 1080f, 2f);
            UIKit.Image(rule, WithAlpha(BrandGold, 0.5f)).raycastTarget = false;

            // The channel bug on the grid's left line, the live dot after it, the line in the rest (to the right margin).
            const float bugWidth = 156f;
            var bug = Child(stripRoot, "Bug", Margin, 6f, bugWidth, StripHeight - 12f);
            SlantPlate(bug, BrandGold);
            var logo = Txt(bug, "SURVIS", UIKit.Display, 28, GoldInk, TextAnchor.MiddleCenter, true, false);
            UIKit.Stretch(logo.rectTransform);
            AddShine(bug, 6f, 1.5f, 0.45f);
            var dot = Child(stripRoot, "Live", Margin + bugWidth + 12f, StripHeight * 0.5f - 7f, 14f, 14f);
            liveDot = UIKit.Image(dot, Danger, UIKit.Circle);
            liveDot.raycastTarget = false;

            stripText = UIKit.Label(stripRoot, "", 34, BrandGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            var r = stripText.rectTransform;
            UIKit.Stretch(r);
            r.offsetMin = new Vector2(Margin + bugWidth + 12f + 14f + Space.S, 0f);
            r.offsetMax = new Vector2(-Margin, 0f);
            stripText.font = UIKit.Heading;
            stripText.fontSize = 32;
            stripText.supportRichText = false; // viewer names go through it
            BestFit(stripText, TextSize.Min, 32);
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

        /// <summary>
        /// The commentator's call to action (ModeLive.md 21.2), on the ticker while the voice says it: the same idea in the
        /// ticker's words ("PLUS QUE 3 PLACES · ÉCRIS TON ARME"), first in the queue, one at a time (a new one replaces it).
        /// </summary>
        void OnVoicePrompt(string text)
        {
            if (string.IsNullOrEmpty(text) || !stripText) return;
            BandLine(text, UIKit.Gold, 4f, "voice|cta", null, false, true);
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
            // An alert card is up over the strip's place: the strip fades out and its clock stops (nothing is shown to
            // nobody: the line on air and the rotation pick up where they were once the alert has gone).
            bool alert = bigRoot && bigRoot.gameObject.activeSelf;
            float dt = Time.unscaledDeltaTime;
            stripRootGroup.alpha = Mathf.MoveTowards(stripRootGroup.alpha, alert ? 0f : 1f, dt * 8f);
            if (alert || stripRootGroup.alpha < 0.99f)
            {
                bandStart += dt;
                bandUntil += dt;
                stripSlotStart += dt;
                stripSlotEnd += dt;
                if (alert) return;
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
                    stripText.fontStyle = bandNow.italic ? FontStyle.Italic : FontStyle.Normal;
                    stripText.text = FitStripLine(bandNow.text);
                    stripText.color = bandNow.italic ? bandNow.color : UIKit.Ink;
                    stripBg.color = bandNow.italic ? StripColor : Darken(bandNow.color, 0.42f, 0.94f);
                }
                stripGroup.alpha = Mathf.Clamp01((now - bandStart) / 0.15f) * Mathf.Clamp01((bandUntil - now) / 0.25f);
                return;
            }

            int mode = round.Phase == LivePhase.Inscriptions ? 0 : round.Fighting ? 1 : 2;
            bool gifts = LiveGifts.Instance;
            // While the INSCRITS list takes the whole width, the gift tiers (off the menu then) turn here.
            bool wide = mode == 0 && MenuWide;
            int key = mode * 1000 + (wide ? 500 : 0) + LiveGifts.Tiers.Count * 2 + (gifts ? 1 : 0);
            if (key != stripKey)
            {
                stripKey = key;
                BuildStripLines(mode, gifts, wide);
                stripIndex = -1;
                stripSlotEnd = 0f;
            }
            if (stripLines.Count == 0) return;
            if (now >= stripSlotEnd)
            {
                stripIndex = (stripIndex + 1) % stripLines.Count;
                stripSlotStart = now;
                stripSlotEnd = now + StripSlot;
                stripText.text = FitStripLine(stripLines[stripIndex]);
                stripText.color = stripColors[stripIndex];
            }
            // A short dip between two lines, so the change is seen as a change.
            stripGroup.alpha = stripLines.Count < 2 ? 1f : Mathf.Clamp01((now - stripSlotStart) / 0.2f) * Mathf.Clamp01((stripSlotEnd - now) / 0.2f);
        }

        /// <summary>
        /// Inscriptions: the stakes, the tap boost and the crown (the menu shows the rest), plus the gift tiers while the
        /// list hides the menu's info card. COUPEZ: how to join.
        /// Fight: one tier per slot, the join line every fourth slot, the weapon, the tap boost and the audimat between.
        /// </summary>
        void BuildStripLines(int mode, bool gifts, bool wide = false)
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
                if (wide)
                {
                    var all = LiveGifts.Tiers;
                    for (int i = 0; i < all.Count; i++)
                        if (all[i] != null) AddStrip(TierLine(all[i]), TierColor(i));
                    AddStrip(WeaponLine, WeaponColor);
                }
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

        TextGenerator stripMeasure;
        readonly Dictionary<string, string> stripFitted = new();

        /// <summary>
        /// The strip is ONE line (786 wide, 48 tall, best fit 32 down to 24): a line too long even at 24 would wrap and
        /// lose its end (a word cut in half, or the name gone). Such a line loses its last " · " parts until it fits at 24,
        /// else it is cut at a word with "…". Never a word cut. Remembered per text (the rotation repeats its lines).
        /// </summary>
        string FitStripLine(string text)
        {
            if (string.IsNullOrEmpty(text) || !stripText) return text;
            bool italic = stripText.fontStyle == FontStyle.Italic;
            string key = italic ? "/" + text : text;
            if (stripFitted.TryGetValue(key, out string fitted)) return fitted;
            if (stripFitted.Count > 256) stripFitted.Clear();
            float room = stripText.rectTransform.rect.width;
            fitted = text;
            if (room > 1f && StripWidth(text) > room)
            {
                // Drop the last parts first ("lea · Rose x12 · BOOST : ton arme +1" -> "lea · Rose x12").
                string s = text;
                int cut;
                while (StripWidth(s) > room && (cut = s.LastIndexOf('·')) > 0)
                    s = s.Substring(0, cut).TrimEnd(' ', '·');
                // One part still too long: whole words only, and an ellipsis.
                if (StripWidth(s) > room)
                {
                    while (StripWidth(s + "…") > room && (cut = s.LastIndexOf(' ')) > 0)
                        s = s.Substring(0, cut).TrimEnd(' ', '·', ',', ':');
                    s += "…";
                }
                fitted = s;
            }
            stripFitted[key] = fitted;
            return fitted;
        }

        /// <summary>The width of a line on the strip at its smallest size (TextSize.Min), on one line.</summary>
        float StripWidth(string s)
        {
            stripMeasure ??= new TextGenerator(128);
            var settings = stripText.GetGenerationSettings(Vector2.zero);
            settings.fontSize = TextSize.Min;
            settings.resizeTextForBestFit = false;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            settings.scaleFactor = 1f;
            return stripMeasure.GetPreferredWidth(s, settings);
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
            sb.Append("TOP DU LIVE :  ");
            AppendTop(a, false);
            if (b) AppendTop(b, true);
            if (c) AppendTop(c, true);
            return sb.ToString();
        }

        void AppendTop(Candidate x, bool separator)
        {
            if (separator) sb.Append("  ·  ");
            sb.Append(Short(SafeName(x.Viewer), 11)).Append(' ').Append(x.LiveKills);
        }

        /// <summary>"100+ PIÈCES · FRAPPE ORBITALE · laser + rage pour tous".</summary>
        static string TierLine(LiveGifts.Tier t)
        {
            string head = t.minCoins + "+ PIÈCES  ·  " + (t.title ?? "");
            return string.IsNullOrEmpty(t.legend) ? head : head + "  ·  " + t.legend;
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
