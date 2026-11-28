using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// The promo clips' texts (Docs/Promo.md), in survis_promo.json next to survis_config.json (the project root in the
    /// editor, next to SURVIS.exe in a build). Written with the defaults the first time, so the owner rewrites every
    /// line, the rendezvous and the fake pseudos without touching code. Delete the file to get the defaults back.
    /// The beats (when each line shows, who writes what) live in PromoDirector; the file only holds the words.
    /// </summary>
    [Serializable]
    public class PromoConfig
    {
        public const string FileName = "survis_promo.json";

        [Serializable]
        public class Clip
        {
            /// <summary>File name of the video (Promo/Clips/date/id.mp4). Keep it: PromoDirector finds a clip by id.</summary>
            public string id;
            /// <summary>The first 2-3 seconds, the line that stops the scroll.</summary>
            public string accroche;
            /// <summary>The lines that follow, in order (PromoDirector decides when).</summary>
            public string[] etapes;
            /// <summary>Last line of the end card (empty = <see cref="slogan"/>).</summary>
            public string fin;
            /// <summary>The TikTok description to paste with the video (written to LEGENDES.txt).</summary>
            public string legende;
        }

        public string _aide = "Textes des clips promo (Docs/Promo.md). MAJUSCULES courtes à l'écran : 28 caractères par ligne au plus. Supprime le fichier pour revenir aux textes de départ.";
        /// <summary>Your TikTok @, on the end card.</summary>
        public string compte = "@mwn.exe";
        /// <summary>When the live happens, big on the end card. Change it before each shoot ("CE SOIR 21H", "TOUS LES SOIRS 21H"...).</summary>
        public string rendezVous = "LIVE CE SOIR 21H";
        public string slogan = "ÉCRIS TON ARME, BATS LE PATRON";
        /// <summary>A small "DÉMO" tag in the corner: the chat in these clips is simulated, so the video says it.</summary>
        public bool tagDemo = true;
        public string texteDemo = "DÉMO · CHAT SIMULÉ";
        /// <summary>The pseudo the viewer reads as "me" in the clips.</summary>
        public string toi = "ton_pseudo";
        /// <summary>Invented pseudos for the rest of the fake chat (never real people's names).</summary>
        public string[] pseudos =
        {
            "kevin.la.pompe", "zoe_tesla", "mamie_machette", "le_sniper_du_93", "lulu.revolver", "nono_rpg",
            "clara.zap", "tonton_bazooka", "jade_lame", "momo_ak", "sam.eclair", "ines_pompe", "theo_cowboy", "lina_ko",
        };
        /// <summary>What the fake chat shouts during the fight (shown as speech bubbles).</summary>
        public string[] cris =
        {
            "allez !!", "on le démonte", "il a peur", "go go go", "encore !", "il tombe", "TAPEZ", "ptdrr", "le patron pleure",
            "on lâche rien", "je reviens", "trop fort", "à l'attaque",
        };
        public Clip[] clips = Defaults();

        public static Clip[] Defaults() => new[]
        {
            new Clip
            {
                id = "1_ecris_ton_arme",
                accroche = "TON PSEUDO DANS LE JEU ?",
                etapes = new[] { "ÉCRIS UNE ARME DANS LE CHAT", "TON PERSO ENTRE DANS L'ARÈNE", "TOUT LE CHAT REJOINT LA PARTIE", "ENSEMBLE CONTRE LE PATRON" },
                fin = "",
                legende = "Tu écris « pompe » dans le chat… et ton perso entre dans l'arène avec TON pseudo 😳 Le jeu se joue en LIVE, tout le chat contre le Patron. #jeuvideo #tiktoklive #gaming #jeuinteractif #survis",
            },
            new Clip
            {
                id = "2_tape_l_ecran",
                accroche = "TU TAPES L'ÉCRAN…",
                etapes = new[] { "…TON PERSO TIRE PLUS VITE", "PLUS TU TAPES, PLUS IL FAIT MAL" },
                fin = "",
                legende = "Chaque like que tu tapes pendant le live, ton perso tire plus vite 🔥 Viens tester ce soir. #jeuvideo #tiktoklive #gaming #survis",
            },
            new Clip
            {
                id = "3_quelle_arme",
                accroche = "REVOLVER, POMPE, MACHETTE OU TESLA ?",
                etapes = new[] { "CHAQUE MANCHE, UNE ARME GAGNE", "ET TOI, TU PRENDS QUOI ?" },
                fin = "TON ARME EN COMMENTAIRE",
                legende = "Revolver, pompe, machette ou tesla : c'est quoi ton arme ? 👇 Réponds en commentaire, et viens la jouer en live. #jeuvideo #tiktoklive #gaming #survis",
            },
            new Clip
            {
                id = "4_contre_le_patron",
                accroche = "TOUT LE CHAT CONTRE UN MILLIARDAIRE",
                etapes = new[] { "ÉCRIS ET TAPE POUR LE FAIRE TOMBER", "LE CHAT A GAGNÉ !", "LE PATRON A GAGNÉ…" },
                fin = "",
                legende = "Un milliardaire contre tout le chat. Qui gagne ? 👀 Chaque soir en live, c'est vous qui décidez. #jeuvideo #tiktoklive #gaming #jeuinteractif #survis",
            },
            new Clip
            {
                id = "5_le_patron_gagne",
                accroche = "ET SI PERSONNE NE FAISAIT RIEN ?",
                etapes = new[] { "PERSONNE N'ÉCRIT. PERSONNE NE TAPE.", "LE PATRON GAGNE.", "ILS ONT EU DE LA CHANCE…" },
                fin = "VIENS L'EN EMPÊCHER",
                legende = "Quand le chat ne fait rien, le Patron gagne 😤 Ce soir on a besoin de toi. #jeuvideo #tiktoklive #gaming #survis",
            },
        };

        public static string FilePath
        {
            get
            {
                string dir = Path.GetDirectoryName(Application.dataPath);
                return Path.Combine(string.IsNullOrEmpty(dir) ? "." : dir, FileName);
            }
        }

        public Clip Find(string id)
        {
            if (clips != null)
                foreach (var c in clips)
                    if (c != null && c.id == id) return c;
            foreach (var c in Defaults())
                if (c.id == id) return c;
            return null;
        }

        public static PromoConfig Load()
        {
            string path = FilePath;
            try
            {
                if (File.Exists(path))
                {
                    var c = JsonUtility.FromJson<PromoConfig>(File.ReadAllText(path, Encoding.UTF8));
                    if (c != null) return c;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PROMO] " + FileName + " illisible, textes de départ utilisés : " + e.Message);
                return new PromoConfig();
            }
            var fresh = new PromoConfig();
            try { File.WriteAllText(path, JsonUtility.ToJson(fresh, true), new UTF8Encoding(false)); }
            catch (Exception e) { Debug.LogWarning("[PROMO] impossible d'écrire " + path + " : " + e.Message); }
            return fresh;
        }
    }
}
