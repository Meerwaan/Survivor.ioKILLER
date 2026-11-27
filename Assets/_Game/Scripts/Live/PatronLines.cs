using UnityEngine;

namespace Survivor
{
    /// <summary>What the Patron says on his screens (Docs/ModeLive.md 3.4). "{0}" is a viewer's name.</summary>
    public static class PatronLines
    {
        public static readonly string[] Inscriptions =
        {
            "Bienvenue sur MA chaîne.",
            "Nouveaux candidats, nouvelles dettes.",
            "Inscrivez-vous. Le Patron s'occupe du reste.",
            "Le Patron vous remercie de mourir en direct.",
            "Effacer votre dette ? Il faudra la mériter.",
        };

        public static readonly string[] ShowStart =
        {
            "Que le show commence !",
            "Faites-moi de l'audience.",
            "Souriez, vous êtes en direct.",
        };

        public static readonly string[] Fall =
        {
            "@{0}, tu es licencié.",
            "@{0}, ta dette vient de doubler.",
            "Au revoir @{0}. Le public a adoré.",
            "@{0}, déjà ? Quelle déception.",
            "Merci @{0}, très bonne audience.",
        };

        public static readonly string[] Attack =
        {
            "Un petit cadeau du Patron.",
            "Mes drones vous saluent.",
            "Ça, c'est pour l'audimat.",
            "Je paie, vous mourez. C'est simple.",
        };

        public static readonly string[] Arrives =
        {
            "Assez joué. Le Patron descend en personne.",
            "Vous voulez le Patron ? Le voilà.",
            "Le Patron est chez lui.",
        };

        public static readonly string[] ChatWins =
        {
            "COUPEZ ! On la refait.",
            "Ce n'était qu'une répétition.",
            "COUPEZ ! Le Patron sort le chéquier.",
        };

        public static readonly string[] PatronWins =
        {
            "Merci d'avoir regardé. Candidats suivants !",
            "L'audimat est excellent. Continuez de mourir.",
            "Le Patron gagne toujours. C'est contractuel.",
        };

        public static readonly string[] Live =
        {
            "Le Patron prend les commandes. En direct.",
        };

        // ---------- Version 4: gifts, crown, fan club (LiveGifts / LiveRound pick from these) ----------

        /// <summary>A gift of 10+ coins: he thanks the giver by name, grumbling.</summary>
        public static readonly string[] Thanks =
        {
            "Merci @{0}. Le Patron note ton nom.",
            "@{0} sponsorise le chat ? Traître.",
            "Belle offre, @{0}. Elle ne te sauvera pas.",
            "Merci @{0}. C'est déductible de ta dette. Un peu.",
            "Un don de @{0} ! La régie, augmentez son loyer.",
            "@{0} paie pour que le chat survive. Touchant. Inutile.",
        };

        /// <summary>A GÉANT gift: the giver's candidate doubles in size.</summary>
        public static readonly string[] Giant =
        {
            "@{0} a pris des stéroïdes. Contractuellement interdit.",
            "@{0} a doublé de volume. Mes avocats sont prévenus.",
            "Qui a nourri @{0} ? Ce n'était pas au budget.",
            "@{0}, rétrécis immédiatement. C'est un ordre.",
        };

        /// <summary>FRAPPE ORBITALE: a laser from the sky in the giver's name.</summary>
        public static readonly string[] Orbital =
        {
            "Qui a piraté MON satellite ? @{0} !",
            "Le ciel appartient à REGEN, @{0}. Je te facture.",
            "@{0} loue mon laser sans contrat. Quel culot.",
            "Un rayon du ciel ? @{0}, c'est du vol de matériel.",
        };

        /// <summary>BOMBARDEMENT: a carpet of bombs over the whole arena.</summary>
        public static readonly string[] Bomb =
        {
            "@{0} vient de raser MON plateau.",
            "@{0}, les assurances ne couvrent pas ça.",
            "Trois mois de décor rasés par @{0}. Bravo.",
            "Qui paie les dégâts ? Ah oui. @{0}.",
        };

        /// <summary>LA STAR DU SOIR (1000+ coins): gold outfit for the whole live.</summary>
        public static readonly string[] Star =
        {
            "@{0}... la star du soir. Même le Patron applaudit.",
            "@{0} brille plus que moi. C'est inacceptable.",
            "Tout en or, @{0} ? Même mon trône est jaloux.",
            "Applaudissez @{0}. Puis remettez-vous à mourir.",
        };

        /// <summary>A viewer joins the fan club: "sous contrat".</summary>
        public static readonly string[] FanClub =
        {
            "@{0} signe un contrat. Bienvenue dans la famille REGEN.",
            "Contrat signé, @{0}. Lis bien les petites lignes.",
            "Bienvenue sous contrat, @{0}. La sortie est payante.",
            "@{0} rejoint la famille. La famille ne rembourse pas.",
        };

        /// <summary>A Twitch raid (no name: the raider is announced by the HUD).</summary>
        public static readonly string[] Raid =
        {
            "Un raid ? Plus de candidats, plus de dettes.",
            "Des renforts ? Le Patron adore les livraisons.",
            "Bienvenue aux nouveaux. Signez ici, mourez là.",
            "Encore du monde ? Distribuez-leur des dettes.",
        };

        /// <summary>Start of the show: the last round's MVP wears the crown and becomes his favourite target.</summary>
        public static readonly string[] Crown =
        {
            "@{0} porte la couronne. Pas pour longtemps.",
            "Visez @{0}. Une couronne, c'est une cible.",
            "Mes drones adorent ce qui brille, @{0}.",
            "La couronne te va bien, @{0}. Elle ira mieux au suivant.",
        };

        // ---------- Version 6: the chat makes the win (LiveRound picks from these) ----------

        /// <summary>A K.O. candidate is back up because its viewer wrote in the chat.</summary>
        public static readonly string[] Comeback =
        {
            "@{0} se relève ? Personne ne l'a autorisé.",
            "Qui a ranimé @{0} ? Ah, son public. Évidemment.",
            "@{0} est de retour. Le Patron note.",
            "Debout, @{0} ? Le chat t'aime trop.",
        };

        /// <summary>The whole chat is K.O. (they have a few seconds to write).</summary>
        public static readonly string[] AllDown =
        {
            "Tout le monde à terre. Magnifique audience.",
            "Plus personne debout ? Le chat dort ?",
            "Silence dans le chat. Le Patron adore le silence.",
        };

        /// <summary>The forecast says he gets away: he rubs it in (the chat must tap and write).</summary>
        public static readonly string[] Winning =
        {
            "Pas de likes ? Le Patron s'en sort.",
            "Le chat regarde. Le Patron gagne.",
            "Tapotez, tapotez... ou pas. Merci.",
            "À ce rythme, je rentre dîner.",
            "Le public dort ? Parfait pour moi.",
        };

        public static string Pick(string[] lines) => lines[Random.Range(0, lines.Length)];

        /// <summary>A line naming a viewer: the name is moderated first (an offensive one shows masked, "f***").</summary>
        public static string Pick(string[] lines, string name) => string.Format(Pick(lines), ChatFilter.Name(name));
    }
}
