# Pont TikTok LIVE pour SURVIS

TikTok n'a pas d'API officielle pour lire un live. Le jeu lit donc les événements (commentaires, likes, cadeaux, follows, partages, fan club, Super Fan) sur une **adresse locale** de ton PC, fournie par l'un de ces deux programmes :

| | Quoi | Adresse | Dans `survis_config.json` |
|---|---|---|---|
| **A (conseillé)** | L'appli **TikFinity** (Windows, gratuite) | `ws://127.0.0.1:21213` | `"tiktokSource": "tikfinity"` |
| **B (secours)** | Ce dossier : **le pont** (`bridge.js`, Node.js) | `ws://127.0.0.1:21214` | `"tiktokSource": "bridge"` |

Les deux envoient exactement les mêmes messages au jeu : tu peux passer de l'un à l'autre en changeant une ligne.

Le fichier `survis_config.json` est **à côté du jeu** (dans le dossier du `.exe` ; dans l'éditeur Unity, à la racine du projet). Il est créé au premier lancement du mode live, avec une aide en tête (`_aide`).

---

## A. Avec TikFinity

1. Installe TikFinity, ouvre-le et connecte-le à ton compte / ton live.
2. Dans `survis_config.json` : `"tiktok": true` et `"tiktokSource": "tikfinity"`.
3. Lance le mode live. Dans la Console : `TikTok : déconnecté relais TikFinity ouvert…, en attente d'événements`, puis `TikTok : connecté` dès que le premier événement du live arrive (un commentaire, un like…).

Si le jeu dit « TikFinity introuvable » : TikFinity n'est pas ouvert, ou son port n'est pas 21213 (il peut aller de 21213 à 21222). Regarde le port dans les réglages de TikFinity et mets-le dans `tikfinityUrl`.

---

## B. Avec le pont (ce dossier)

### Installer (une seule fois)

1. Installe **Node.js** (version 20 ou plus, la version « LTS » de https://nodejs.org).
2. Ouvre un terminal dans ce dossier (`Tools\LiveBridge`) et lance :
   ```
   npm install
   ```
   Ça télécharge la bibliothèque `tiktok-live-connector` dans `node_modules` (le dossier n'est pas versionné).

### Pendant un live

1. Lance ton live sur TikTok (LIVE Studio).
2. Dans ce dossier :
   ```
   node bridge.js ton_pseudo
   ```
   (avec ou sans `@`, ou l'adresse `https://www.tiktok.com/@ton_pseudo/live`). Laisse la fenêtre ouverte pendant tout le live. Elle affiche la connexion et chaque cadeau.
3. Dans `survis_config.json` : `"tiktok": true` et `"tiktokSource": "bridge"`.
4. Lance le jeu en mode live. La Console dit `[SURVIS] TikTok : connecté`.

L'ordre n'a pas d'importance : le jeu et le pont se retrouvent tout seuls, et se reconnectent si l'un des deux redémarre. Les cadeaux, abonnements, follows et partages reçus pendant que le jeu est fermé (moins de 2 minutes) lui sont envoyés quand il revient.

### Tester sans TikTok

```
node bridge.js --fake
```

Pas besoin de `npm install` pour ça. Le pont invente un live crédible : des commentaires, des likes, des cadeaux de toutes les tailles (combos de roses, Doughnut, Confetti, Money Gun, Galaxy), des follows, des partages, quelqu'un qui rejoint le fan club (le cadeau « Heart Me »), un Super Fan, le nombre de spectateurs. Il envoie aussi exprès des doublons et un combo sans fin, pour vérifier que le jeu compte chaque cadeau une seule fois.

Avec `"tiktok": true` et `"tiktokSource": "bridge"`, lance le mode live : toute la chaîne est testée comme pendant un vrai live. (Quand TikTok est activé, les faux spectateurs du jeu sont verrouillés : Ctrl+F12 les déverrouille, puis F9 pour le remplissage automatique.)

### Options

| Option | Effet |
|---|---|
| `--port 21215` | Un autre port (mets la même adresse dans `tiktokBridgeUrl`). |
| `--apiKey TA_CLE` | Clé du service de signature Euler Stream (voir plus bas). Ou la variable d'environnement `EULER_API_KEY`. |
| `--log` | Écrit chaque événement brut de TikTok dans `logs/` (un fichier par lancement). À faire au premier vrai live pour vérifier ce que TikTok envoie (fan club, abonnés…). |
| `--verbose` | Affiche tous les événements (commentaires, likes…), pas seulement les cadeaux. |

---

## Si TikTok bloque la connexion

`tiktok-live-connector` est une bibliothèque **non officielle** : elle imite le site de TikTok, et peut casser du jour au lendemain quand TikTok change quelque chose. Le pont réessaie tout seul (de 5 s à 1 minute ; toutes les 30 s si tu n'es pas en live).

- **« n'est pas en live »** : lance d'abord ton live, le pont se connecte dès qu'il démarre. Vérifie le pseudo (celui de l'adresse tiktok.com/@…, pas le nom affiché).
- **« limite du service de signature »** : la bibliothèque passe par un service gratuit (Euler Stream) pour signer ses requêtes. Sans clé, le quota est partagé et limité (environ 1 500 requêtes par jour). Crée une clé gratuite sur https://www.eulerstream.com, puis :
  ```
  node bridge.js ton_pseudo --apiKey TA_CLE
  ```
  ou, une fois pour toute la fenêtre PowerShell : `$env:EULER_API_KEY="TA_CLE"` puis `node bridge.js ton_pseudo`.
- **« TikTok refuse la connexion »** ou plus rien ne marche : mets la bibliothèque à jour (`npm install tiktok-live-connector@latest` dans ce dossier), attends un peu (TikTok bloque parfois une adresse IP quelques heures après trop d'essais), essaie un autre réseau (partage de connexion du téléphone), ou passe sur **TikFinity** (`"tiktokSource": "tikfinity"`).
- Le live continue de toute façon : le jeu tourne sans événements. Le simulateur (Ctrl+F12, puis F8, G, L…) sert aux tests, jamais pendant un vrai live.

---

## Pour les développeurs : ce que reçoit le jeu

Un objet JSON par message WebSocket, au format de TikFinity :

```json
{"event": "gift", "data": {"userId": "6812345678901234567", "uniqueId": "lea_92", "nickname": "Léa",
  "followRole": 1, "isModerator": false, "isSubscriber": false, "teamMemberLevel": 3, "userBadges": [],
  "giftId": 5655, "giftName": "Rose", "giftType": 1, "diamondCount": 1, "repeatCount": 7, "repeatEnd": true,
  "groupId": "1700000000123", "msgId": "7311111111111111111", "createTime": "1700000000000"}}
```

- Événements : `chat` (`comment`), `gift`, `like` (`likeCount`, `totalLikeCount`), `member` (`actionId` 1 = arrivée), `social` / `follow` / `share` (`displayType`), `subscribe` / `superFan` / `superFanJoin` (`subMonth`), `roomUser` (`viewerCount`), et `status` (`connected`, `message`), propre au pont.
- Les champs viennent des noms « à plat » de tiktok-live-connector 1.x. La version 2 envoie des objets imbriqués : le pont les aplatit (`flatten` dans `bridge.js`). Un champ que TikTok n'envoie pas est simplement absent.
- Les combos sont transmis tels quels (un événement par tap, `repeatEnd` à la fin) : c'est **le jeu** qui compte chaque combo une fois (`Assets/_Game/Scripts/Live/Platforms/TikTokEvents.cs`), pareil pour TikFinity.
- Le pont n'écoute que sur `127.0.0.1` (rien n'est accessible depuis le réseau) et ne parle à TikTok qu'en lecture, sans ton mot de passe.
