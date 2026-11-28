using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// The stakes, always in sight (version 6, Docs/ModeLive.md 18): "if we don't act, we lose". One row of the fight HUD,
    /// right under the Patron's bar, says where the fight is going at the chat's current pace:
    ///   while he is measured   SANS VOS LIKES, IL GAGNE — TAPOTEZ !                     pink, the tap icon
    ///   he falls in time       À CE RYTHME : IL TOMBE !                                 mint
    ///   it is close            À CE RYTHME : C'EST SERRÉ — TAPOTEZ !                    pink, beating
    ///   he gets away           À CE RYTHME : IL S'EN SORT — TAPOTEZ !                   red, pulsing
    ///   the whole chat is K.O. TOUT LE CHAT EST K.O. — ÉCRIVEZ ! 5                      red, fast
    /// When some candidates are K.O., the call alternates between "TAPOTEZ !" (pink) and "ÉCRIVEZ !" (mint: a comment
    /// brings them back). In the show (no Patron yet) the row only appears when someone is K.O.:
    /// "3 K.O. — ÉCRIVEZ POUR VOUS RELEVER". The forecast comes from LiveRound.PatronOutlook (the damage he really takes,
    /// smoothed over ~3 s, against what he has left and the clock) with some hysteresis, so it never flickers.
    /// </summary>
    public partial class LiveHUD
    {
        const float ForecastHeight = 40f;
        const int StakeMeasuring = 0, StakeFalls = 1, StakeClose = 2, StakeEscapes = 3, StakeAllDown = 4, StakeShowDown = 5;

        RectTransform forecastRoot, forecastIconRoot;
        Image forecastWash, forecastAccent, forecastIcon;
        Text forecastText;
        int stakeState = -1, stakeWanted = -1, stakeKey = int.MinValue;
        float stakeWantedSince, stakeSince;

        static readonly string CapHex = ColorUtility.ToHtmlStringRGB(UIKit.Hex(0x8E9AA8));

        void BuildForecast(RectTransform parent)
        {
            forecastRoot = UIKit.Rect("Forecast", parent);
            Box(forecastRoot, BoardLeft, 0f, BoardWidth, ForecastHeight);
            Glass(forecastRoot, Night, Mint, Accent.None, 12f);
            var wash = UIKit.Rect("Wash", forecastRoot);
            UIKit.Stretch(wash);
            forecastWash = UIKit.Image(wash, new Color(1f, 1f, 1f, 0f), UIKit.FadeRightSprite);
            forecastWash.raycastTarget = false;
            var accent = Child(forecastRoot, "Accent", 0f, 8f, 6f, ForecastHeight - 16f);
            forecastAccent = UIKit.Image(accent, Mint);
            forecastAccent.raycastTarget = false;

            forecastText = TxtAt(forecastRoot, "", UIKit.Display, 32, UIKit.Ink, TextAnchor.MiddleCenter, CardPad, 0f, BoardWidth - CardPad - 80f,
                ForecastHeight, true);
            forecastText.horizontalOverflow = HorizontalWrapMode.Overflow;
            CenterPivot(forecastText.rectTransform);

            forecastIconRoot = Child(forecastRoot, "Icon", BoardWidth - CardPad - 34f, 3f, 34f, 34f);
            CenterPivot(forecastIconRoot);
            forecastIcon = UIKit.Image(forecastIconRoot, LikeColor, TapIcon);
            forecastIcon.preserveAspect = true;
            forecastIcon.raycastTarget = false;
            forecastRoot.gameObject.SetActive(false);
        }

        /// <summary>The row is up during the Patron's fight, and in the show while somebody is K.O.</summary>
        static bool ForecastVisible(LiveRound round, bool boss, int down) =>
            boss || (round.Phase == LivePhase.Show && (down > 0 || round.AllDown));

        /// <summary>Where the fight is going, with some hysteresis on the verdict.</summary>
        int WantedStake(LiveRound round, bool boss)
        {
            if (round.AllDown) return StakeAllDown;
            if (!boss) return StakeShowDown;
            if (round.PatronMeasuring) return StakeMeasuring;
            float o = round.PatronOutlook;
            switch (stakeState)
            {
                case StakeFalls: return o > 0.95f ? (o > 1.08f ? StakeEscapes : StakeClose) : StakeFalls;
                case StakeClose: return o < 0.88f ? StakeFalls : o > 1.08f ? StakeEscapes : StakeClose;
                case StakeEscapes: return o < 1f ? (o < 0.88f ? StakeFalls : StakeClose) : StakeEscapes;
                default: return o < 0.9f ? StakeFalls : o <= 1.05f ? StakeClose : StakeEscapes;
            }
        }

        void UpdateForecast(LiveRound round, float now, bool boss, int down)
        {
            if (!forecastRoot.gameObject.activeSelf) return;

            // A new verdict must hold a moment before it shows (one laser hit must not flip it back and forth); the
            // moments that are facts (measuring, everyone K.O., the show) switch at once.
            int wanted = WantedStake(round, boss);
            if (wanted != stakeWanted)
            {
                stakeWanted = wanted;
                stakeWantedSince = now;
            }
            bool fact = wanted == StakeMeasuring || wanted == StakeAllDown || wanted == StakeShowDown
                        || stakeState == StakeMeasuring || stakeState == StakeAllDown || stakeState == StakeShowDown;
            if (wanted != stakeState && (stakeState < 0 || fact || now - stakeWantedSince >= 0.8f))
            {
                stakeState = wanted;
                stakeSince = now;
            }

            // The call: tap, or write when somebody is K.O. (taking turns every 2.5 s).
            bool write = stakeState == StakeAllDown || stakeState == StakeShowDown ||
                         (down > 0 && (stakeState == StakeClose || stakeState == StakeEscapes) && Mathf.Repeat(now - stakeSince, 5f) >= 2.5f);
            int secs = stakeState == StakeAllDown ? Mathf.CeilToInt(round.AllDownLeft) : 0;
            int count = stakeState == StakeShowDown ? Mathf.Min(down, 99) : 0;
            int key = stakeState | (write ? 8 : 0) | (secs << 4) | (count << 9);
            if (key != stakeKey)
            {
                stakeKey = key;
                DrawStake(stakeState, write, secs, count);
            }

            // Motion: losing pulses (red wash, the words beat), close beats gently, the icon always bobs with the call.
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * (stakeState == StakeAllDown ? 11f : 7f));
            float wash, beat;
            switch (stakeState)
            {
                case StakeEscapes:
                    wash = 0.16f + 0.24f * pulse;
                    beat = 1f + 0.05f * pulse;
                    break;
                case StakeAllDown:
                    wash = 0.25f + 0.3f * pulse;
                    beat = 1f + 0.07f * pulse;
                    break;
                case StakeClose:
                case StakeMeasuring:
                    wash = 0.1f + 0.12f * pulse;
                    beat = 1f + 0.025f * pulse;
                    break;
                case StakeFalls:
                    wash = 0.14f;
                    beat = 1f;
                    break;
                default:
                    wash = 0.12f;
                    beat = 1f;
                    break;
            }
            // Owner, 27/11: "les vibrations font qu'on n'arrive pas à lire les textes". The words and the icon keep a
            // steady size (Docs/ModeLive.md 17): only the color wash pulses. A new verdict still lands with one pop.
            beat = 1f;
            float since = now - stakeSince;
            if (since < 0.35f) beat *= Mathf.LerpUnclamped(0.8f, 1f, EaseOutBack(Mathf.Clamp01(since / 0.3f)));
            var wc = forecastWash.color;
            wc.a = wash;
            forecastWash.color = wc;
            SetScale(forecastText.rectTransform, beat);
            if (forecastIconRoot.gameObject.activeSelf) SetScale(forecastIconRoot, 1f);
        }

        void DrawStake(int state, bool write, int secs, int count)
        {
            Color main, call = write ? Mint : LikeColor;
            string text;
            string callWord = write ? "ÉCRIVEZ !" : "TAPOTEZ !";
            string callHex = Hex(call);
            switch (state)
            {
                case StakeMeasuring:
                    main = LikeColor;
                    text = "SANS VOS LIKES, IL GAGNE  —  TAPOTEZ !";
                    break;
                case StakeFalls:
                    main = Mint;
                    text = $"<size=26><color=#{CapHex}>À CE RYTHME :</color></size>  IL TOMBE !";
                    break;
                case StakeClose:
                    main = LikeColor;
                    text = $"<size=26><color=#{CapHex}>À CE RYTHME :</color></size>  C'EST SERRÉ  —  <color=#{callHex}>{callWord}</color>";
                    break;
                case StakeEscapes:
                    main = Danger;
                    text = $"<size=26><color=#{CapHex}>À CE RYTHME :</color></size>  IL S'EN SORT  —  <color=#{callHex}>{callWord}</color>";
                    break;
                case StakeAllDown:
                    main = Danger;
                    text = $"TOUT LE CHAT EST K.O.  —  <color=#{Hex(Mint)}>ÉCRIVEZ !</color>  {secs}";
                    break;
                default:
                    main = Danger;
                    text = count == 1
                        ? $"1 K.O.  —  <color=#{Hex(Mint)}>ÉCRIS POUR TE RELEVER</color>"
                        : $"{count} K.O.  —  <color=#{Hex(Mint)}>ÉCRIVEZ POUR VOUS RELEVER</color>";
                    break;
            }
            forecastText.text = text;
            forecastText.color = main;
            forecastAccent.color = main;
            var wc = main;
            wc.a = forecastWash.color.a;
            forecastWash.color = wc;
            // One line always: smaller type rather than spilling out of the plate (never under the type floor).
            float room = BoardWidth - CardPad - 96f;
            int size = 32;
            forecastText.fontSize = size;
            while (size > TextSize.Min && forecastText.preferredWidth > room)
            {
                size -= 2;
                forecastText.fontSize = size;
            }

            bool icon = state != StakeFalls;
            SetActive(forecastIconRoot, icon);
            if (icon)
            {
                bool chat = state == StakeAllDown || state == StakeShowDown || write;
                forecastIcon.sprite = chat ? ChatIcon : TapIcon;
                forecastIcon.color = chat ? Mint : LikeColor;
            }
        }
    }
}
