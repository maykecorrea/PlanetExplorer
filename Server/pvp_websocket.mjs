import crypto from 'node:crypto';
import { Buffer } from 'node:buffer';
import { URL } from 'node:url';

export const PVP_WS_DEFAULT_PATH = '/ws/pvp';
export const PVP_WS_DEFAULT_HEARTBEAT_MS = 25000;
export const PVP_WS_MAX_PAYLOAD_BYTES = 16384;
export const PVP_WS_MAX_CONNECTIONS_PER_KEY = 4;

const WS_ACCEPT_GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';
const WS_KEY_RE = /^[A-Za-z0-9+/]{22}==$/;
const WS_TOKEN_RE = /^[A-Za-z0-9_\-]{20,200}$/;
const BEARER_HEADER_RE = /^Bearer\s+([A-Za-z0-9_\-]{20,200})$/;
const LOOPBACK = new Set(['127.0.0.1', '::1', '::ffff:127.0.0.1']);
const MAX_SUBSCRIPTIONS_PER_SOCKET = 8;
const CLOSE_GRACE_MS = 50;
const UTF8_DECODER = new TextDecoder('utf-8', { fatal: true });

const OP_CONT = 0x0;
const OP_TEXT = 0x1;
const OP_BINARY = 0x2;
const OP_CLOSE = 0x8;
const OP_PING = 0x9;
const OP_PONG = 0xa;

function isSafeObjectKey(key) {
  return typeof key === 'string' && key.trim().length > 0 && key.length <= 128
    && key !== '__proto__' && key !== 'constructor' && key !== 'prototype';
}

function isValidClientCloseCode(code) {
  if (!Number.isInteger(code)) return false;
  if (code >= 1000 && code <= 1003) return true;
  if (code >= 1007 && code <= 1011) return true;
  if (code >= 3000 && code <= 4999) return true;
  return false;
}

function getClientIp(req, trustProxy = false) {
  const remote = req.socket?.remoteAddress || 'unknown';
  if (LOOPBACK.has(remote)) {
    const real = String(req.headers['x-real-ip'] || '').trim();
    if (real && real.length <= 64) return real;
  }
  if (trustProxy) {
    const xff = String(req.headers['x-forwarded-for'] || '').split(',')[0].trim();
    if (xff) return xff;
  }
  return remote;
}

function hasConnectionUpgrade(headerValue) {
  if (!headerValue) return false;
  return String(headerValue)
    .split(',')
    .some((part) => part.trim().toLowerCase() === 'upgrade');
}

function extractAuthToken(req, url) {
  const authHeader = String(req.headers.authorization || '').trim();
  if (authHeader) {
    const match = BEARER_HEADER_RE.exec(authHeader);
    return { provided: true, token: match ? match[1] : null };
  }
  if (url.searchParams.has('token')) {
    const queryToken = String(url.searchParams.get('token') || '').trim();
    return {
      provided: queryToken.length > 0,
      token: queryToken && WS_TOKEN_RE.test(queryToken) ? queryToken : null,
    };
  }
  return { provided: false, token: null };
}

function writeHttpError(socket, statusCode, reasonPhrase, message = '', extraHeaders = {}) {
  if (!socket || socket.destroyed || !socket.writable) return;
  const body = message ? Buffer.from(message, 'utf8') : Buffer.alloc(0);
  const lines = [
    `HTTP/1.1 ${statusCode} ${reasonPhrase}`,
    'Connection: close',
    'Content-Type: text/plain; charset=utf-8',
    `Content-Length: ${body.length}`,
  ];
  for (const [key, value] of Object.entries(extraHeaders)) {
    lines.push(`${key}: ${value}`);
  }
  lines.push('', '');
  try {
    socket.end(Buffer.concat([Buffer.from(lines.join('\r\n'), 'utf8'), body]));
  } catch {
    try { socket.destroy(); } catch { /* ignore */ }
  }
}

export function computeWebSocketAcceptKey(secWebSocketKey) {
  return crypto
    .createHash('sha1')
    .update(secWebSocketKey + WS_ACCEPT_GUID, 'ascii')
    .digest('base64');
}

export function encodeWebSocketFrame(opcode, payloadInput = Buffer.alloc(0)) {
  const payload = Buffer.isBuffer(payloadInput)
    ? payloadInput
    : Buffer.from(String(payloadInput), 'utf8');
  const len = payload.length;
  let header;
  if (len <= 125) {
    header = Buffer.allocUnsafe(2);
    header[0] = 0x80 | (opcode & 0x0f);
    header[1] = len;
  } else if (len <= 65535) {
    header = Buffer.allocUnsafe(4);
    header[0] = 0x80 | (opcode & 0x0f);
    header[1] = 126;
    header.writeUInt16BE(len, 2);
  } else {
    header = Buffer.allocUnsafe(10);
    header[0] = 0x80 | (opcode & 0x0f);
    header[1] = 127;
    header.writeBigUInt64BE(BigInt(len), 2);
  }
  return Buffer.concat([header, payload]);
}

function encodeCloseFrame(code = 1000, reason = '') {
  let reasonBuf = reason ? Buffer.from(String(reason), 'utf8') : Buffer.alloc(0);
  if (reasonBuf.length > 123) {
    reasonBuf = reasonBuf.subarray(0, 123);
  }
  const body = Buffer.allocUnsafe(2 + reasonBuf.length);
  body.writeUInt16BE(code, 0);
  if (reasonBuf.length > 0) {
    reasonBuf.copy(body, 2);
  }
  return encodeWebSocketFrame(OP_CLOSE, body);
}

function cloneMatchSnapshot(match) {
  return {
    ...match,
    actions: Array.isArray(match.actions) ? [...match.actions] : [],
  };
}

function isMatchParticipant(match, playerId) {
  if (!match || !playerId) return false;
  return match.player1?.playerId === playerId || match.player2?.playerId === playerId;
}

function parseActionPayloadObject(msg) {
  if (msg.payload !== undefined && msg.payload !== null) {
    if (typeof msg.payload !== 'object' || Array.isArray(msg.payload)) {
      return { ok: false, error: 'payload deve ser um objeto JSON.' };
    }
    return { ok: true, value: msg.payload };
  }
  if (typeof msg.payloadJson === 'string' && msg.payloadJson.trim().length > 0) {
    try {
      const parsed = JSON.parse(msg.payloadJson);
      if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) {
        return { ok: false, error: 'payloadJson deve ser um objeto JSON.' };
      }
      return { ok: true, value: parsed };
    } catch {
      return { ok: false, error: 'payloadJson inválido.' };
    }
  }
  return { ok: true, value: {} };
}

export function attachPvPWebSocketServer(httpServer, {
  state,
  persistFn = async () => {},
  accountStore = null,
  applyMatchAction = null,
  path = PVP_WS_DEFAULT_PATH,
  heartbeatMs = PVP_WS_DEFAULT_HEARTBEAT_MS,
  maxPayloadBytes = PVP_WS_MAX_PAYLOAD_BYTES,
  maxConnectionsPerKey = PVP_WS_MAX_CONNECTIONS_PER_KEY,
  trustProxy = false,
} = {}) {
  const normalizedPath = typeof path === 'string' && path.startsWith('/') ? path : PVP_WS_DEFAULT_PATH;
  const effectiveHeartbeatMs = Number.isFinite(Number(heartbeatMs)) ? Number(heartbeatMs) : PVP_WS_DEFAULT_HEARTBEAT_MS;
  const effectiveMaxPayload = Number.isInteger(maxPayloadBytes) && maxPayloadBytes > 0 ? maxPayloadBytes : PVP_WS_MAX_PAYLOAD_BYTES;
  const effectiveMaxConnPerKey = Number.isInteger(maxConnectionsPerKey) && maxConnectionsPerKey > 0 ? maxConnectionsPerKey : PVP_WS_MAX_CONNECTIONS_PER_KEY;

  const allClients = new Set();
  const connectionsByKey = new Map(); // key -> Set<client>
  const rooms = new Map(); // matchId -> Set<client>
  const pendingTimers = new Set();
  let heartbeatTimer = null;
  let closed = false;

  function clearHeartbeatIfIdle() {
    if (allClients.size === 0 && heartbeatTimer !== null) {
      clearInterval(heartbeatTimer);
      heartbeatTimer = null;
    }
  }

  function sendFrame(client, frame) {
    if (!client || client.closed || client.socket.destroyed || !client.socket.writable) return false;
    try {
      client.socket.write(frame);
      return true;
    } catch {
      cleanupClient(client);
      return false;
    }
  }

  function sendJson(client, payload) {
    return sendFrame(client, encodeWebSocketFrame(OP_TEXT, JSON.stringify(payload)));
  }

  function sendError(client, code, message, matchId = '') {
    return sendJson(client, {
      type: 'error',
      code,
      message,
      matchId: typeof matchId === 'string' ? matchId : '',
    });
  }

  function scheduleSocketDestroy(client, forceRef = false) {
    if (client.destroyTimer !== null || client.socket.destroyed) return;
    const timer = setTimeout(() => {
      pendingTimers.delete(timer);
      client.destroyTimer = null;
      if (!client.socket.destroyed) {
        try { client.socket.destroy(); } catch { /* ignore */ }
      }
    }, CLOSE_GRACE_MS);
    if (!forceRef) timer.unref();
    pendingTimers.add(timer);
    client.destroyTimer = timer;
  }

  function initiateClose(client, code = 1000, reason = '', forceRef = false) {
    if (!client || client.closed || client.closing) return;
    client.closing = true;
    if (!client.socket.destroyed && client.socket.writable) {
      try {
        client.socket.write(encodeCloseFrame(code, reason));
        client.socket.end();
      } catch {
        try { client.socket.destroy(); } catch { /* ignore */ }
      }
      scheduleSocketDestroy(client, forceRef);
    }
    cleanupClient(client);
  }

  function notifyRoom(matchId, payload, excludeClient = null) {
    const roomSet = rooms.get(matchId);
    if (!roomSet || roomSet.size === 0) return 0;
    const frame = encodeWebSocketFrame(OP_TEXT, JSON.stringify(payload));
    let sent = 0;
    for (const peer of Array.from(roomSet)) {
      if (peer === excludeClient || peer.closed || peer.closing) continue;
      if (sendFrame(peer, frame)) {
        sent++;
      }
    }
    return sent;
  }

  function leaveRoom(client, matchId, notifyPeers = true) {
    const sub = client.rooms.get(matchId);
    if (!sub) return false;
    client.rooms.delete(matchId);

    const roomSet = rooms.get(matchId);
    if (!roomSet) return true;
    roomSet.delete(client);

    if (roomSet.size === 0) {
      rooms.delete(matchId);
      return true;
    }

    if (notifyPeers && sub.playerId) {
      let stillOnline = false;
      for (const peer of roomSet) {
        if (peer.rooms.get(matchId)?.playerId === sub.playerId) {
          stillOnline = true;
          break;
        }
      }
      notifyRoom(matchId, {
        type: 'presence',
        matchId,
        playerId: sub.playerId,
        online: stillOnline,
        connections: roomSet.size,
      });
    }
    return true;
  }

  function cleanupClient(client) {
    if (!client || client.closed) return;
    client.closed = true;
    client.fragActive = false;
    client.fragChunks = [];
    client.fragBytes = 0;
    client.rxBuffer = Buffer.alloc(0);

    for (const matchId of Array.from(client.rooms.keys())) {
      leaveRoom(client, matchId, true);
    }

    allClients.delete(client);

    const keySet = connectionsByKey.get(client.connKey);
    if (keySet) {
      keySet.delete(client);
      if (keySet.size === 0) {
        connectionsByKey.delete(client.connKey);
      }
    }

    clearHeartbeatIfIdle();
  }

  function ensureHeartbeat() {
    if (closed || heartbeatTimer !== null || !Number.isFinite(effectiveHeartbeatMs) || effectiveHeartbeatMs <= 0) {
      return;
    }
    heartbeatTimer = setInterval(() => {
      if (closed) {
        clearInterval(heartbeatTimer);
        heartbeatTimer = null;
        return;
      }
      const pingFrame = encodeWebSocketFrame(OP_PING);
      for (const client of Array.from(allClients)) {
        if (client.closed || client.closing) continue;
        if (!client.isAlive) {
          cleanupClient(client);
          try { client.socket.destroy(); } catch { /* ignore */ }
          continue;
        }
        client.isAlive = false;
        sendFrame(client, pingFrame);
      }
      clearHeartbeatIfIdle();
    }, effectiveHeartbeatMs);
    heartbeatTimer.unref();
  }

  function broadcastMatchUpdate(matchId, update, { fallbackClient = null } = {}) {
    if (!isSafeObjectKey(matchId) || !update || !update.ok) return 0;

    const match = update.match || (state?.matches && Object.prototype.hasOwnProperty.call(state.matches, matchId) ? state.matches[matchId] : null);
    const matchSnapshot = match ? cloneMatchSnapshot(match) : null;
    const seq = Number.isInteger(update.seq) ? update.seq : (matchSnapshot ? matchSnapshot.actions.length : 0);
    const actionAppliedPayload = {
      type: 'action_applied',
      matchId,
      seq,
      event: update.event || null,
      match: matchSnapshot,
    };

    const actionFrame = encodeWebSocketFrame(OP_TEXT, JSON.stringify(actionAppliedPayload));
    const isFinished = (update.matchStatus || matchSnapshot?.status) === 'finished';
    const finishedFrame = isFinished
      ? encodeWebSocketFrame(OP_TEXT, JSON.stringify({
        type: 'match_finished',
        matchId,
        winnerId: update.winnerId ?? matchSnapshot?.winnerId ?? null,
        eloDelta: update.eloDelta ?? null,
        match: matchSnapshot,
      }))
      : null;

    const roomSet = rooms.get(matchId);
    let sent = 0;
    let fallbackNotified = false;
    if (roomSet && roomSet.size > 0) {
      for (const peer of Array.from(roomSet)) {
        if (peer.closed || peer.closing) continue;
        if (peer === fallbackClient) fallbackNotified = true;
        if (sendFrame(peer, actionFrame)) {
          sent++;
          if (finishedFrame) sendFrame(peer, finishedFrame);
        }
      }
    }

    if (fallbackClient && !fallbackNotified && !fallbackClient.closed && !fallbackClient.closing) {
      if (sendFrame(fallbackClient, actionFrame)) {
        sent++;
        if (finishedFrame) sendFrame(fallbackClient, finishedFrame);
      }
    }
    return sent;
  }

  function handleSubscribe(client, msg) {
    const matchId = msg.matchId;
    if (!isSafeObjectKey(matchId)) {
      return sendError(client, 'invalid_match_id', 'matchId obrigatório.', typeof matchId === 'string' ? matchId : '');
    }
    const match = state?.matches && Object.prototype.hasOwnProperty.call(state.matches, matchId)
      ? state.matches[matchId]
      : null;
    if (!match) {
      return sendError(client, 'match_not_found', 'Partida não encontrada.', matchId);
    }

    const rawPlayerId = msg.playerId !== undefined && msg.playerId !== null ? String(msg.playerId) : '';
    let effectivePlayerId = rawPlayerId;

    if (client.auth?.account?.id) {
      if (rawPlayerId && rawPlayerId !== client.auth.account.id) {
        return sendError(client, 'account_mismatch', 'playerId não corresponde à sessão autenticada.', matchId);
      }
      effectivePlayerId = client.auth.account.id;
    } else if (rawPlayerId && !isSafeObjectKey(rawPlayerId)) {
      return sendError(client, 'invalid_player_id', 'playerId inválido.', matchId);
    }

    if ((client.auth?.account?.id || effectivePlayerId) && !isMatchParticipant(match, effectivePlayerId)) {
      return sendError(client, 'not_participant', 'Jogador não participa desta partida.', matchId);
    }

    const alreadySub = client.rooms.get(matchId);
    if (!alreadySub && client.rooms.size >= MAX_SUBSCRIPTIONS_PER_SOCKET) {
      return sendError(client, 'too_many_subscriptions', 'Limite de inscrições simultâneas atingido.', matchId);
    }

    let roomSet = rooms.get(matchId);
    if (!roomSet) {
      roomSet = new Set();
      rooms.set(matchId, roomSet);
    }

    const isNewJoin = !alreadySub || alreadySub.playerId !== effectivePlayerId;
    client.rooms.set(matchId, { playerId: effectivePlayerId });
    roomSet.add(client);

    const parsedSince = Number(msg.sinceSeq);
    const sinceSeq = Number.isFinite(parsedSince) && parsedSince >= 0 ? Math.floor(parsedSince) : 0;
    const actions = Array.isArray(match.actions) ? match.actions : [];
    const eventsSince = actions.filter((a) => a.seq > sinceSeq);

    sendJson(client, {
      type: 'match_state',
      matchId,
      match: cloneMatchSnapshot(match),
      eventsSince,
      seq: actions.length,
    });

    if (isNewJoin) {
      notifyRoom(matchId, {
        type: 'presence',
        matchId,
        playerId: effectivePlayerId,
        online: true,
        connections: roomSet.size,
      }, client);
    }
  }

  function handleUnsubscribe(client, msg) {
    const matchId = msg.matchId;
    if (!isSafeObjectKey(matchId)) {
      return sendError(client, 'invalid_match_id', 'matchId obrigatório.', typeof matchId === 'string' ? matchId : '');
    }
    leaveRoom(client, matchId, true);
  }

  async function handleAction(client, msg) {
    const matchId = msg.matchId;
    if (!isSafeObjectKey(matchId)) {
      return sendError(client, 'invalid_match_id', 'matchId obrigatório.', typeof matchId === 'string' ? matchId : '');
    }
    if (typeof applyMatchAction !== 'function') {
      return sendError(client, 'unavailable', 'Processador de ações PvP indisponível.', matchId);
    }

    const payloadParsed = parseActionPayloadObject(msg);
    if (!payloadParsed.ok) {
      return sendError(client, 'invalid_payload', payloadParsed.error, matchId);
    }
    const payloadObj = payloadParsed.value;
    const actionBody = {
      playerId: (typeof msg.playerId === 'string' && msg.playerId.trim().length > 0)
        ? msg.playerId
        : (payloadObj.playerId ?? payloadObj.PlayerId),
      actionType: msg.action || payloadObj.actionType || payloadObj.ActionType,
      unitId: payloadObj.unitId ?? payloadObj.UnitId ?? '',
      skillId: payloadObj.skillId ?? payloadObj.SkillId ?? '',
      targetX: payloadObj.targetX ?? payloadObj.TargetX ?? 0,
      targetZ: payloadObj.targetZ ?? payloadObj.TargetZ ?? 0,
      declaredWinnerId: payloadObj.declaredWinnerId ?? payloadObj.DeclaredWinnerId ?? null,
    };

    const result = await applyMatchAction(state, persistFn, matchId, actionBody, client.auth);
    if (!result || !result.ok) {
      return sendError(
        client,
        result?.code || 'action_rejected',
        result?.error || 'Ação rejeitada.',
        matchId,
      );
    }

    broadcastMatchUpdate(matchId, result, { fallbackClient: client });
  }

  function handlePing(client, msg) {
    client.isAlive = true;
    const rawTime = Number(msg.clientTimeMs);
    sendJson(client, {
      type: 'pong',
      clientTimeMs: Number.isFinite(rawTime) ? rawTime : 0,
      serverTimeMs: Date.now(),
    });
  }

  async function handleTextMessage(client, text) {
    if (client.closed || client.closing) return;
    let msg;
    try {
      msg = JSON.parse(text);
    } catch {
      sendError(client, 'invalid_json', 'Mensagem JSON inválida.');
      return;
    }
    if (!msg || typeof msg !== 'object' || Array.isArray(msg)) {
      sendError(client, 'invalid_envelope', 'Envelope deve ser um objeto JSON.');
      return;
    }

    const type = typeof msg.type === 'string' ? msg.type : '';
    try {
      if (type === 'subscribe') {
        handleSubscribe(client, msg);
      } else if (type === 'unsubscribe') {
        handleUnsubscribe(client, msg);
      } else if (type === 'action') {
        await handleAction(client, msg);
      } else if (type === 'ping') {
        handlePing(client, msg);
      } else {
        sendError(client, 'unknown_message_type', 'Tipo de mensagem desconhecido.', typeof msg.matchId === 'string' ? msg.matchId : '');
      }
    } catch {
      sendError(client, 'internal', 'Erro interno ao processar mensagem.', typeof msg.matchId === 'string' ? msg.matchId : '');
    }
  }

  function enqueueTextMessage(client, payloadBuffer) {
    let text;
    try {
      text = UTF8_DECODER.decode(payloadBuffer);
    } catch {
      initiateClose(client, 1007, 'invalid_utf8');
      return;
    }
    client.msgChain = client.msgChain
      .then(() => handleTextMessage(client, text))
      .catch(() => { /* handled inside handleTextMessage */ });
  }

  function processIncomingBytes(client, chunk) {
    if (client.closed || client.closing || !chunk || chunk.length === 0) return;

    client.rxBuffer = client.rxBuffer.length === 0
      ? Buffer.from(chunk)
      : Buffer.concat([client.rxBuffer, chunk]);

    while (!client.closed && !client.closing) {
      const buf = client.rxBuffer;
      if (buf.length < 2) break;

      const b0 = buf[0];
      const b1 = buf[1];
      const fin = (b0 & 0x80) !== 0;
      const rsv = b0 & 0x70;
      const opcode = b0 & 0x0f;
      const masked = (b1 & 0x80) !== 0;
      const lenCode = b1 & 0x7f;

      if (rsv !== 0) {
        initiateClose(client, 1002, 'rsv_bits_unsupported');
        return;
      }
      if (!masked) {
        initiateClose(client, 1002, 'unmasked_client_frame');
        return;
      }

      const isControl = (opcode & 0x08) !== 0;
      if (isControl && (!fin || lenCode > 125)) {
        initiateClose(client, 1002, 'invalid_control_frame');
        return;
      }

      let offset = 2;
      let payloadLen = lenCode;
      if (lenCode === 126) {
        if (buf.length < 4) break;
        payloadLen = buf.readUInt16BE(2);
        offset = 4;
      } else if (lenCode === 127) {
        if (buf.length < 10) break;
        if ((buf[2] & 0x80) !== 0) {
          initiateClose(client, 1002, 'invalid_frame_length');
          return;
        }
        const bigLen = buf.readBigUInt64BE(2);
        if (bigLen > BigInt(effectiveMaxPayload)) {
          initiateClose(client, 1009, 'payload_too_large');
          return;
        }
        payloadLen = Number(bigLen);
        offset = 10;
      }

      if (payloadLen > effectiveMaxPayload) {
        initiateClose(client, 1009, 'payload_too_large');
        return;
      }

      const totalFrameLen = offset + 4 + payloadLen;
      if (buf.length < totalFrameLen) break;

      const maskKey = buf.subarray(offset, offset + 4);
      const payloadStart = offset + 4;
      const payload = Buffer.allocUnsafe(payloadLen);
      for (let i = 0; i < payloadLen; i++) {
        payload[i] = buf[payloadStart + i] ^ maskKey[i & 3];
      }

      const remaining = buf.length - totalFrameLen;
      client.rxBuffer = remaining > 0
        ? Buffer.from(buf.subarray(totalFrameLen))
        : Buffer.alloc(0);

      if (isControl) {
        if (opcode === OP_CLOSE) {
          if (payloadLen === 1) {
            initiateClose(client, 1002, 'invalid_close_payload');
            return;
          }
          let replyCode = 1000;
          if (payloadLen >= 2) {
            const receivedCode = payload.readUInt16BE(0);
            replyCode = isValidClientCloseCode(receivedCode) ? receivedCode : 1002;
          }
          initiateClose(client, replyCode);
          return;
        }
        if (opcode === OP_PING) {
          sendFrame(client, encodeWebSocketFrame(OP_PONG, payload));
          continue;
        }
        if (opcode === OP_PONG) {
          client.isAlive = true;
          continue;
        }
        initiateClose(client, 1002, 'unknown_control_opcode');
        return;
      }

      if (opcode === OP_TEXT) {
        if (client.fragActive) {
          initiateClose(client, 1002, 'expected_continuation');
          return;
        }
        if (fin) {
          enqueueTextMessage(client, payload);
        } else {
          client.fragActive = true;
          client.fragChunks = [payload];
          client.fragBytes = payload.length;
        }
        continue;
      }

      if (opcode === OP_CONT) {
        if (!client.fragActive) {
          initiateClose(client, 1002, 'unexpected_continuation');
          return;
        }
        client.fragBytes += payload.length;
        if (client.fragBytes > effectiveMaxPayload) {
          client.fragActive = false;
          client.fragChunks = [];
          client.fragBytes = 0;
          initiateClose(client, 1009, 'payload_too_large');
          return;
        }
        client.fragChunks.push(payload);
        if (fin) {
          const fullPayload = Buffer.concat(client.fragChunks, client.fragBytes);
          client.fragActive = false;
          client.fragChunks = [];
          client.fragBytes = 0;
          enqueueTextMessage(client, fullPayload);
        }
        continue;
      }

      if (opcode === OP_BINARY) {
        initiateClose(client, 1003, 'binary_not_supported');
        return;
      }

      initiateClose(client, 1002, 'unsupported_opcode');
      return;
    }
  }

  function onUpgrade(req, socket, head) {
    socket.on('error', () => { /* avoid unhandled socket reset errors */ });

    if (closed) {
      writeHttpError(socket, 503, 'Service Unavailable', 'Server closing');
      return;
    }

    let url;
    try {
      url = new URL(req.url || '/', 'http://localhost');
    } catch {
      writeHttpError(socket, 400, 'Bad Request', 'Invalid URL');
      return;
    }

    if (url.pathname !== normalizedPath) {
      return;
    }

    if (req.method !== 'GET') {
      writeHttpError(socket, 405, 'Method Not Allowed', 'GET required', { Allow: 'GET' });
      return;
    }

    const upgradeHdr = String(req.headers.upgrade || '').trim().toLowerCase();
    if (upgradeHdr !== 'websocket' || !hasConnectionUpgrade(req.headers.connection)) {
      writeHttpError(socket, 400, 'Bad Request', 'Invalid WebSocket upgrade headers');
      return;
    }

    const wsVersion = String(req.headers['sec-websocket-version'] || '').trim();
    if (wsVersion !== '13') {
      writeHttpError(socket, 426, 'Upgrade Required', 'WebSocket version 13 required', { 'Sec-WebSocket-Version': '13' });
      return;
    }

    const wsKey = String(req.headers['sec-websocket-key'] || '').trim();
    if (!WS_KEY_RE.test(wsKey) || Buffer.from(wsKey, 'base64').length !== 16) {
      writeHttpError(socket, 400, 'Bad Request', 'Invalid Sec-WebSocket-Key');
      return;
    }

    const devRoutesEnabled = process.env.PD_ENABLE_DEV_ROUTES === '1';
    let auth = null;
    if (accountStore) {
      const { provided, token } = extractAuthToken(req, url);
      if (provided) {
        auth = token ? accountStore.authenticate(token) : null;
        if (!auth) {
          writeHttpError(socket, 401, 'Unauthorized', 'Invalid authentication token');
          return;
        }
      } else if (!devRoutesEnabled) {
        writeHttpError(socket, 401, 'Unauthorized', 'Authentication required');
        return;
      }
    }

    const connKey = auth?.account?.id
      ? `acct:${auth.account.id}`
      : `ip:${getClientIp(req, trustProxy)}`;
    let keySet = connectionsByKey.get(connKey);
    if (keySet && keySet.size >= effectiveMaxConnPerKey) {
      writeHttpError(socket, 429, 'Too Many Requests', 'Too many WebSocket connections', { 'Retry-After': '10' });
      return;
    }

    const acceptKey = computeWebSocketAcceptKey(wsKey);
    try {
      socket.write([
        'HTTP/1.1 101 Switching Protocols',
        'Upgrade: websocket',
        'Connection: Upgrade',
        `Sec-WebSocket-Accept: ${acceptKey}`,
        '',
        '',
      ].join('\r\n'));
      socket.setNoDelay(true);
    } catch {
      try { socket.destroy(); } catch { /* ignore */ }
      return;
    }

    const client = {
      socket,
      auth,
      connKey,
      isAlive: true,
      closed: false,
      closing: false,
      destroyTimer: null,
      rxBuffer: Buffer.alloc(0),
      fragActive: false,
      fragChunks: [],
      fragBytes: 0,
      rooms: new Map(), // matchId -> { playerId }
      msgChain: Promise.resolve(),
    };

    allClients.add(client);
    if (!keySet) {
      keySet = new Set();
      connectionsByKey.set(connKey, keySet);
    }
    keySet.add(client);
    ensureHeartbeat();

    socket.on('data', (chunk) => processIncomingBytes(client, chunk));
    socket.on('end', () => {
      cleanupClient(client);
      if (!socket.destroyed && socket.writable) {
        try { socket.end(); } catch { /* ignore */ }
      }
      scheduleSocketDestroy(client);
    });
    socket.on('close', () => {
      if (client.destroyTimer !== null) {
        clearTimeout(client.destroyTimer);
        pendingTimers.delete(client.destroyTimer);
        client.destroyTimer = null;
      }
      cleanupClient(client);
    });
    socket.on('error', () => cleanupClient(client));

    if (head && head.length > 0) {
      processIncomingBytes(client, head);
    }
  }

  function close() {
    if (closed) return;
    closed = true;

    if (heartbeatTimer !== null) {
      clearInterval(heartbeatTimer);
      heartbeatTimer = null;
    }

    if (httpServer && typeof httpServer.off === 'function') {
      httpServer.off('upgrade', onUpgrade);
      httpServer.off('close', close);
    }

    for (const client of Array.from(allClients)) {
      initiateClose(client, 1001, 'server_closing', true);
    }
  }

  httpServer.on('upgrade', onUpgrade);
  httpServer.on('close', close);

  return {
    path: normalizedPath,
    broadcastMatchUpdate,
    getConnectionCount: () => allClients.size,
    getRoomConnectionCount: (matchId) => rooms.get(matchId)?.size || 0,
    close,
  };
}
