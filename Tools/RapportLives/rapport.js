#!/usr/bin/env node
// SURVIS: compares the lives recorded by LiveStats (Assets/_Game/Scripts/Live/LiveStats.cs, Docs/ModeLive.md 22).
//
// Usage:  node Tools/RapportLives/rapport.js [dossier] [--sans-tests]
//   dossier       folder of the .jsonl files (default: %USERPROFILE%/AppData/LocalLow/DefaultCompany/SURVIS/lives)
//   --sans-tests  leave out the sessions marked "test" (editor, or no real platform set)
//
// Node 24, no dependency. Reads every .jsonl of the folder, groups the sessions of one live (a relaunch less than
// 20 min after the previous session continues the same live), prints one French row per live.

'use strict';
const fs = require('fs');
const path = require('path');
const os = require('os');

const args = process.argv.slice(2);
const noTests = args.includes('--sans-tests');
const folderArg = args.find(a => !a.startsWith('--'));
const folder = folderArg
  ? path.resolve(folderArg)
  : path.join(process.env.USERPROFILE || os.homedir(), 'AppData', 'LocalLow', 'DefaultCompany', 'SURVIS', 'lives');

if (!fs.existsSync(folder)) {
  console.error(`Dossier introuvable : ${folder}\nUsage : node Tools/RapportLives/rapport.js [dossier] [--sans-tests]`);
  process.exit(1);
}

const files = fs.readdirSync(folder).filter(f => f.endsWith('.jsonl')).sort();
if (files.length === 0) {
  console.log(`Aucun fichier .jsonl dans ${folder} (le jeu en écrit un par session de live).`);
  process.exit(0);
}

// ---------- Read the sessions ----------

let badLines = 0;
const lives = new Map(); // live id -> live

function liveFor(id) {
  if (!lives.has(id)) {
    lives.set(id, {
      id, start: null, sessions: 0, restarts: 0, test: false, minutes: 0, spanMin: 0,
      msgs: 0, likes: 0, joins: 0, firstJoins: 0, coins: 0, gifts: 0, follows: 0, shares: 0, errors: 0,
      fpsSum: 0, fpsN: 0, peak: 0, rounds: 0, patronWins: 0, viewers: new Set(), newcomerFlags: new Map(),
      roundsPerViewer: new Map(), silentMin: 0, disconnects: 0, says: 0, ctaAfter: 0, ctaBase: 0, cleanEnd: 0,
    });
  }
  return lives.get(id);
}

for (const file of files) {
  const text = fs.readFileSync(path.join(folder, file), 'utf8');
  let live = null;
  let first = null, last = null;
  let lastConn = new Map();
  for (const line of text.split('\n')) {
    if (!line.trim()) continue;
    let r;
    try { r = JSON.parse(line); } catch { badLines++; continue; } // a line cut by a crash
    if (r.ts) {
      const t = new Date(r.ts);
      if (!isNaN(t)) { if (!first) first = t; last = t; }
    }
    if (r.t === 'session') {
      live = liveFor(r.live || file.replace(/\.jsonl$/, ''));
      live.sessions++;
      if (r.relanceApresArret) live.restarts++;
      if (r.test) live.test = true;
      const d = new Date(r.debut);
      if (!isNaN(d) && (!live.start || d < live.start)) live.start = d;
      continue;
    }
    if (!live) { live = liveFor(file.replace(/\.jsonl$/, '')); live.sessions++; }
    switch (r.t) {
      case 'min':
        live.minutes++;
        live.msgs += r.msgs || 0;
        live.likes += r.likes || 0;
        live.joins += r.inscriptions || 0;
        live.firstJoins += r.premieresInscriptions || 0;
        live.coins += r.pieces || 0;
        live.gifts += r.cadeaux || 0;
        live.follows += r.follows || 0;
        live.shares += r.partages || 0;
        live.errors += r.erreurs || 0;
        if (r.fps > 0) { live.fpsSum += r.fps; live.fpsN++; }
        live.peak = Math.max(live.peak, r.vus || 0);
        if (r.connexion === 'silencieux') live.silentMin++;
        break;
      case 'viewer':
        live.viewers.add(r.h);
        if (!live.newcomerFlags.has(r.h)) live.newcomerFlags.set(r.h, !!r.nouveau);
        break;
      case 'round':
        if ((r.joueurs || 0) > 0) {
          live.rounds++;
          if (r.resultat === 'patron') live.patronWins++;
        }
        for (const h of r.joueursH || []) live.roundsPerViewer.set(h, (live.roundsPerViewer.get(h) || 0) + 1);
        break;
      case 'conn': {
        const was = lastConn.get(r.plateforme);
        if (was === true && r.connecte === false) live.disconnects++;
        lastConn.set(r.plateforme, r.connecte);
        break;
      }
      case 'say':
        live.says++;
        if (r.sorte === 'cta') { live.ctaAfter += r.msgsApres20s || 0; live.ctaBase += r.base20s || 0; }
        break;
      case 'end':
        live.cleanEnd++;
        break;
    }
  }
  if (live && first && last) live.spanMin += (last - first) / 60000;
  if (live && !live.start && first) live.start = first;
}

// ---------- Rows ----------

let list = [...lives.values()].sort((a, b) => (a.start || 0) - (b.start || 0));
if (noTests) list = list.filter(l => !l.test);
if (list.length === 0) {
  console.log('Aucun live à comparer (que des sessions de test ? enlever --sans-tests).');
  process.exit(0);
}

const seenBefore = new Set();
const pct = (a, b) => (b > 0 ? Math.round((100 * a) / b) + ' %' : '–');
const dur = m => { m = Math.round(m); return m >= 60 ? `${Math.floor(m / 60)} h ${String(m % 60).padStart(2, '0')}` : `${m} min`; };
const days = ['dim.', 'lun.', 'mar.', 'mer.', 'jeu.', 'ven.', 'sam.'];
const when = d => d ? `${days[d.getDay()]} ${String(d.getDate()).padStart(2, '0')}/${String(d.getMonth() + 1).padStart(2, '0')} ${String(d.getHours()).padStart(2, '0')}h${String(d.getMinutes()).padStart(2, '0')}` : '?';
const n1 = v => v.toFixed(1).replace('.', ',');

const header = ['Live', 'Durée', 'Relances', 'Spect. uniques', 'Revenus', 'Pic/min', 'Msgs/min', 'Inscriptions',
  '2e manche', 'Manches', 'Patron gagne', 'Pièces', 'Follows', 'Coupures', 'Images/s', 'Erreurs', 'Effet appels'];
const rows = [];
for (const l of list) {
  let back = 0;
  for (const h of l.viewers) if (seenBefore.has(h)) back++;
  for (const h of l.viewers) seenBefore.add(h);
  const players = l.roundsPerViewer.size;
  let twoPlus = 0;
  for (const n of l.roundsPerViewer.values()) if (n >= 2) twoPlus++;
  const minutes = Math.max(l.minutes, 1);
  rows.push([
    when(l.start) + (l.test ? ' (test)' : ''),
    dur(l.spanMin),
    String(l.restarts),
    String(l.viewers.size),
    pct(back, l.viewers.size),
    String(l.peak),
    n1(l.msgs / minutes),
    String(l.joins),
    pct(twoPlus, players),
    String(l.rounds),
    pct(l.patronWins, l.rounds),
    String(l.coins),
    String(l.follows),
    String(l.disconnects),
    l.fpsN ? String(Math.round(l.fpsSum / l.fpsN)) : '–',
    String(l.errors),
    l.ctaBase > 0 ? 'x' + n1(l.ctaAfter / l.ctaBase) : '–',
  ]);
}

const widths = header.map((h, i) => Math.max(h.length, ...rows.map(r => r[i].length)));
const fmt = r => r.map((c, i) => (i === 0 ? c.padEnd(widths[i]) : c.padStart(widths[i]))).join('  ');
console.log(`SURVIS : comparaison de ${list.length} live(s), dossier ${folder}\n`);
console.log(fmt(header));
console.log(widths.map(w => '-'.repeat(w)).join('  '));
for (const r of rows) console.log(fmt(r));

console.log(`
Colonnes : Revenus = spectateurs déjà vus à un live précédent de ce dossier ; Pic/min = le plus de spectateurs actifs
en une minute ; Coupures = connexion TikTok perdue ; 2e manche = joueurs qui ont fini au moins 2 manches ; Effet appels = messages dans les 20 s après une
invitation à jouer du commentateur, divisés par l'habituel (au-dessus de x1 = elles font écrire).
Détails de chaque live : le fichier rapport_<date>.md à côté des .jsonl.`);
if (badLines > 0) console.log(`(${badLines} ligne(s) illisible(s) ignorée(s) : une ligne coupée par un plantage.)`);
