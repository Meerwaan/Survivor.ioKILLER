# Premier live SURVIS : la checklist

À faire dans l'ordre. Compte 45 minutes de préparation la première fois, 10 minutes les fois suivantes.

Le programme est `Builds\SURVIS\SURVIS.exe`, dans le dossier du projet. Ce fichier est copié à côté de lui (`PremierLive.md`).

---

## 1. Une seule fois (cet après-midi)

- [ ] **TikTok LIVE Studio** installé sur le PC (le logiciel officiel de TikTok pour Windows), et ton compte peut lancer un LIVE. S'il n'y a pas de bouton pour démarrer un LIVE, c'est une question d'éligibilité de TikTok (âge, nombre d'abonnés) : le jeu n'y peut rien.
- [ ] **TikFinity** installé : **l'application Windows**, gratuite (page de téléchargement : https://tikfinity.zerody.one/app/). La version dans le navigateur ne suffit pas : le jeu parle à l'application ouverte sur ton PC (adresse locale `ws://localhost:21213`). Au premier lancement, TikFinity te fait créer un **compte TikFinity gratuit** (e-mail ou Google), puis te demande **ton nom TikTok** (le @pseudo de l'adresse tiktok.com/@…, pas le nom affiché). Pas besoin de donner ton mot de passe TikTok : TikFinity lit ton live comme un spectateur. Si Windows demande d'autoriser TikFinity sur le réseau, accepte pour les réseaux **privés**.
- [ ] **Pourquoi TikFinity ?** TikTok LIVE Studio diffuse l'image du jeu sur ton compte, mais il ne donne pas les commentaires, les likes et les cadeaux aux autres programmes. TikFinity les lit sur ton live et les passe au jeu. Le jeu ne se connecte donc **jamais** à ton compte : c'est LIVE Studio qui diffuse, TikFinity qui écoute.
- [ ] Ouvre `survis_config.json` (à côté de `SURVIS.exe`) avec le Bloc-notes et vérifie deux lignes : `"tiktok": true` et `"tiktokSource": "tikfinity"`. Ne touche pas au reste.
- [ ] Windows : active **Ne pas déranger** (aucune notification ne doit sonner ou s'afficher en direct), branche le portable sur secteur, ferme Discord, les jeux et les onglets inutiles. Internet par câble si possible.

## 2. Avant chaque live (15 minutes avant)

### Lancer

1. Ouvre **TikFinity**.
2. Double-clique sur **SURVIS.exe**. Une fenêtre verticale « SURVIS » s'ouvre, directement dans le jeu, sans curseur de souris dessus.
3. En haut à gauche du jeu, le **panneau opérateur** (une ligne sur fond sombre) dit où en est la connexion :

| Ce que tu lis | Ce que ça veut dire |
|---|---|
| « TikFinity introuvable » (rouge) | TikFinity n'est pas ouvert. Ouvre-le : le jeu réessaie tout seul, pas besoin de le relancer. |
| « TikFinity trouvé · en attente du live » (vert) | L'appli TikFinity est ouverte (le jeu l'a trouvée), **mais ça ne prouve pas encore qu'elle lit ton live**. La seule preuve, c'est « TikTok connecté » au premier commentaire. |
| « TikTok connecté » (vert, 6 secondes), puis plus rien | Les événements du live arrivent. Parfait. |
| « TikTok déconnecté, reconnexion… » (rouge, en haut à gauche) | **Normal du lancement du jeu jusqu'au premier commentaire du live.** Pendant le live, après des commentaires : « Si quelque chose se passe mal », section 3. |

Ce coin est caché par la barre de TikTok sur les téléphones : les spectateurs ne le voient pas.

### TikTok LIVE Studio

1. Passe en mode **vertical (portrait)**. **Résolution du live : 720×1280** (720p). Sur ton écran 1440p, la fenêtre du jeu fait environ 748×1330 : en 720p, elle est presque à sa taille, donc nette. En 1080p, LIVE Studio l'agrandit d'environ 1,4 fois et le texte devient un peu flou. Pour du vrai 1080p net, il faudrait un écran tourné en vertical et `"windowHeight": 1920` dans `survis_config.json`.
2. Ajoute une source **Capture de fenêtre** et choisis la fenêtre **SURVIS**. Étire-la pour qu'elle remplisse **tout** le cadre vertical, sans bande noire. **Si la capture reste noire** : essaie la source « Capture de jeu » à la place ; sinon, ferme le jeu et lance-le avec un raccourci qui ajoute ` -force-d3d11` après `SURVIS.exe` (clic droit sur SURVIS.exe > Créer un raccourci > Propriétés > Cible).
3. **Micro** : ajoute ton micro, et parle pour vérifier que la jauge bouge.
4. **Son du jeu** : il passe par le son du PC (l'audio du bureau). Il doit rester **sous ta voix**. Trop fort ? Baisse le son du PC, ou coupe le jeu avec **F7**.
5. **Pas de caméra** : ton visage casserait le jeu (choix du propriétaire). Ta présence passe par **ta voix** (tout le temps) et par **le Patron que tu joues en direct** (F1). Si un jour tu veux en ajouter une : petite, en bas à gauche sur le logo SURVIS au sol, jamais en bas à droite (le moniteur), en haut (le score) ni sur l'arène.
6. Ne **réduis jamais** la fenêtre du jeu : la capture deviendrait noire. Mets LIVE Studio à côté d'elle.

### Le test privé de 2 minutes (avant de lancer le live)

1. Clique une fois sur la fenêtre du jeu, puis **Ctrl+F12** : une ligne rouge **« MODE TEST : faux spectateurs actifs »** s'affiche.
2. **F9** : de faux spectateurs entrent dans l'arène. **G** : un faux cadeau. **Maj+G**, **Ctrl+G**, **Alt+G** : de plus gros. **L** : des likes.
3. Pendant ce temps, regarde l'aperçu de LIVE Studio : l'image remplit le cadre, le texte se lit, le son du jeu ne couvre pas ta voix.
4. **Ferme le jeu (Alt+F4) et relance SURVIS.exe.** C'est la seule façon de vider l'arène des faux spectateurs. Après la relance, la ligne rouge « MODE TEST » ne doit plus être là, et l'écran affiche « PERSONNE POUR L'INSTANT ».

> Les faux spectateurs sont **verrouillés** dès que TikTok est réglé : aucune touche ne peut en envoyer pendant le vrai live sans Ctrl+F12 d'abord. Si la ligne rouge « MODE TEST » apparaît pendant un vrai live, appuie sur Ctrl+F12, puis relance le jeu à la fin de la manche.

### Lancer le live et vérifier la connexion

1. Titre du live : par exemple **« SURVIS au Patron : écris ton arme pour jouer ! »**, catégorie Jeux vidéo.
2. Démarre le live dans LIVE Studio.
3. **Dans TikFinity, clique sur « Connect to TikTok LIVE »** (TikFinity ne peut se brancher qu'une fois le live lancé). Le panneau du jeu affiche « TikFinity trouvé · en attente du live » tant que personne n'a rien écrit.
4. Depuis ton téléphone, écris **« pompe »** dans ton propre live : **ton perso doit entrer dans l'arène** avec ton pseudo et un fusil à pompe, 2 à 10 secondes plus tard (le live a un peu de retard, c'est normal). Le panneau affiche « TikTok connecté ».
5. Écris **« machette »** : ton perso change d'arme tout de suite, sans perdre son niveau.
6. Écris **« salut »** (sans arme) : rien ne change pour toi, c'est normal. Un nouveau qui écrit « salut » n'est pas inscrit, et le bandeau lui répond par son pseudo : « pseudo : ÉCRIS REVOLVER, POMPE, MACHETTE OU TESLA ».
7. Tapote l'écran du téléphone (des likes) : ton perso tire plus vite.
8. Si tu peux, regarde le live sur un deuxième téléphone pendant 1 minute : est-ce que les commentaires ou les boutons de TikTok cachent quelque chose d'important ? Regarde surtout **le bord droit du moniteur du plateau** (en bas à droite) : les boutons de TikTok peuvent le couvrir sur certains téléphones. Prends une capture d'écran pour plus tard.
9. **Les cadeaux** : tu ne peux pas t'en envoyer à toi-même. Demande à un ami d'envoyer **1 Rose**, puis **5 Roses d'affilée** (un combo). Le bandeau doit afficher **une seule ligne « x5 »**, pas cinq lignes ni « x15 ». Si le nombre est faux, note-le : c'est le format des cadeaux de TikFinity qui est en cause.

### Plan B si TikFinity ne marche pas

Le projet a son propre lecteur de live (`Tools\LiveBridge`). Il faut l'installer **une fois, à l'avance** (il télécharge une bibliothèque depuis internet) : ouvre PowerShell dans le dossier `Tools\LiveBridge` du projet et tape `npm install`. Le soir du live, s'il le faut :
1. Ferme le jeu. Dans `survis_config.json`, remplace `"tikfinity"` par `"bridge"`.
2. Dans PowerShell, dans `Tools\LiveBridge` : `node bridge.js ton_pseudo` (ton @pseudo TikTok). Laisse cette fenêtre ouverte pendant tout le live.
3. Relance SURVIS.exe et refais le test « pompe ».
Pour revenir à TikFinity : remets `"tikfinity"` dans `survis_config.json`.

## 3. Pendant le live

### La première minute : ce que tu dis

Avec tes mots, mais tout y est :

> « Bienvenue sur SURVIS ! Ici, c'est **vous** qui jouez. **Écrivez le nom d'une arme dans le chat : pompe, machette, tesla ou revolver.** Votre perso entre dans l'arène avec votre pseudo et cette arme. Vous êtes **tous ensemble contre le Patron**, et ce soir, le Patron, c'est moi. **Tapotez l'écran** : votre perso tire plus vite. Écrivez une autre arme pour en changer, vous gardez votre niveau. Vous êtes K.O. ? **Réécrivez**, vous vous relevez. Vous voulez battre un pote ? Écrivez **« duel @sonpseudo »**. Jouer, c'est gratuit. »

Redis-le toutes les 10 minutes : les gens arrivent et repartent tout le temps. Si quelqu'un écrit « salut » et ne comprend pas pourquoi il n'est pas dans l'arène, réponds-lui par son pseudo : « écris pompe ! ». Tant que personne n'a écrit d'arme, c'est normal que l'arène soit vide : les inscriptions restent ouvertes et l'écran affiche « PERSONNE POUR L'INSTANT ». Dès le premier joueur, la manche se lance 15 secondes plus tard (même seul contre le Patron). Parle, explique, invite à écrire. Tu peux prendre le Patron (F1) pour faire le show.

> Si la règle de l'arme gêne trop ce soir (personne n'arrive à s'inscrire), ferme le jeu, mets `"inscriptionParArme": false` dans `survis_config.json` et relance : n'importe quel message inscrit de nouveau.

**Les cadeaux** : l'écran explique ce qu'ils font. Tu peux remercier par le pseudo (« merci lea pour la Rose ! »). Tu ne les réclames jamais (voir section 5).

### Les touches

Clique d'abord sur la fenêtre du jeu. Sur un portable, il faut parfois appuyer sur **Fn** en même temps que la touche F.

| Touche | Effet |
|---|---|
| **F1** | Prendre ou rendre le Patron (en haut, pendant son combat : « PATRON EN DIRECT »). Tant que tu l'as, ses attaques spéciales ne partent que quand tu appuies sur 1 à 4 |
| **1 à 4** | Quand tu joues le Patron : frappe de drone, largage, rafale, conteneur |
| **F2** | Cacher ou montrer le panneau opérateur (en haut à gauche) |
| **F3** | Horde géante |
| **F4** | Tout le monde debout, vie pleine |
| **F5** | Pause des manches (« PAUSE » s'affiche) ; F5 encore pour reprendre |
| **F6** | Passer au moment suivant (inscriptions → show → Patron ; COUPEZ → manche suivante). Pas pendant le combat du Patron, ni quand personne n'est inscrit : le panneau dit pourquoi |
| **F7** | Couper ou remettre le son du jeu |
| **Ctrl+F12** | Mode test (faux spectateurs) : **jamais pendant un vrai live** |
| **Alt+F4** | Quitter (les profils des spectateurs sont enregistrés) |

Échap ne fait rien : pas de risque de quitter par erreur.

### Si quelque chose se passe mal

- **« TikTok déconnecté, reconnexion… » en rouge** : attends 20 secondes, le jeu se reconnecte tout seul. Continue de parler, la manche continue avec ceux qui sont déjà là.
- **« TikFinity introuvable »** : TikFinity s'est fermé. Rouvre-le, le jeu le retrouve tout seul.
- **« rien reçu depuis X min »** alors que des gens écrivent : dans TikFinity, reconnecte-le à ton live. Si ça ne revient pas, ferme et rouvre TikFinity.
- **Le jeu fige ou plante** : dis-le en direct (« petit souci technique, on relance »), Alt+F4 (ou ferme la fenêtre), relance SURVIS.exe. Si la capture reste noire dans LIVE Studio, rechoisis la fenêtre SURVIS dans la source. Le score de la soirée repart de zéro, les profils des spectateurs sont gardés.
- **« LE JEU RAME » en orange dans le panneau**, ou **tout le PC rame** : ferme les programmes inutiles, F5 (pause) le temps que ça passe. Dans LIVE Studio, une qualité plus basse (720p) soulage le PC. Note l'heure : `Player.log` garde une ligne « Fluidité » par minute.
- **Un spectateur insulte** : le jeu n'affiche pas les messages injurieux, les liens ni les numéros, et masque les pseudos injurieux. Dans le chat de TikTok, c'est à toi ou à ton modérateur de supprimer, bloquer ou exclure.

## 4. Après le live

1. **Alt+F4** dans le jeu **avant** de couper le live (les profils sont enregistrés à ce moment-là, et à la fin de chaque manche).
2. Arrête le live dans LIVE Studio, puis ferme TikFinity.
3. Les profils des spectateurs (présences, séries, contrats) et le journal du jeu sont dans : `%USERPROFILE%\AppData\LocalLow\DefaultCompany\SURVIS\` (colle ce chemin dans la barre d'adresse de l'Explorateur). Fichiers : `survis_profiles.json` (les profils, avec une sauvegarde `.bak`) et `Player.log` (le journal). Garde une copie du dossier après chaque live.
4. Note, pendant que c'est frais :
   - le nombre de spectateurs au plus fort, et combien de temps les gens sont restés ;
   - ce qu'ils n'ont pas compris (les questions dans le chat) ;
   - si des membres du fan club ou des Super Fans (l'abonnement payant) ont été reconnus (double anneau doré, « SOUS CONTRAT »), et si les nouveaux abonnés (les follows) ont eu leur badge ;
   - ce que les commentaires et les animations de TikTok cachaient sur le téléphone (la capture d'écran) ;
   - chaque problème, avec l'heure : c'est ce qui permet de le retrouver dans `Player.log`.

## 5. Les règles TikTok à respecter

Résumé à relire dans l'appli TikTok (règles LIVE et règles de monétisation des LIVE) : elles changent, et c'est le texte de TikTok qui compte.

- **Tu es là pendant tout le live**, au micro (et idéalement en caméra), et tu réagis au chat. Un live qui tourne tout seul, un écran fixe, une boucle ou une vidéo enregistrée peuvent être moins diffusés, coupés, et ne touchent pas l'argent des cadeaux. Ne laisse jamais le jeu tourner sans toi, même 5 minutes.
- **Les cadeaux restent un bonus, jamais une obligation.** Jouer, c'est écrire, et c'est gratuit. Tu peux dire ce que fait un cadeau dans le jeu et remercier par le pseudo. Mais jamais :
  - réclamer, insister, relancer quelqu'un (« envoie une rose », « allez, qui envoie ? ») ;
  - promettre quelque chose en dehors du jeu contre un cadeau (t'abonner en retour, de l'argent, un objet, une faveur) ;
  - un objectif ou un compte à rebours de cadeaux (« à 1 000 pièces je fais… ») ;
  - opposer deux camps qui se battent à coups de cadeaux, ou dire que le chat va perdre sans cadeaux ;
  - « cadeau contre cadeau », « like contre like », « follow contre follow ».
- **Âge** : il faut avoir 18 ans pour lancer un LIVE et recevoir des cadeaux, et seuls les spectateurs majeurs peuvent en envoyer. Le jeu reste cartoon (pas de sang), mais ne t'adresse jamais à des enfants et ne pousse jamais un mineur à dépenser.
- **Pas de musique** sous droits d'auteur pendant le live, et rien de personnel à l'écran : la capture ne montre que la fenêtre du jeu, garde-la comme ça.
- **Modération** : active le filtre de mots-clés des commentaires dans les réglages du LIVE, et nomme un modérateur de confiance si tu en as un.

## 6. Points d'attention pour ce soir

- **C'est le premier vrai branchement sur TikTok.** Le jeu lit les noms de champs que TikFinity utilise d'habitude, et accepte plusieurs variantes, mais rien n'a encore été vu sur un vrai live. Le test du commentaire depuis ton téléphone (section 2) est indispensable. Si ton perso n'apparaît pas alors que le panneau dit « TikFinity trouvé », note-le : c'est le format des événements qui est en cause, pas toi.
- **Fan club et Super Fans** : leur détection n'a jamais été vérifiée sur un vrai live. Si personne n'est reconnu « SOUS CONTRAT » ce soir, ce n'est pas grave pour le jeu : note-le.
- **TikFinity n'est pas officiel** : TikTok peut le casser du jour au lendemain. Si plus rien n'arrive, le jeu continue de tourner avec ceux qui sont déjà dans l'arène. Tu peux finir le live en jouant le Patron (F1) et en parlant.
- **Le retard du live** : un spectateur voit son perso arriver quelques secondes après avoir écrit. Dis-le (« ça prend quelques secondes »).
- **Netteté** : sur un écran de 1080 pixels de haut, la fenêtre du jeu fait environ 560×1000 pixels, et TikTok l'agrandit. C'est lisible, un peu moins net. Sur un grand écran (1440p, 4K) elle est plus grande. Tu peux fixer la hauteur dans `survis_config.json` (`"windowHeight": 1920` sur un écran 4K ou tourné à la verticale).
- **Tes propres commentaires** te donnent un perso, comme à tout le monde : c'est voulu, et c'est le meilleur test.
- **Le score de la soirée** (manches, niveau du Patron, record) repart de zéro si tu relances le jeu. Les profils des spectateurs, eux, sont gardés.
- **Les touches F** ne marchent que si la fenêtre du jeu est active : clique dessus avant (et sur un portable, pense à Fn).
- **Les gros cadeaux de TikTok** (animations plein écran) cachent le jeu quelques secondes : normal, le jeu continue derrière.
