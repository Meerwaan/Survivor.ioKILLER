# SURVIS — la promo du live en vidéos courtes

Le but : des gens qui ne connaissent pas le live tombent sur une vidéo de 10 à 30 secondes, comprennent le jeu tout de suite, s'abonnent, et TikTok les prévient quand le live commence.

Une seule idée à faire passer : **« tu écris ton arme dans le chat, et ton perso entre dans le jeu avec ton pseudo »**. Tout le reste (le Patron, les likes, les armes) vient après.

## 1. Les clips faits par le jeu (sans montage)

Dans Unity : **Survivor > Promo > Tourner les clips promo**. Le jeu lance le live avec un faux chat scénarisé pendant deux manches (environ 5 minutes), filme cinq clips verticaux et sort de Play tout seul. Les clips arrivent dans `Promo/Clips/date_heure/` :

| Fichier | Ce qu'on voit | L'accroche |
|---|---|---|
| `1_ecris_ton_arme.mp4` | une arène vide, « ton_pseudo » écrit « pompe », son perso arrive, puis tout le chat | TON PSEUDO DANS LE JEU ? |
| `2_tape_l_ecran.mp4` | ton_pseudo tape des likes, son perso tire plus vite | TU TAPES L'ÉCRAN… |
| `3_quelle_arme.mp4` | la bagarre des 4 armes | REVOLVER, POMPE, MACHETTE OU TESLA ? |
| `4_contre_le_patron.mp4` | le combat du Patron et le résultat | TOUT LE CHAT CONTRE UN MILLIARDAIRE |
| `5_le_patron_gagne.mp4` | le chat ne fait rien, le Patron gagne | ET SI PERSONNE NE FAISAIT RIEN ? |

Avec chaque vidéo : une image `.png` (la couverture TikTok) et, pour le tout, `LEGENDES.txt` (la description et les hashtags à coller).

Chaque clip finit sur une carte : le rendez-vous (« LIVE CE SOIR 21H »), ton @, et une phrase.

**Avant de tourner** : **Survivor > Promo > Modifier les textes des clips** ouvre `survis_promo.json` (à la racine du projet). Change au moins `rendezVous` (l'heure de ton prochain live). Tu peux réécrire toutes les phrases, les faux pseudos et les cris du chat. Supprime le fichier pour retrouver les textes de départ.

**Pendant le tournage** : la fenêtre Game doit rester visible (pas réduite) et le son du jeu allumé (le bouton « Mute Audio » de la fenêtre Game coupe aussi le son du clip). Ne touche pas au jeu. Un tournage ne change rien à tes vrais spectateurs : TikTok est débranché, les profils vont dans un fichier à part (`survis_profiles_promo.json`).

Les manches changent à chaque tournage (le hasard des armes, qui tombe, qui gagne) : si un clip est raté, relance un tournage, ça coûte 5 minutes.

**Le petit tag « DÉMO · CHAT SIMULÉ »** en haut à gauche : le chat de ces clips est faux, la vidéo le dit. Ça protège la chaîne (pas de tromperie sur l'audience). Tu peux l'enlever (`"tagDemo": false`), mais je te conseille de le garder sur ces clips-là.

## 2. Les vrais moments du live (le meilleur contenu)

Rien ne vaut un vrai moment : le Patron battu à 2 secondes de la fin, un viewer qui finit MVP, une série de 100. Pour ne pas les rater, **la Xbox Game Bar de Windows enregistre en continu** :

1. Paramètres Windows > Jeux > Captures : active **« Enregistrer ce qui s'est passé »** (30 secondes suffisent).
2. Pendant le live, au moment fort : **Win + Alt + G** sauve les 30 dernières secondes de la fenêtre SURVIS (dans Vidéos > Captures).
3. Le lendemain, poste-les avec une phrase : « hier soir, 3 secondes avant la fin… ».

Les pseudos des vrais spectateurs sont visibles : c'est public sur un live, mais ne te moque jamais d'un viewer, et un viewer qui ne veut pas apparaître est retiré de la vidéo.

**Le clip « merci »** marche très bien : « le top 3 d'hier soir : @a, @b, @c ». Les gens cités partagent la vidéo avec leurs amis, et leurs amis découvrent le live.

## 3. Le rythme

- **Une à deux vidéos par jour**, postées **2 à 4 heures avant le live** : la vidéo a le temps de tourner, et ceux qui la voient peuvent venir le soir même.
- **Toujours la même heure de live** (par exemple 21h) : les gens prennent l'habitude. L'heure est écrite sur chaque clip.
- **Programme le live** dans TikTok (Événement LIVE, si ton compte l'a) : ceux qui cliquent « me rappeler » reçoivent une notification au début.
- **Épingle 3 vidéos** en haut du profil : 1 (comment jouer), 4 (le Patron), et ton meilleur vrai moment. Quelqu'un qui arrive sur le profil comprend en 10 secondes.
- Poste sur **le compte du live** (@mwn.exe), pas un autre : un abonné y reçoit les alertes du live.

## 4. Les règles d'une bonne vidéo courte

1. **La première seconde** : du mouvement et une phrase qui donne envie de rester (les accroches des clips font ça).
2. **Court** : 10 à 25 secondes. Coupe dans TikTok si un clip traîne (le 4 peut durer 40 s).
3. **Une seule idée par vidéo.**
4. **Une question à la fin** quand c'est possible (« ton arme en commentaire ») : les commentaires poussent la vidéo, et tu réponds avec une nouvelle vidéo.
5. **Le son** : le son du jeu est dans le clip. Tu peux ajouter un son tendance de TikTok très bas par-dessus.
6. **Ne promets rien qui n'existe pas**, ne demande jamais de cadeaux dans une vidéo (les règles TikTok sont strictes là-dessus) : parle du jeu, des armes, du Patron, des likes.

## 5. D'autres idées de vidéos (à la main)

- **« Je crée un jeu où c'est le chat qui joue »** : ta voix sur des images du jeu (pas besoin de montrer ton visage). Les vidéos de création marchent bien et donnent envie de suivre l'histoire.
- **« Le Patron répond »** : tu réponds à un commentaire en jouant le Patron (F1).
- **Le résultat d'hier** : « hier soir, CHAT 14 – 9 PATRON. Ce soir il revient plus fort. »
- **Une nouveauté** : chaque nouvelle arme, attaque du Patron ou tenue = une vidéo.

## 6. Savoir ce qui marche

Après une semaine, regarde dans les statistiques TikTok, pour chaque vidéo : les vues, les visites du profil, les abonnés gagnés. Garde les formats qui amènent des abonnés (pas seulement des vues), et refais-en des variantes (autre accroche, autre arme).

## 7. Technique (pour la suite)

- `Scripts/Live/Promo/PromoDirector.cs` : le scénario (qui écrit quoi, quand les phrases s'affichent, quand chaque clip commence et finit). Il ne marche qu'avec le drapeau `survis_promo` (menu) ou `-promo` sur la ligne de commande.
- `Scripts/Live/Promo/PromoCaptions.cs` : les phrases à l'écran et la carte de fin, dans la zone que l'interface de TikTok ne cache pas (y 300 à 560, à gauche de ses boutons).
- `Scripts/Live/Promo/PromoConfig.cs` : `survis_promo.json` (les mots).
- `Scripts/Live/Promo/PromoRecorder.cs` + `PromoAudioTap.cs` (éditeur seulement) : la fenêtre Game et le son du jeu en MP4 1080x1920, 30 images/s, H.264 + AAC, en temps réel (une image lente de l'éditeur est répétée, le son reste calé).
- `Editor/PromoStudio.cs` : les menus, le dossier, `LEGENDES.txt`.
- `SURVIS.exe -promo` joue le même scénario avec ses phrases sans enregistrer (pour le filmer avec la Game Bar).
