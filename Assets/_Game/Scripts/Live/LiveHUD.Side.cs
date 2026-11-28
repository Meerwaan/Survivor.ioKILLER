using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// The round's top 3 kills, one row of three chips in the fight HUD (Docs/ModeLive.md 14.4): a crown for the leader
    /// (the crown is theirs next round), silver and bronze badges, the name in the viewer's color, the kills big.
    /// Nothing more: it stays readable, and it sits above the candidates' band instead of on its side.
    /// Chips are only redrawn when their candidate or count changes; the row is hidden until somebody has a kill.
    /// </summary>
    public partial class LiveHUD
    {
        /// <summary>Three chips across the grid's width, 16 px apart.</summary>
        const float Top3ChipGap = CardGap, Top3ChipWidth = (ContentWidth - 2f * Top3ChipGap) / 3f;

        class Top3Chip
        {
            public RectTransform root, crown, badge;
            public Text name, kills;
            public Candidate who;
            public string shownName;
            public int shownKills = -1;
        }

        RectTransform top3Root;
        readonly Top3Chip[] top3 = new Top3Chip[3];
        readonly List<Candidate> top3List = new(4);
        int top3Count, top3Shape = -1;
        float top3NextScan;

        void BuildTop3(RectTransform parent)
        {
            top3Root = UIKit.Rect("Top 3", parent);
            Box(top3Root, BoardLeft, 0f, BoardWidth, Top3Height);
            for (int i = 0; i < 3; i++)
            {
                var chip = new Top3Chip { root = Child(top3Root, "Place " + (i + 1), i * (Top3ChipWidth + Top3ChipGap), 0f, Top3ChipWidth, Top3Height) };
                Glass(chip.root, Night, PlaceColors[i], Accent.Bottom, 10f, 3f);
                // Medal at the card's padding line, the name after it, the kills big at the right end.
                if (i == 0)
                {
                    chip.crown = Child(chip.root, "Crown", Space.S, 4f, 36f, 36f);
                    var crown = UIKit.Image(chip.crown, BrandGold, CrownIcon);
                    crown.preserveAspect = true;
                    crown.raycastTarget = false;
                }
                else
                {
                    chip.badge = Child(chip.root, "Badge", Space.S + 1f, 5f, 34f, 34f);
                    UIKit.Image(chip.badge, PlaceColors[i], UIKit.Circle).raycastTarget = false;
                    var place = Txt(chip.badge, (i + 1).ToString(), UIKit.Display, TextSize.Min, GoldInk, TextAnchor.MiddleCenter, false, false);
                    UIKit.Stretch(place.rectTransform);
                }
                const float nameLeft = Space.S + 36f + 12f, killsRoom = 116f;
                chip.name = TxtAt(chip.root, "", UIKit.Heading, 30, UIKit.Ink, TextAnchor.MiddleLeft, nameLeft, 0f, Top3ChipWidth - nameLeft - killsRoom, Top3Height);
                chip.name.supportRichText = false;
                BestFit(chip.name, TextSize.Min, 30);
                Icon(chip.root, AimIcon, Caption, UIKit.Right, new Vector2(-96f, 0f), 24f).rectTransform.pivot = UIKit.Center;
                chip.kills = TxtAt(chip.root, "", UIKit.Display, 36, UIKit.Ink, TextAnchor.MiddleRight, Top3ChipWidth - Space.S - 64f, 0f, 64f, Top3Height);
                // Three digits do not fit the box at this size: never wrap ("116" read as "11" over "6").
                chip.kills.horizontalOverflow = HorizontalWrapMode.Overflow;
                chip.kills.verticalOverflow = VerticalWrapMode.Overflow;
                chip.root.gameObject.SetActive(false);
                top3[i] = chip;
            }
            top3Root.gameObject.SetActive(false);
        }

        void UpdateTop3(LiveRound round, float now)
        {
            if (now >= top3NextScan)
            {
                top3NextScan = now + 0.25f;
                FillTop3(round);
            }
            top3Count = top3List.Count;

            // Fewer than three: the chips gather in the middle.
            if (top3Count != top3Shape)
            {
                top3Shape = top3Count;
                float total = top3Count * Top3ChipWidth + Mathf.Max(0, top3Count - 1) * Top3ChipGap;
                float x0 = (BoardWidth - total) * 0.5f;
                for (int i = 0; i < 3; i++)
                    top3[i].root.anchoredPosition = new Vector2(x0 + i * (Top3ChipWidth + Top3ChipGap), 0f);
            }

            for (int i = 0; i < 3; i++)
            {
                var chip = top3[i];
                bool on = i < top3Count;
                SetActive(chip.root, on);
                if (!on)
                {
                    chip.who = null;
                    continue;
                }
                var c = top3List[i];
                if (chip.who != c || !ReferenceEquals(chip.shownName, c.Viewer.name))
                {
                    chip.who = c;
                    chip.shownName = c.Viewer.name;
                    chip.name.text = Short(SafeName(c.Viewer), 11);
                    chip.name.color = ViewerColor(c.Viewer);
                }
                if (chip.shownKills != c.RoundKills)
                {
                    chip.shownKills = c.RoundKills;
                    chip.kills.text = c.RoundKills.ToString();
                }
            }
        }

        /// <summary>The round's best killers from <see cref="LiveRound.Board"/> (or ranked here while the board is empty).</summary>
        void FillTop3(LiveRound round)
        {
            top3List.Clear();
            var board = round.Board;
            if (board.Count > 0)
            {
                for (int i = 0; i < board.Count && top3List.Count < 3; i++)
                {
                    var c = board[i];
                    if (c && c.Viewer != null && c.RoundKills > 0) top3List.Add(c);
                }
                return;
            }
            foreach (var c in Candidate.All)
            {
                if (!c || c.Viewer == null || c.RoundKills <= 0) continue;
                int at = top3List.Count;
                while (at > 0 && top3List[at - 1].RoundKills < c.RoundKills) at--;
                if (at >= 3) continue;
                top3List.Insert(at, c);
                if (top3List.Count > 3) top3List.RemoveAt(3);
            }
        }
    }
}
