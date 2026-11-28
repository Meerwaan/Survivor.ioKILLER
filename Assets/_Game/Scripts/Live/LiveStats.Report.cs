using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// LiveStats' French report for the owner (rapport_*.md next to the .jsonl): key numbers, hours, weapons, the Patron,
    /// loyalty, the commentator's lines, quiet periods, errors, a top 10 and 3-5 "à améliorer" hints from simple rules.
    /// Built on the main thread every 10 minutes (a few KB, well under a millisecond), written on a pool thread.
    /// </summary>
    public partial class LiveStats
    {
        static readonly CultureInfo Fr = French();

        static CultureInfo French()
        {
            try { return CultureInfo.GetCultureInfo("fr-FR"); }
            catch (Exception) { return CultureInfo.InvariantCulture; } // a player build without culture data
        }

        static string F0(float v) => v.ToString("0", Fr);
        static string F1(float v) => v.ToString("0.0", Fr);
        static string Pct(int a, int b) => b > 0 ? Mathf.RoundToInt(100f * a / b) + " %" : "–";

        /// <summary>A display name for the report table: moderated, no markdown table break.</summary>
        static string CleanName(string raw) => (ChatFilter.Name(raw) ?? "joueur").Replace("|", "/").Replace("`", "'");

        void WriteReport(bool sync)
        {
            if (!opened) return;
            string text;
            try { text = BuildReport(); }
            catch (Exception e)
            {
                Debug.LogWarning($"[SURVIS] Statistiques : rapport impossible ({e.Message}).");
                return;
            }
            WriteText(reportPath, text, sync);
        }

        string BuildReport()
        {
            var now = DateTime.Now;
            var sb = new StringBuilder(8192);
            float minutesLive = Mathf.Max(1f, (float)(now - sessionStart).TotalMinutes);
            var done = rounds.Where(r => r.done && r.players > 0).ToList();
            int chatWins = done.Count(r => r.chatWon), patronWins = done.Count - chatWins;
            int lostInShow = done.Count(r => r.lostInShow);

            // Viewers.
            int seen = viewers.Count, wrote = 0, joined = 0, played = 0, once = 0, twice = 0, threePlus = 0, newcomers = 0, neverSpot = 0;
            var delays = new List<float>();
            foreach (var v in viewers.Values)
            {
                if (v.newcomer) newcomers++;
                if (v.msgs > 0) wrote++;
                if (v.joins > 0) joined++;
                if (v.joins > 0 && v.rounds == 0) neverSpot++;
                if (v.rounds > 0) played++;
                if (v.rounds == 1) once++;
                else if (v.rounds == 2) twice++;
                else if (v.rounds >= 3) threePlus++;
                if (v.firstMsg >= 0f && v.firstMsg - v.firstSeen > 1f) delays.Add(v.firstMsg - v.firstSeen);
            }
            delays.Sort();

            sb.Append("# Rapport du live SURVIS – ").Append(sessionStart.ToString("dddd d MMMM yyyy", Fr)).Append("\n\n");
            sb.Append("_Mis à jour à ").Append(now.ToString("HH:mm", Fr)).Append(closed ? " (fin de session)" : " (le live tourne encore, réécrit toutes les 10 min)")
              .Append(". Fichier de données : `").Append(System.IO.Path.GetFileName(jsonlPath)).Append("`._\n\n");

            // ---------- Session ----------
            sb.Append("## La session\n\n");
            sb.Append("- Début ").Append(sessionStart.ToString("HH:mm", Fr)).Append(", ").Append(closed ? "fin " : "maintenant ")
              .Append(now.ToString("HH:mm", Fr)).Append(" : **").Append(Duration(minutesLive)).Append("**.\n");
            if (restarted) sb.Append("- **Relancé après un arrêt inattendu** (plantage ou fermeture forcée) : la session précédente n'a pas quitté proprement.\n");
            if (liveId != stamp) sb.Append("- Suite du live commencé à la session `").Append(liveId).Append("` (relancé moins de 20 min après).\n");
            var c = LiveConfig.Current ?? new LiveConfig();
            sb.Append("- Réglages : commentateur ").Append(c.commentateur).Append(" (voix ").Append(c.voixCommentateur).Append(")")
              .Append(", inscription par l'arme ").Append(c.inscriptionParArme ? "oui" : "non")
              .Append(", TikTok ").Append(c.tiktok ? "oui (" + c.tiktokSource + ")" : "non")
              .Append(Application.isEditor ? ", **dans l'éditeur (test)**" : "").Append(".\n\n");

            // ---------- Key numbers ----------
            sb.Append("## Les chiffres clés\n\n");
            sb.Append("| | |\n|---|---|\n");
            sb.Append("| Spectateurs vus (uniques) | **").Append(seen).Append("** dont ").Append(newcomers).Append(" à leur premier live, ")
              .Append(seen - newcomers).Append(" déjà venus |\n");
            sb.Append("| Ont écrit dans le chat | ").Append(wrote).Append(" (").Append(Pct(wrote, seen)).Append(" des vus) |\n");
            sb.Append("| Se sont inscrits (ont joué) | ").Append(joined).Append(" (").Append(played).Append(" ont fini au moins une manche) |\n");
            sb.Append("| Messages | ").Append(totMsgs).Append(" (").Append(F1(totMsgs / minutesLive)).Append(" par minute) |\n");
            sb.Append("| Likes | ").Append(totLikes).Append(" |\n");
            sb.Append("| Cadeaux | ").Append(totGifts).Append(" (").Append(totCoins).Append(" pièces, ").Append(bigGifts).Append(" de 500 pièces ou plus), ")
              .Append(totSpectacles).Append(" spectacles |\n");
            sb.Append("| Follows / partages / fan club / abonnements | ").Append(totFollows).Append(" / ").Append(totShares).Append(" / ")
              .Append(totFanClub).Append(" / ").Append(totSubs).Append(" |\n");
            sb.Append("| Manches jouées | ").Append(done.Count).Append(" : le chat en gagne ").Append(chatWins).Append(", le Patron ")
              .Append(patronWins).Append(" (**").Append(Pct(patronWins, done.Count)).Append(" pour le Patron**) |\n");
            sb.Append("| Fluidité | ").Append(fpsMinutes > 0 ? F0(fpsSum / fpsMinutes) : "–").Append(" images/s en moyenne, pire image ")
              .Append(F0(worstFrameMs)).Append(" ms |\n\n");

            // ---------- Hours ----------
            var allHours = new List<HourStat>(hours);
            bool hourOpen = !closed && hour != null && hour.minutes > 0 && !hours.Contains(hour);
            if (hourOpen)
            {
                hour.uniques = hourActive.Count;
                hour.chatters = hourChatters.Count;
                allHours.Add(hour);
            }
            if (allHours.Count > 0)
            {
                sb.Append("## Heure par heure\n\n");
                sb.Append("| Heure | Minutes | Spectateurs actifs | Ont écrit | Messages/min | Inscriptions | Pièces | Manches (chat gagne) |\n");
                sb.Append("|---|---|---|---|---|---|---|---|\n");
                foreach (var h in allHours)
                    sb.Append("| ").Append(h.start.ToString("HH", Fr)).Append(" h | ").Append(h.minutes).Append(" | ").Append(h.uniques)
                      .Append(" | ").Append(h.chatters).Append(" | ").Append(F1(h.msgs / Mathf.Max(1f, h.minutes))).Append(" | ").Append(h.joins)
                      .Append(" | ").Append(h.coins).Append(" | ").Append(h.rounds).Append(" (").Append(h.chatWins).Append(") |\n");
                var full = allHours.Where(h => h.minutes >= 20).ToList();
                if (full.Count >= 2)
                {
                    var best = full.OrderByDescending(h => h.msgs / (float)h.minutes).First();
                    var worst = full.OrderBy(h => h.msgs / (float)h.minutes).First();
                    sb.Append("\nMeilleure heure : **").Append(best.start.ToString("HH", Fr)).Append(" h** (")
                      .Append(F1(best.msgs / (float)best.minutes)).Append(" messages/min, ").Append(best.uniques).Append(" actifs). ")
                      .Append("Plus creuse : **").Append(worst.start.ToString("HH", Fr)).Append(" h** (")
                      .Append(F1(worst.msgs / (float)worst.minutes)).Append(" messages/min).\n");
                }
                sb.Append('\n');
            }

            // ---------- Weapons ----------
            if (weaponPicks.Count > 0 || weaponHolders.Count > 0)
            {
                sb.Append("## Les armes\n\n| Arme | Choisie au début des manches | Tenue à la fin | Tués par joueur |\n|---|---|---|---|\n");
                foreach (var fam in Candidate.Families.Concat(weaponPicks.Keys).Concat(weaponHolders.Keys).Distinct())
                {
                    weaponPicks.TryGetValue(fam, out int picks);
                    weaponHolders.TryGetValue(fam, out int holders);
                    weaponKills.TryGetValue(fam, out int kills);
                    string title = Candidate.FamilyTitle(fam);
                    sb.Append("| ").Append(title.Length > 0 ? title : fam).Append(" | ").Append(picks).Append(" | ").Append(holders).Append(" | ")
                      .Append(holders > 0 ? F1(kills / (float)holders) : "–").Append(" |\n");
                }
                sb.Append('\n');
            }

            // ---------- The Patron ----------
            if (done.Count > 0)
            {
                sb.Append("## Le Patron\n\n");
                sb.Append("- Le Patron gagne **").Append(Pct(patronWins, done.Count)).Append("** des manches ; ").Append(lostInShow)
                  .Append(" perdues avant même son arrivée (tout le chat K.O. pendant le show).\n");
                sb.Append("- Durée moyenne d'une manche : ").Append(F0(done.Average(r => r.duration))).Append(" s (inscriptions ")
                  .Append(F0(done.Average(r => r.ins))).Append(" s, show ").Append(F0(done.Average(r => r.show))).Append(" s, Patron ")
                  .Append(F0(done.Average(r => r.patron))).Append(" s). Niveau du Patron atteint : ").Append(done.Max(r => r.patronLevel)).Append(".\n");
                sb.Append("- Selon le nombre de candidats : ");
                var buckets = new[] { (1, 3, "1 à 3"), (4, 8, "4 à 8"), (9, 16, "9 à 16"), (17, 999, "17 et plus") };
                bool firstBucket = true;
                foreach (var (lo, hi, label) in buckets)
                {
                    var b = done.Where(r => r.candidatesAtShow >= lo && r.candidatesAtShow <= hi).ToList();
                    if (b.Count == 0) continue;
                    if (!firstBucket) sb.Append(" ; ");
                    firstBucket = false;
                    sb.Append(label).Append(" : ").Append(b.Count).Append(" manches, Patron ").Append(Pct(b.Count(r => !r.chatWon), b.Count));
                }
                sb.Append(".\n\n");
            }

            // ---------- Loyalty ----------
            sb.Append("## Fidélité\n\n");
            sb.Append("- Joueurs qui ont fini 1 manche : ").Append(once).Append(", 2 manches : ").Append(twice).Append(", 3 ou plus : ")
              .Append(threePlus).Append(" (").Append(Pct(twice + threePlus, played)).Append(" reviennent pour une 2e manche).\n");
            if (neverSpot > 0) sb.Append("- ").Append(neverSpot).Append(" inscrits n'ont fini aucune manche (file d'attente, ou partis avant la fin).\n");
            if (delays.Count > 0)
                sb.Append("- Entre leur arrivée et leur premier message : ").Append(F0(delays[delays.Count / 2])).Append(" s (médiane, ")
                  .Append(delays.Count).Append(" spectateurs vus avant d'écrire).\n");
            sb.Append("- Déjà venus à un autre live : ").Append(seen - newcomers).Append(" sur ").Append(seen).Append(" (").Append(Pct(seen - newcomers, seen)).Append(").\n\n");

            // ---------- Commentator ----------
            var kindRows = kinds.Where(k => k.Value.count > 0).OrderByDescending(k => k.Value.count).ToList();
            if (kindRows.Count > 0)
            {
                sb.Append("## Le commentateur : quelles phrases font écrire ?\n\n");
                sb.Append("Messages du chat dans les 20 s après la phrase, comparés aux 20 s habituelles juste avant (moyenne de la minute précédente). ")
                  .Append("Un effet au-dessus de x1,2 = la phrase fait écrire. Deux phrases proches se partagent les mêmes messages.\n\n");
                sb.Append("| Sorte | Phrases | Messages après (moy.) | Habituel (moy.) | Effet |\n|---|---|---|---|---|\n");
                foreach (var k in kindRows)
                    sb.Append("| ").Append(k.Key).Append(" | ").Append(k.Value.count).Append(" | ").Append(F1(k.Value.after / k.Value.count))
                      .Append(" | ").Append(F1(k.Value.baseline / k.Value.count)).Append(" | x").Append(F1(Lift(k.Value))).Append(" |\n");
                var ctaRows = ctaIds.Where(k => k.Value.count >= 2).OrderByDescending(k => Lift(k.Value)).Take(8).ToList();
                if (ctaRows.Count > 0)
                {
                    sb.Append("\nLes invitations à jouer (texte du bandeau), de la plus efficace à la moins efficace :\n\n");
                    foreach (var k in ctaRows)
                        sb.Append("- x").Append(F1(Lift(k.Value))).Append(" « ").Append(k.Key.Replace("|", "/")).Append(" » (").Append(k.Value.count).Append(" fois)\n");
                }
                sb.Append('\n');
            }

            // ---------- Quiet periods ----------
            var quiet = QuietPeriods(5);
            sb.Append("## Moments calmes\n\n");
            if (quiet.Count == 0) sb.Append("Aucun silence du chat de 5 minutes ou plus.\n\n");
            else
            {
                sb.Append("Le chat n'a rien écrit pendant 5 minutes ou plus ").Append(quiet.Count).Append(" fois :\n\n");
                foreach (var q in quiet.Take(12))
                    sb.Append("- ").Append(q.from.ToString("HH:mm", Fr)).Append(" – ").Append(q.to.ToString("HH:mm", Fr)).Append(" (")
                      .Append(q.length).Append(" min").Append(q.sourceSilent ? ", TikTok ne recevait plus rien non plus" : "").Append(")\n");
                sb.Append('\n');
            }

            // ---------- Connection & errors ----------
            sb.Append("## Connexion et erreurs\n\n");
            sb.Append("- TikTok : ").Append(disconnects).Append(" coupure(s), ").Append(reconnects).Append(" reconnexion(s), ").Append(silentMinutes)
              .Append(" minute(s) sans rien recevoir depuis plus de 2 min.\n");
            int errs = errors + exceptions;
            sb.Append("- Erreurs du jeu : ").Append(errs).Append(" (dont ").Append(exceptions).Append(" exceptions), avertissements : ").Append(warnings)
              .Append(", voix relancée ").Append(voiceRestarts).Append(" fois").Append(voiceGaveUp > 0 ? ", voix abandonnée " + voiceGaveUp + " fois" : "").Append(".\n");
            List<KeyValuePair<string, int>> topErrors;
            lock (errLock) topErrors = errorKinds.OrderByDescending(e => e.Value).Take(5).ToList();
            foreach (var e in topErrors) sb.Append("  - ").Append(e.Value).Append(" x `").Append(e.Key.Replace("`", "'")).Append("`\n");
            if (writeFailures > 0) sb.Append("- Écritures de ce fichier ratées : ").Append(writeFailures).Append(".\n");
            sb.Append('\n');

            // ---------- Top 10 ----------
            var top = viewers.Values.Where(v => v.msgs > 0 || v.rounds > 0 || v.coins > 0)
                .OrderByDescending(v => v.rounds * 3 + v.msgs + v.coins / 10).Take(10).ToList();
            if (top.Count > 0)
            {
                sb.Append("## Les 10 plus actifs\n\n| Pseudo | Manches | Messages | Likes | Pièces | Nouveau |\n|---|---|---|---|---|---|\n");
                foreach (var v in top)
                    sb.Append("| ").Append(CleanName(v.name)).Append(" | ").Append(v.rounds).Append(" | ").Append(v.msgs).Append(" | ").Append(v.likes)
                      .Append(" | ").Append(v.coins).Append(" | ").Append(v.newcomer ? "oui" : "").Append(" |\n");
                sb.Append('\n');
            }

            // ---------- Hints ----------
            sb.Append("## À améliorer\n\n");
            var hints = Hints(done, patronWins, lostInShow, quiet, seen, wrote, played, once, joined, neverSpot, minutesLive);
            if (hints.Count == 0) sb.Append("- Rien d'alarmant dans les chiffres. Comparer avec les autres lives : `node Tools/RapportLives/rapport.js`.\n");
            foreach (var h in hints.Take(5)) sb.Append("- ").Append(h).Append('\n');
            return sb.ToString();
        }

        static float Lift(KindStat k) => k.after / Mathf.Max(k.baseline, 0.5f * k.count);

        static string Duration(float minutes)
        {
            int m = Mathf.RoundToInt(minutes);
            return m >= 60 ? $"{m / 60} h {m % 60:00}" : $"{m} min";
        }

        struct Quiet
        {
            public DateTime from, to;
            public int length;
            public bool sourceSilent;
        }

        /// <summary>Runs of minutes with no message, at least <paramref name="min"/> long (the minute history).</summary>
        List<Quiet> QuietPeriods(int min)
        {
            var list = new List<Quiet>();
            int run = 0;
            bool silent = false;
            for (int i = 0; i <= minutes.Count; i++)
            {
                bool still = i < minutes.Count && minutes[i].msgs == 0;
                if (still)
                {
                    run++;
                    silent |= minutes[i].silentSource;
                    continue;
                }
                if (run >= min)
                    list.Add(new Quiet { from = minutes[i - run].at, to = minutes[i - 1].at.AddMinutes(1), length = run, sourceSilent = silent });
                run = 0;
                silent = false;
            }
            return list.OrderByDescending(q => q.length).ToList();
        }

        /// <summary>The "à améliorer" rules, most useful first.</summary>
        List<string> Hints(List<RoundStat> done, int patronWins, int lostInShow, List<Quiet> quiet, int seen, int wrote, int played,
                           int once, int joined, int neverSpot, float minutesLive)
        {
            var h = new List<string>();
            int errs = errors + exceptions;
            if (restarted)
                h.Add("**Le jeu a été relancé après un arrêt inattendu** : regarder `relances.log` et la fin de `Player-prev.log` pour trouver la cause.");
            if (done.Count >= 5)
            {
                float p = patronWins / (float)done.Count;
                if (p > 0.7f)
                    h.Add($"**Le Patron gagne trop** ({Mathf.RoundToInt(p * 100)} % des manches) : le chat se décourage. Baisser `patronHardness` (LiveRound, {(LiveRound.Instance ? LiveRound.Instance.patronHardness : 1.2f):0.00}) ou rendre les likes plus forts.");
                else if (p < 0.25f)
                    h.Add($"**Le Patron perd presque toujours** ({Mathf.RoundToInt(p * 100)} % de victoires) : pas de suspense. Monter un peu `patronHardness`.");
                if (lostInShow > done.Count * 0.3f)
                    h.Add($"{lostInShow} manches sur {done.Count} perdues **avant l'arrivée du Patron** : le show est trop dur (ennemis, hordes) pour le nombre de joueurs.");
            }
            if (quiet.Count > 0)
            {
                var q = quiet[0];
                h.Add($"Le chat s'est tu **{quiet.Count} fois plus de 5 min** (le plus long : {q.from:HH:mm}–{q.to:HH:mm}, {q.length} min" +
                      (q.sourceSilent ? ", TikTok ne recevait rien : live sans spectateurs ou TikFinity décroché ?" : "") +
                      ") : prévoir un moment automatique quand personne n'écrit depuis 2 min (mini-défi, question, arène vide plus animée).");
            }
            if (played >= 8 && once > played * 0.6f)
                h.Add($"**{Mathf.RoundToInt(100f * once / played)} % des joueurs ne font qu'une manche** : donner une raison de rester (récompense à la 2e manche, rappel de la couronne, manche plus courte ?).");
            if (seen >= 20 && wrote < seen * 0.15f)
                h.Add($"**{Mathf.RoundToInt(100f * (seen - wrote) / seen)} % des spectateurs regardent sans écrire** : l'invitation « écris ton arme » doit être plus visible ou plus souvent dite.");
            if (joined >= 10 && neverSpot > joined * 0.2f)
                h.Add($"{neverSpot} inscrits sur {joined} n'ont fini aucune manche : file d'attente trop longue (monter `maxCandidates`) ou ils partent avant la fin de la manche.");
            var ranked = kinds.Where(k => k.Value.count >= 5).Select(k => (k.Key, lift: Lift(k.Value))).OrderByDescending(k => k.lift).ToList();
            if (ranked.Count >= 2 && ranked[0].lift >= 1.3f && ranked[ranked.Count - 1].lift <= 0.9f)
                h.Add($"Les phrases « {ranked[0].Key} » font écrire (x{F1(ranked[0].lift)}), les « {ranked[ranked.Count - 1].Key} » non (x{F1(ranked[ranked.Count - 1].lift)}) : garder les premières, réécrire ou espacer les secondes.");
            if (disconnects > 0 || silentMinutes > 15)
                h.Add($"Connexion TikTok : {disconnects} coupure(s), {silentMinutes} min sans rien recevoir : vérifier que TikFinity reste ouvert et connecté au live.");
            if (fpsMinutes > 5 && fpsSum / fpsMinutes < 55f)
                h.Add($"Le jeu tourne à {F0(fpsSum / fpsMinutes)} images/s en moyenne (60 voulu) : fermer les programmes inutiles sur le PC du live.");
            if (errs > 0)
                h.Add($"{errs} erreur(s) dans le jeu : envoyer `Player.log` (dossier du jeu dans AppData\\LocalLow) pour correction.");
            if (voiceRestarts > 3) h.Add($"La voix du commentateur a été relancée {voiceRestarts} fois : regarder les lignes « voix interrompue » de `Player.log`.");
            if (minutesLive > 60 && totGifts == 0 && seen >= 20) h.Add("Aucun cadeau en plus d'une heure : montrer plus clairement ce que fait un petit cadeau (la rose).");
            return h;
        }
    }
}
