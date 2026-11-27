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

**Vérifier le rendu** : menu `Survivor > Live > Captures automatiques de chaque moment` (case cochée), puis lancer le live : chaque moment de chaque manche (inscriptions, show, Patron, COUPEZ podium et classement, grosses alertes) est enregistré en 1080×1920 avec l'interface dans `Captures/live_r{manche}_*.png`.

**Règles pour la suite** : une nouvelle information à l'écran prend une des pièces ci-dessus et une couleur du tableau 16.1, jamais une nouvelle couleur ; on ne met rien d'important sous les commentaires ni au-dessus de y 280 ; rien de saturé dans la bande des candidats.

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
