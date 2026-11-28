# SURVIS — le jeu live TikTok

Document de design du mode interactif TikTok LIVE. Troisième version (18 novembre 2026), **cadre validé par le propriétaire** : le Patron est un milliardaire avec son armée privée, et le live est **son émission de survie, SURVIS**.

Les mots du propriétaire : « faut que ça aille vite, que les gens comprennent vite », « que les gens s'attachent à leur personnage », « si ça fait 6 fois que tu reviens, un petit truc qui montre que t'es là », « qu'il y ait un truc d'équipe, de solo, une petite compétition entre eux, mais qu'ils essaient de me battre moi », « je passe un bon moment, je repasserai ». Sur le Patron : « j'aime le nom, ça fait un peu mégalo », « c'est un riche : un riche baron, un gangster, un patron d'une société technologique, une milice privée, une armée privée, un truc un peu à la Call of ». Sur l'univers : « dystopique, pas vraiment apocalyptique, semi-réaliste, le design un peu cartoon, mais on voit vraiment ce qui peut se passer ». CORDON et Relais 17 : « c'est nul, ça me parle pas ».

---

## 0. Le pitch

Un milliardaire de la biotech, **le Patron**, a racheté une ville mise en quarantaine et en a fait **son émission de survie en direct : SURVIS**. Chaque spectateur qui écrit inscrit **son candidat** (son pseudo au-dessus de la tête). En face : l'armée privée du Patron, ses drones et les infectés de son labo. Une manche dure **environ 2 minutes**, puis le score s'affiche : **CHAT 14 – 9 PATRON**. Chaque victoire du chat le pousse à sortir un plus gros jouet, et toute la soirée, le chat essaie de battre le record.

Le live TikTok **est** l'émission : les likes sont l'audimat, les cadeaux sont les sponsors, le chat est le public. Le propriétaire de la chaîne peut incarner le Patron au clavier.

Ce n'est pas un jeu à vendre : c'est la chaîne du propriétaire. Le but, ce sont les abonnés et les cadeaux.

## 1. Les piliers

1. **Compris en 3 secondes.** Un bandeau fixe : « 💬 Écris pour jouer · ❤️ Like = soin + force · 🎁 Cadeau = gros boost ». L'objectif est toujours visible : la barre de vie du Patron et le score.
2. **Ça va vite.** Une manche de 2 minutes, un temps fort toutes les 20 secondes. Quelqu'un qui tombe sur le live voit une fin de manche dans la minute.
3. **Je me vois à l'écran.** Mon pseudo, mon candidat, mon commentaire en bulle au-dessus de sa tête, mon nom au classement.
4. **Tout le monde contre le Patron, et chacun pour sa couronne.** L'équipe, le solo et la compétition en même temps (section 6).
5. **Revenir se voit.** Les habitués ont un badge, une couleur, une arrivée annoncée. Ils ont l'air plus importants que les autres, parce qu'ils le sont.
6. **Dystopique mais plausible.** Un milliardaire, une armée privée, une émission qui fait de l'audience avec des gens endettés : rien de magique, tout ce qu'on voit pourrait arriver. Le style reste un peu cartoon, lisible et léger à faire tourner.

## 2. L'univers du live

- **Le monde** : pas une apocalypse. Le reste du pays vit normalement. Une seule ville a été fermée après une fuite au labo de **REGEN**, la boîte du Patron. Plutôt que de nettoyer, REGEN a racheté la zone, et le Patron en a fait un plateau de télé.
- **L'émission** : chaque soir, des **candidats endettés** entrent dans la zone. S'ils tiennent, leur dette est effacée. (Ça prolonge l'univers existant : le programme GREFFE de REGEN recrutait déjà des « volontaires endettés ».)
- **Les menaces** : les **infectés** du labo (les ennemis existants), lâchés par conteneurs, et **REGEN-SEC**, l'armée privée du Patron : opérateurs, boucliers, drones, hélicoptère.
- **Le ton** : sérieux dans le décor, drôle dans la mise en scène. Le Patron joue au présentateur, les candidats en baveront, et le public adore.
- **Le décor** : une ville évacuée transformée en plateau, avec des projecteurs, des écrans géants, des caméras sur drones, et des panneaux publicitaires REGEN partout. L'arène du live, c'est une place de cette ville, caméra fixe, écran vertical.

## 3. Le Patron

### 3.1 Qui c'est

**Konrad Vell**, le PDG de REGEN (déjà dans la bible : « jamais vu, seulement signé »). Dans ses bureaux et sur son armée, tout le monde l'appelle **le Patron**. Pendant des années, il ne s'est jamais montré. L'émission, c'est son caprice : c'est la première fois qu'il passe devant la caméra, et il adore ça.

- **Mégalo** : il parle de lui à la troisième personne et de l'émission comme de son chef-d'œuvre. « Le Patron vous remercie de mourir en direct. »
- **Look, façon chef de milice** : costume sombre sur mesure sous un gilet pare-balles noir, montre en or, lunettes fumées, oreillette, cheveux plaqués. Toujours deux gardes du corps devant lui. C'est la seule touche d'or à l'écran : on le repère au premier coup d'œil.
- **Son armée, REGEN-SEC** : plaques gris clair, combinaisons blanches, respirateurs à visière cyan (on ne voit jamais un visage), chevrons cyan. Un look de soldats privés, propre et menaçant, qui tranche avec les candidats en vêtements de tous les jours.
- **Comment il se montre** : pendant la horde, il apparaît sur les écrans géants du plateau et commente. Pour la phase de boss, il arrive en hélicoptère et descend dans l'arène.
- **Le propriétaire de la chaîne peut l'incarner** au clavier (section 9) : un bandeau annonce « LE PATRON EST EN DIRECT ». Sinon, l'IA le joue avec les mêmes attaques.

### 3.2 Ses attaques

Chaque attaque a un signal d'au moins 0,5 s, comme tout le Bestiaire.

| Attaque | Signal | Effet |
|---|---|---|
| Frappe de drone | un cercle rouge au sol | Explosion dans la zone. |
| Largage | un hélicoptère passe en haut de l'écran | 4 opérateurs REGEN-SEC descendent en rappel. |
| Rafale | une ligne rouge au sol | L'hélicoptère mitraille la ligne. |
| Conteneur | un conteneur blanc et cyan tombe, ses portes clignotent | Il s'ouvre et lâche des infectés. |

### 3.3 Son niveau : plus il perd, plus il sort le chéquier

- Il gagne un niveau à chaque victoire du chat et en perd un à chaque défaite. La difficulté se règle donc toute seule autour d'une victoire sur deux.
- **Pourquoi il monte** : chaque défaite l'humilie devant son public. Alors il paie : plus d'hommes, de plus gros jouets.
- **Tous les 10 niveaux, il change d'équipement**, et c'est un événement annoncé à l'avance :

| Niveaux | Ce qu'il sort |
|---|---|
| 1–9 | En costume derrière ses deux gardes du corps, un pistolet plaqué or |
| 10–19 | Un essaim de drones qui tourne autour de lui |
| 20–29 | Son hélicoptère de combat reste au-dessus de l'arène |
| 30–39 | Un exosquelette prototype REGEN : il charge et encaisse |
| 40 et plus | Il s'injecte son propre sérum : **le Patron Greffé**, une forme unique, réservée aux grands soirs |

- **Record du jour et record absolu** (« Le chat a fait tomber le Patron niveau 31 »). C'est l'arc long qui donne envie de rester au-delà d'une manche.
- **Il ne meurt jamais** : battu, il crie « COUPEZ ! », et la manche suivante commence.

### 3.4 Il chambre

Des répliques de présentateur mégalo, à l'écran (et plus tard en voix) :

- « Bienvenue sur MA chaîne. »
- « @pseudo, ta dette vient de doubler. »
- « Un like ? Mignon. Moi, j'ai des milliards. »
- « @pseudo, tu es licencié. »
- « L'audimat est excellent. Continuez de mourir. »
- Quand une couronne tombe : « @pseudo se prend pour le Patron ? Il n'y a qu'UN Patron. »
- Quand il perd : « COUPEZ ! On la refait. »

## 4. La manche (environ 2 minutes)

| Moment | Durée | Ce qui se passe |
|---|---|---|
| Inscriptions | 10 s | Compte à rebours. Les nouveaux entrent (un commentaire = un candidat). Le Patron présente la manche sur les écrans. |
| Le show | 60 s | Les conteneurs d'infectés et les escouades de REGEN-SEC (le RunDirector existant, en accéléré). Les candidats montent de niveau toutes les quelques secondes, armes choisies automatiquement. Un pic toutes les 20 s. |
| Le Patron | 45 s | Il arrive en hélicoptère et descend dans l'arène avec sa barre de vie. Le chat doit le faire tomber avant la fin du chrono. |
| Coupez ! | 8 s | « LE CHAT GAGNE » ou « LE PATRON GAGNE », score du jour, couronne de la manche, puis la suivante. |

Environ 160 manches sur 6 heures.

**Ce qui se remet à zéro à chaque manche** : les niveaux gagnés en tuant (la montée en puissance rapide, c'est le plaisir de chaque manche).
**Ce qui reste pendant tout le live** : ce que les cadeaux ont acheté. Un spectateur qui a payé ne doit jamais voir son achat disparaître au bout de 2 minutes.

## 5. Ce que fait le spectateur

| Action TikTok | Dans l'émission | Effet en jeu |
|---|---|---|
| Arriver sur le live | — | Si c'est un habitué, son arrivée est annoncée (section 7). |
| Écrire un commentaire | Il s'inscrit | Ton candidat entre en jeu, et ton message s'affiche en bulle au-dessus de sa tête. Gratuit. |
| Liker (taper l'écran) | L'audimat | **Pour toi** : « le public t'adore », ton candidat est un peu plus fort et un peu plus gros pendant quelques secondes, avec un plafond. **Pour tout le monde** : la jauge d'audimat monte, et quand elle est pleine, la production relance tous les candidats tombés (« le public en veut plus »). Gratuit. |
| Suivre le compte | Un fan de plus | Médaille sur ton candidat, et des soins. |
| Partager le live | Ça fait de la pub | Un largage de matériel tombe dans l'arène. |
| Petit cadeau (1 à 9 pièces) | Un sponsor | Une amélioration durable de ton candidat (vie, dégâts, vitesse), gardée tout le live. |
| Cadeau moyen (10 à 199 pièces) | Un gros sponsor | Une vraie arme ou une évolution d'arme, gardée tout le live. Ton candidat se relève s'il était tombé. |
| Gros cadeau (200 à 999 pièces) | Un coup de théâtre | Une attaque spéciale contre le Patron, à ton nom. |
| Très gros cadeau (1 000 pièces et plus) | La star du soir | Ton candidat passe en tenue de star pour tout le live, et ton nom s'affiche en grand. |

Les cadeaux sont classés **par valeur en pièces**, pas par nom de cadeau : le catalogue TikTok change, la valeur reste.

La jauge d'audimat s'adapte au nombre de spectateurs présents, pour se remplir environ une fois par manche.

**Limite d'écran** : environ 40 candidats actifs en même temps. Au-delà, les nouveaux attendent dans la file des inscriptions, et les habitués, les candidats sous contrat et les donateurs passent devant.

**Filtre de mots** sur les bulles de commentaires : TikTok filtre déjà son chat, mais ce qui s'affiche dans le jeu engage le compte.

## 6. Équipe, solo, compétition

| | Ce que c'est |
|---|---|
| Équipe | Le chat contre le Patron. Le score du jour, le niveau du Patron, le record à battre. |
| Solo | Ton candidat, ses améliorations, ses tués, tes séries de présence. |
| Compétition | **La couronne** : le meilleur candidat de la manche (le plus de dégâts au Patron) la porte pendant la manche suivante. Classement du jour (dégâts au Patron, couronnes) et classement des sponsors. |

## 7. Revenir se voit : les séries de présence

Le jeu compte, pour **chaque** spectateur, le nombre de lives différents où il est venu (il a commenté, liké ou donné), et sa série en cours. Ça marche pour tout le monde, pas seulement le fan club.

| Lives | Rang | Ce qui se voit |
|---|---|---|
| 3 | Habitué | Un petit badge à côté du pseudo |
| 6 | Favori du public | Pseudo en couleur, une aura légère, et son arrivée sur le live est annoncée à l'écran |
| 15 | Vétéran | Une tenue à part, priorité dans la file |
| 30 | Légende du show | Grande annonce à l'arrivée, nom affiché sur le mur des légendes de l'arène |

L'annonce d'arrivée marche même avant le premier commentaire : TikTok envoie un événement quand quelqu'un entre dans le live.

## 8. La persistance : les candidats « sous contrat »

| Qui | Ce qui reste |
|---|---|
| Spectateur de passage | Son candidat et ses améliorations tiennent pendant tout le live, puis disparaissent. Ses séries de présence, elles, restent toujours. À la fin de chaque manche, il voit ce qu'il **aurait** gardé. |
| Membre du fan club : **sous contrat** | Son candidat est **à lui** d'un live à l'autre : améliorations, armes, tenue, couronnes gagnées. |
| Abonné payant (LIVE Subscription) | Tout ce qu'a le fan club, plus des tenues rares et une entrée à part. |

**Pourquoi le fan club d'abord** : d'après les sources trouvées, les abonnements payants demandent environ 10 000 abonnés au compte, alors que le fan club n'a pas de minimum connu. Les sources se contredisent : il faut vérifier dans TikTok Studio.

**Le message qui fait rejoindre** : « Tu as 3 sponsors sur ton candidat. Passe sous contrat (fan club) pour le retrouver demain. »

**Garde-fou** : chaque amélioration a un plafond. Un candidat très chargé reste impressionnant, mais un nouveau venu n'est jamais inutile, et le niveau du Patron compense de toute façon.

**La clé d'un spectateur**, c'est son identifiant numérique TikTok : il ne change pas quand le pseudo change.

## 9. La console admin (clavier)

| Touche | Effet |
|---|---|
| F1 | Prendre ou rendre les commandes du Patron (bandeau « EN DIRECT ») |
| 1 à 4 | Attaques du Patron quand le propriétaire le contrôle : frappe de drone, largage, rafale, conteneur |
| F2 | Largage de matériel |
| F3 | Horde géante |
| F4 | Soigner et relever tout le monde |
| F5 | Pause ou reprise des manches |
| F6 | Annonce texte à l'écran |
| F8 | Simuler un commentaire, un like ou un cadeau (pour tester hors live) |

## 10. Tourner sans le propriétaire

- Les manches s'enchaînent toutes seules. L'IA joue le Patron.
- Si la connexion à TikTok tombe, le jeu se reconnecte seul et le note dans un journal.
- La scène est rechargée régulièrement, pour éviter les fuites mémoire sur 6 heures.
- Statistiques par heure : spectateurs, likes, cadeaux, nouveaux membres du fan club, taux de victoire du chat.
- **Pas de triche avec la modération.** Les règles TikTok visent les lives statiques, les boucles et les écrans vides. Un jeu qui réagit en direct à chaque commentaire n'est rien de tout ça, et le propriétaire peut prendre la main. Le risque qui reste porte sur le compte : il faut un compte dédié au jeu, et relire la page officielle « LIVE » et « LIVE Gifts » de TikTok avant le premier live.

## 11. Technique

- **Build PC (Windows)**, fenêtre 1080×1920, capturée par TikTok LIVE Studio.
- **Bus d'événements live** : le jeu ne connaît que des événements génériques (arrivée, commentaire, like, follow, partage, cadeau avec valeur). Chaque plateforme est un adaptateur, et le premier adaptateur est le **simulateur clavier** (F8).
- **Connecteur TikTok** : pas d'API officielle. On passe par la bibliothèque non officielle tiktok-live-connector (Node, qui envoie les événements au jeu par WebSocket local) ou par un service tiers. Ça peut casser du jour au lendemain. Événements utiles confirmés dans la documentation : `chat`, `like` (avec le nombre de taps par spectateur ; pas toujours envoyé sur les très gros lives), `member` (quelqu'un entre), `gift`, `social` (follow, partage). `isSubscriber` existe ; le niveau fan club n'est pas documenté, à vérifier sur un vrai live.
- **Sauvegarde** : un petit fichier local par spectateur vu (identifiant, pseudo, lives, série, rang), plus le candidat complet pour ceux sous contrat. Écrit à la fin de chaque manche.
- **Ce qu'on réutilise** : les infectés, les unités REGEN du Bestiaire (Opérateur, Bouclier, Drone, Greffé), le RunDirector, les armes, les effets, l'UIKit, le pipeline Blender et son style low-poly.
- **Ce qui change** : un seul joueur devient N candidats pilotés par l'IA. Les armes lisent déjà leurs stats sur leur propre objet (`GetComponent<PlayerStats>()` dans `Weapon.cs`), donc un candidat peut les porter. Les ennemis et le RunDirector visent « le joueur » : il faut leur donner une notion de cible (le candidat le plus proche). Le méta mobile (camp, campagne, boutique, pubs) ne sert pas en live.

## 12. Jalons

1. **Une manche qui tourne seule** : scène verticale, caméra fixe, des candidats IA qui entrent via le simulateur clavier, une horde, le Patron, le « Coupez ! », le score, puis la manche suivante. **Fait et testé le 19 novembre 2026** : 4 manches de suite sans erreur, plusieurs fois (voir 12.1).
2. **Le spectateur se sent là** : bulles de commentaires, likes (audimat et boost perso), cadeaux par valeur, couronne, bandeau d'explication.
3. **Branché sur TikTok** : le connecteur, le journal des vrais événements, la vérification des champs fan club et abonné. Premier live test.
4. **Revenir paie** : séries de présence, annonces d'arrivée, candidats sous contrat, niveau et records du Patron.
5. **Prêt pour 6 heures** : console admin complète, reconnexion, rechargement, statistiques, lisibilité sur téléphone.

### 12.1 Le jalon 1 : comment le lancer, ce qu'il contient

**Lancer** : dans Unity, passer la vue Game en portrait (menu `Survivor > Game View Portrait`), puis `Survivor > Live > Jouer le mode live (SURVIS)`. Le bouton Play normal lance toujours le jeu solo. Pour un test sans toucher au clavier : `Survivor > Live > Test automatique (4 manches)` joue 4 manches en accéléré et écrit des lignes `[SMOKE]` dans la Console (phase, candidats, ennemis, score, erreurs).

**Touches** :

| Touche | Effet |
|---|---|
| F8 / Maj+F8 | Un / dix faux spectateurs écrivent dans le chat |
| F9 | Remplissage automatique (allumé au départ : environ 16 candidats) |
| L / Ctrl+L / Maj+L | Un spectateur tapote 5 s (14 likes/s) / trois spectateurs / l'ancienne pluie de 60 likes (version 5) |
| F1 | Prendre ou rendre le Patron |
| 1 à 4 | Ses attaques quand tu le joues : frappe de drone, largage, rafale, conteneur |
| F3 | Horde géante |
| F4 | Tout le monde debout |
| F5 | Pause des manches |

**Dans le code** (`Assets/_Game/Scripts/Live/`) :

- `LiveMode` : lance le mode dans la scène Game. Il cache le joueur, coupe le directeur de vagues, les événements d'arène et les HUD solo, et fixe la caméra.
- `LiveEvents` : le bus d'événements (pour l'instant les commentaires ; les likes et les cadeaux viendront au jalon 2).
- `LiveSimulator` : les faux spectateurs.
- `Candidate` : un candidat IA qui porte les vraies armes du jeu, garde sa place, recule devant les ennemis, monte de niveau avec les tués et choisit seul ses améliorations (une évolution d'abord, une nouvelle arme de temps en temps, jusqu'à 3).
- `LiveRound` : la manche (10 s, 60 s, 45 s, 8 s), le flot d'ennemis, une horde toutes les 20 s, le Patron et ses 4 attaques, le score, le niveau du Patron et le record du jour.
- `LiveHUD` : le bandeau, le score, la phase et le chrono, la barre du Patron, ses répliques, les grandes annonces, le pseudo et la vie au-dessus de chaque candidat.
- Côté moteur : `Enemies/EnemyTargets.cs`. Les ennemis visent maintenant « la cible la plus proche » (le joueur en solo, rien ne change ; le candidat le plus proche en live). `Combat.Killed`, `Enemy.Damaged`, `Loot.Disabled` et `Weapon.QuietEvolutions` servent au live.

**Lisibilité** (le propriétaire, au premier essai : « on ne comprend rien à ce qui se passe, il y a beaucoup trop de trucs à l'écran, ils vont jamais réussir à se voir ») :

- Chaque candidat a **un cercle au sol à la couleur de son spectateur**. C'est ce qui distingue vingt personnages qui se ressemblent.
- **Pas de pseudo au-dessus de tout le monde.** Un spectateur qui écrit dans le chat voit son candidat s'allumer : cercle qui pulse, pseudo, son message dans une bulle blanche, sa vie. Ça dure 4,5 s, 7 à la fois au plus, plus le MVP de la manche en doré. C'est comme ça qu'on se retrouve : « j'écris, mon perso s'allume ».
- 24 candidats à l'écran au plus (les suivants attendent la manche d'après) et 150 ennemis au plus.
- Les candidats n'utilisent que des armes « propres » (revolver, fusil à pompe, machettes, fléchettes, Tesla). Molotov, grenades, lance-flammes et scies couvraient l'écran de feu et de fumée : ils sont gardés pour les cadeaux (jalon 2), où une seule à la fois devient un spectacle.
- Pas de chiffres de dégâts, pas d'anneaux d'évolution, pas d'anneau de montée de niveau (sauf pour un candidat allumé).
- Le haut de l'écran laisse la place au nom de la chaîne affiché par TikTok. Les attaques du Patron s'écrivent en rouge dans le HUD, jamais au milieu du combat. Les grandes annonces ont une bande sombre derrière elles.
- Le Patron a un grand cercle doré au sol et ne clignote plus en blanc quand on le touche.
- Les candidats restent dans la bande du milieu de l'écran (33 % à 67 % de la hauteur), sous le HUD et au-dessus des commentaires de TikTok. Les vraies marges de TikTok sont à vérifier au premier live (jalon 3).

**Équilibrage** : la vie du Patron se règle toute seule. Elle vaut les dégâts par seconde qu'un candidat lui a vraiment faits aux combats précédents, multipliés par le nombre de candidats debout et par la durée voulue : 28 s au niveau 1, plus 3 s par niveau. Au premier test, le chat gagnait en quelques secondes. Aujourd'hui, le combat dure 25 à 35 s, des candidats tombent, et le Patron gagne quand son niveau monte.

**Provisoire, en attendant la suite** : le Patron utilise le corps du boss actuel (le Boucher), et les unités REGEN-SEC du largage utilisent des Cracheurs et des Fiévreux. Il n'y a pas encore de bulles de commentaires, de likes, de cadeaux ni de couronne : c'est le jalon 2. Tous les réglages (durées, vie du Patron, flot d'ennemis) sont à ajuster après les premiers essais.

## 14. Version 4 : le jeu complet (19 novembre 2026)

Demande du propriétaire : « un jeu complet, fun et agréable à jouer », « les cadeaux pris en compte selon la valeur », « le boosting un peu plus abusé, un peu plus visuel », « des boosts d'équipe, des boosts pour que je sois le meilleur au classement, celui qui a fait le plus de kills », « à chaque manche, un petit récap des classements avec les kills », « ça peut améliorer ton arme », « il y a beaucoup trop de sorts : on réduit pour que ce soit plus visuel », « le persistant pour le fan club, ceux qui s'abonnent, qui donnent des pièces », « adapté à TikTok, et Twitch ».

### 14.1 Une seule arme par candidat, qui grandit

- **Quatre familles** : REVOLVER, POMPE, MACHETTE, TESLA. Chaque candidat n'a **qu'une arme**. Par défaut, elle est tirée de son identifiant (toujours la même pour lui). Il peut **écrire le nom dans le chat** (« pompe », « machette »…) : l'arme change tout de suite pendant les inscriptions, sinon à la manche suivante. Le choix est gardé dans son profil.
- **Les tués font monter l'arme** pendant la manche (niveaux de l'arme du jeu, puis l'évolution : « ARME ULTIME »). Au-delà, chaque niveau en plus donne des dégâts (surcharge, avec un plafond).
- **Ça se voit** : le candidat grandit un peu à chaque palier, une aura apparaît à ses pieds à la couleur du palier (0 rien, 1 blanc, 2 vert, 3 bleu, 4 violet, 5 or = arme ultime), et ses tirs grossissent.
- **Plus de deuxième ni de troisième arme.** Les armes de zone (molotov, grenades, lance-flammes, scies) ne servent qu'aux cadeaux : prêtées quelques secondes, une à la fois, c'est un spectacle.

### 14.2 Les cadeaux, par valeur en pièces

La valeur d'un cadeau, c'est son prix en pièces TikTok multiplié par le nombre envoyé (un combo de 10 roses vaut 10 pièces, il compte une fois, à la fin du combo). Twitch : 1 Bit = 1 pièce, un abonnement compte comme un cadeau (section 14.5).

Chaque cadeau fait **toujours deux choses** : un boost **pour toi** (ton arme, ton candidat : pour monter au classement des tués) et de l'**audimat pour l'équipe**. À partir de 100 pièces, il déclenche en plus un **spectacle d'équipe** à ton nom.

| Palier | Valeur | Exemple | Pour toi | Pour l'équipe | Ce qu'on voit |
|---|---|---|---|---|---|
| BOOST | 1 à 9 | Rose, TikTok, Cœur (5) | Arme +1 niveau (gardé tout le live), FRÉNÉSIE 8 s (tir x2), soin complet, relevé s'il était K.O. | Audimat | L'icône du cadeau saute au-dessus de sa tête, son anneau s'allume, son pseudo s'affiche |
| GÉANT | 10 à 99 | Donut (30) | Arme +3 niveaux, GÉANT 12 s (taille x2, dégâts x3, vie x2, il ne recule plus) | Audimat | Il grossit d'un coup, onde de choc qui repousse les ennemis, ligne dans le fil des cadeaux |
| FRAPPE ORBITALE | 100 à 499 | Cœurs (100), Confettis (100) | Arme +6 niveaux, lance-flammes prêté 15 s | Un laser du ciel à ton nom balaie l'arène (rase la horde, 8 % de la vie du Patron), RAGE pour tout le chat 10 s (dégâts x2) | Grande bannière, laser, écran qui tremble |
| BOMBARDEMENT | 500 à 999 | — | Arme ultime tout de suite, scies prêtées 20 s | Tapis de bombes sur toute l'arène, tout le chat relevé et soigné, Patron −15 % | Bannière, avions qui passent, explosions en ligne |
| LA STAR DU SOIR | 1 000 et plus | Galaxie (1 000), Lion… | Tenue d'or tout le live, arme ultime +10 niveaux, BOUCLIER 20 s | LA BOMBE : tous les ennemis à l'écran meurent, Patron −25 %, tout le chat relevé + RAGE 20 s | Flash blanc, pluie de billets dorés, son nom en géant 5 s |

- **Les cadeaux ne décident jamais seuls du résultat** (les règles TikTok visent les jeux où les cadeaux font le score) : les spectacles d'équipe retirent **au plus 25 % de la vie du Patron par manche**, le chat doit finir le travail. Et les ennemis tués par un spectacle (laser, bombes) **ne comptent pour personne** au classement : le classement des tués reste une course d'armes, que les boosts perso aident sans la remplacer.
- **Merci par son nom** : le Patron remercie (en râlant) chaque cadeau de 10 pièces et plus, avec le pseudo. C'est la première raison de donner : être vu.
- **Rendements décroissants** : le même palier refait par la même personne dans les 30 s dure 70 % du temps.
- **Une seule chose énorme à la fois** : les spectacles d'équipe passent dans une file (« ENSUITE : pseudo »), au moins 3 s d'écart. Les boosts perso sont immédiats.
- **Plafonds** : niveaux achetés plafonnés, une seule arme prêtée à la fois par candidat, un seul géant à la fois par candidat (un nouveau cadeau prolonge). Un nouveau venu n'est jamais inutile : la moitié de ce que font les gros cadeaux profite à toute l'équipe.
- **Le Patron ne doit pas punir le chat pour les cadeaux** : sa vie suit les dégâts mesurés hors boosts (on ne compte pas une manche où un gros cadeau a tout rasé comme la nouvelle normale).
- **Pendant les inscriptions et le COUPEZ**, un cadeau garde ses effets : les niveaux sont acquis, le géant et la frénésie attendent le début du show, les spectacles d'équipe partent au début du show.

### 14.3 Les likes, les follows, les partages, le fan club

| Action | Pour toi | Pour l'équipe |
|---|---|---|
| Likes | **Tapoter = booster** (version 5) : plus tu tapotes pendant la manche, plus ton perso tire vite et fort, jusqu'à x2 (environ 12 likes par seconde pendant 2-3 s). Ça redescend en 5 s quand tu arrêtes. Un « x1,6 » rose s'allume à côté de ton pseudo. | La jauge d'**AUDIMAT** monte. Pleine : « LE PUBLIC EN VEUT PLUS » : tout le chat relevé, soigné, RAGE 8 s. Sa taille suit le rythme des likes, pour se remplir environ toutes les 40 s de combat. |
| Suivre le compte | Médaille, BOUCLIER 5 s | Audimat |
| Partager le live | — | « +1 NIVEAU POUR TOUT LE CHAT » pour la manche (3 fois par manche au plus) |
| Rejoindre le fan club | Passe **sous contrat** (14.6) : grande annonce, double anneau doré, +2 niveaux de départ | — |
| S'abonner (TikTok LIVE Subscription, abonnement Twitch) | Comme un cadeau BOMBARDEMENT, et sous contrat | Comme un cadeau BOMBARDEMENT |
| Raid Twitch | — | « RAID ! » : tout le chat relevé + RAGE 15 s, le raider est annoncé |

### 14.4 Le classement des tués et le récap

- **Pendant le combat** : un petit top 3 des tués de la manche, sur le côté, sous le HUD (pseudo en couleur + tués). Rien de plus : ça reste lisible.
- **La couronne** : le meilleur tueur de la manche porte la couronne pendant la manche suivante (couronne dorée au-dessus de la tête, toujours nommé, +2 niveaux d'arme). Le Patron le vise en priorité.
- **COUPEZ ! (10 s au lieu de 8)** : le résultat, puis le **récap** : un podium (top 3 de la manche, gros pseudos, gros chiffres de tués), puis les places 4 et 5 ; deux prix gratuits (« DERNIER DEBOUT », « MEILLEUR NOUVEAU ») pour que tout le monde puisse être cité ; « MERCI AUX SPONSORS » (top 3 des donateurs du live) ; une ligne « NOUVEAU RECORD » quand il y en a un. Si un spectateur sans contrat est dans le top 5 : « Sous contrat, tu aurais gardé +N niveaux ».
- **Pendant les inscriptions** : le top 5 du live (tués cumulés) et le record du jour.
- **Les kills sont vraiment comptés** : chaque coup sait de quel candidat il vient (`Combat.Attacker`), le dernier qui touche a le kill. Plus d'approximation « le plus proche ».

### 14.5 Les plateformes

- **TikTok, voie principale : TikFinity** (application Windows gratuite, faite par l'auteur de tiktok-live-connector). Elle se branche sur ton live et envoie les événements en local (`ws://localhost:21213`) ; le jeu les lit directement. Une connexion ouverte ne prouve pas que TikFinity est branché sur le live : le jeu ne dit « connecté » qu'à l'arrivée des premiers événements.
- **TikTok, plan B : le petit programme Node** (`Tools/LiveBridge`), avec tiktok-live-connector 2.5. Il renvoie exactement le même format que TikFinity, sur `ws://127.0.0.1:21214`. Il signe ses connexions via Euler Stream (gratuit jusqu'à environ 1 500 requêtes par jour, clé optionnelle au-delà) et ne se reconnecte pas tout seul : le programme s'en charge. Bibliothèque non officielle : elle peut casser du jour au lendemain.
- **Ce que TikTok envoie vraiment** (vérifié dans le code de la bibliothèque) : l'identifiant numérique, le pseudo, `isSubscriber`, `followRole`, et `teamMemberLevel` = **le niveau dans le fan club** (0 = pas membre). On rejoint le fan club en envoyant le cadeau « Heart Me » (1 pièce). L'abonnement payant s'appelle maintenant **Super Fan** (9,99 $ par mois, depuis septembre 2025) ; il compte comme un abonnement (500 pièces). Un combo de cadeaux envoie plusieurs événements : on ne compte que le dernier (`repeatEnd`).
- **Twitch** : le jeu lit directement le chat de la chaîne, sans compte (IRC anonyme) : messages, Bits, abonnements, abonnements offerts, raids. Les follows demanderaient une connexion au compte : pas pour la première version.
- **Un fichier de réglages** (`survis_config.json`, à côté du jeu) : TikTok oui/non, chaîne Twitch, simulateur oui/non. Pas besoin de recompiler.
- **Valeurs Twitch** : 1 Bit = 1 pièce. Abonnement Prime ou niveau 1 = 500 pièces, niveau 2 = 1 000, niveau 3 = 2 500. Abonnement offert = pareil, au nom de celui qui offre.
- **Le simulateur** (sans live) envoie aussi des likes, des cadeaux de chaque palier, des follows, des partages et des adhésions au fan club, pour tout tester au clavier.

- **Règles de monétisation TikTok à respecter** (paraphrase d'octobre 2026, à relire dans l'appli avant le premier live) : un live surtout automatique, sans le créateur, **ne peut pas gagner d'argent** ; les lives en boucle ou statiques non plus ; le « gift-baiting » est puni, y compris « opposer deux camps et faire choisir avec des cadeaux ». Donc : **le propriétaire est présent et commente** (micro, caméra en incrustation, il joue le Patron au clavier quand il veut) ; jouer reste gratuit (un commentaire) ; aucun cadeau n'aide le Patron ou ne sabote un autre spectateur. TikTok encourage d'ailleurs les petits cadeaux (5 pièces ou moins) liés à un remerciement ou à un effet : c'est exactement le palier BOOST.
- **Twitch** : 18 juin 2026, le double format (horizontal + vertical en même temps) est ouvert à tous, avec OBS 32+. Le jeu en 1080×1920 sert de canal vertical ; pour le canal horizontal, on le place au milieu d'une scène 1920×1080 avec le classement et le chat sur les côtés.

### 14.6 La persistance : « sous contrat »

- **Tout le monde a un profil** : lives, série, tués cumulés, couronnes, pièces données, arme préférée. Les rangs de présence (section 7) restent.
- **Sous contrat** = membre du fan club, abonné, ou 300 pièces données au total (sur tous les lives).
- **Ce que garde un candidat sous contrat** : ses niveaux achetés d'un live à l'autre, et des niveaux de départ selon son rang (Habitué +1, Favori +2, Vétéran +3, Légende +4). **Plafond : +6 niveaux de départ au total**, pour qu'un habitué soit fort sans écraser un nouveau. Il a un double anneau doré et son arrivée est annoncée.
- **Sans contrat** : ses niveaux achetés tiennent tout le live puis disparaissent ; le récap lui dit ce qu'il aurait gardé.
- **Le rang vient de la présence, pas de l'argent** (lives, manches jouées). L'argent achète des boosts et le contrat, pas le rang.

### 14.7 Lisibilité sur téléphone (repères pour 1080×1920)

- TikTok couvre le haut (pseudo de la chaîne, spectateurs : y 0 à 280), les bannières de combo de cadeaux à gauche (y 1000 à 1200), les commentaires sur les 70 % gauche (y 1150 à 1750) et la barre de saisie (y 1750 à 1920). Les grosses animations de cadeaux TikTok couvrent tout l'écran 3 à 8 s. Ces repères sont estimés : à mesurer au premier live.
- Tout ce qui compte (chrono, vie du Patron, audimat, bannières, classement) tient entre y 280 et 1100. Le bas de l'écran n'est que du décor : le Patron ne s'y gare jamais.
- Texte principal 48 px au moins. Les pseudos ne s'affichent que pour : le top 3, la couronne, les candidats boostés ou qui viennent d'écrire.

## 15. Version 5 : lisible, avec des menus (26 novembre 2026)

Demande du propriétaire après avoir regardé une manche : « des petits menus pour que les gens se retrouvent vite », « on voit pas les ennemis, on voit pas sur quoi ils tirent », « on distingue pas les joueurs et les ennemis », « le Patron perd tout le temps », « les bruitages sont horribles, beaucoup trop », « s'il tapote en likant, son joueur tire plus », « s'il écrit pendant le combat, son perso parle, mais modéré », et un programme .exe.

- **Trois écrans, un par moment de la manche** :
  - **Inscriptions** = un menu : manche, score, compte à rebours, « ÉCRIS DANS LE CHAT POUR JOUER », la liste des **INSCRITS** qui s'agrandit (grandes lignes, puis 2 et 3 colonnes, puis « +N en attente »), les armes, les cadeaux, « TAPOTE = TIR x2 ».
  - **Combat** = un bloc compact en haut (score et chrono, vie du Patron, audimat, top 3, réplique du Patron) qui finit au-dessus de y 610 : il ne cache plus jamais le Patron ni les candidats.
  - **COUPEZ** = un menu de fin : page PODIUM (podium, prix gratuits, record), puis page CLASSEMENT (tableau : tués, dégâts sur le Patron, arme, debout ou K.O.), sponsors, rappel du contrat.
- **Le Patron se voit** : 2,2 fois plus grand, il tombe du ciel sur un cercle doré au milieu de l'arène et reste dans la bande visible.
- **Les ennemis se voient** : un disque rouge sous chacun ; ils entrent par les bords gauche et droit, les hordes sont annoncées (« HORDE À GAUCHE ! ») avec des marques rouges au bord de l'écran. Les armes ne visent que ce qu'on voit, avec des portées plus courtes.
- **Le Patron gagne parfois** : il mesure les dégâts du chat pendant ses 4 premières secondes au sol (il encaisse peu pendant ce temps), puis règle son armure pour que le combat dure ce qu'il faut. Ensuite, les K.O., les likes et les cadeaux décident. Une dureté cachée monte après une victoire du chat et baisse après une défaite : environ deux victoires du chat sur trois.
- **Les armes s'équilibrent seules** : après chaque manche, les dégâts de chaque famille sont ajustés pour que chacune fasse à peu près autant de tués par candidat.
- **Tapoter = booster** (14.3) et **les bulles de chat modérées** : insultes, liens, numéros, e-mails bloqués (le pseudo s'allume quand même), 40 caractères au plus, une bulle toutes les 9 s par spectateur, pseudos injurieux masqués (`Live/ChatFilter.cs`).
- **Le son** : en live, les armes ne font qu'un petit bruit discret de temps en temps, les ramassages, blessures et montées de niveau sont muets, et les grands moments (horde, Patron, cadeaux) baissent le reste (`SFX.LiveMix`).
- **SURVIS.exe** : menu `Survivor > Live > Construire SURVIS.exe (Windows)` → `Builds/SURVIS/` (le jeu s'ouvre directement en live, en fenêtre verticale), avec `survis_config.json` (TikTok par TikFinity activé) et `LANCER LE LIVE.txt`.

## 16. Direction artistique du live (26 novembre 2026)

Demande du propriétaire après avoir regardé le live : « l'arène doit être belle, les menus doivent être beaux, là c'est vraiment moche », « que tout soit bien expliqué, beau, intuitif, facile, que n'importe qui comprenne vite », « un vrai design de jeu vidéo, fait avec le cœur, qui fait PRO ».

**L'idée** : SURVIS est une **émission de télé en direct**, lisse et cynique, tournée **de nuit** dans une ville fermée. Tout ce qu'on voit doit avoir l'air produit par une chaîne : un plateau, des projecteurs, des caméras, un logo, des bandeaux d'info. Le décor raconte l'histoire (REGEN a construit un plateau au milieu des ruines), l'interface parle comme une chaîne sportive (bandeaux inclinés, chiffres énormes, or et noir).

### 16.1 Les couleurs (une couleur = un sens, partout)

| Couleur | Sens | Exemples |
|---|---|---|
| **Or** `#F6C445` (encre sombre `#16110A` dessus) | L'émission et le Patron : la marque, les étiquettes de phase, le camp du Patron, les récompenses | logo SURVIS, « INSCRIPTIONS », score du Patron, barre du Patron, podium, record |
| **Menthe** `#4FDB8F` | L'équipe du chat | « LE CHAT », son score, INSCRITS, « ENSEMBLE », DEBOUT |
| **Rose** `#FF4F7B` | Les likes | AUDIMAT, TAPOTE, le « x1,6 » au-dessus d'un perso |
| **Cyan REGEN** `#3CCBDD` | Le système (la société du Patron) : armes, contrat, fan club | « TON ARME », les noms d'armes, le rappel du contrat |
| **Rouge** `#FF4A3D` | Le danger, et seulement lui | attaques du Patron (« LARGAGE ! »), 3 dernières secondes, K.O., le point EN DIRECT |
| Verre de nuit `#0B0F15` à 88-95 % | Le fond de tous les panneaux | |
| Encre `#E6E9EC`, légende `#8E9AA8` | Le texte, les petites légendes | |

L'ambre reste réservé à l'infection (la bible). Les couleurs des paliers de cadeaux et des joueurs ne servent qu'à leurs puces et à leurs noms. Dans l'arène, la bande des candidats reste **sombre et calme** : rien de rouge ni de saturé sous les combattants (les disques rouges = ennemis, les anneaux = joueurs).

### 16.2 La typographie

- **Roboto Black italique** : les titres, le logo, les chiffres qui comptent (l'inclinaison fait « chaîne sportive »). MANCHE 3, LE CHAT GAGNE !, les scores, l'horloge.
- **Roboto Bold** : les pseudos, les étiquettes.
- **Inter SemiBold** : les explications (une ligne, deux au plus).
- Tailles fixes, sans mise à l'échelle : appel principal 50 à 66, titres 40 à 60, texte clé 40 et plus, légendes 24 à 30 (jamais plus d'une ligne).
- Une police d'affichage condensée (libre de droits) ferait encore mieux pour les titres et le logo : voir le rapport (à valider par le propriétaire avant tout téléchargement).

### 16.3 Les pièces de l'interface (`Live/LiveHUD.Style.cs`)

- **Panneau de verre** (`Glass`) : rectangle arrondi sombre, un filet de lumière en haut, une barre d'accent de la couleur du rôle (à gauche, en haut ou en bas).
- **Étiquette inclinée** (`Tag`, `SlantPlate`) : la forme de l'émission (« / / »), pour les phases, « LE PATRON », « MERCI AUX SPONSORS ».
- **Boîte de score pleine** (`Solid`) : menthe pour le chat, or pour le Patron, chiffre sombre.
- **Anneau de compte à rebours** (`MakeRing`) : un arc doré qui se vide, les secondes au centre, rouge pour les 3 dernières.
- **Reflet** (`AddShine`) : une lueur qui traverse les plaques dorées toutes les quelques secondes.
- **Pictogrammes** (`LiveHUD.Icons.cs`) : bulle de chat (écrire), toucher (tapoter), cadeau, cravate (le Patron), viseur (tués), couronne, cœur, contrat.
- **Le mouvement** : tout entre en glissant ou en « pop » (0,25 à 0,35 s, sortie douce), les chiffres battent quand ils changent, le point EN DIRECT clignote, la traînée blanche de la barre du Patron montre chaque coup. Les alertes repartent en glissant vers la droite (jamais un fantôme transparent par-dessus le HUD).
- **La transition entre deux moments** (`PlayStinger`) : une bande dorée inclinée « SURVIS / LE SHOW COMMENCE » traverse l'écran en 0,75 s, suivie d'une bande sombre, comme un jingle de chaîne.
- **Les pseudos dans l'arène ne se chevauchent plus** : chaque étiquette va à la place libre la plus proche (au-dessus ou en dessous), jamais dans le HUD ni coupée par le bord de l'écran.

### 16.4 Les écrans

- **Bandeau du haut** (tous les moments, y 280-328) : la puce « SURVIS » dorée + le point rouge EN DIRECT, puis la ligne qui tourne (explications, cadeaux, arrivées).
- **INSCRIPTIONS** : en-tête (MANCHE 3, score, niveau du Patron, anneau DÉPART) ; le grand appel doré **« ÉCRIS DANS LE CHAT POUR JOUER »** (étape 1) ; trois cartes numérotées : **TAPOTE** (rose), **CADEAU** (or), **ENSEMBLE** (menthe : faites tomber le Patron) ; puis INSCRITS (à gauche) et CADEAUX + TON ARME (à droite). Comprendre le jeu = lire de haut en bas.
- **COMBAT** : le « scorebug » d'une chaîne de sport (LE CHAT | horloge | LE PATRON), la barre du Patron avec son étiquette de niveau, l'AUDIMAT, le top 3 (médailles), la réplique du Patron en bandeau bas (« LE PATRON » doré + citation), les attaques en alerte rouge. Tout tient au-dessus de y 601.
- **ALERTES** (gros cadeaux, annonces) : un bandeau « flash info » qui glisse de la gauche, lavé de la couleur du palier, badge cadeau, le pseudo en très grand, l'effet dessous, un reflet qui passe.
- **COUPEZ** : en-tête du résultat, un sélecteur PODIUM | CLASSEMENT, le podium (médailles or, argent, bronze), les prix, le record en plaque dorée ; puis le tableau, les sponsors et le rappel du contrat.
- **Pseudos dans l'arène** : pastilles arrondies sombres, bulle blanche arrondie pour le chat modéré.

### 16.5 Le plateau (`Live/LiveStage.cs`, décor `Art/Props/LiveSet.fbx`)

Construit au lancement du mode live seulement (le jeu solo ne change pas).

- **La scène** (la bande des candidats) : un sol de studio sombre et brillant en dalles de 2 m, un cercle discret au centre, des bords à chevrons or et noir, une lèvre LED à l'avant et à l'arrière.
- **La fosse** (bas de l'écran, sous les commentaires TikTok) : projecteurs au sol, une caméra sur rail, une caméra sur pied, une grue, le logo SURVIS peint au sol (« une production REGEN »), des barrières REGEN, des flight cases, des enceintes. Le logo reste discret pour ne pas gêner la lecture des commentaires.
- **Le fond** (haut de l'écran, sous le HUD et la barre TikTok) : le mur LED avec le logo, EN DIRECT et une ligne qui suit la manche, deux tours de projecteurs, des enceintes, des conteneurs REGEN et la ville fermée derrière.
- **La lumière** : une émission de nuit. Le soleil devient une lune froide, une lumière principale chaude éclaire la scène, des faisceaux balaient depuis les tours, un étalonnage « télé » par-dessus celui du jeu (plus de contraste et de couleur, LED qui brillent, coins assombris).
- **Une ambiance par moment** : INSCRIPTIONS or et calme, LE SHOW blanc froid et cyan, LE PATRON rouge qui pulse comme une alarme, COUPEZ des éclats dorés. Les LED des bords font une chenille qui accélère avec la tension.
- **Les pièces 3D** sont faites par `Tools/Blender/assets/live_set.py` (kit `cordon_kit.py`, palette commune, nouvelles pastilles LED ajoutées en fin de palette) ; `Editor/LiveSetArtSetup.cs` les relie à `Resources/Live/LiveSetArt.asset`. Si un fichier manque, le plateau se construit sans lui.

### 16.6 Le Patron en 3D (27 novembre 2026)

Avant, le Patron du live empruntait le corps du Boucher (le boss du solo, un monstre couvert d'ambre). Il a maintenant le sien : **Konrad Vell**, PDG de REGEN, en méchant de télé riche et puissant.

- **Le look** : costume bleu nuit sur mesure, chemise blanche, **cravate en or**, pochette dorée, cheveux plaqués en arrière aux tempes argentées, lunettes fumées cerclées d'or, oreillette, montre en or, et son **pistolet plaqué or** dans la main gauche. Par-dessus le costume, l'**exosquelette prototype REGEN** : plaques blanches comme son armée REGEN-SEC, mais bordées d'or (c'est le patron), lumières cyan REGEN. Un sac d'énergie entre les omoplates (fente cyan dessus, cœur cyan derrière, deux cheminées), deux grosses épaulières, une colonne vertébrale en métal, une ceinture à vérins de hanches, des montants le long des bras et des jambes, des plaques de tibia, des semelles renforcées, et un **gantelet de frappe** sur le poing droit. Deux sangles noires sur la poitrine rappellent le gilet pare-balles de la bible.
- **Vu d'en haut** (la caméra du live) : deux épaulières blanches cerclées d'or autour d'une tête sombre, le sac blanc à fente cyan derrière, le gantelet blanc à droite, l'éclat doré du pistolet à gauche. L'or reste la touche de l'émission ; pas de rouge (le danger) ni d'ambre (l'infection) sur lui. Quand on le touche, il lâche des éclats blancs, des étincelles cyan et de l'huile sombre (pas de sang).
- **Ses mouvements** (mêmes noms que le Boucher, l'IA du boss le pilote sans changement) : marche sûre de lui, torse bombé et menton levé ; **Idle**, il balaie son plateau du regard ; **Attack**, une fente profonde et un coup de gantelet dans le sol ; **Windup** (0,75 s avant sa charge), il se fait craquer la nuque, se ramasse derrière son épaulière droite, le sac s'emballe ; **Charge**, il fonce épaule en avant, tête baissée ; **Special** (l'anneau de projectiles), il lève son pistolet doré et tire en l'air, le sac pulse.
- **Les fichiers** : le script `Tools/Blender/assets/patron.py` (kit `cordon_kit.py`, palette commune, une seule couleur par surface, aperçus `Tools/Blender/previews/patron*.png`) exporte `Art/Characters/Patron.fbx`. `Editor/PrototypeBuilder.Patron.cs` en fait le prefab `Prefabs/Enemy_Patron` et le type `Data/Patron.asset` (les chiffres du boss solo, recopiés à chaque construction : le combat ne change pas), relié à `Resources/Live/LiveSetArt.asset`. C'est fait tout seul quand `Patron.fbx` apparaît, par `Build Prototype Scene`, ou par le menu `Survivor > Live > Construire le Patron (Patron.fbx)` (à relancer si on ajoute ou renomme une animation). Si le modèle manque, le live reprend le corps du Boucher.
- **Pistes** : l'équipement par paliers de 10 niveaux (essaim de drones, hélicoptère, sérum « Patron Greffé ») n'a pas encore de modèle ; l'exosquelette est porté dès le niveau 1.

**Vérifier le rendu** : menu `Survivor > Live > Captures automatiques de chaque moment` (case cochée), puis lancer le live : chaque moment de chaque manche (inscriptions, show, Patron, COUPEZ podium et classement, grosses alertes) est enregistré en 1080×1920 avec l'interface dans `Captures/live_r{manche}_*.png`.

**Règles pour la suite** : une nouvelle information à l'écran prend une des pièces ci-dessus et une couleur du tableau 16.1, jamais une nouvelle couleur ; on ne met rien d'important sous les commentaires ni au-dessus de y 280 ; rien de saturé dans la bande des candidats.

## 17. Lisibilité des combats quand l'arène est pleine (27 novembre 2026)

Demande du propriétaire, « un point d'honneur » : avec beaucoup de joueurs, « il y a trop d'attaques en même temps, on ne voit plus rien, ça clignote de partout ». Il faut continuer à voir les attaques, mais garder le décor ; comprendre **qui attaque qui, où et quand**, même avec beaucoup d'ennemis ; dynamique, visible et beau.

**Ce qu'on voyait à 24 candidats** (captures du 27/11) : les lames de machette blanches éparpillées partout (on ne savait pas à qui elles étaient), des gerbes jaunes de pompe toutes pareilles, un éclair Tesla tombé de 14 m qui traversait tout l'écran et le titre, des grands anneaux de plus de 4 m qui se superposaient, chaque ennemi qui flashait en blanc à chaque impact, les anneaux des candidats blessés qui clignotaient 4 fois par seconde.

**Les quatre règles** (`Live/LiveClarity.cs`, appliquées par `Core/GameFX.cs`, en live seulement : le solo ne change pas) :

1. **Priorité.** Trois niveaux d'effets :
   - **Majeur**, jamais coupé ni atténué : le danger (cercles d'alerte, attaques du Patron et des drones, son anneau d'enragement, sa chute), les spectacles des cadeaux, les moments personnels (K.O., relevé, retour par le chat, nouveau palier, arrivée d'un spectateur). Dans le code : `using var _ = LiveClarity.Major();`.
   - **Attaque** d'un candidat (éclair de tir, balle, traînée, lame, arc électrique, impact, explosion de ses tirs).
   - **Mineur** : likes, montées de niveau, sang et débris, fumée.
   Les attaques et les mineurs partagent un **budget par seconde** (flashs, anneaux, étincelles, éclairs, fumées) qui baisse quand l'arène se remplit, et ils rapetissent et pâlissent avec la foule (`LiveClarity.Load` : 0 à 5 candidats debout, 1 à 18 et plus, ou quand les attaques demandent plus de 150 effets par seconde ; lissé sur 0,6 s, il ne saute jamais). Un effet mineur ne remplace jamais un effet majeur encore à l'écran.
2. **Chaque joueur a sa couleur, ses attaques aussi.** Les tirs, traînées, impacts, arcs Tesla, explosions et le reflet des lames d'un candidat prennent la couleur de son anneau au sol (celle de son pseudo). Suivre une couleur, c'est suivre un joueur ; une étincelle verte sur un ennemi, c'est le joueur vert qui le frappe.
3. **Sous l'éblouissement.** Les attaques des candidats restent sous le seuil du bloom (luminosité 0,92, seuil 1,0) : elles se lisent sur le sol sans briller par-dessus le décor. Seuls le danger et les spectacles brillent. Pas de grande onde (plus de 4 m) en dehors du danger et des spectacles.
4. **Rien ne clignote.** Un ennemi flashe en blanc au plus 3 fois par seconde (une pulsation, plus un stroboscope) ; l'anneau d'un candidat blessé gonfle doucement vers le rouge au lieu de clignoter ; un coup reçu fait virer son anneau au rouge 0,35 s (on voit qui se fait attaquer, sans rien ajouter par-dessus) ; la foudre de la Tempête électrique tombe de 3,2 m au lieu de 14 ; la machette n'a plus de contour sombre (`M_CordonDecor`).

5. **Rien ne tremble.** La caméra du live ne tremble plus jamais (caméra de plateau fixe) : les tremblements, déclenchés en continu par les explosions des candidats, faisaient vibrer toute l'image et tous les noms (ils suivent la caméra). Le Patron ne clignote plus avant ses attaques : lueur ambrée fixe, puis blanc fixe pour le dernier tiers. Le texte « À CE RYTHME… » garde sa taille (seule sa couleur pulse). Les anneaux au sol restent sous l'éblouissement pour garder la couleur du joueur.

**Ce qui ne change pas** : les dégâts, portées, vitesses et cadences (rien de gameplay), le solo, les cercles d'alerte.

### 17.1 Chaque spectateur retrouve son perso (27 novembre 2026)

Demande du propriétaire : « le spectateur doit pouvoir repérer son perso à chaque fois, sinon c'est sûr ils vont pas rester ». Avant, au-delà de 15 candidats, seuls 5 noms s'affichaient : un spectateur qui regardait sans écrire ne voyait jamais le sien. Règles (`Live/LiveHUD.Tags.cs`), en plus des priorités existantes et jamais coupées par elles :

- **La présentation** : les 4 premières secondes de chaque SHOW, TOUS les noms (sans bulle ; les « ÉCRIS POUR TE RELEVER » restent).
- **Petite arène** (8 candidats ou moins) : tous les noms en permanence.
- **Chaque action allume ton nom** : écrire, offrir, être appelé allume le nom au moins 2,5 s, même arène pleine (seules les bulles de texte restent plafonnées).
- **L'appel** : 2 places (3 au-delà de 15 candidats) font tourner les noms des candidats nommés le moins récemment, 2,5 s chacun : sans rien faire, chacun voit son nom revenir environ toutes les 20 s à 24 candidats.
- **Tapoter** : le nom et son « x1,6 » 2,5 s, puis 7 s de repos (4 tapoteurs nommés à la fois au plus).
- **Plafond** : au-delà de 15 candidats, jamais plus de 12 noms à la fois (les K.O. non comptés).
- Le nom est écrit dans la couleur de l'anneau du joueur : nom, anneau et tirs ont la même couleur.

### 17.2 Le moniteur du plateau et les zones safe (27 novembre 2026)

Demande du propriétaire : « intégrer dans le décor un écran qui affiche les infos de la partie », « bien intégré, on ne doit pas sentir que c'est ajouté », « faire attention aux zones safe », « un maximum d'infos utiles, rien d'inutile », « que ça libère de l'espace visuel ».

**Les zones safe** (`LiveSafeZone` dans `Live/LiveScreen.cs`, image 1080×1920, origine en haut à gauche) : ce que TikTok recouvre, à mesurer au premier live et à corriger là, une seule fois :
- en-tête (nom de la chaîne, spectateurs) : y 0-280 ;
- bandeaux de combos de cadeaux : x 0-540, y 1000-1200 ;
- commentaires : x 0-756, y 1150-1750 (les 70 % gauche du bas) ;
- barre de saisie et boutons : y 1750-1920.
Tout ce qui doit être lu se place hors de ces rectangles (`LiveSafeZone.IsSafe`).

**Le moniteur** (`LiveScreen`) : un vrai moniteur de plateau sur pied, dans le tiers droit de la fosse (x 758-1072, y 1414-1746, à droite des commentaires), posé par `LiveStage.BuildPit`. C'est un objet du décor (cadre 3D, pied, lignes de balayage) dont l'écran est net comme le HUD (1 unité = 1 pixel de l'image). Règles de lecture sur téléphone : chaque ligne fait au moins 40 px, une seule info courte par ligne, les noms sont coupés à 10-12 caractères avec « … », un titre long passe sur deux lignes coupées à l'espace du milieu, jamais au milieu d'un mot. Ce qu'il montre, par priorité :
1. **Un moment** (4 à 6 s, 4 en attente au plus) : un gros cadeau (« MERCI ! », le pseudo dans sa couleur, le cadeau, l'effet), l'audimat plein, une arrivée ou une montée de rang d'un habitué.
2. **Les K.O.** pendant un combat : tous, par pages de 4 qui tournent toutes les 2,5 s (« 9 K.O. · 1/3 »), ceux qui n'ont pas encore écrit d'abord ; un K.O. qui a écrit passe en menthe avec son compte à rebours (« lea_92 3 s »).
3. **Sinon** : « ÉCRIS / POUR JOUER » et le nombre de joueurs (ou en attente).

**Ce que ça a libéré** : plus de grosse bulle rouge « ÉCRIS POUR TE RELEVER » au milieu de l'arène (le K.O. garde juste son nom et « K.O. » au-dessus de lui, et les étiquettes K.O. tournent aussi), plus de carte d'alerte posée sur le tableau des scores pour les gros cadeaux (le moniteur remercie, le bandeau du haut porte la ligne ; la carte ne sert plus que si le moniteur n'existe pas). La caméra sur pied et la grue de la fosse ont été déplacées pour ne jamais passer devant l'écran.

**Ajouter un écran** : `LiveScreen.Build(parent, camera, rectangle de l'image, matériau du cadre, false)` avec un rectangle hors des zones TikTok ; pour un nouveau type d'info, un moment se pousse avec `LiveScreen.Pit.Moment(titre, couleur, nom, couleur du nom, ligne 1, ligne 2, secondes)`.

**Réglages** : budgets et facteurs en haut de `LiveClarity.cs` (`Rates`, `Shrink`, `Dim`, `Thin`, `AttackHdr`) ; `Enemy.LiveFlashGap` ; `TeslaWeapon.liveStrikeHeight`.

## 18. Version 6 : c'est le chat qui fait gagner (27 novembre 2026)

Demande du propriétaire : « le Patron ne doit pas gagner ou perdre tout le temps. Si les spectateurs ne sont pas actifs, s'ils n'aident pas assez, il n'y a pas de victoire. Ce sont leurs interactions qui décident. Adapté au nombre d'inscrits : à 2, on ne met pas autant d'ennemis qu'à 10 000. Proportionnel, mais avec une vraie difficulté. Sinon les gens regardent et partent. »

### 18.1 Le Patron : plus de « dureté cachée », c'est l'activité qui décide

- **Avant** : une dureté cachée montait après une victoire du chat et baissait après une défaite (section 15). Résultat : environ deux victoires sur trois, **quoi que fasse le chat**. Supprimée.
- **Maintenant** : à l'atterrissage, le Patron mesure pendant 4 s (jusqu'à 8 s avec 1 ou 2 candidats) les dégâts du chat **sans les boosts** (likes, cadeaux, rage divisés). Puis son armure est réglée une fois : sans aucun boost et sans aucun K.O., il faudrait au chat **1,2 fois le temps qui reste** pour le faire tomber (+0,05 par niveau du Patron, 2 au plus). Un chat qui ne fait que regarder **perd** ; les K.O. s'ajoutent (un chat passif a la moitié de ses candidats à terre pendant le combat).
- **Ce qui fait gagner** : les likes (tir jusqu'à x2 pour celui qui tapote, l'audimat), les messages (les K.O. se relèvent, les blessés se soignent), les cadeaux (boosts et spectacles).
- **Le niveau reste la progression visible** : +1 après une victoire du chat, −1 après une défaite. Un chat très actif monte haut (le record), un chat normal se stabilise autour du niveau 3-4.
- **Les cadeaux ne décident jamais seuls** : les spectacles prennent au plus 25 % de la vie du Patron par manche (corrigé : son armure cachée faussait ce plafond), et la RAGE d'équipe offerte par les cadeaux est limitée à 20 s par manche. Un cadeau ne rend jamais la manche suivante plus dure (la mesure ignore les boosts ; seul le niveau, gagné par une victoire, monte).
- Si une rafale énorme (cadeaux, raid) lui retire plus de 30 % pendant sa mesure, il est mesuré tout de suite : il y a toujours un combat.

### 18.2 Écrire garde ton perso en vie

| Situation | Tu écris dans le chat | Limite |
|---|---|---|
| Ton perso est K.O. | **Il se relève** avec la moitié de sa vie (son anneau s'allume, ton message s'affiche) | une fois toutes les 15 s ; si tu écris pendant l'attente, il se relève dès qu'elle est finie (« DEBOUT DANS 6 s ») |
| Ton perso est debout | **Il récupère un quart de sa vie** | une fois toutes les 10 s |
| Tout le chat est K.O. | **7 s pour écrire** (« TOUT LE CHAT EST K.O. — ÉCRIVEZ ! 5 ») : chaque message relève son perso tout de suite, sans attente | sinon le Patron gagne |

Un spectateur qui n'écrit pas reste à terre (jusqu'à l'audimat, un cadeau ou la manche suivante) : son perso ne tire plus, le chat fait moins de dégâts.

### 18.3 Une difficulté à la taille du chat

- **Ennemis sur scène** : proportionnels aux candidats debout (0,8 par candidat au début du show, 1,9 à la fin, 0,56 pendant le Patron), **3 au moins**. 2 candidats = 3 ennemis, 24 = 45.
- **Hordes** : 1,9 corps par candidat debout (+5 % par niveau), de 4 à 48.
- **Attaques du Patron** (et frappes de drone du show) : toutes les 4,5 s × √(12 / candidats debout), de x0,85 à x2,2 : 2 candidats en reçoivent une toutes les ~10 s, 24 toutes les ~4 s. Largage : 2 soldats, 4 à partir de 14 candidats. Conteneur : un demi-infecté par candidat (3 à 8). Ses propres coups : x0,6 à 1 candidat, plein à partir de 9.
- **Grosse audience (10 000 spectateurs)** : 24 candidats à l'écran au plus ; le boost de likes est par candidat (x2 au plus) ; l'audimat suit le rythme des likes **sans plafond** (avant : 6 000 likes, rempli toutes les quelques secondes par une grosse audience) et ne se déclenche qu'une fois toutes les 25 s ; RAGE des cadeaux limitée (18.1).
- **Les likes comptent plus** : x2 dès 9 likes par seconde (avant 12) ; audimat plein en ~30 s de combat (avant 40), RAGE 10 s (avant 8).

### 18.4 L'enjeu à l'écran

- **Sous la barre du Patron**, une ligne dit où va le combat (`Live/LiveHUD.Stakes.cs`) : pendant sa mesure « SANS VOS LIKES, IL GAGNE — TAPOTEZ ! » (rose) ; puis « À CE RYTHME : IL TOMBE ! » (menthe), « À CE RYTHME : C'EST SERRÉ — TAPOTEZ ! » (rose), « À CE RYTHME : IL S'EN SORT — TAPOTEZ ! » (rouge, qui pulse). Quand des candidats sont K.O., l'appel alterne avec « ÉCRIVEZ ! ». Calcul : la vie qui lui reste ÷ les dégâts qu'il prend vraiment (lissés sur 3 s) ÷ le temps restant, avec une marge pour ne pas clignoter.
- **Pendant le show**, la même ligne n'apparaît que s'il y a des K.O. : « 3 K.O. — ÉCRIVEZ POUR VOUS RELEVER ».
- **Au-dessus des K.O.** (les 5 derniers tombés) : leur pseudo « K.O. » et une bulle rouge « ÉCRIS POUR TE RELEVER », ou menthe « DEBOUT DANS 6 s ».
- **Les annonces** : « QUE LE SHOW COMMENCE ! · K.O. ? ÉCRIS DANS LE CHAT POUR TE RELEVER », « LE PATRON ARRIVE · SANS VOS LIKES ET VOS MESSAGES, IL GAGNE ! ». Le Patron chambre quand il s'en sort (« Pas de likes ? Le Patron s'en sort. ») et râle quand un candidat se relève.
- **Les inscriptions et le bandeau** apprennent les règles : TAPOTE (« sans likes, le Patron gagne »), RÉÉCRIS (« K.O. ? tu te relèves »), CADEAU.

### 18.5 Le simulateur et les mesures

- `LiveSimulator.activity` (touche **F10**) : **PASSIF** (ils s'inscrivent, puis rien), **NORMAL** (un quart des joueurs tapote, un message toutes les 2,5-5 s, la moitié des K.O. réécrivent en 2-8 s, une rose de temps en temps, un cadeau moyen rare), **TRÈS ACTIF** (60 % tapotent, un message par seconde, 9 K.O. sur 10 réécrivent en 1-4 s, cadeaux de tous les paliers). Il tourne au temps du jeu (un test en x4 voit le même chat qu'en x1). `midRoundExtra` = 0 garde l'arène à `autoTarget` pour un test.
- **Mesures du 27/11** (x4, puis une manche en x1 ; niveau remis à 1 à chaque scénario) :

| Scénario | Résultat | Combat |
|---|---|---|
| Passif, 16 | Patron 2/2 | il garde 63-67 % de sa vie ; la 2e fois tout le chat K.O. à 40 s |
| Normal, 16 | chat 4/6 | 37-42 s ; défaites au niveau 3 (de justesse) et 4 (17 % restants) |
| Très actif, 16 | chat 3/3 | 24-31 s (niveaux 1 à 3) |
| Normal, 3 | chat 2/3 | 17 s, 39 s ; défaite au niveau 3 (41 % restants) |
| Très actif, 3 | chat 2/2 | 9 s, 21 s (beaucoup de cadeaux pour 3 joueurs) |
| Passif, 3 | Patron 1/1 | tout le chat K.O. à 18 s, 96 % restants |
| Normal, 24 | chat 3/3 | 33-44 s (niveaux 1 à 3) |
| Normal, 16, en x1 | chat 1/1 | 44 s (une seconde avant la fin) |

Chaque manche écrit une ligne `[SURVIS] manche N : ...` (durée du combat, vie restante, debout en moyenne, boost moyen, part des spectacles, K.O., relevés par le chat, soins) et `[SURVIS] Patron mesuré : ...`.

## 19. Version 7 : studio pro, fans mis en avant, prêt pour le premier live (27 novembre 2026)

Demande du propriétaire : « que ce soit épuré, qu'on arrive à tout lire, des marges, un rendu de vrai studio » ; « les abonnés et ceux qui mettent des cadeaux mis en avant » ; « à la fin, des classements : top abonnés, top non-abonnés, un classement général » ; « on lance le premier live ce soir ».

- **Grille et typographie** (`LiveHUD.Style.cs`) : marges 48 px, espacements 8/16/24/32/48, cartes avec 24 px de marge intérieure, titres 56-72, texte courant ≥ 32, jamais sous 24. Au plus 3 blocs par écran.
- **Inscriptions** (`LiveHUD.Menu.cs`) : un seul point focal, « ÉCRIS DANS LE CHAT » ; la liste des inscrits grandit (1, 2 puis 3 colonnes) ; une carte d'aide tourne toutes les 5 s (en combat / cadeaux / ton arme).
- **Fans** (`LiveHUD.Fans.cs`, `LiveHUD.Tags.cs`) : badge doré sur le nom (contrat, cadeau du soir, follow du soir, habitué), liseré doré pour contrats et donateurs, lignes d'arrivée des soutiens, « MERCI À NOS SOUTIENS » aux inscriptions. Hook vocal prévu : `LiveHUD.FanAnnounced` (pas encore branché).
- **COUPEZ en 15 s, 3 pages** : PODIUM, CLASSEMENT (la manche), LE LIVE (classement général par tués depuis le début du live, à partir de la manche 2, + un tableau qui tourne : top abonnés / top donateurs / top non-abonnés avec « rejoins le fan club »). « Abonné » = suit le compte ou fan club / Super Fan (`IsAbonne`).
- **Lisibilité** : plus de tremblement de caméra en live (`CameraFollow.Shake` ignoré), plus de textes qui battent fort (audimat, chrono, compte à rebours, cœurs des likes adoucis), étiquettes de noms qui glissent au lieu de sauter, plafond d'étiquettes en arène pleine et étiquettes écartées du Patron (section 17).
- **Prêt pour le live** (`LiveMode.cs`, `Platforms/*`, `Docs/PremierLive.md`) : faux spectateurs verrouillés dès qu'une vraie plateforme est réglée (Ctrl+F12 pour un test), touches F2 (panneau opérateur), F6 (passer au moment suivant, `LiveRound.SkipPhase`), F7 (son) ; fenêtre 9:16 à la taille de l'écran ; noms « fantaisie » ramenés en lettres simples ; checklist pas à pas dans `PremierLive.md` (copiée à côté de l'exe).

## 20. Version 8 : on s'inscrit avec son arme, et les joueurs se battent entre eux (27 novembre 2026)

Demande du propriétaire : « le mec qui veut s'inscrire choisit son arme : tu nommes l'arme et ça t'inscrit avec », « une fois inscrit, si tu envoies une arme, tu changes d'arme, ça t'inscrit pas deux fois », « des trucs pour être au top du classement, que les gens soient meilleurs que les autres », « que le niveau de dopamine soit au max, que ce soit addictif », « que ça fasse la promotion du jeu qui va sortir ».

### 20.1 S'inscrire = écrire son arme

- **Pour jouer, on écrit le nom d'une arme**, n'importe où dans le message : « pompe », « je prends le revolver », « go machette ! », ou un emoji 🔫 (revolver), 🔪 🗡 ⚔ (machette), ⚡ (tesla), 💥 (pompe). Synonymes : pistolet, flingue, gun, glock, sniper, kalash, ak47 (ak, ak-47), m4, m16, mp5, mitraillette, mitrailleuse, uzi, famas, carabine ; fusil, shotgun, bazooka, roquette, grenade, explosif, dynamite, rpg ; couteau, poignard, katana, épée, hache, sabre, lame ; éclair, foudre, élec, électrique, taser. « pas la pompe » ne compte pas.
- **Un message sans arme n'inscrit pas.** Le bandeau répond au spectateur par son nom : « pseudo : ÉCRIS TON ARME POUR JOUER · POMPE · REVOLVER · MACHETTE · TESLA » (une ligne toutes les 8 s au plus, une fois par minute pour le même spectateur).
- **Un cadeau inscrit toujours** (avec l'arme de son profil, sinon une arme tirée de son identifiant). Un spectateur déjà venu dans ce live (sa place reprise parce qu'il ne faisait rien) revient avec n'importe quel message.
- **Inscrit, on change d'arme en l'écrivant** : tout de suite, même en plein combat, **au même niveau** (on ne perd rien). Le message doit commencer par l'arme ou être court (4 mots au plus) : une longue phrase qui parle d'une arme ne change rien. Pendant le combat, 8 s au moins entre deux changements (un mot écrit pendant l'attente est gardé : « POMPE dans 5 s »). Jamais deux inscriptions.
- **Réglage** : `"inscriptionParArme": false` dans `survis_config.json` revient à l'ancienne règle (tout message inscrit).
- **À l'écran** : la carte dorée des inscriptions dit « ÉCRIS TON ARME » / « pompe · revolver · machette · tesla » ; le bandeau « POUR JOUER, ÉCRIS TON ARME : … » ; le moniteur du plateau « ÉCRIS / TON ARME ».

### 20.2 Les joueurs les uns contre les autres (`Live/LiveRivalry.cs`)

Tout se gagne en jouant (tués, likes, messages) : aucun cadeau ne décide d'une rivalité, personne ne sabote personne (règles TikTok, section 14.5).

| Mécanique | Comment ça marche | Ce qu'on voit |
|---|---|---|
| **La guerre des armes** | À chaque manche, chaque arme marque ses tués ÷ ses joueurs (un joueur seul compte pour 2). L'arme gagnante donne **+1 niveau** à tous ceux qui la tiennent au début de la manche suivante (changer d'arme pendant les inscriptions pour rejoindre le camp gagnant, c'est permis). | À mi-show : « GUERRE DES ARMES : LA POMPE MÈNE » ; au COUPEZ, sur le moniteur : « LA POMPE GAGNE LA GUERRE DES ARMES » ; aux inscriptions : « LES POMPE ONT GAGNÉ · +1 NIVEAU CETTE MANCHE ». |
| **Les séries** | Tués sans tomber. 25 = EN FEU, 50 = INARRÊTABLE, 100 = LÉGENDAIRE (au premier test, le meilleur d'une manche faisait 110 à 170 tués, le 5e environ 70). Un K.O. remet la série à zéro : rester debout (likes, messages) compte pour toi, pas seulement pour l'équipe. | Bulle sur le perso à chaque palier, ligne au bandeau à 50, moment sur le moniteur à 100 ; le Patron chambre quand une série de 30 ou plus s'arrête ; « MEILLEURE SÉRIE » au COUPEZ. |
| **Le classement qui bouge** | Le premier change (15 tués au moins, une annonce toutes les 7 s au plus). | « pseudo PASSE 1er · devant X », « pseudo VEUT LA COURONNE » quand il dépasse le couronné, bulle « 1er ! ». |
| **Le record perso** | Battre son meilleur score d'une manche (20 tués au moins avant). | Bulle « RECORD PERSO ! », ligne au bandeau. |
| **Les duels** | « duel @pseudo » (ou « défi », « vs », « 1v1 », « battle ») : le plus de tués jusqu'à la fin de la manche (demandé pendant le COUPEZ : toute la manche suivante). « revanche » relance le dernier adversaire. Égalité départagée par les dégâts sur le Patron. 4 duels à la fois au plus, un duel par joueur, une demande toutes les 20 s. Le pseudo est cherché dans le nom affiché et dans le @ TikTok, sans majuscules ni accents, ou par un début unique. | « DUEL ! A DÉFIE B », bulles « DUEL vs B » puis « DUEL 12-9 » quand l'avance change ; au COUPEZ « A GAGNE LE DUEL · 23-17 contre B » (le premier sur le moniteur). Gagnés et perdus gardés dans le profil. |
| **Le ticket d'or** | Au début de chaque show, un joueur qui a écrit ou liké pendant les inscriptions est tiré au sort (3 candidats au moins ; pas le couronné, pas deux fois de suite). Les nouveaux et ceux qui n'ont rien donné ont 2 fois et 1,5 fois plus de chances : c'est le jackpot des joueurs gratuits, et une raison d'écrire à chaque manche. | **GÉANT 10 s et arme +2**, « TICKET D'OR » sur le moniteur, bulle sur le perso. |
| **Le roi du tapotage** | Le plus de likes pendant le combat de la manche (30 au moins). | « ROI DU TAPOTAGE : pseudo · 1 240 likes » au COUPEZ. |

- **Les nouvelles passent par les tuyaux existants** (`LiveGifts.News`) : une petite = une ligne du bandeau, une grosse = un moment sur le moniteur du plateau (« BRAVO ! pseudo »). Une ligne toutes les 2,6 s au plus (les plus importantes d'abord, 4 en attente au plus), un moment de moniteur toutes les 5 s au plus. Les pseudos sont modérés (`ChatFilter.Name`). En éditeur, chaque nouvelle s'écrit aussi dans la Console (`[SURVIS] rivalité …`).
- **Le profil garde** (`LiveProfile`) : `duelWins`, `duelLosses`, `bestStreak`, `warWins`.
- **L'équilibre des armes** (section 15) ne compte pas un joueur qui a changé d'arme pendant le combat.

### 20.3 Les cadeaux

- **Tous les cadeaux TikTok marchent** : ils sont classés par valeur en pièces (section 14.2), donc les centaines de cadeaux du catalogue, et les nouveaux, sont pris en compte sans liste à tenir.
- **Ce que le cadeau fait pour TOI passe en premier** dans les textes (le classement, c'est là que ça se joue) : BOOST « ton arme +1, tir x2 », GÉANT « ton perso géant, arme +3 », FRAPPE ORBITALE « ton arme +6, laser pour tous », BOMBARDEMENT « ton arme ultime, bombes », STAR « tenue d'or, écran rasé » ; la carte des inscriptions dit « CADEAU : ton perso plus fort ».

### 20.4 La promo du jeu

- `"promo"` dans `survis_config.json` : une phrase au bandeau pendant les inscriptions, une manche sur deux (par défaut « SURVIS ARRIVE SUR MOBILE · ABONNE-TOI » ; vide = rien).
- **Idées à valider par le propriétaire** (rien n'est promis à l'écran tant qu'il n'a pas décidé) : les 10 meilleurs du mois ont leur pseudo sur le mur des légendes du vrai jeu ; une tenue « vétéran du live » offerte à la sortie aux habitués ; un code à la fin de chaque live.

### 20.5 Finitions avant le premier vrai live (28 novembre 2026, nuit)

Demande du propriétaire : « c'est dans les détails que tout se joue », « que ça lag pas », « que tout soit jouable ».

- **Les inscriptions alignent les persos en bas de la bande** (`LiveArena.LineupShare`, 30 % du bas) : les cartes INSCRITS et CADEAUX couvrent le haut de la bande jusqu'à y ≈ 1000, et avec 2 joueurs, l'un était caché derrière une carte. Au début du show, chacun remonte vers sa place sur toute la bande (`BeginShow`). Un nouveau venu pendant les inscriptions arrive aussi en bas (`FreeSpot`).
- **Lecture des armes** : un emoji ne change l'arme que dans un message court (4 mots au plus) ; un @pseudo n'est jamais lu comme une arme (« duel @glock_92 », « @tesla_queen ») ; « pas d'épée », « sans l'éclair », « pas ma pompe » ne donnent pas l'arme (les petits mots gardent le « pas »).
- **Textes** : « LE REVOLVER GAGNE », « LE TESLA » (plus « LA REVOLVER ») ; « ÉQUIPE POMPE : +1 NIVEAU CETTE MANCHE » ; le ticket d'or n'est annoncé que s'il peut être tiré (3 candidats au moins) ; « PREND LA TÊTE » sort enfin (le premier meneur à 15 tués) ; les sous-titres du moniteur tiennent en 16 caractères (« série de 100 », « vs pseudo », « GUERRE DES ARMES ») ; « 106 ATTENDENT » au lieu de « 106 EN » coupé ; le moniteur suit la manche au-delà de 15 ; les duels passent avant la guerre des armes sur le moniteur.
- **Fluidité** : le panneau opérateur affiche « LE JEU RAME » sous 45 images/s, et `Player.log` reçoit une ligne « Fluidité » par minute (images/s, pire image, à-coups) et une ligne par à-coup de plus de 0,25 s. Mesuré dans SURVIS.exe sur le PC du propriétaire (i7-10700K, RTX 3080), arène pleine (24 candidats) : 60 images/s stables, pire image 17 à 42 ms après la première minute.
- **Profils** : enregistrés de force en quittant (Alt+F4 juste après une manche perdait la dernière manche).
- **Le Patron se lit d'en haut et reste dans l'image** : 1,45 fois son modèle au lieu de 1,9 (4,5 m, 2,2 candidats ; à 1,9 sa tête montait jusqu'à l'AUDIMAT et le bord droit le coupait). Sa zone (`LiveArena.PatronZone`) vient de sa taille mesurée sur son modèle à chaque atterrissage (`LiveRound.MeasurePatronBody`) : son corps entier (tête, épaulières, bras) reste sous le HUD (y ≥ 634), à 24 px des bords, ses pieds au-dessus des commentaires. Ses coups dépassent sa taille debout (gantelet, pistolet levé, fente) : marges x 1,35 sur les côtés, x 1,12 en hauteur. Mesuré sur son maillage animé projeté toutes les 0,25 s d'un combat entier : x 49 à 774, y 641 à 1207 (avant : jusqu'à −45 et 1113, et y 603 sous le HUD). Son matériau du live (`LiveRound.PatronLook`) : liseré et contour dorés, un peu plus de lumière sur ce qui regarde le ciel (tête, épaulières), costume bleu nuit lisible ; la lueur de ses préparations d'attaque (14 % du combat) est dorée, plus ambrée (l'ambre, c'est l'infection). Erreur « Concave Mesh Colliders » à chaque arrivée d'un candidat corrigée (`Candidate.Decal`).
- **Les noms de la présentation ne se chevauchent plus** (`LiveHUD.Tags`) : au-delà de 12 candidats, la présentation montre les noms en deux moitiés de 2,5 s (3,3 s pour la première, sous le jingle), les voisins jamais dans la même moitié (d'après les places où ils vont) ; seul l'écart du nom à son perso glisse (le nom suit son perso sans retard) ; un nom garde son côté d'un voisin au lieu de sauter par-dessus ; un glissement qui passerait sur un autre nom rattrape d'un coup. Mesuré à 24 candidats, toutes les 0,1 s des 7 premières secondes : 4 instants sur 64 avec deux pastilles qui se touchent (avant : presque tous, jusqu'à 4 paires). Les noms poussés hors du Patron ne retombent plus sur un autre nom (on évite le Patron, puis on écarte ; un nom arrêté par le bord de l'image n'est plus caché pour 1 px ; une petite arène garde tous ses noms ; une arène pleine cache aussi le nom d'un K.O. collé au Patron, le moniteur les liste tous), et un nom trop long (« MVP zoedu13 NIV 20 RAGE ») perd le bonus, puis le niveau, puis « MVP » au lieu de déborder.
- **Le bandeau** : une ligne trop longue pour tenir en 24 px perd ses dernières parties « · … », jamais un mot coupé (`FitStripLine`). « pseudo : ÉCRIS REVOLVER, POMPE, MACHETTE OU TESLA » répond à qui écrit sans arme (aussi un « duel @x » d'un non-joueur), après les séries et records. « DUEL ! A DÉFIE B », « A GAGNE LE DUEL · 23-17 contre B », une égalité gagnée aux dégâts sur le Patron le dit (« A GAGNE LE DUEL 7-7 : PLUS DE DÉGÂTS AU PATRON », moniteur « dégâts Patron »), « ROI DU TAPOTAGE : pseudo · 1 240 likes ».
- **Armes** : sniper, kalash, ak47, ak, m4, m16, mitraillette, mitrailleuse, uzi, famas, carabine = revolver ; bazooka, roquette, grenade, explosif, dynamite, rpg = pompe.
- **Inscriptions** : le premier inscrit d'une arène vide a 15 s au moins avant le show (avant : 2 s, il ne voyait jamais son nom avec le délai de TikTok) ; « +33 EN ATTENTE » au lieu de « +33 AUTRES » quand ce sont des spectateurs en attente.
- **Rien ne dépasse** : la bande grise du moniteur du plateau et celle du mur LED sont coupées à leur écran ; la ligne du mur LED rétrécit pour rester entre ses poteaux (« MA|NCHE ») ; pendant le COUPEZ le moniteur annonce la manche suivante ; une ligne du moniteur trop longue (13 caractères à sa plus petite taille) est coupée après un mot entier (« GUERRE DES A… » devient « GUERRE / DES ARMES » en titre, puis « MACHETTE », « GAGNE ») ; les légendes de la page LE LIVE ont une plaque sombre. Les LED du plateau respirent lentement pendant le Patron (elles clignotaient une fois par seconde). F6 dit pourquoi il ne fait rien (combat du Patron, personne d'inscrit, pause).
- **Vérification finale** : les annonces d'attaque du Patron (« LARGAGE ! ») ne se fondent plus dans le top 3 ou sa phrase en disparaissant (on lisait « LA8GA2E! » pendant 0,4 s) : ce qu'elles couvrent revient une fois l'annonce partie (`LiveHUD.UpdateFight`). Le bouclier d'un candidat s'éteint doucement au lieu de clignoter 5 fois par seconde à la fin (`Candidate`). `PremierLive.md` et « LANCER LE LIVE.txt » : F1 (les attaques du Patron ne partent plus seules), F6, « LE JEU RAME », la réponse du bandeau à « salut », les 15 s du premier inscrit.

## 21. Le commentateur (28 novembre 2026, début)

Demande du propriétaire : « commence à mettre en place le commentateur ». Une **voix off d'émission**, comme une chaîne de sport : elle dit à voix haute ce qui compte. Ce n'est **pas** le Patron (ses répliques restent à l'écran) et elle **ne lit jamais les messages du chat**, seulement les pseudos, modérés (`ChatFilter.Name` ; un pseudo masqué n'est pas prononcé).

- **La voix** (`Live/LiveVoice.cs`) : les voix françaises de Windows (Julie, Paul, Hortense), rien à installer, rien d'envoyé sur Internet. Un PowerShell caché tourne pendant tout le live et fabrique chaque phrase en 70 à 150 ms ; Unity la joue sur sa propre source, donc **F7 la coupe avec le reste du jeu** et LIVE Studio l'entend comme le jeu. Pendant qu'elle parle, les petits bruitages baissent (`SFX.VoiceDuckUntil`). Si la voix ne démarre pas, le jeu continue sans elle et le panneau opérateur l'écrit.
- **Ce qu'elle dit** (`Live/LiveCommentator.cs`) : chaque manche (les règles à la manche 1 puis toutes les 3 manches, sinon le score), « que le show commence », l'arrivée du Patron, le résultat et le score, la couronne et ses tués ; pendant le combat du Patron : « c'est serré, tapotez », « il vacille », « dix secondes » ; tout le chat K.O. ; l'audimat plein ; les cadeaux par palier (GÉANT, FRAPPE ORBITALE, BOMBARDEMENT, STAR), le fan club, les abonnements, les raids ; les bienvenues, petits cadeaux et follows **regroupés** (« Merci lea, max et 3 autres ») ; les annonces des soutiens (`LiveHUD.FanAnnounced`) ; la rivalité (tête du classement, séries, duels, ticket d'or, guerre des armes) via `LiveCommentator.Rivalry`.
- **Elle reste discrète** : une phrase à la fois, un silence après chaque, un budget de parole par minute, une phrase qui attend trop est abandonnée, jamais deux fois la même de suite (chiffres en 21.2). **F11** : NORMAL → DISCRET (manches, résultats, gros cadeaux, tout le chat K.O.) → COUPÉ.
- **Réglages** (`survis_config.json`) : `commentateur` (`normal`, `discret`, `coupe`), `voixCommentateur` (`Julie`, `Paul`, `Hortense`), `volumeCommentateur` (0 à 1), `debitCommentateur` (1 = normal).
- **Live sans surveillance (28 novembre, avant une journée entière de live pendant que le propriétaire est au travail)** :
  - chaque phrase dite est écrite dans `Player.log` avec l'heure, aussi dans l'exe : c'est le seul moyen de savoir après coup ce que la voix a dit ;
  - la voix ne renonce plus définitivement après 2 plantages dans la journée : le compteur repart à zéro quand elle a tenu 5 minutes ;
  - si le programme de voix est bloqué (pas mort) plus de 12 s, il est relancé (60 s laissées au premier démarrage, plus lent après un redémarrage du PC) ; s'il a quand même renoncé (3 plantages de suite), il réessaie 10 minutes plus tard ;
  - le jeu empêche la veille de Windows et l'extinction de l'écran tant qu'il tourne (LIVE Studio ne capte plus rien sinon), sans changer aucun réglage de Windows ;
  - `LANCER_SANS_SURVEILLANCE.cmd` à côté de l'exe le relance 10 s après s'il se ferme (heures dans `relances.log`) ;
  - la file d'attente se vide des spectateurs partis (rien fait de toute la manche), qui sinon prenaient des places et poussaient dehors les vrais joueurs ;
  - un pseudo avec un lien ou un numéro de téléphone est masqué comme une insulte (`ChatFilter.Name`), sauf le pseudo par défaut de TikTok (« user » + chiffres) ;
  - les noms dits par la voix dans les annonces des soutiens passent par la même prononciation que le reste (`LiveCommentator.Spoken`), un nom masqué n'est pas dit.
- **Essai dans SURVIS.exe fait le 28 novembre (05:52)** avec `bridge.js --fake` : la voix démarre, parle, et tourne à 60 images/s.
- **Mixage et prononciation (28 novembre, après « on entend pas top »)** :
  - **la voix** passe par une chaîne de studio à chaque phrase (`Audio/VoiceDsp.cs`, hors de l'image) : coupe des graves sous 95 Hz et du décalage du moteur, moins de « carton » vers 280 Hz, plus de présence vers 3 kHz (on comprend mieux sur un téléphone), dé-esseur, compresseur doux, silences du début et de la fin coupés (0,7 s de moins par phrase), passage propre à 48 kHz, et **toutes les phrases au même niveau** ;
  - **les bruitages du live sont réglés au niveau mesuré**, plus à l'oreille : la voix au-dessus, puis les grands moments (horde, Patron, alertes) 2 à 4 dB dessous, les explosions, puis les tirs de la foule tout en bas. Avant, le rugissement du Patron passait 11 dB au-dessus de la voix. Pendant que la voix parle, tout le reste **descend en douceur** (-8 dB pour les petits bruits, -4 dB pour les grands moments) et remonte en 0,4 s, sans à-coup ;
  - **un limiteur général** (`Audio/MasterBus.cs`) sur la sortie : le son du jeu ne sature jamais, même quand tout tombe en même temps, et ne monte jamais avec le temps ;
  - **les pseudos** sont dits comme un animateur les dirait (`Live/LiveSpeech.cs`) : « yanis2k8 » → « Yaniss », « ilyes_ttv » → « Iliesse », « max_off » → « Max », « zoe92 » → « Zoé 92 », « maaaax » → « Max » ; les étiquettes (ttv, tv, fr, off, yt, xx...) et les chiffres en vrac disparaissent, les majuscules ne sont plus épelées ;
  - **les mots du jeu** sont réécrits pour la voix française : « chat » → « tchate » (sinon elle dit « le chat » l'animal), « likez » → « laïkez », « follow » → « folo », « show » → « chô », « K.O. » → « kao », « fan club » → « fane cleub », « 1 manche » → « une manche ». Vérifié avec la reconnaissance vocale de Windows, pas encore à l'oreille.
- **Pas encore fait** : réglage du volume face à la voix du propriétaire sur un vrai live ; la voix du Patron (ses répliques en voix, Paul plus grave) ; une voix de meilleure qualité (ElevenLabs, payant) si celle de Windows ne plaît pas.

### 21.2 Parler moins, mieux, et faire jouer le chat (28 novembre 2026)

Retour du propriétaire après l'essai dans l'exe : « elle s'arrête pas de parler mais c'est pas mal, il faut juste faire en sorte que ça parle un peu moins souvent », « rendre tout ça fun et donner envie aux gens d'écrire sur le chat, participer et jouer ». Mesuré avant : 26 phrases en 2 min 40 (une toutes les 6 s), beaucoup de mercis. Elle est maintenant **le seul animateur** d'un live sans surveillance : peu de phrases, courtes, et le reste du temps de l'air ou des invitations à jouer. Les phrases sont dans `Live/LiveCommentator.Lines.cs`, le rythme dans `LiveCommentator.cs`.

- **Le rythme (NORMAL)** : environ **14 s de parole par minute glissante** ; silence après une phrase : **9 s** avant une petite phrase, **7 s** avant une normale, 3,5 s avant un moment clé (le Patron arrive, il vacille, dix secondes, gros cadeau), 0,8 s avant le résultat, tout le chat K.O., la star du soir. Au-delà du budget : les petites phrases (au-dessus de 60 % du budget déjà) et les normales sont jetées sans attendre, les moments clés passent jusqu'à 6 s de plus, le résultat toujours. Une phrase attend 5 à 16 s au plus. La même phrase pas deux fois en 2 minutes ; chaque groupe de variantes évite les deux dernières dites. **DISCRET** : 7 s par minute, silences x1,6, seulement les moments clés (plus l'invitation quand l'arène est vide).
- **Chaque sorte de phrase se repose** après avoir été dite : les mercis **55 s** (tous regroupés), le merci « à nos soutiens » 5 min, un géant 40 s, un abonnement 20 s, frappe orbitale et bombardement 10 s (les gros cadeaux restent annoncés), séries 45 s, tête du classement 40 s, duels 45 s, records 90 s, invitations 25 s, « le chat est calme » 70 s, arène vide 55 s, bienvenue aux nouveaux 100 s, follow / partage 5 min, autre sorte 60 s.
- **Les mercis** : un seul panier pour les petits cadeaux, les follows, les partages et le fan club, dit une fois par minute au plus, jamais pendant le combat du Patron : « Merci lea, max et 4 autres pour votre soutien ! », « Merci pour les follows ! Le Patron, lui, ne dit jamais merci. », « Bienvenue au fan club, lea ! Vous voilà sous contrat. ». Un géant, un abonnement ou une frappe tombés pendant le repos de leur sorte passent dans le panier. Plus de « bienvenue » quand quelqu'un s'inscrit (son nom s'affiche déjà), plus de série de 25 ni de « meilleure série » à la voix.
- **Une manche** (environ 2 min 15) : l'ouverture (règles à la manche 1 puis toutes les 3 manches, sinon « Manche 5, c'est la revanche ! Écrivez votre arme ! » ou « Le Patron a réajusté sa cravate. Qui entre dans l'arène ? ») ; un appel dans les 12 dernières secondes des inscriptions ; « C'est parti ! » (une manche sur deux avec une règle) ; une invitation au milieu du show ; parfois « Le Patron arrive dans quelques secondes. Préparez vos likes ! » ; l'arrivée du Patron (avec le score s'il mène) ; la tension (« C'est serré ! », « Il transpire dans son costume ! », « Encore 25 secondes ! ») ; « Il vacille ! », « Dix secondes ! » ; **une seule phrase de résultat** avec le score et la couronne (« Victoire du chat ! Le chat mène 3 à 1. La couronne pour lea ! »).
- **Les invitations à jouer** (seulement dans un silence, jamais par-dessus une autre phrase) :
  - inscriptions : « Plus que 3 places dans l'arène ! Écrivez votre arme ! », « Arène pleine ! Écrivez quand même… », l'arme que personne ne prend (« Personne ne prend le tesla ? Qui ose ? », « L'équipe machette est en minorité, qui vient la sauver ? »), la guerre des armes (« L'équipe pompe a gagné la guerre des armes : un niveau de plus cette manche ! Écrivez pompe pour la rejoindre. »), les duels (« Écrivez duel, puis son pseudo ! »), la couronne (« lea porte la couronne. Qui va la lui prendre ? »), le dernier appel ; le premier inscrit d'une arène vide est nommé (« lea ouvre le bal ! Qui vient l'aider ? ») ;
  - **arène vide** (les inscriptions attendent) : toutes les 55 s environ, une explication qui tourne (« Le premier qui écrit son arme lance la partie », « Comment jouer ? Écrivez pompe, revolver, machette ou tesla… », « Vos likes rendent votre perso plus fort, vos messages le soignent… ») ;
  - show : tapoter (tir x2), écrire pour se soigner, entrer en cours de manche, changer d'arme, et toutes les 5 min au plus « Partagez le live : vos partages donnent des niveaux à tout le chat ! » ou « Abonnez-vous… » ; si personne n'a écrit depuis 35 s : « Silence dans le chat ? Le Patron adore ça. Écrivez quelque chose ! » ;
  - **nouveaux spectateurs** (ils arrivent toute la journée) : toutes les 100 s au plus, s'il en est arrivé, la règle en une phrase (« Nouveau ici ? Écrivez une arme dans le chat, et votre perso entre dans l'arène ! »), avec un pseudo une fois sur trois environ.
- **Le bandeau dit la même chose** : une invitation affiche sa version courte sur le bandeau du haut pendant que la voix la dit (« PLUS QUE 3 PLACES · ÉCRIS TON ARME POUR JOUER », « L'ÉQUIPE TESLA CHERCHE DES JOUEURS · ÉCRIS TESLA », « TAPOTE L'ÉCRAN : TON PERSO TIRE x2 ») : en tête de sa file, 4 s, une à la fois (`LiveCommentator.Prompted` → `LiveHUD.OnVoicePrompt`). Rien de plus à l'écran (règles de lisibilité de la section 17).
- **Règles TikTok** : la voix ne demande jamais de cadeau ni de pièces, ne promet rien pour un cadeau, ne fait jamais choisir un camp avec des cadeaux ; elle invite à écrire, liker, suivre, partager et jouer (c'est gratuit, elle le dit). Elle taquine le Patron, jamais un spectateur. Elle ne lit toujours pas les messages, seulement des pseudos, et peu.
- **À écouter au prochain essai** : le rythme (une phrase toutes les 10 à 15 s en moyenne, des silences de 7 s au moins) ; l'arène vide (une invitation par minute environ, pas plus) ; que le merci regroupé tombe bien une fois par minute au plus ; dans `Player.log`, les lignes « commentateur : » donnent l'heure de chaque phrase.

## 22. Les données de chaque live (28 novembre 2026)

Demande du propriétaire : « prévois un truc pour relever des données aussi pour s'améliorer à chaque live ». Le jeu enregistre tout seul, pendant tout le live, ce qui permet de savoir après coup ce qui a marché et quoi changer (`Live/LiveStats.cs`, ajouté par `LiveMode`). Rien à régler, rien à lancer.

- **Où** : `%USERPROFILE%\AppData\LocalLow\DefaultCompany\SURVIS\lives\` pour l'exe (dans l'éditeur : le même dossier sous le nom du projet). Un fichier par lancement du jeu :
  - `2026-11-29_09-00.jsonl` : les données brutes, une ligne par minute, par manche, par phrase du commentateur… écrites chaque minute (un plantage fait perdre une minute au plus) ;
  - `rapport_2026-11-29_09-00.md` : **le résumé en français à lire**, réécrit toutes les 10 minutes et à la fermeture (s'ouvre avec le Bloc-notes, ou mieux un lecteur Markdown).
- **Ce qu'il y a dans le rapport** : durée, relances, réglages ; spectateurs uniques (nouveaux / déjà venus), combien ont écrit, se sont inscrits, messages par minute, likes, cadeaux et pièces, follows, partages ; un tableau **heure par heure** (meilleure et plus creuse heure) ; les **armes** choisies et leurs tués ; le **Patron** (victoires, selon le nombre de candidats, durée des phases) ; la **fidélité** (combien font 2 ou 3 manches, inscrits jamais entrés, délai avant le premier message) ; le **commentateur** : pour chaque sorte de phrase, les messages du chat dans les 20 s après comparés à d'habitude (au-dessus de x1,2, la phrase fait écrire), et les invitations à jouer de la plus à la moins efficace ; les **moments calmes** (chat muet 5 min ou plus) ; connexion TikTok, erreurs, relances de la voix ; les 10 plus actifs ; et **3 à 5 conseils « À améliorer »** tirés de règles simples (Patron trop fort au-dessus de 70 % de victoires, chat muet plus de 5 min, joueurs qui ne font qu'une manche, spectateurs qui n'écrivent pas, file d'attente trop longue, coupures TikTok, jeu qui rame, erreurs).
- **Les plantages** : si le jeu est relancé (par `LANCER_SANS_SURVEILLANCE.cmd`) après s'être arrêté sans quitter proprement, la nouvelle session le note (« relancé après un arrêt inattendu ») ; une session commencée moins de 20 min après la précédente compte comme **le même live** dans la comparaison.
- **Comparer les lives** : dans le dossier du projet, `node Tools/RapportLives/rapport.js` (Node 24, rien à installer) affiche un tableau, une ligne par live : durée, relances, spectateurs uniques, part de revenus d'un live précédent, messages par minute, inscriptions, joueurs d'au moins 2 manches, manches, % du Patron, pièces, follows, coupures, images/s, erreurs, effet des invitations du commentateur. `node Tools/RapportLives/rapport.js D:\autre\dossier` pour un autre dossier, `--sans-tests` pour enlever les essais (éditeur, ou aucune vraie plateforme réglée).
- **Vie privée** : aucun message du chat n'est enregistré. Un spectateur n'apparaît dans les `.jsonl` que sous un code (empreinte salée de son identifiant, le sel est dans `lives\.sel` et ne quitte pas le PC) : on peut compter qui revient d'un live à l'autre sans garder son identité. Seul le rapport `.md` montre les pseudos (modérés par `ChatFilter.Name`) des 10 plus actifs, pour le propriétaire. Pendant un vrai live, les faux spectateurs du simulateur ne sont pas comptés.
- **Ce que mesurent les lignes du .jsonl** (champ `t`) : `session` (heure, version, date de l'exe, réglages, durées des phases, relance), `min` (chaque minute : spectateurs actifs, nouveaux, messages, likes, cadeaux, pièces, follows, partages, inscriptions, candidats, file d'attente, phase, images/s, pire image, état de TikTok, phrases dites, erreurs), `hour`, `round` (chaque manche : durées, candidats, armes, résultat, tués, qui a écrit, nouveaux / habitués, codes des joueurs), `say` (chaque phrase : sorte, invitation, messages dans les 20 s après / d'habitude), `gift` (cadeaux de 500 pièces et plus), `conn` (connexion / coupure), `viewer` (premier passage d'un code), `restart`, `end`.
- **Limites** : l'effet d'une phrase est une corrélation (une phrase dite au début des inscriptions profite de l'envie d'écrire de ce moment) ; les « spectateurs » sont ceux que TikTok signale (arrivée, message, like, cadeau), pas tous ceux qui regardent en silence ; le nombre total de spectateurs de TikTok n'arrive que s'il est envoyé par TikFinity.

## 13. Noms et questions ouvertes

**Choisis par le propriétaire le 18 novembre 2026** :

- Le jeu et l'émission : **SURVIS**. Titre du live : « SURVIS au Patron ».
- Le Patron : **Konrad Vell**, PDG de **REGEN**. Son armée : **REGEN-SEC**.
- **Abandonnés** : CORDON, Relais 17, les Passeurs (le joueur est maintenant un candidat).
- La ville (Ostrov dans la bible) n'a pas besoin d'être nommée dans le live.

**Questions ouvertes** :
- ~~Faut-il des cadeaux de **sabotage** ?~~ **Non** (19 novembre) : les règles TikTok punissent le fait de faire choisir un camp avec des cadeaux, et ça frustre. Les cadeaux aident toujours le chat.
- Le niveau fan club arrive-t-il dans les événements ? Sinon, plan B : la persistance pour les spectateurs qui suivent le compte.
- 2 minutes, est-ce la bonne durée de manche ? Il faudra mesurer combien de temps les gens restent.
- `Univers.md` décrit encore l'ancien cadre (CORDON, Relais 17, Passeurs). Il faudra le réviser une fois le cadre du live validé.
