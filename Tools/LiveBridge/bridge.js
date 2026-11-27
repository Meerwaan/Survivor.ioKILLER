#!/usr/bin/env node
'use strict';

/*
 * SURVIS - TikTok LIVE bridge (Docs/ModeLive.md 14.5).
 *
 * Reads a TikTok LIVE with tiktok-live-connector and re-sends every event to the game on a LOCAL WebSocket
 * (ws://127.0.0.1:21214), in exactly the shape TikFinity uses: {"event": "chat", "data": {...}} with the FLAT field
 * names of tiktok-live-connector 1.x (userId, uniqueId, nickname, followRole, isSubscriber, teamMemberLevel, giftType,
 * diamondCount, repeatCount, repeatEnd, msgId...). Version 2 of the library sends nested objects; they are flattened
 * here, so the game has ONE parser for TikFinity and for this bridge (Assets/_Game/Scripts/Live/Platforms/TikTokEvents.cs).
 * Raw events are forwarded, gift streaks included: the game counts each combo once.
 * The bridge adds {"event": "status", "data": {"connected", "message"}} about its own TikTok connection.
 *
 * The WebSocket server is written with Node's own http + crypto (handshake, text frames, ping/pong): no dependency
 * besides tiktok-live-connector, which is loaded only when not faking, so `node bridge.js --fake` runs with no install.
 *
 * Usage: node bridge.js <tiktok_username> [--port 21214] [--apiKey KEY] [--log] [--verbose]
 *        node bridge.js --fake [--port 21214] [--verbose]
 */

const http = require('http');
const crypto = require('crypto');
const fs = require('fs');
const path = require('path');

const WS_GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';
const HOST = '127.0.0.1';
const MAX_CLIENT_FRAME = 64 * 1024;      // the game never talks; anything big is not ours
const MAX_CLIENT_BACKLOG = 4 * 1024 * 1024; // a client that stops reading is dropped, not buffered forever
const PING_EVERY_MS = 15000;
const CLIENT_SILENCE_MS = 45000;
const PENDING_MAX = 500;
const PENDING_AGE_MS = 120000;
/** Events kept while the game is not connected (it may be restarting): what someone paid or did for the streamer. */
const KEEP_WHILE_ALONE = new Set(['gift', 'subscribe', 'superFan', 'superFanJoin', 'follow', 'share', 'social']);
/** Events forwarded from the library (v1 and v2 use the same names). */
const FORWARDED = ['chat', 'gift', 'like', 'member', 'social', 'follow', 'share', 'subscribe', 'superFan', 'superFanJoin', 'roomUser'];

/** Command line options; set by main() (defaults when the file is loaded by a test). */
let opt = { username: null, fake: false, port: 21214, apiKey: '', log: false, verbose: false, help: false };

// ---------------------------------------------------------------------------------------------------------------
// Local WebSocket server
// ---------------------------------------------------------------------------------------------------------------

const clients = new Set();
let pending = [];
let state = { connected: false, message: 'démarrage' };

const server = http.createServer((req, res) => {
  res.writeHead(200, { 'Content-Type': 'text/plain; charset=utf-8' });
  res.end(`Pont SURVIS : le jeu se connecte en WebSocket sur ws://${HOST}:${opt.port}\nTikTok : ${state.connected ? 'connecté' : 'non connecté'} (${state.message})\n`);
});

server.on('upgrade', (req, socket, head) => {
  const key = req.headers['sec-websocket-key'];
  const upgrade = String(req.headers.upgrade || '').toLowerCase();
  const version = String(req.headers['sec-websocket-version'] || '');
  if (upgrade !== 'websocket' || !key || version !== '13' || !originAllowed(req.headers.origin)) {
    socket.end('HTTP/1.1 400 Bad Request\r\nConnection: close\r\n\r\n');
    return;
  }
  const accept = crypto.createHash('sha1').update(key + WS_GUID).digest('base64');
  socket.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n' +
    `Sec-WebSocket-Accept: ${accept}\r\n\r\n`);
  socket.setNoDelay(true);

  const client = { socket, buffer: Buffer.alloc(0), lastSeen: Date.now(), closed: false };
  clients.add(client);
  socket.on('data', (chunk) => onClientData(client, chunk));
  socket.on('close', () => dropClient(client));
  socket.on('error', () => dropClient(client));
  if (head && head.length) onClientData(client, head);
  log(`jeu connecté (${clients.size} client${clients.size > 1 ? 's' : ''})`);

  sendTo(client, encodeText({ event: 'status', data: state }));
  if (pending.length) {
    const now = Date.now();
    const fresh = pending.filter((p) => now - p.at < PENDING_AGE_MS);
    if (fresh.length) log(`${fresh.length} événement(s) reçu(s) pendant l'absence du jeu : envoyés`);
    for (const p of fresh) sendTo(client, p.frame);
    pending = [];
  }
});

server.on('error', (e) => {
  if (e.code === 'EADDRINUSE') {
    console.error(`Le port ${opt.port} est déjà pris (un autre pont, ou TikFinity ?). Ferme-le, ou lance avec --port ${opt.port + 1}` +
      ' et mets la même adresse dans tiktokBridgeUrl (survis_config.json).');
  } else console.error('Serveur WebSocket : ' + e.message);
  process.exit(1);
});

/** Only the game (no Origin header) or a page served from this PC may read the events, not any website. */
function originAllowed(origin) {
  if (!origin || origin === 'null') return true;
  try {
    const host = new URL(origin).hostname;
    return host === 'localhost' || host === '127.0.0.1' || host === '[::1]' || host === '::1';
  } catch {
    return false;
  }
}

function encodeFrame(opcode, payload) {
  const len = payload.length;
  let header;
  if (len < 126) {
    header = Buffer.alloc(2);
    header[1] = len;
  } else if (len < 65536) {
    header = Buffer.alloc(4);
    header[1] = 126;
    header.writeUInt16BE(len, 2);
  } else {
    header = Buffer.alloc(10);
    header[1] = 127;
    header.writeBigUInt64BE(BigInt(len), 2);
  }
  header[0] = 0x80 | opcode; // FIN + opcode; server frames are never masked
  return Buffer.concat([header, payload]);
}

function encodeText(obj) {
  return encodeFrame(0x1, Buffer.from(safeStringify(obj), 'utf8'));
}

/** Reads the client's frames (always masked): answers pings and closes, ignores data (the game never talks). */
function onClientData(client, chunk) {
  client.lastSeen = Date.now();
  client.buffer = client.buffer.length ? Buffer.concat([client.buffer, chunk]) : chunk;
  for (;;) {
    const b = client.buffer;
    if (b.length < 2) return;
    const opcode = b[0] & 0x0f;
    const masked = (b[1] & 0x80) !== 0;
    let len = b[1] & 0x7f;
    let off = 2;
    if (len === 126) {
      if (b.length < 4) return;
      len = b.readUInt16BE(2);
      off = 4;
    } else if (len === 127) {
      if (b.length < 10) return;
      const big = b.readBigUInt64BE(2);
      if (big > BigInt(MAX_CLIENT_FRAME)) return closeClient(client, 1009);
      len = Number(big);
      off = 10;
    }
    if (!masked) return closeClient(client, 1002); // RFC 6455: a client must mask
    if (len > MAX_CLIENT_FRAME) return closeClient(client, 1009);
    if (b.length < off + 4 + len) return;
    const mask = b.subarray(off, off + 4);
    off += 4;
    const payload = Buffer.from(b.subarray(off, off + len));
    for (let i = 0; i < payload.length; i++) payload[i] ^= mask[i & 3];
    client.buffer = b.subarray(off + len);

    if (opcode === 0x8) { // close: answer with the same code, then hang up
      if (!client.closed) {
        client.closed = true;
        try { client.socket.end(encodeFrame(0x8, payload.subarray(0, 2))); } catch { /* gone */ }
      }
      return;
    }
    if (opcode === 0x9) sendTo(client, encodeFrame(0xA, payload)); // ping -> pong
    // 0xA pong, 0x0/0x1/0x2 data: nothing to do, lastSeen is already updated
  }
}

function closeClient(client, code) {
  if (client.closed) return;
  client.closed = true;
  const p = Buffer.alloc(2);
  p.writeUInt16BE(code, 0);
  try { client.socket.end(encodeFrame(0x8, p)); } catch { /* gone */ }
  dropClient(client);
}

function dropClient(client) {
  if (!clients.delete(client)) return;
  client.closed = true;
  try { client.socket.destroy(); } catch { /* gone */ }
  log(`jeu déconnecté (${clients.size} client${clients.size > 1 ? 's' : ''})`);
}

function sendTo(client, frame) {
  if (client.closed) return;
  if (client.socket.writableLength > MAX_CLIENT_BACKLOG) {
    log('un client ne lit plus ses messages : coupé');
    dropClient(client);
    return;
  }
  client.socket.write(frame);
}

function broadcast(event, data) {
  const frame = encodeText({ event, data });
  if (clients.size === 0) {
    if (KEEP_WHILE_ALONE.has(event)) {
      pending.push({ at: Date.now(), frame });
      if (pending.length > PENDING_MAX) pending.splice(0, pending.length - PENDING_MAX);
    }
    return;
  }
  for (const c of clients) sendTo(c, frame);
}

setInterval(() => {
  const now = Date.now();
  const ping = encodeFrame(0x9, Buffer.from('survis'));
  for (const c of clients) {
    if (now - c.lastSeen > CLIENT_SILENCE_MS) dropClient(c);
    else sendTo(c, ping);
  }
  if (pending.length) pending = pending.filter((p) => now - p.at < PENDING_AGE_MS);
}, PING_EVERY_MS).unref();

function setStatus(connected, message) {
  state = { connected: !!connected, message: String(message || '') };
  log(`TikTok : ${state.connected ? 'connecté' : 'non connecté'} - ${state.message}`);
  broadcast('status', state);
}

// ---------------------------------------------------------------------------------------------------------------
// Event normalization: v2 nested -> v1 flat (what TikFinity sends)
// ---------------------------------------------------------------------------------------------------------------

function isObj(v) { return v !== null && typeof v === 'object' && !Array.isArray(v); }

/** First value that is set (0 and false count as set, '' does not). */
function first(...values) {
  for (const v of values) if (v !== undefined && v !== null && v !== '') return v;
  return undefined;
}

/** Ids as strings: int64 may come as string, number, BigInt or a Long object. */
function idStr(v) {
  if (v === undefined || v === null || v === '') return undefined;
  if (typeof v === 'string') return v;
  if (typeof v === 'number') return Number.isFinite(v) ? String(Math.trunc(v)) : undefined;
  if (typeof v === 'bigint') return v.toString();
  if (typeof v === 'object' && typeof v.toString === 'function') {
    const s = v.toString();
    return /^-?\d+$/.test(s) ? s : undefined;
  }
  return undefined;
}

function num(v) {
  if (v === undefined || v === null || v === '') return undefined;
  if (typeof v === 'number') return Number.isFinite(v) ? v : undefined;
  if (typeof v === 'boolean') return v ? 1 : 0;
  if (typeof v === 'bigint') return Number(v);
  const s = idStr(v) ?? (typeof v === 'string' ? v : undefined);
  if (s === undefined) return undefined;
  const n = Number(s);
  return Number.isFinite(n) ? n : undefined;
}

function str(v) {
  if (typeof v === 'string') return v;
  if (typeof v === 'number' || typeof v === 'bigint') return String(v);
  return undefined;
}

function bool(v) {
  if (typeof v === 'boolean') return v;
  if (typeof v === 'number') return v !== 0;
  if (typeof v === 'string') {
    if (v === 'true' || v === '1') return true;
    if (v === 'false' || v === '0') return false;
  }
  return undefined;
}

function put(out, key, value) { if (value !== undefined) out[key] = value; }

function pictureOf(u) {
  const p = u.profilePicture || u.avatarThumb;
  if (!isObj(p)) return undefined;
  const urls = Array.isArray(p.urls) ? p.urls : Array.isArray(p.url) ? p.url : Array.isArray(p.urlList) ? p.urlList : [];
  return str(urls[0]);
}

/** Badges as v1 describes them: badgeSceneType 1 moderator, 4 / 7 subscriber, 10 fan club (with its level). */
function badgesOf(list) {
  if (!Array.isArray(list)) return [];
  const out = [];
  for (const b of list) {
    if (!isObj(b)) continue;
    const badge = {};
    put(badge, 'type', str(first(b.type, b.badgeType, b.displayType)));
    put(badge, 'badgeSceneType', num(first(b.badgeSceneType, b.sceneType)));
    put(badge, 'level', num(first(b.level, b.privilegeLogExtra?.level, b.combine?.str)));
    put(badge, 'name', str(first(b.name, b.text?.defaultPattern, b.combine?.str)));
    out.push(badge);
  }
  return out;
}

/**
 * One library event in the flat v1 shape. Already-flat data (v1, the deprecated WebcastPushConnection) passes
 * through; v2 nested data (data.user.*, data.giftDetails.*, data.common.*, data.userIdentity.*) is read as a fallback.
 * Every field is guarded: a field the library does not send is simply left out.
 */
function flatten(event, d) {
  const out = {};
  if (!isObj(d)) return out;
  const u = isObj(d.user) ? d.user : {};
  const ident = isObj(d.userIdentity) ? d.userIdentity : isObj(u.userIdentity) ? u.userIdentity : {};
  const common = isObj(d.common) ? d.common : {};
  const rawBadges = Array.isArray(d.userBadges) ? null : first(u.badges, u.badgeList, u.userBadges);
  const badges = Array.isArray(d.userBadges) ? d.userBadges : badgesOf(rawBadges);
  const scene = (n) => badges.find((b) => isObj(b) && num(b.badgeSceneType) === n);

  put(out, 'userId', idStr(first(d.userId, u.userId, u.id, u.idStr)));
  put(out, 'uniqueId', str(first(d.uniqueId, u.uniqueId, u.displayId)));
  put(out, 'nickname', str(first(d.nickname, u.nickname)));
  put(out, 'profilePictureUrl', str(first(d.profilePictureUrl, pictureOf(u))));

  let followRole = num(first(d.followRole, u.followRole, isObj(u.followInfo) ? u.followInfo.followStatus : undefined));
  if (followRole === undefined) {
    if (ident.isMutualFollowingWithAnchor === true) followRole = 2;
    else if (ident.isFollowerOfAnchor === true) followRole = 1;
    else if (ident.isFollowerOfAnchor === false) followRole = 0;
  }
  put(out, 'followRole', followRole);
  if (Array.isArray(d.userBadges) || Array.isArray(rawBadges)) put(out, 'userBadges', badges);

  let moderator = bool(first(d.isModerator, u.isModerator, ident.isModeratorOfAnchor));
  if (moderator === undefined && badges.length) {
    moderator = !!(scene(1) || badges.some((b) => isObj(b) && /moderator/i.test(String(b.type || ''))));
  }
  put(out, 'isModerator', moderator);

  let subscriber = bool(first(d.isSubscriber, u.isSubscriber, ident.isSubscriberOfAnchor));
  if (subscriber === undefined && badges.length) subscriber = !!(scene(4) || scene(7));
  put(out, 'isSubscriber', subscriber);

  const fans = isObj(u.fansClub) ? (isObj(u.fansClub.data) ? u.fansClub.data : u.fansClub) : isObj(u.fansClubInfo) ? u.fansClubInfo : {};
  let level = num(first(d.teamMemberLevel, u.teamMemberLevel, fans.level));
  if (level === undefined && badges.length) {
    const fan = scene(10);
    level = fan ? Math.max(1, num(fan.level) || 1) : 0;
  }
  put(out, 'teamMemberLevel', level);

  put(out, 'isNewGifter', bool(first(d.isNewGifter, u.isNewGifter)));
  put(out, 'topGifterRank', num(first(d.topGifterRank, u.topGifterRank)));
  put(out, 'gifterLevel', num(first(d.gifterLevel, u.gifterLevel, isObj(u.payGrade) ? u.payGrade.level : undefined)));
  put(out, 'msgId', idStr(first(d.msgId, common.msgId)));
  put(out, 'createTime', idStr(first(d.createTime, common.createTime)));

  switch (event) {
    case 'chat':
      put(out, 'comment', str(first(d.comment, d.content)));
      break;
    case 'gift': {
      const det = isObj(d.giftDetails) ? d.giftDetails : isObj(d.gift) ? d.gift : {};
      const ext = isObj(d.extendedGiftInfo) ? d.extendedGiftInfo : {};
      put(out, 'giftId', num(first(d.giftId, det.id, det.giftId, ext.id)));
      put(out, 'giftName', str(first(d.giftName, det.giftName, det.name, ext.name)));
      put(out, 'giftType', num(first(d.giftType, det.giftType, det.type, ext.type)));
      put(out, 'diamondCount', num(first(d.diamondCount, det.diamondCount, ext.diamond_count)));
      put(out, 'repeatCount', num(first(d.repeatCount, d.comboCount)));
      put(out, 'repeatEnd', bool(first(d.repeatEnd)));
      put(out, 'groupId', idStr(first(d.groupId)));
      break;
    }
    case 'like':
      put(out, 'likeCount', num(first(d.likeCount, d.count)));
      put(out, 'totalLikeCount', num(first(d.totalLikeCount, d.total)));
      break;
    case 'member':
      put(out, 'actionId', num(first(d.actionId, d.action)));
      break;
    case 'social':
    case 'follow':
    case 'share':
      put(out, 'displayType', str(first(d.displayType, isObj(common.displayText) ? common.displayText.key : undefined)));
      put(out, 'label', str(first(d.label, isObj(common.displayText) ? common.displayText.defaultPattern : undefined)));
      break;
    case 'subscribe':
    case 'superFan':
    case 'superFanJoin':
      put(out, 'subMonth', num(first(d.subMonth, isObj(d.subscribeInfo) ? d.subscribeInfo.subMonth : undefined, d.months)));
      break;
    case 'roomUser':
      put(out, 'viewerCount', num(first(d.viewerCount, d.totalUser, d.total)));
      break;
    default:
      break;
  }
  return out;
}

/** JSON that survives BigInt and cycles (a cycle becomes null rather than crashing the bridge). */
function safeStringify(obj) {
  const seen = new WeakSet();
  return JSON.stringify(obj, (k, v) => {
    if (typeof v === 'bigint') return v.toString();
    if (v && typeof v === 'object') {
      if (seen.has(v)) return null;
      seen.add(v);
    }
    return v;
  });
}

let logStream = null;
function logRaw(event, raw) {
  if (!opt.log) return;
  try {
    if (!logStream) {
      const dir = path.join(__dirname, 'logs');
      fs.mkdirSync(dir, { recursive: true });
      const stamp = new Date().toISOString().replace(/[:.]/g, '-');
      const file = path.join(dir, `events-${stamp}.jsonl`);
      logStream = fs.createWriteStream(file, { flags: 'a' });
      log(`journal brut des événements : ${file}`);
    }
    logStream.write(safeStringify({ t: Date.now(), event, raw }) + '\n');
  } catch (e) {
    console.warn('journal impossible : ' + e.message);
    opt.log = false;
  }
}

/** Forwards one library event to the game, flattened. */
function forward(event, raw) {
  logRaw(event, raw);
  let data;
  try {
    data = flatten(event, raw);
  } catch (e) {
    console.warn(`événement ${event} illisible : ${e.message}`);
    return;
  }
  broadcast(event, data);
  describe(event, data);
}

/** Console: gifts (when they count), subs, follows... Chat and likes only with --verbose. */
function describe(event, d) {
  const who = d.nickname || d.uniqueId || d.userId || '?';
  if (opt.verbose) {
    const extra = event === 'chat' ? `: ${d.comment}` : event === 'like' ? `x${d.likeCount}` :
      event === 'gift' ? `${d.giftName} x${d.repeatCount}${d.giftType === 1 && !d.repeatEnd ? ' (combo en cours)' : ''}` :
        event === 'roomUser' ? `${d.viewerCount} spectateurs` : '';
    log(`${event} ${event === 'roomUser' ? '' : who} ${extra}`);
    return;
  }
  if (event === 'gift' && (d.giftType !== 1 || d.repeatEnd)) {
    if (!firstTime('gift:' + (d.msgId || Math.random()))) return; // TikTok re-sends some ends: the game counts them once too
    const coins = (d.diamondCount || 0) * (d.repeatCount || 1);
    log(`cadeau : ${who} - ${d.giftName || '?'} x${d.repeatCount || 1} (${coins} pièce${coins > 1 ? 's' : ''})`);
  } else if (event === 'subscribe' || event === 'superFan' || event === 'superFanJoin') {
    if (!firstTime('sub:' + d.userId + ':' + Math.floor(Date.now() / 10000))) return; // one act, several events
    log(`abonnement (${event}) : ${who}`);
  }
}

const described = new Set();
const describedOrder = [];
/** For the console only: true the first time a key is seen (the last 500 are remembered). */
function firstTime(key) {
  if (described.has(key)) return false;
  described.add(key);
  describedOrder.push(key);
  if (describedOrder.length > 500) described.delete(describedOrder.shift());
  return true;
}

function log(line) {
  const t = new Date();
  const hh = String(t.getHours()).padStart(2, '0');
  const mm = String(t.getMinutes()).padStart(2, '0');
  const ss = String(t.getSeconds()).padStart(2, '0');
  console.log(`[${hh}:${mm}:${ss}] ${line}`);
}

// ---------------------------------------------------------------------------------------------------------------
// TikTok (tiktok-live-connector, loaded lazily)
// ---------------------------------------------------------------------------------------------------------------

let lib = null;
let conn = null;
let attempt = 0;
let reconnectTimer = null;

async function startTikTok() {
  try {
    const mod = await import('tiktok-live-connector');
    lib = Object.assign({}, isObj(mod.default) || typeof mod.default === 'function' ? mod.default : {}, mod);
  } catch (e) {
    console.error(`Impossible de charger tiktok-live-connector (${e.code || e.message}).`);
    console.error('Lance d\'abord "npm install" dans ce dossier (voir README.md), ou teste sans TikTok : node bridge.js --fake');
    process.exit(1);
  }
  const Ctor = lib.TikTokLiveConnection || lib.WebcastPushConnection;
  if (typeof Ctor !== 'function') {
    console.error('tiktok-live-connector chargé, mais sans TikTokLiveConnection ni WebcastPushConnection : version inattendue.');
    process.exit(1);
  }
  if (opt.apiKey) {
    try { if (lib.SignConfig) lib.SignConfig.apiKey = opt.apiKey; } catch { /* older versions */ }
    try {
      const sp = lib.signatureProvider;
      if (sp && sp.config && sp.config.extraParams) sp.config.extraParams.apiKey = opt.apiKey;
    } catch { /* older versions */ }
  }
  connect();
}

function makeConnection() {
  const Ctor = lib.TikTokLiveConnection || lib.WebcastPushConnection;
  const options = {
    processInitialData: false,     // no replay of the last messages on (re)connection: gifts would count twice
    enableExtendedGiftInfo: false, // diamondCount is in every gift event already
  };
  if (opt.apiKey) options.signApiKey = opt.apiKey;
  return new Ctor(opt.username, options);
}

async function connect() {
  reconnectTimer = null;
  if (conn) {
    try { conn.removeAllListeners(); } catch { /* ignore */ }
    try { const p = conn.disconnect(); if (p && typeof p.catch === 'function') p.catch(() => {}); } catch { /* ignore */ }
    conn = null;
  }
  let c;
  try {
    c = makeConnection();
  } catch (e) {
    scheduleReconnect(e);
    return;
  }
  conn = c;
  for (const name of FORWARDED) c.on(name, (data) => { if (conn === c) forward(name, data); });
  c.on('streamEnd', () => { if (conn === c) scheduleReconnect(new Error('le live est terminé'), 30000); });
  c.on('disconnected', () => { if (conn === c) scheduleReconnect(new Error('déconnecté de TikTok')); });
  c.on('error', (e) => { if (opt.verbose) console.warn('erreur tiktok-live-connector : ' + describeError(e)); });

  setStatus(false, `connexion à @${opt.username}...`);
  try {
    const st = await c.connect();
    if (conn !== c) return;
    attempt = 0;
    const room = st && (st.roomId || (st.roomInfo && st.roomInfo.id));
    setStatus(true, `@${opt.username}${room ? ' (salle ' + room + ')' : ''}`);
  } catch (e) {
    if (conn === c) scheduleReconnect(e);
  }
}

function describeError(e) {
  if (!e) return 'erreur inconnue';
  const name = (e.constructor && e.constructor.name) || e.name || '';
  const msg = e.message || String(e);
  return name && name !== 'Error' ? `${name}: ${msg}` : msg;
}

/** No auto-reconnect in the library: back off and connect again. Offline creator: every 30 s. Rate limit: retryAfter. */
function scheduleReconnect(e, forcedDelay) {
  if (reconnectTimer) return;
  attempt++;
  const name = (e && ((e.constructor && e.constructor.name) || e.name)) || '';
  const msg = (e && e.message) || '';
  let delay = Math.min(60000, 5000 * 2 ** Math.min(attempt - 1, 4));
  let why = describeError(e);
  if (forcedDelay) delay = forcedDelay;
  else if (/UserOffline/i.test(name) || /offline|not (currently )?live|isn't online|n'est pas en live|LIVE has ended/i.test(msg)) {
    delay = 30000;
    why = `@${opt.username} n'est pas en live`;
  } else if (/SignatureRateLimit|RateLimit/i.test(name) || /rate.?limit|429/i.test(msg)) {
    const after = Number(e && e.retryAfter);
    delay = after > 0 ? Math.min(600000, after < 1000 ? after * 1000 : after) : 60000;
    why = 'limite du service de signature (Euler Stream) atteinte : voir README (clé API)';
  } else if (/captcha|sign|403|blocked|forbidden/i.test(msg)) {
    why = `TikTok refuse la connexion (${msg}) : voir README`;
  }
  delay += Math.floor(Math.random() * 1000);
  setStatus(false, `${why} - nouvel essai dans ${Math.round(delay / 1000)} s`);
  reconnectTimer = setTimeout(connect, delay);
}

// ---------------------------------------------------------------------------------------------------------------
// --fake: a believable live with no TikTok at all, through the same flatten + broadcast path
// ---------------------------------------------------------------------------------------------------------------

function startFake() {
  const rnd = (a, b) => a + Math.random() * (b - a);
  const irnd = (a, b) => Math.floor(rnd(a, b + 1)); // inclusive
  const pickOne = (list) => list[Math.floor(Math.random() * list.length)];
  let msgCounter = 1;
  const nextMsgId = () => String(7300000000000000000n + BigInt(msgCounter++));

  const names = ['lea_92', 'max.off', 'nina_tv', 'kenzo77', 'ines_fr', 'yanis2k8', 'sarah.prd', 'theo_bzh', 'lina31',
    'adam_ttv', 'jade_x', 'noah69', 'zoe_92', 'ryan.off', 'emma_tv', 'sami77', 'manon_fr', 'enzo2k8', 'chloe.prd',
    'nael_bzh', 'louna31', 'ilyes_ttv', 'maya_x', 'tom69', 'konrad_hater', 'patron_nul'];
  const users = names.map((n, i) => {
    const hash = crypto.createHash('sha1').update(n).digest();
    return {
      userId: String(6800000000000000000n + BigInt(hash.readUInt32BE(0)) * 1000n + BigInt(i)),
      uniqueId: n,
      nickname: n.replace(/[._]/g, ' ').trim(),
      followRole: Math.random() < 0.4 ? 1 : Math.random() < 0.1 ? 2 : 0,
      isModerator: i === 3,
      isSubscriber: i === 5,
      teamMemberLevel: i % 7 === 0 ? irnd(1, 12) : 0,
    };
  });
  const active = []; // viewers who already commented (they have a candidate)

  const base = (u) => ({
    userId: u.userId, uniqueId: u.uniqueId, nickname: u.nickname,
    profilePictureUrl: `https://example.invalid/avatar/${u.uniqueId}.webp`,
    followRole: u.followRole, userBadges: u.teamMemberLevel ? [{ type: 'privilege', badgeSceneType: 10, level: u.teamMemberLevel }] : [],
    isModerator: u.isModerator, isNewGifter: false, isSubscriber: u.isSubscriber, topGifterRank: null,
    teamMemberLevel: u.teamMemberLevel, gifterLevel: 0, msgId: nextMsgId(), createTime: String(Date.now()),
  });
  const someone = () => (active.length && Math.random() < 0.8 ? pickOne(active) : pickOne(users));

  const comments = ['go', 'je joue', 'moi', 'on va le défoncer', 'allez', 'le patron va tomber', 'je suis là', "let's go",
    'trop bien ce jeu', "c'est parti", 'on gagne celle-là', 'first', 'pompe', 'machette', 'tesla', 'revolver', '❤️❤️'];
  const small = [['Rose', 5655, 1], ['TikTok', 5269, 1], ['GG', 6064, 1], ['Ice Cream Cone', 5827, 1], ['Finger Heart', 5487, 5]];
  const medium = [['Rosa', 8913, 10], ['Perfume', 5658, 20], ['Doughnut', 5879, 30], ['Cap', 6104, 99]];
  const big = [['Hand Hearts', 5660, 100, 2], ['Confetti', 5585, 100, 2], ['Money Gun', 7168, 500, 2]];
  let totalLikes = 0;
  let viewers = 60;

  function chat(u) {
    if (!active.includes(u)) active.push(u);
    forward('chat', { ...base(u), comment: pickOne(comments) });
  }

  /** A streak as TikTok sends it: one event per tap (repeatEnd false), then the end. Sometimes the end comes twice. */
  function streak(u, [giftName, giftId, coins], count, { noEnd = false } = {}) {
    const groupId = String(Date.now()) + irnd(100, 999);
    const gift = { giftId, giftName, diamondCount: coins, giftType: 1, groupId };
    for (let i = 1; i <= count; i++) {
      setTimeout(() => forward('gift', { ...base(u), ...gift, repeatCount: i, repeatEnd: false }), i * 220);
    }
    if (noEnd) return; // the game must close it by itself after 6 s
    setTimeout(() => {
      const end = { ...base(u), ...gift, repeatCount: count, repeatEnd: true };
      forward('gift', end);
      if (Math.random() < 0.2) setTimeout(() => forward('gift', end), 150); // exact duplicate (same msgId)
    }, count * 220 + 400);
  }

  function single(u, [giftName, giftId, coins, giftType]) {
    forward('gift', { ...base(u), giftId, giftName, diamondCount: coins, giftType, repeatCount: 1, repeatEnd: true, groupId: '0' });
  }

  const loops = [
    [500, 2200, () => chat(Math.random() < 0.15 ? pickOne(users) : someone())],
    [250, 900, () => {
      const n = irnd(1, 15);
      totalLikes += n;
      forward('like', { ...base(someone()), likeCount: n, totalLikeCount: totalLikes });
    }],
    [2500, 7000, () => forward('member', { ...base(pickOne(users)), actionId: 1 })],
    [5000, 10000, () => streak(someone(), pickOne(small), Math.random() < 0.3 ? 1 : irnd(2, 15))],
    [20000, 35000, () => streak(someone(), pickOne(medium), irnd(1, 3))],
    [45000, 70000, () => single(someone(), pickOne(big))],
    [150000, 240000, () => single(someone(), ['Galaxy', 11046, 1000, 2])],
    [9000, 20000, () => { // TikTok sends a follow as "social" and as "follow": the game counts it once
      const u = pickOne(users);
      const ev = { ...base(u), displayType: 'pm_main_follow_message_viewer_2', label: '{0:user} followed the LIVE creator' };
      u.followRole = Math.max(1, u.followRole);
      forward('social', ev);
      forward('follow', ev);
    }],
    [14000, 30000, () => forward('share', { ...base(someone()), displayType: 'pm_mt_guidance_share', label: '{0:user} shared the LIVE' })],
    [70000, 120000, fanClubJoin],
    [110000, 180000, superFan],
    [4000, 6000, () => {
      viewers = Math.max(20, Math.min(400, viewers + irnd(-8, 12)));
      forward('roomUser', { viewerCount: viewers, topViewers: [] });
    }],
    [80000, 140000, () => streak(someone(), pickOne(small), irnd(3, 8), { noEnd: true })],
  ];

  /** A viewer sends the 1-coin "Heart Me" (that is how one joins the fan club), then talks with the badge. */
  function fanClubJoin() {
    const u = users.find((x) => !x.teamMemberLevel) || pickOne(users);
    streak(u, ['Heart Me', 7934, 1], 1);
    setTimeout(() => {
      u.teamMemberLevel = 1;
      chat(u);
    }, 1500);
  }

  function superFan() {
    const u = someone();
    forward('superFanJoin', { ...base(u), subMonth: 1 });
    if (Math.random() < 0.5) setTimeout(() => forward('subscribe', { ...base(u), subMonth: 1 }), 300); // same act, twice
  }

  for (const [min, max, fn] of loops) {
    const tick = () => {
      try { fn(); } catch (e) { console.warn('faux événement : ' + e.message); }
      setTimeout(tick, rnd(min, max));
    };
    setTimeout(tick, rnd(min, max) * (min > 20000 ? 0.15 : 1)); // the rare ones show up early once
  }
  setTimeout(() => streak(pickOne(users), small[0], 7), 3000); // a combo right away
  setTimeout(fanClubJoin, 20000);
  setTimeout(superFan, 35000);

  setStatus(true, 'faux live (--fake) : aucun lien avec TikTok');
}

// ---------------------------------------------------------------------------------------------------------------
// Start
// ---------------------------------------------------------------------------------------------------------------

function parseArgs(argv) {
  const o = { username: null, fake: false, port: 21214, apiKey: process.env.EULER_API_KEY || '', log: false, verbose: false, help: false };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    const eq = a.startsWith('--') ? a.indexOf('=') : -1;
    const flag = eq > 0 ? a.slice(0, eq) : a;
    const value = () => (eq > 0 ? a.slice(eq + 1) : argv[++i]);
    switch (flag) {
      case '--fake': o.fake = true; break;
      case '--port': o.port = Number(value()); break;
      case '--apiKey': case '--api-key': o.apiKey = value() || ''; break;
      case '--log': o.log = true; break;
      case '--verbose': case '-v': o.verbose = true; break;
      case '--help': case '-h': o.help = true; break;
      default:
        if (flag.startsWith('-')) {
          console.error(`Option inconnue : ${a}`);
          o.help = true;
        } else o.username = normalizeUsername(a);
    }
  }
  if (!Number.isInteger(o.port) || o.port < 1 || o.port > 65535) {
    console.error('--port : un nombre entre 1 et 65535');
    o.help = true;
  }
  return o;
}

/** "@name", "name" or a pasted "https://www.tiktok.com/@name/live" -> "name". */
function normalizeUsername(s) {
  s = String(s || '').trim();
  const m = s.match(/tiktok\.com\/@([^/?#]+)/i);
  if (m) s = m[1];
  return s.replace(/^@+/, '') || null;
}

function printUsage() {
  console.log([
    'Pont TikTok LIVE pour SURVIS.',
    '',
    '  node bridge.js <pseudo_tiktok>   lit ton live et l\'envoie au jeu sur ws://127.0.0.1:21214',
    '  node bridge.js --fake            faux live, sans TikTok ni npm install (pour tester le jeu)',
    '',
    'Options :',
    '  --port N        autre port (mets la même adresse dans tiktokBridgeUrl, survis_config.json)',
    '  --apiKey CLÉ    clé Euler Stream (sinon variable d\'environnement EULER_API_KEY) : voir README',
    '  --log           écrit chaque événement brut dans logs/ (pour vérifier les champs au premier live)',
    '  --verbose       affiche tous les événements (chat, likes...)',
  ].join('\n'));
}

function shutdown() {
  log('arrêt du pont');
  try { if (conn) { conn.removeAllListeners(); const p = conn.disconnect(); if (p && p.catch) p.catch(() => {}); } } catch { /* ignore */ }
  for (const c of clients) closeClient(c, 1001);
  if (logStream) logStream.end();
  server.close();
  setTimeout(() => process.exit(0), 200).unref();
}
function main() {
  opt = parseArgs(process.argv.slice(2));
  if (opt.help || (!opt.fake && !opt.username)) {
    printUsage();
    process.exit(opt.help ? 0 : 1);
  }
  process.on('SIGINT', shutdown);
  process.on('SIGTERM', shutdown);
  server.listen(opt.port, HOST, () => {
    log(`pont SURVIS prêt : ws://${HOST}:${opt.port} (Ctrl+C pour arrêter)`);
    if (opt.fake) startFake();
    else startTikTok();
  });
}

if (require.main === module) main();
else module.exports = { flatten, encodeFrame, normalizeUsername }; // for local tests only
