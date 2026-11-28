using UnityEngine;

namespace Survivor
{
    public partial class LiveGifts
    {
        /// <summary>
        /// Version 8 (LiveRivalry, Docs/ModeLive.md 20): news that is not a gift (streaks, duels, the weapon war, the
        /// golden ticket...) through the same pipe as the gift alerts, so the HUD draws it the same way: a small one is a
        /// line on the strip, a big one a moment on the set's monitor ("BRAVO ! pseudo"). Nothing here counts as a gift.
        /// </summary>
        public void News(LiveViewer viewer, string title, string subtitle, Color color, float seconds, bool big) =>
            RaiseAlert(new GiftAlert { viewer = viewer, title = title, subtitle = subtitle, color = color, seconds = seconds, big = big });
    }
}
