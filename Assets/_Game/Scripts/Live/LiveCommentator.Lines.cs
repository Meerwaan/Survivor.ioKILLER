using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survivor
{
    /// <summary>
    /// WHAT the commentator says and WHEN (Docs/ModeLive.md 21.2): the show host of an unattended live. Few lines, short,
    /// with air between them; each kind of line (thanks, streaks, calls to action...) rests a while after it is said;
    /// thanks are pooled into one line every minute or so; and when nothing happens, the voice invites the chat to play
    /// (write a weapon, tap, heal, duel, follow, share). Never asks for gifts, never promises anything for one.
    /// The pacing machinery (queue, budget, gaps) lives in LiveCommentator.cs.
    /// </summary>
    public partial class LiveCommentator
    {
        // ---------- Kinds: how long a kind of line rests after it is said ----------

        struct KindInfo
        {
            public float rest;
            /// <summary>Also marked when this kind is said (a giant gift's "merci" counts as the minute's thanks).</summary>
            public string family;
            /// <summary>Stays quiet while its family rests too (else it only marks it).</summary>
            public bool waitsFamily;
            public KindInfo(float rest, string family = null, bool waitsFamily = false)
            {
                this.rest = rest;
                this.family = family;
                this.waitsFamily = waitsFamily;
            }
        }

        static readonly Dictionary<string, KindInfo> Kinds = new()
        {
            { "phase", new KindInfo(0f) },
            { "result", new KindInfo(0f) },
            { "mvp", new KindInfo(0f) },
            { "alldown", new KindInfo(20f) },
            { "audimat", new KindInfo(90f) },
            { "stake", new KindInfo(11f) },
            { "finale", new KindInfo(0f) }, // he wavers, ten seconds left: always said
            { "tease", new KindInfo(100f) },
            // The chat's support: one pooled "merci" a minute at most; big gifts still get their own line.
            { "thanks", new KindInfo(55f) },
            { "supporters", new KindInfo(300f, "thanks", true) },
            { "giant", new KindInfo(40f, "thanks", true) },
            { "sub", new KindInfo(20f, "thanks") },
            { "spectacle", new KindInfo(10f, "thanks") },
            { "star", new KindInfo(0f, "thanks") },
            { "raid", new KindInfo(0f) },
            { "fan", new KindInfo(90f) },
            // Calls to action.
            { "welcome", new KindInfo(100f) },
            { "cta", new KindInfo(25f) },
            { "empty", new KindInfo(55f) },
            { "quiet", new KindInfo(70f) },
            { "social", new KindInfo(300f) },
            // The players against each other.
            { "streak", new KindInfo(45f) },
            { "leader", new KindInfo(40f) },
            { "duel", new KindInfo(45f) },
            { "ticket", new KindInfo(0f) },
            { "recap", new KindInfo(60f) },
            { "record", new KindInfo(90f) },
            { "crown", new KindInfo(150f) },
        };

        float Rest(string kind) =>
            (Kinds.TryGetValue(kind, out var k) ? k.rest : kindRestDefault) * (CurrentMode == Mode.Discret ? 1.5f : 1f);

        bool Resting(string kind, float now)
        {
            if (kind == null) return false;
            if (kindAt.TryGetValue(kind, out float at) && now - at < Rest(kind)) return true;
            return Kinds.TryGetValue(kind, out var k) && k.waitsFamily && k.family != null && Resting(k.family, now);
        }

        void MarkKind(string kind, float now)
        {
            if (kind == null) return;
            if (kindAt.Count > 64) kindAt.Clear(); // a fixed small set; a guard all the same
            kindAt[kind] = now;
            if (Kinds.TryGetValue(kind, out var k) && k.family != null) kindAt[k.family] = now;
        }

        // ---------- State ----------

        [Tooltip("The pooled thanks (gifts, follows, shares, fan club): said once the pool is quiet this long (s), or this long after its first entry.")]
        public float poolQuiet = 3f, poolMax = 8f;
        [Tooltip("A pool older than this (s) without being said is forgotten (the names are stale).")]
        public float poolStale = 150f;
        [Tooltip("No comment for this long (s) during the show: the chat is quiet, the voice invites it.")]
        public float quietChat = 35f;

        enum Support { Gift, Follow, Share, Club }

        class Pool
        {
            public readonly List<LiveViewer> named = new(2);
            public readonly HashSet<string> ids = new();
            public int extra, gifts, follows, shares, clubs;
            public float first, last;
            public bool Empty => named.Count == 0 && extra == 0;
            public void Clear()
            {
                named.Clear();
                ids.Clear();
                extra = gifts = follows = shares = clubs = 0;
            }
        }

        readonly Pool pool = new();
        readonly Dictionary<string, float> thankedAt = new();

        // Newcomers (opened the live, not playing yet): counted for the next welcome.
        int arrivals;
        LiveViewer arrivedOne;
        // LiveHUD's supporter line waiting for room.
        string fanText, fanKind;
        float fanAt;
        float lastComment = -999f;

        // The round, watched.
        bool wasAllDown, saidLowHp, saidLastSeconds, saidMidFight, saidInscriptionCall, saidShowCall, saidTease, saidQuiet;
        int stakeSaid = -1, stakeSeen = -1, lastTotal = -1, callTurn, showTurn, emptyTurn, quietTurn;
        float stakeSince, nextStakeLine, phaseAt, lastAudimat;

        void SubscribeLines()
        {
            LiveEvents.Arrived += OnArrived;
            LiveEvents.Commented += OnCommented;
            LiveEvents.Gifted += OnGifted;
            LiveEvents.Followed += OnFollowed;
            LiveEvents.Shared += OnShared;
            LiveEvents.JoinedFanClub += OnFanClub;
            LiveEvents.Subscribed += OnSubscribed;
            LiveEvents.Raided += OnRaided;
            LiveHUD.FanAnnounced += OnFanAnnounced;
        }

        void UnsubscribeLines()
        {
            LiveEvents.Arrived -= OnArrived;
            LiveEvents.Commented -= OnCommented;
            LiveEvents.Gifted -= OnGifted;
            LiveEvents.Followed -= OnFollowed;
            LiveEvents.Shared -= OnShared;
            LiveEvents.JoinedFanClub -= OnFanClub;
            LiveEvents.Subscribed -= OnSubscribed;
            LiveEvents.Raided -= OnRaided;
            LiveHUD.FanAnnounced -= OnFanAnnounced;
        }

        static bool ByWeapon => LiveRound.JoinByWeapon;
        static string WriteToPlay => ByWeapon ? "écrivez votre arme" : "écrivez dans le chat";
        static string StripJoin => ByWeapon ? "ÉCRIS TON ARME POUR JOUER" : "ÉCRIS DANS LE CHAT POUR JOUER";

        // ---------- The round's moments ----------

        void OnPhase(LivePhase phase)
        {
            var r = hooked;
            if (!r) return;
            float now = Time.unscaledTime;
            phaseAt = now;
            wasAllDown = false;
            saidLowHp = saidLastSeconds = saidMidFight = saidInscriptionCall = saidShowCall = saidTease = saidQuiet = false;
            stakeSaid = stakeSeen = -1;
            nextStakeLine = 0f;
            lastTotal = r.Total;
            // A new moment: what waited for the last one is stale.
            queue.RemoveAll(l => l.priority < Top);
            switch (phase)
            {
                case LivePhase.Inscriptions: Opening(r, now); break;
                case LivePhase.Show: ShowStarts(r); break;
                case LivePhase.Patron: PatronArrives(r); break;
            }
        }

        void Opening(LiveRound r, float now)
        {
            int n = r.Round;
            if (n <= 1)
            {
                Push(ByWeapon
                    ? "Bienvenue sur SURVIS ! Pour jouer, écrivez votre arme dans le chat : pompe, revolver, machette ou tesla."
                    : "Bienvenue sur SURVIS ! Écrivez dans le chat pour jouer.", High, "phase", true, "phase", StripJoin);
                MarkKind("welcome", now); // the rule was just said
                return;
            }
            if (n % 3 == 1)
            {
                Push($"Manche {n} ! {Score(r)} Pour jouer, {(ByWeapon ? "écrivez pompe, revolver, machette ou tesla" : "écrivez dans le chat")}.", High, "phase", false, "phase", StripJoin);
                MarkKind("welcome", now);
                return;
            }
            string score = ScoreNumbers(r);
            string line = r.LastChatWon
                ? Pick("open.won",
                    $"Manche {n} ! Le Patron revient, et il est vexé. {WriteToPlay.Cap()} !",
                    $"Manche {n} ! {score} Le Patron veut sa revanche.",
                    $"Manche {n} ! On remet ça ? {WriteToPlay.Cap()} !",
                    $"Manche {n} ! Le Patron a réajusté sa cravate. Qui entre dans l'arène ?")
                : Pick("open.lost",
                    $"Manche {n}, c'est la revanche ! {WriteToPlay.Cap()} !",
                    $"Manche {n} ! {score} On se venge ?",
                    $"Manche {n} ! Le Patron fanfaronne déjà. Qui vient le faire taire ?",
                    $"Manche {n} ! Plus on est nombreux, plus il tombe vite. {WriteToPlay.Cap()} !");
            Push(line, High, "phase", false, "phase");
        }

        void ShowStarts(LiveRound r)
        {
            string line = (r.Round % 2 == 1)
                ? Pick("show.rule",
                    "C'est parti ! Si votre perso tombe, écrivez dans le chat pour le relever.",
                    "Que le show commence ! Tapotez l'écran, votre perso tire plus vite.",
                    "Action ! Un message dans le chat, et votre perso se relève.")
                : Pick("show",
                    "Que le show commence !",
                    "C'est parti !",
                    "Lumières, caméra, action !",
                    "Moteur, ça tourne !",
                    "Le show commence, bonne chance à tous !");
            Push(line, High, "phase", true, "phase");
        }

        void PatronArrives(LiveRound r)
        {
            string line;
            if (r.PatronWins > r.ChatWins)
                line = Pick("patron.behind",
                    $"Voilà le Patron ! Il mène {r.PatronWins} à {r.ChatWins}, on égalise ?",
                    "Le Patron arrive, sûr de lui. Likez pour lui faire ravaler son sourire !");
            else
                line = Pick("patron",
                    "Le Patron entre dans l'arène ! Likez et écrivez, sinon il gagne !",
                    "Voilà le Patron ! Tapotez l'écran, tous ensemble !",
                    "Le Patron descend en personne ! Sans vos likes, il gagne !",
                    "Attention, le Patron arrive ! Tout le monde tapote !",
                    "Le Patron est là, costume impeccable. À vos likes pour le froisser !");
            Push(line, High, "phase", true, "phase");
        }

        void OnRoundEnded(bool chatWon)
        {
            var r = hooked;
            if (!r) return;
            // ONE line: the result, the score, then the crowned one (a second line would wait out the silence and expire).
            string score = ScoreNumbers(r);
            var mvp = r.LastMvp;
            string king = mvp && mvp.Viewer != null ? Spoken(mvp.Viewer) : null;
            string crown = king != null ? Pick("mvp", $"La couronne pour {king} !", $"{king} prend la couronne !", $"Couronne pour {king} !") : null;
            string line = chatWon
                ? $"{Pick("win", "Le chat gagne !", "Victoire du chat !", "Le Patron est tombé !", "Bravo le chat, il est à terre !")} {score} {(r.NewRecord ? "Nouveau record !" : "")} {crown ?? Pick("win.tail", $"Le Patron passe niveau {r.PatronLevel}.", "Il reviendra plus fort.")}"
                : $"{Pick("lose", "Le Patron gagne cette manche.", "Le Patron s'en sort, cette fois.", "Raté, le Patron gagne.", "Le Patron gagne, mais pas pour longtemps.")} {score} {crown ?? Pick("lose.tail", "Revanche dans quelques secondes !", "On se rattrape tout de suite !")}";
            Push(line, Top, "result", false, "result");
        }

        static string ScoreNumbers(LiveRound r)
        {
            int c = r.ChatWins, p = r.PatronWins;
            if (c == p) return $"{c} partout.";
            return c > p ? $"Le chat mène {c} à {p}." : $"Le Patron mène {p} à {c}.";
        }

        static string Score(LiveRound r) => r.ChatWins + r.PatronWins == 0 ? "" : ScoreNumbers(r);

        // ---------- Polled (every frame, from Update) ----------

        /// <summary>The moments no event announces, and the calls to action when nothing else is said.</summary>
        void Watch(LiveRound r, float now)
        {
            float inPhase = now - phaseAt;
            switch (r.Phase)
            {
                case LivePhase.Inscriptions: WatchInscriptions(r, now, inPhase); break;
                case LivePhase.Show: WatchShow(r, now, inPhase); break;
                case LivePhase.Patron: WatchPatron(r, now); break;
            }
            lastTotal = r.Total;
            if (!r.Fighting) lastAudimat = 0f;
            WelcomeNewcomers(r, now);
            WatchFan(r, now);
            FlushPool(now);
        }

        void WatchInscriptions(LiveRound r, float now, float inPhase)
        {
            int total = r.Total;
            // The arena is empty (the inscriptions wait for a first player): explain how to play, now and then.
            if (total == 0)
            {
                if (inPhase > 8f && !Resting("empty", now) && Room(Normal, now, true)) EmptyArena(now);
                return;
            }
            // The first one in an empty arena: named, and the others invited.
            if (lastTotal == 0 && Room(Normal, now))
            {
                LiveViewer first = null;
                foreach (var c in Candidate.All)
                    if (c && c.Viewer != null) { first = c.Viewer; break; }
                string name = Spoken(first);
                Push(name != null
                    ? Pick("first", $"{name} ouvre le bal ! Qui vient l'aider ?", $"Premier joueur : {name} ! Qui le rejoint ?")
                    : "Un premier joueur ! Qui le rejoint ?", Normal, "cta", false, "first", StripJoin);
                return;
            }
            // One call a round, in the last seconds of the inscriptions.
            if (!saidInscriptionCall && r.TimeLeft <= 12f && r.TimeLeft > 4f && Room(Normal, now))
            {
                saidInscriptionCall = true;
                InscriptionCall(r, now);
            }
        }

        void EmptyArena(float now)
        {
            int turn = emptyTurn++ % 6;
            string line, strip = StripJoin;
            if (!ByWeapon)
                line = Pick("empty.free",
                    "L'arène est vide ! Écrivez dans le chat pour jouer, c'est gratuit.",
                    "Ici, c'est vous qui jouez ! Un message dans le chat, et votre perso entre dans l'arène.",
                    "Le Patron attend un adversaire. Écrivez dans le chat pour le défier !");
            else switch (turn)
            {
                case 0: line = "L'arène est vide ! Le premier qui écrit son arme lance la partie."; strip = "LE PREMIER QUI ÉCRIT SON ARME LANCE LA PARTIE"; break;
                case 1: line = "Comment jouer ? Écrivez pompe, revolver, machette ou tesla dans le chat. Votre perso entre dans l'arène."; strip = "ÉCRIS : POMPE · REVOLVER · MACHETTE · TESLA"; break;
                case 2: line = "Le Patron attend un adversaire. Écrivez pompe dans le chat pour le défier !"; break;
                case 3: line = "Ici, c'est le chat qui joue ! Une arme dans le chat, et vous êtes dans le jeu. C'est gratuit."; break;
                case 4: line = "Vos likes rendent votre perso plus fort, vos messages le soignent. Il ne manque que vous : écrivez votre arme !"; break;
                default:
                    if (!Resting("social", now))
                    {
                        line = "Le show vous plaît ? Abonnez-vous, et revenez défier le Patron quand vous voulez.";
                        strip = null;
                        MarkKind("social", now);
                    }
                    else line = "Le Patron s'ennuie tout seul... Écrivez machette, revolver, pompe ou tesla pour jouer !";
                    break;
            }
            // DISCRET keeps this one: an empty arena with a silent voice is a dead live.
            Push(line, CurrentMode == Mode.Discret ? High : Normal, "empty", true, "empty", strip);
        }

        void InscriptionCall(LiveRound r, float now)
        {
            int total = r.Total, room = r.maxCandidates - total;
            if (room <= 0)
            {
                Push(Pick("full", $"Arène pleine ! {WriteToPlay.Cap()} quand même, vous entrez à la manche suivante.",
                    "Complet ! Écrivez quand même, la file d'attente passe à la manche suivante."), Normal, "cta", false, "cta", "ARÈNE PLEINE · ÉCRIS POUR LA FILE D'ATTENTE");
                return;
            }
            if (room <= 5 && total >= 8)
            {
                Push(room == 1 ? $"Plus qu'une place dans l'arène ! {WriteToPlay.Cap()} !" : $"Plus que {room} places dans l'arène ! {WriteToPlay.Cap()} !",
                    Normal, "cta", false, "cta", room == 1 ? "PLUS QU'UNE PLACE · " + StripJoin : $"PLUS QUE {room} PLACES · " + StripJoin);
                return;
            }
            // Turn through the ideas; skip the ones that don't fit this round.
            for (int tries = 0; tries < 5; tries++)
            {
                int turn = callTurn++ % 5;
                if (turn == 0 && ByWeapon && MinorityCall(total)) return;
                if (turn == 1 && ByWeapon && WarCall()) return;
                if (turn == 2 && total >= 4 && !Resting("duel", now))
                {
                    Push(Pick("duel.call", "Un rival dans l'arène ? Écrivez duel, puis son pseudo !", "Envie d'un face à face ? Écrivez duel et le pseudo de votre adversaire !"),
                        Normal, "cta", false, "cta", "ÉCRIS « DUEL @PSEUDO » POUR DÉFIER UN JOUEUR");
                    return;
                }
                if (turn == 3 && r.Crowned && r.Crowned.Viewer != null && Spoken(r.Crowned.Viewer) is string king && !Resting("crown", now))
                {
                    Push(Pick("crown", $"{king} porte la couronne. Qui va la lui prendre ?", $"Tout le monde veut la couronne de {king} !"), Normal, "crown", false, "crown");
                    return;
                }
                if (turn == 4)
                {
                    Push(Pick("countdown", $"Plus que quelques secondes pour {(ByWeapon ? "écrire votre arme" : "vous inscrire")} !", $"Dernier appel ! {WriteToPlay.Cap()} pour jouer !",
                        $"Ça va commencer ! {WriteToPlay.Cap()} !"), Normal, "cta", false, "cta", "DERNIÈRES SECONDES · " + StripJoin);
                    return;
                }
            }
        }

        static readonly int[] familyCount = new int[4];

        /// <summary>"L'équipe tesla est en minorité, qui vient la sauver ?": the weapon the fewest hold (4 players at least).</summary>
        bool MinorityCall(int total)
        {
            if (total < 4) return false;
            var families = Candidate.Families;
            if (families.Length != familyCount.Length) return false;
            Array.Clear(familyCount, 0, familyCount.Length);
            foreach (var c in Candidate.All)
            {
                if (!c) continue;
                int f = Array.IndexOf(families, c.ChosenFamily);
                if (f >= 0) familyCount[f]++;
            }
            int min = 0;
            for (int i = 1; i < familyCount.Length; i++)
                if (familyCount[i] < familyCount[min]) min = i;
            // Half its fair share or less.
            if (familyCount[min] * families.Length * 2 > total) return false;
            string fam = families[min];
            string withArticle = Candidate.FamilyWithArticle(fam).ToLowerInvariant();
            string strip = $"L'ÉQUIPE {Candidate.FamilyTitle(fam).ToUpperInvariant()} CHERCHE DES JOUEURS · ÉCRIS {fam.ToUpperInvariant()}";
            Push(familyCount[min] == 0
                    ? Pick("minority0", $"Personne ne prend {withArticle} ? Qui ose ?", $"Pas un seul joueur pour {withArticle} ? Écrivez {fam} pour l'essayer !")
                    : Pick("minority", $"L'équipe {fam} est en minorité, qui vient la sauver ?", familyCount[min] == 1 ? $"Un seul joueur dans l'équipe {fam}. Qui le rejoint ?" : $"Seulement {familyCount[min]} dans l'équipe {fam}. Qui les rejoint ?"),
                Normal, "cta", false, "cta", strip);
            return true;
        }

        /// <summary>"L'équipe pompe a gagné la guerre des armes : écrivez pompe pour la rejoindre" (the +1 level is real, LiveRivalry).</summary>
        bool WarCall()
        {
            var rv = LiveRivalry.Instance;
            string w = rv ? rv.WarWinner : "";
            if (string.IsNullOrEmpty(w)) return false;
            Push(Pick("war.call", $"L'équipe {w} a gagné la guerre des armes : un niveau de plus cette manche ! Écrivez {w} pour la rejoindre.",
                    $"Victoire de l'équipe {w} à la guerre des armes ! Qui la rejoint ? Écrivez {w} !"),
                Normal, "cta", false, "cta", $"ÉQUIPE {Candidate.FamilyTitle(w).ToUpperInvariant()} : +1 NIVEAU · ÉCRIS {w.ToUpperInvariant()}");
            return true;
        }

        void WatchShow(LiveRound r, float now, float inPhase)
        {
            if (WatchFight(r, now)) return;
            // Once a show, a little past its middle and only into a silence: one way to play better.
            if (!saidShowCall && inPhase > 22f && SilentFor(now) > 10f && Room(Normal, now))
            {
                saidShowCall = true;
                ShowCall(r, now);
                return;
            }
            // The Patron is coming: a little suspense, into a silence.
            if (!saidTease && r.TimeLeft <= 14f && r.TimeLeft > 6f && SilentFor(now) > 10f && !Resting("tease", now) && Room(Normal, now))
            {
                saidTease = true;
                Push(Pick("tease", "Le Patron arrive dans quelques secondes. Préparez vos likes !", "Dans un instant, le Patron. Échauffez vos doigts !", "J'entends des pas... Le Patron approche !"),
                    Normal, "tease", false, "tease", "LE PATRON ARRIVE · PRÉPAREZ VOS LIKES");
                return;
            }
            // The chat has gone quiet.
            if (!saidQuiet && now - lastComment > quietChat && inPhase > 15f && SilentFor(now) > 12f && !Resting("quiet", now) && Room(Normal, now))
            {
                saidQuiet = true;
                int turn = quietTurn++ % 3;
                if (turn == 2 && r.Total >= r.maxCandidates) turn = 0; // "vous entrez tout de suite": only with a free spot
                string line = turn == 0 ? "Le chat est bien calme... Écrivez, votre perso se soigne !"
                    : turn == 1 ? "Silence dans le chat ? Le Patron adore ça. Écrivez quelque chose !"
                    : $"Vous regardez sans jouer ? {WriteToPlay.Cap()}, vous entrez tout de suite !";
                Push(line, Normal, "quiet", false, "quiet", turn == 2 ? StripJoin : "ÉCRIS DANS LE CHAT : TON PERSO SE SOIGNE");
            }
        }

        void ShowCall(LiveRound r, float now)
        {
            for (int tries = 0; tries < 5; tries++)
            {
                int turn = showTurn++ % 5;
                switch (turn)
                {
                    case 0:
                        Push(Pick("tap", "Tapotez l'écran : plus vous tapotez, plus votre perso tire vite !", "Un conseil : tapotez l'écran, votre perso devient jusqu'à deux fois plus fort !"),
                            Normal, "cta", true, "cta", "TAPOTE L'ÉCRAN : TON PERSO TIRE x2");
                        return;
                    case 1:
                        Push(Pick("heal", "Votre perso est blessé ? Écrivez dans le chat, il se soigne !", "Chaque message dans le chat soigne votre perso !"),
                            Normal, "cta", true, "cta", "ÉCRIS DANS LE CHAT : TON PERSO SE SOIGNE");
                        return;
                    case 2:
                        if (r.Total >= r.maxCandidates) break;
                        Push(Pick("join.show", $"Vous regardez sans jouer ? {WriteToPlay.Cap()}, vous entrez tout de suite !", $"Il reste de la place ! {WriteToPlay.Cap()}, et rejoignez la bagarre !"),
                            Normal, "cta", false, "cta", StripJoin);
                        return;
                    case 3:
                        if (!ByWeapon) break;
                        Push(Pick("swap", "Votre arme ne vous plaît pas ? Écrivez-en une autre, vous changez tout de suite !", "Changez d'arme quand vous voulez : écrivez simplement son nom !"),
                            Normal, "cta", true, "cta", "CHANGE D'ARME : ÉCRIS SON NOM");
                        return;
                    default:
                        if (Resting("social", now)) break;
                        MarkKind("social", now);
                        Push(Pick("share", "Partagez le live : vos partages donnent des niveaux à tout le chat !", "Abonnez-vous pour ne rater aucune manche contre le Patron !"),
                            Normal, "cta", true, "cta", null);
                        return;
                }
            }
        }

        /// <summary>What both fights share: everyone K.O., the audimat. True when something was said.</summary>
        bool WatchFight(LiveRound r, float now)
        {
            bool allDown = r.AllDown;
            bool said = false;
            if (allDown && !wasAllDown && !Resting("alldown", now))
            {
                Push(Pick("alldown", "Tout le chat est K.O. ! Écrivez vite dans le chat pour vous relever !", "Tout le monde à terre ! Un message dans le chat, et vous vous relevez !"),
                    Top, "alldown", true, "alldown");
                said = true;
            }
            wasAllDown = allDown;
            var gifts = LiveGifts.Instance;
            if (gifts)
            {
                float a = gifts.Audimat01;
                if (lastAudimat >= 0.98f && a < 0.2f && !Resting("audimat", now))
                {
                    Push(Pick("audimat", "Audimat au maximum ! Tout le monde se relève !", "Le public en veut plus ! Tout le monde se relève !"), Normal, "audimat", true, "audimat");
                    said = true;
                }
                lastAudimat = a;
            }
            return said;
        }

        void WatchPatron(LiveRound r, float now)
        {
            if (WatchFight(r, now) || !r.PatronAlive) return;
            float hp = r.Patron.HealthFraction;
            if (!saidLowHp && hp <= 0.2f)
            {
                saidLowHp = true;
                Push(Pick("lowhp", "Il vacille ! Achevez-le !", "Plus que quelques coups ! Achevez-le !", "Sa cravate est de travers ! Encore un effort !", "Il est à genoux ! On ne lâche rien !"),
                    High, "stake", true, "finale");
                return;
            }
            if (!saidLastSeconds && r.TimeLeft <= 10f && r.TimeLeft > 3f && hp > 0.05f)
            {
                saidLastSeconds = true;
                Push(Pick("ten", "Dix secondes ! Tout le monde tapote !", "Dix secondes ! C'est maintenant ou jamais, tapotez !"), High, "stake", true, "finale");
                return;
            }

            // The forecast (the same thresholds as the line under his bar), held 2 s, one line every 14 s at most.
            if (r.PatronMeasuring || r.AllDown || saidLowHp) return;
            float o = r.PatronOutlook;
            int stake = o > 1.08f ? 2 : o > 0.95f ? 1 : 0;
            if (stake != stakeSeen)
            {
                stakeSeen = stake;
                stakeSince = now;
            }
            if (stake != stakeSaid && now - stakeSince >= 2f && now >= nextStakeLine)
            {
                stakeSaid = stake;
                nextStakeLine = now + 14f;
                switch (stake)
                {
                    case 2:
                        Push(Pick("escape", "À ce rythme, il s'en sort ! Tapotez l'écran !", "Il va nous échapper ! Likez, likez !", "Il rigole, là ! Tapotez plus fort !"), Normal, "stake", true, "stake");
                        break;
                    case 1:
                        Push(Pick("close", "C'est serré ! Tout le monde tapote !", "Ça se joue à rien ! Encore des likes !", "Suspense total ! Chaque like compte !"), Normal, "stake", true, "stake");
                        break;
                    default:
                        Push(Pick("falls", "Il va tomber, continuez comme ça !", "Le Patron recule ! Ne lâchez rien !", "Il transpire dans son costume ! Continuez !"), Low, "stake", true, "stake");
                        break;
                }
                return;
            }
            // Halfway with nothing said for a while: the stakes, once.
            if (!saidMidFight && r.TimeLeft < 30f && r.TimeLeft > 16f && SilentFor(now) > 12f && Room(Normal, now))
            {
                saidMidFight = true;
                int t = Mathf.RoundToInt(r.TimeLeft / 5f) * 5;
                Push(Pick("midfight", $"Encore {t} secondes ! Likez, écrivez, tout compte !", $"Plus que {t} secondes pour le faire tomber ! Tapotez !"), Normal, "stake", false, "stake");
            }
        }

        // ---------- Newcomers ----------

        void OnArrived(LiveViewer v)
        {
            if (v == null || v.playing || v.joinedOnce) return;
            if (arrivals < 1000) arrivals++;
            if (arrivedOne == null && Spoken(v) != null) arrivedOne = v;
        }

        void OnCommented(LiveViewer v, string text) => lastComment = Time.unscaledTime;

        /// <summary>Viewers keep arriving all day: now and then, a welcome with the one-line rule (never in the Patron's fight).</summary>
        void WelcomeNewcomers(LiveRound r, float now)
        {
            if (arrivals == 0 || r.Phase == LivePhase.Patron || Resting("welcome", now) || SilentFor(now) < 8f) return;
            // An empty arena already explains the rule (EmptyArena).
            if (r.Phase == LivePhase.Inscriptions && r.Total == 0) return;
            if (!Room(Low, now)) return;
            string name = arrivedOne != null && !arrivedOne.playing && Random.value < 0.4f ? Spoken(arrivedOne) : null;
            string line;
            if (!ByWeapon)
                line = name != null ? $"Bienvenue {name} ! Écrivez dans le chat pour jouer." : "Bienvenue aux nouveaux ! Ici, c'est le chat qui joue : écrivez pour entrer dans l'arène.";
            else if (name != null)
                line = Pick("welcome.name", $"Bienvenue {name} ! Écrivez une arme dans le chat pour entrer dans l'arène.", $"Salut {name} ! Pompe, revolver, machette ou tesla : écrivez votre arme pour jouer.");
            else
                line = Pick("welcome",
                    "Bienvenue aux nouveaux ! Pour jouer, écrivez pompe, revolver, machette ou tesla dans le chat.",
                    "Nouveau ici ? Écrivez une arme dans le chat, et votre perso entre dans l'arène !",
                    "Salut les nouveaux ! Ici, c'est le chat qui joue contre le Patron. Écrivez votre arme !",
                    "Bienvenue ! Le jeu est simple : une arme dans le chat, et vous voilà dans l'arène.");
            arrivals = 0;
            arrivedOne = null;
            Push(line, Low, "welcome", name == null, "welcome", StripJoin);
        }

        // ---------- The chat's support ----------

        void OnFollowed(LiveViewer v) => AddToPool(v, Support.Follow);

        void OnShared(LiveViewer v) => AddToPool(v, Support.Share);

        void OnFanClub(LiveViewer v)
        {
            Thanked(v);
            AddToPool(v, Support.Club);
        }

        void OnGifted(LiveGift gift)
        {
            var v = gift?.viewer;
            if (v == null) return;
            float now = Time.unscaledTime;
            // A sub arrives as a banner AND as a gift: thanked once.
            if (thankedAt.TryGetValue(v.id ?? "", out float at) && now - at < 6f) return;
            int tier = LiveGifts.TierOf(gift.TotalCoins);
            string who = Spoken(v) ?? "notre donateur";
            switch (tier)
            {
                case LiveGifts.TierStar:
                    Thanked(v);
                    Push(Pick("star", $"Incroyable ! {who} devient la star du soir !", $"{who} est la star du soir ! Un immense merci !", $"Tapis rouge pour {who}, la star du soir !"),
                        Top, "gift:" + v.id, false, "star");
                    break;
                case LiveGifts.TierBomb:
                    if (Resting("spectacle", now)) { AddToPool(v, Support.Gift); break; }
                    Thanked(v);
                    Push(Pick("bomb", $"Bombardement signé {who} ! Merci !", $"Les bombes tombent sur l'arène ! Merci {who} !", $"Alerte bombardement ! Merci {who} !"),
                        High, "gift:" + v.id, false, "spectacle");
                    break;
                case LiveGifts.TierOrbital:
                    if (Resting("spectacle", now)) { AddToPool(v, Support.Gift); break; }
                    Thanked(v);
                    Push(Pick("orbital", $"Frappe orbitale ! Merci {who} !", $"Le laser de {who} balaie l'arène ! Merci !", $"Frappe orbitale signée {who} !"),
                        High, "gift:" + v.id, false, "spectacle");
                    break;
                case LiveGifts.TierGiant:
                    if (Resting("giant", now)) { AddToPool(v, Support.Gift); break; }
                    Thanked(v);
                    Push(Pick("giant", $"{who} devient géant ! Merci !", $"Merci {who} ! Son perso devient géant !", $"Attention, {who} passe en taille géante ! Merci !"),
                        Normal, "gift:" + v.id, false, "giant");
                    break;
                default:
                    AddToPool(v, Support.Gift);
                    break;
            }
        }

        void OnSubscribed(LiveViewer v, int months)
        {
            float now = Time.unscaledTime;
            Thanked(v);
            if (Resting("sub", now))
            {
                AddToPool(v, Support.Gift);
                return;
            }
            string name = Spoken(v);
            Push(name != null
                    ? Pick("sub", $"{name} s'abonne ! Merci énormément !", $"Merci {name} pour l'abonnement ! Bienvenue sous contrat !")
                    : "Un nouvel abonné ! Merci énormément !",
                High, "gift:" + (v?.id ?? ""), false, "sub");
        }

        void OnRaided(LiveViewer v, int viewers)
        {
            string name = Spoken(v);
            Push((name != null ? $"Raid de {name} ! " : "Un raid ! ") + (ByWeapon ? "Bienvenue à tous ! Écrivez votre arme pour jouer !" : "Bienvenue à tous ! Écrivez dans le chat pour jouer !"),
                Top, "raid", false, "raid", StripJoin);
        }

        /// <summary>LiveHUD's supporter lines: "Merci à nos soutiens : ..." (once in a while) and "x est de retour".</summary>
        void OnFanAnnounced(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            // It comes with the inscriptions' opening line: kept until there is room (WatchFan), the latest one wins.
            fanText = text;
            fanKind = text.StartsWith("Merci", StringComparison.OrdinalIgnoreCase) ? "supporters" : "fan";
            fanAt = Time.unscaledTime;
        }

        void WatchFan(LiveRound r, float now)
        {
            if (fanText == null) return;
            if (now - fanAt > 45f || CurrentMode != Mode.Normal)
            {
                fanText = null;
                return;
            }
            if (r.Phase == LivePhase.Patron || Resting(fanKind, now) || !Room(Low, now)) return;
            Push(fanText, Low, "fan", false, fanKind);
            fanText = null;
        }

        void Thanked(LiveViewer v)
        {
            if (v?.id == null) return;
            if (thankedAt.Count > 256) thankedAt.Clear();
            thankedAt[v.id] = Time.unscaledTime;
        }

        void AddToPool(LiveViewer v, Support what)
        {
            if (v == null || CurrentMode != Mode.Normal) return;
            float now = Time.unscaledTime;
            if (pool.Empty) pool.first = now;
            pool.last = now;
            switch (what)
            {
                case Support.Gift: pool.gifts++; break;
                case Support.Follow: pool.follows++; break;
                case Support.Share: pool.shares++; break;
                default: pool.clubs++; break;
            }
            if (pool.ids.Count >= 500 || !pool.ids.Add(v.id ?? v.name ?? "")) return;
            if (pool.named.Count < 2 && Spoken(v) != null) pool.named.Add(v);
            else pool.extra++;
        }

        /// <summary>One "merci" for everyone of the last minute or so, when there is room (never in the Patron's fight).</summary>
        void FlushPool(float now)
        {
            if (pool.Empty) return;
            if (now - pool.first > poolStale)
            {
                pool.Clear();
                return;
            }
            if (now - pool.last < poolQuiet && now - pool.first < poolMax) return;
            if (Resting("thanks", now) || (hooked && hooked.Phase == LivePhase.Patron) || !Room(Low, now)) return;

            var names = new List<string>(2);
            foreach (var v in pool.named)
                if (Spoken(v) is string n) names.Add(n);
            int extra = pool.extra + (pool.named.Count - names.Count);
            bool onlyClub = pool.clubs > 0 && pool.gifts + pool.follows + pool.shares == 0;
            bool onlyFollow = pool.follows > 0 && pool.gifts + pool.shares + pool.clubs == 0;
            bool onlyGift = pool.gifts > 0 && pool.follows + pool.shares + pool.clubs == 0;
            bool onlyShare = pool.shares > 0 && pool.gifts + pool.follows + pool.clubs == 0;
            int people = names.Count + extra;
            string what = onlyFollow ? (people > 1 ? "pour les follows" : "pour le follow")
                : onlyGift ? (people > 1 ? "pour les cadeaux" : "pour le cadeau")
                : onlyShare ? (people > 1 ? "pour les partages" : "pour le partage")
                : "pour votre soutien";
            pool.Clear();

            string line;
            if (onlyClub)
                line = names.Count == 0
                    ? Pick("club0", "Bienvenue aux nouveaux membres du fan club ! Vous voilà sous contrat.", "Le fan club s'agrandit ! Bienvenue sous contrat.")
                    : Pick("club", $"Bienvenue au fan club, {List(names, extra)} ! Vous voilà sous contrat.", $"{List(names, extra)} {(names.Count + extra > 1 ? "rejoignent" : "rejoint")} le fan club ! Bienvenue sous contrat.");
            else if (names.Count == 0)
                line = Pick("thanks0", $"Merci {what} !", $"Un grand merci {what}, vous êtes au top !", $"Merci {what} ! Le Patron, lui, ne dit jamais merci.");
            else
                line = Pick("thanks", $"Merci {List(names, extra)} {what} !", $"Un grand merci à {List(names, extra)} {what} !", $"Merci {List(names, extra)} ! Le Patron, lui, ne dit jamais merci.");
            Push(line, Low, "thanks", false, "thanks");
        }

        /// <summary>"lea", "lea et max", "lea, max et 3 autres".</summary>
        static string List(List<string> names, int extra)
        {
            if (extra <= 0) return names.Count == 1 ? names[0] : names[0] + " et " + names[1];
            string first = names.Count == 1 ? names[0] : names[0] + ", " + names[1];
            return extra == 1 ? first + " et un autre" : $"{first} et {extra} autres";
        }

        // ---------- Rivalry (LiveRivalry calls Rivalry()) ----------

        void OnRivalry(Note note, LiveViewer a, LiveViewer b, int n, string what)
        {
            string x = Spoken(a), y = Spoken(b);
            switch (note)
            {
                case Note.Streak:
                    // 25 is a bubble on screen; the voice keeps 50 and 100.
                    if (x == null || n < 50) return;
                    if (n >= 100) Push(Pick("streak100", $"Série légendaire pour {x} ! Cent éliminations sans tomber !", $"{x} est une légende ! Cent d'affilée !"), Normal, "streak:" + a.id, false, "streak");
                    else Push(Pick("streak50", $"{x} est inarrêtable ! Série de {n} !", $"Série de {n} pour {x} ! Qui va l'arrêter ?"), Low, "streak:" + a.id, false, "streak");
                    break;
                case Note.StreakEnd:
                    if (x != null && n >= 50) Push(Pick("streakend", $"Fin de la série pour {x}, après {n} éliminations !", $"La série de {x} s'arrête à {n}. Le Patron respire."), Low, "streak:" + a.id, false, "streak");
                    break;
                case Note.Lead:
                    if (x != null) Push(Pick("lead", $"{x} prend la tête !", $"{x} passe en tête du classement !"), Low, "leader", false, "leader");
                    break;
                case Note.Overtake:
                    if (x != null) Push(y != null ? Pick("overtake", $"{x} passe devant {y} !", $"{x} double {y} !") : $"{x} passe en tête !", Low, "leader", false, "leader");
                    break;
                case Note.WantsCrown:
                    if (x != null) Push(y != null ? $"{x} veut la couronne de {y} !" : $"{x} veut la couronne !", Normal, "leader", false, "leader");
                    break;
                case Note.Duel:
                    if (x != null && y != null) Push(Pick("duel", $"Duel ! {x} défie {y} !", $"{x} provoque {y} en duel !"), Normal, "duel:" + a.id, false, "duel");
                    break;
                case Note.DuelWon:
                    if (x != null) Push(y != null ? $"{x} gagne le duel contre {y}, {what} !" : $"{x} gagne son duel, {what} !", Low, "duelwon:" + a.id, false, "duel");
                    break;
                case Note.GoldenTicket:
                    Push(x != null ? $"Ticket d'or pour {x} ! Son perso devient géant !" : "Ticket d'or ! Un perso devient géant !", High, "ticket", false, "ticket");
                    break;
                case Note.WeaponWar:
                    if (!string.IsNullOrEmpty(what)) Push($"{what.Cap()} gagne la guerre des armes !", Low, "war", false, "recap");
                    break;
                case Note.TopTapper:
                    if (x != null) Push(Pick("tapper", $"Roi du tapotage : {x} !", $"Le roi du tapotage, c'est {x} !"), Low, "tapper", false, "recap");
                    break;
                case Note.RecordPerso:
                    if (x != null) Push($"Record perso pour {x} !", Low, "record:" + a.id, false, "record");
                    break;
                // BestStreak: on screen at COUPEZ, the result and the crown are enough for the voice.
            }
        }

        // ---------- Words ----------

        /// <summary>One of the variants, never one of the last two of this group (the last one with only two).</summary>
        string Pick(string group, params string[] variants)
        {
            int n = variants.Length;
            if (n == 1) return variants[0];
            lastVariant.TryGetValue(group, out int packed);
            int a = packed % 100 - 1, b = packed / 100 - 1;
            int i = Random.Range(0, n);
            for (int t = 0; t < 16 && (i == a || (n > 2 && i == b)); t++) i = Random.Range(0, n);
            lastVariant[group] = (i + 1) + (a + 1) * 100;
            return variants[i];
        }
    }

    static class CommentatorText
    {
        /// <summary>First letter in capitals ("écrivez" → "Écrivez").</summary>
        public static string Cap(this string s) =>
            string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
