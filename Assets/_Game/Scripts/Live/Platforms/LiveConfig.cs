using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// Which platforms the live connects to, read from "survis_config.json" next to the game (build: the folder of the
    /// .exe; editor: the project root) so the owner switches TikTok / Twitch / the simulator without a rebuild
    /// (Docs/ModeLive.md 14.5). The file is created with the defaults the first time. JsonUtility has no comments, so
    /// the "_aide" field carries one line of help per setting, in French; it is rewritten on every load.
    ///
    /// <see cref="Load"/> never throws: a missing, unreadable or broken file gives a warning and the defaults (a broken
    /// file is left alone so the owner can fix it). A file from an older version gets the new fields added, keeping
    /// its values.
    /// </summary>
    [Serializable]
    public class LiveConfig
    {
        public const string FileName = "survis_config.json";

        // Field order = order in the file: the help first, then the settings in the order the help explains them.

        /// <summary>The help shown at the top of the file (French: the owner reads it).</summary>
        public string[] _aide = Help;

        /// <summary>Read the TikTok events from the local bridge (Tools/LiveBridge) or TikFinity.</summary>
        public bool tiktok;
        /// <summary>"tikfinity" (the TikFinity app's local socket, the main path) or "bridge" (our Node program).</summary>
        public string tiktokSource = "tikfinity";
        /// <summary>ws:// address of the Node bridge (Tools/LiveBridge).</summary>
        public string tiktokBridgeUrl = "ws://127.0.0.1:21214";
        /// <summary>ws:// address of TikFinity's local socket (its port can move between 21213 and 21222).</summary>
        public string tikfinityUrl = "ws://127.0.0.1:21213";
        /// <summary>Coins a TikTok subscription / Super Fan counts for (14.3: like a BOMBARDEMENT gift).</summary>
        public int tiktokSubValue = 500;

        /// <summary>Read the Twitch chat of this channel (empty = off).</summary>
        public string twitchChannel = "";
        /// <summary>Coins a Twitch Prime sub counts for (14.5).</summary>
        public int twitchPrimeValue = 500;
        public int twitchSubTier1 = 500;
        public int twitchSubTier2 = 1000;
        public int twitchSubTier3 = 2500;

        /// <summary>
        /// Fake viewers (F8, G, L...). Their automatic stream only starts on its own when no platform is set; with a real
        /// platform set they are locked (no key works) until the operator presses Ctrl+F12 (LiveMode).
        /// </summary>
        public bool simulator = true;

        /// <summary>Height of the SURVIS.exe window in pixels (width = 9/16 of it); 0 = as tall as the screen allows, 1920 at most.</summary>
        public int windowHeight;

        /// <summary>
        /// Version 8 (Docs/ModeLive.md 20): a viewer signs up by naming a weapon in the chat ("pompe", "revolver"...).
        /// false = any message signs up (the old rule). A gift always signs up.
        /// </summary>
        public bool inscriptionParArme = true;
        /// <summary>The owner's promo line, shown on the strip at the inscriptions every other round (empty = none).</summary>
        public string promo = "SURVIS ARRIVE SUR MOBILE · ABONNE-TOI";
        /// <summary>The commentator's voice (Live/LiveCommentator.cs): "normal", "discret" (the key moments only) or "coupe".</summary>
        public string commentateur = "normal";
        /// <summary>A Windows French voice: "Julie", "Paul" or "Hortense".</summary>
        public string voixCommentateur = "Julie";
        /// <summary>
        /// 0 to 1: the voice's fader. Every phrase is already EQ'd and brought to the same loudness (Audio/VoiceDsp.cs),
        /// and the live SFX mix is set against 0.9 (Audio/SFX.cs LiveDefFor): the voice sits about 2 dB over the show's beats.
        /// </summary>
        public float volumeCommentateur = 0.9f;
        /// <summary>
        /// Speed: 1 = the engine's normal, 1.1 a bit lively (0.5 to 3). Kept at 1.1: measured, Julie at 1.0 says about
        /// 4.4 syllables a second, slower than a French host (5 to 6); 1.1 is still under it.
        /// </summary>
        public float debitCommentateur = 1.1f;

        static readonly string[] Help =
        {
            "Réglages du mode live SURVIS. Modifie les valeurs, enregistre, relance le jeu. Pas besoin de recompiler.",
            "tiktok : true pour lire le live TikTok, false sinon.",
            "tiktokSource : \"tikfinity\" (l'appli TikFinity, ouverte et connectée à ton live) ou \"bridge\" (le programme Tools/LiveBridge : node bridge.js ton_pseudo).",
            "tiktokBridgeUrl : adresse du programme Tools/LiveBridge (par défaut ws://127.0.0.1:21214).",
            "tikfinityUrl : adresse de TikFinity (par défaut ws://127.0.0.1:21213 ; si ça ne marche pas, essaie les ports 21214 à 21222).",
            "tiktokSubValue : un abonnement TikTok (Super Fan) compte comme un cadeau de ce nombre de pièces.",
            "twitchChannel : le nom de ta chaîne Twitch (ex. \"machaine\") pour lire son chat ; vide = pas de Twitch.",
            "twitchPrimeValue, twitchSubTier1, twitchSubTier2, twitchSubTier3 : un abonnement Twitch (Prime, niveau 1, 2, 3) compte comme un cadeau de ce nombre de pièces. 1 Bit = 1 pièce.",
            "simulator : true = les faux spectateurs au clavier (F8, F9, G, L, K, P, U, J, R...). Si TikTok ou Twitch est réglé, ils sont verrouillés : Ctrl+F12 les déverrouille pour un test (bandeau MODE TEST à l'écran), puis relance le jeu avant le vrai live.",
            "windowHeight : hauteur de la fenêtre de SURVIS.exe en pixels (la largeur suit en 9/16). 0 = aussi grande que l'écran le permet (1920 au plus). Exemple : 1920 sur un écran 4K ou tourné en vertical.",
            "inscriptionParArme : true = pour jouer, on écrit le nom d'une arme (pompe, revolver, machette, tesla, ou pistolet, couteau, éclair...) ; false = n'importe quel message inscrit. Un cadeau inscrit toujours.",
            "promo : la phrase de pub pour le jeu, affichée dans le bandeau pendant les inscriptions (une manche sur deux). Vide = rien.",
            "commentateur : la voix qui commente le show (manches, résultats, gros cadeaux, fans). \"normal\", \"discret\" (seulement les moments clés) ou \"coupe\". En direct : F11 passe de l'un à l'autre.",
            "voixCommentateur : une voix française de Windows : \"Julie\", \"Paul\" ou \"Hortense\".",
            "volumeCommentateur : de 0 à 1 (le son du jeu, F7, le coupe aussi). Chaque phrase est déjà égalisée et mise au même niveau : 0.9 place la voix juste au-dessus des bruitages ; baisse-la si elle couvre ton micro. debitCommentateur : la vitesse, 1 = normal, 1.1 = un peu plus vif (conseillé), 1.2 = rapide.",
            "Fichier illisible = le jeu prend les valeurs par défaut et l'écrit dans la Console. Supprime le fichier pour le recréer.",
        };

        public static LiveConfig Current { get; private set; } = new LiveConfig();

        /// <summary>Next to the game: the parent of the data folder (Game_Data in a build, Assets in the editor).</summary>
        public static string FilePath
        {
            get
            {
                string dir = Path.GetDirectoryName(Application.dataPath);
                return Path.Combine(string.IsNullOrEmpty(dir) ? "." : dir, FileName);
            }
        }

        public bool UseTikFinity => tiktokSource == "tikfinity";
        /// <summary>A real audience is plugged in (TikTok or Twitch): the fake viewers must not reach the stream by accident.</summary>
        public bool HasRealPlatform => tiktok || !string.IsNullOrEmpty(twitchChannel);
        /// <summary>The socket the TikTok adapter opens, from <see cref="tiktokSource"/>.</summary>
        public string TikTokUrl => UseTikFinity ? tikfinityUrl : tiktokBridgeUrl;

        /// <summary>Coins for a Twitch sub plan ("Prime", "1000", "2000", "3000"; anything else counts as tier 1).</summary>
        public int TwitchSubValue(string plan)
        {
            if (string.IsNullOrEmpty(plan)) return twitchSubTier1;
            if (plan.Equals("Prime", StringComparison.OrdinalIgnoreCase)) return twitchPrimeValue;
            if (plan == "2000") return twitchSubTier2;
            if (plan == "3000") return twitchSubTier3;
            return twitchSubTier1;
        }

        /// <summary>Loads the file (creates it with the defaults the first time). LiveMode calls it at start. Never throws.</summary>
        public static LiveConfig Load()
        {
            var config = new LiveConfig();
            string path = null;
            try
            {
                path = FilePath;
                if (!File.Exists(path))
                {
                    Write(config, path);
                    Debug.Log($"[SURVIS] Réglages créés : {path}");
                }
                else
                {
                    string text = File.ReadAllText(path, Encoding.UTF8);
                    JsonUtility.FromJsonOverwrite(text, config);
                    config.Sanitize();
                    // An older file misses the newest settings: add them (its own values are kept).
                    if (MissesAField(text)) Write(config, path);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SURVIS] Réglages illisibles ({path ?? FileName}) : {e.Message}. Valeurs par défaut utilisées.");
                config = new LiveConfig();
            }
            config._aide = Help;
            Current = config;
            Debug.Log($"[SURVIS] Réglages : TikTok {(config.tiktok ? "oui (" + config.tiktokSource + ")" : "non")}, " +
                      $"Twitch {(string.IsNullOrEmpty(config.twitchChannel) ? "non" : "#" + config.twitchChannel)}, " +
                      $"simulateur {(config.simulator ? "oui" : "non")}.");
            return config;
        }

        static void Write(LiveConfig config, string path)
        {
            try
            {
                config._aide = Help;
                File.WriteAllText(path, JsonUtility.ToJson(config, true), new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SURVIS] Impossible d'écrire {path} : {e.Message}");
            }
        }

        /// <summary>True when one of the settings is not in the file's JSON (a file written by an older version).</summary>
        static bool MissesAField(string text)
        {
            var keys = MiniJson.ParseObject(text);
            if (keys == null) return false;
            foreach (var f in typeof(LiveConfig).GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (!keys.ContainsKey(f.Name)) return true;
            return false;
        }

        /// <summary>Hand-edited values: trimmed, lowercased where it matters, clamped; a bad one falls back with a warning.</summary>
        void Sanitize()
        {
            var defaults = new LiveConfig();

            string source = (tiktokSource ?? "").Trim().ToLowerInvariant();
            if (source != "bridge" && source != "tikfinity")
            {
                Debug.LogWarning($"[SURVIS] tiktokSource \"{tiktokSource}\" inconnu (\"tikfinity\" ou \"bridge\") : \"{defaults.tiktokSource}\" utilisé.");
                source = defaults.tiktokSource;
            }
            tiktokSource = source;

            tiktokBridgeUrl = CheckUrl(tiktokBridgeUrl, defaults.tiktokBridgeUrl, nameof(tiktokBridgeUrl));
            tikfinityUrl = CheckUrl(tikfinityUrl, defaults.tikfinityUrl, nameof(tikfinityUrl));

            string channel = (twitchChannel ?? "").Trim().ToLowerInvariant();
            int slash = channel.LastIndexOf('/');
            if (slash >= 0) channel = channel.Substring(slash + 1); // a pasted "https://www.twitch.tv/name"
            channel = channel.TrimStart('#', '@');
            if (channel.Length > 0 && !IsTwitchName(channel))
            {
                Debug.LogWarning($"[SURVIS] twitchChannel \"{twitchChannel}\" n'est pas un nom de chaîne Twitch : Twitch désactivé.");
                channel = "";
            }
            twitchChannel = channel;

            tiktokSubValue = Mathf.Max(0, tiktokSubValue);
            twitchPrimeValue = Mathf.Max(0, twitchPrimeValue);
            twitchSubTier1 = Mathf.Max(0, twitchSubTier1);
            twitchSubTier2 = Mathf.Max(0, twitchSubTier2);
            twitchSubTier3 = Mathf.Max(0, twitchSubTier3);

            string mode = (commentateur ?? "").Trim().ToLowerInvariant();
            if (mode != "normal" && mode != "discret" && mode != "coupe")
            {
                Debug.LogWarning($"[SURVIS] commentateur \"{commentateur}\" inconnu (\"normal\", \"discret\" ou \"coupe\") : \"{defaults.commentateur}\" utilisé.");
                mode = defaults.commentateur;
            }
            commentateur = mode;
            if (string.IsNullOrWhiteSpace(voixCommentateur)) voixCommentateur = defaults.voixCommentateur;
            voixCommentateur = voixCommentateur.Trim();
            volumeCommentateur = Mathf.Clamp01(volumeCommentateur);
            debitCommentateur = Mathf.Clamp(debitCommentateur <= 0f ? defaults.debitCommentateur : debitCommentateur, 0.5f, 3f);
            if (windowHeight != 0 && (windowHeight < 480 || windowHeight > 4320))
            {
                Debug.LogWarning($"[SURVIS] windowHeight {windowHeight} hors limites (0, ou 480 à 4320) : 0 utilisé (taille automatique).");
                windowHeight = 0;
            }
        }

        static string CheckUrl(string url, string fallback, string field)
        {
            url = (url ?? "").Trim();
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == "ws" || uri.Scheme == "wss")) return url;
            Debug.LogWarning($"[SURVIS] {field} \"{url}\" n'est pas une adresse ws:// : {fallback} utilisé.");
            return fallback;
        }

        /// <summary>Twitch logins: 1 to 25 letters, digits or underscores.</summary>
        static bool IsTwitchName(string s)
        {
            if (s.Length < 1 || s.Length > 25) return false;
            foreach (char c in s)
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_')) return false;
            return true;
        }
    }
}
