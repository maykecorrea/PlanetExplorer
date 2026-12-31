import test from 'node:test';
import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import net from 'node:net';
import { computeEloUpdate, createMatchApp, createPvPServerState } from '../server.mjs';
import {
  PVP_WS_DEFAULT_PATH,
  PVP_WS_MAX_CONNECTIONS_PER_KEY,
  PVP_WS_MAX_PAYLOAD_BYTES,
  computeWebSocketAcceptKey,
  encodeWebSocketFrame,
} from '../pvp_websocket.mjs';
import {
  createAccountHttpHandler,
  createAccountStore,
  openAccountDatabase,
} from '../account_store.mjs';

const OP_CONT = 0x0;
const OP_TEXT = 0x1;
const OP_BINARY = 0x2;
const OP_CLOSE = 0x8;
const OP_PING = 0x9;
const OP_PONG = 0xa;

function buildClientFrame({ opcode, payload = Buffer.alloc(0), fin = true, rsv = 0, masked = true, maskKey = null }) {
  const payloadBuf = Buffer.isBuffer(payload) ? payload : Buffer.from(String(payload), 'utf8');
  const len = payloadBuf.length;
  const b0 = (fin ? 0x80 : 0x00) | (rsv & 0x70) | (opcode & 0x0f);
  const maskBit = masked ? 0x80 : 0x00;

  let header;
  if (len <= 125) {
    header = Buffer.allocUnsafe(2);
    header[0] = b0;
    header[1] = maskBit | len;
  } else if (len <= 65535) {
    header = Buffer.allocUnsafe(4);
    header[0] = b0;
    header[1] = maskBit | 126;
    header.writeUInt16BE(len, 2);
  } else {
    header = Buffer.allocUnsafe(10);
    header[0] = b0;
    header[1] = maskBit | 127;
    header.writeBigUInt64BE(BigInt(len), 2);
  }

  if (!masked) {
    return Buffer.concat([header, payloadBuf]);
  }

  const key = maskKey ? Buffer.from(maskKey) : crypto.randomBytes(4);
  const maskedPayload = Buffer.allocUnsafe(len);
  for (let i = 0; i < len; i++) {
    maskedPayload[i] = payloadBuf[i] ^ key[i & 3];
  }
  return Buffer.concat([header, key, maskedPayload]);
}

class RawWsClient {
  constructor(socket, initialBytes = Buffer.alloc(0)) {
    this.socket = socket;
    this.rxBuffer = initialBytes.length > 0 ? Buffer.from(initialBytes) : Buffer.alloc(0);
    this.frames = [];
    this.waiters = [];
    this.socketClosed = false;
    this.closeWaiters = [];

    this.socket.on('data', (chunk) => {
      this.rxBuffer = this.rxBuffer.length === 0
        ? Buffer.from(chunk)
        : Buffer.concat([this.rxBuffer, chunk]);
      this.#drain();
    });
    this.socket.on('close', () => {
      this.socketClosed = true;
      for (const w of this.waiters.splice(0)) {
        clearTimeout(w.timer);
        w.reject(new Error(`Socket closed before matching frame arrived (buffered=${this.frames.length})`));
      }
      for (const fn of this.closeWaiters.splice(0)) {
        fn();
      }
    });
    this.socket.on('error', () => {
      // Negative protocol tests may provoke TCP resets; handled by close waiters.
    });

    if (this.rxBuffer.length > 0) {
      this.#drain();
    }
  }

  #drain() {
    while (this.rxBuffer.length >= 2) {
      const b0 = this.rxBuffer[0];
      const b1 = this.rxBuffer[1];
      const fin = (b0 & 0x80) !== 0;
      const opcode = b0 & 0x0f;
      const masked = (b1 & 0x80) !== 0;
      const lenCode = b1 & 0x7f;

      let offset = 2;
      let payloadLen = lenCode;
      if (lenCode === 126) {
        if (this.rxBuffer.length < 4) return;
        payloadLen = this.rxBuffer.readUInt16BE(2);
        offset = 4;
      } else if (lenCode === 127) {
        if (this.rxBuffer.length < 10) return;
        payloadLen = Number(this.rxBuffer.readBigUInt64BE(2));
        offset = 10;
      }

      const maskLen = masked ? 4 : 0;
      const total = offset + maskLen + payloadLen;
      if (this.rxBuffer.length < total) return;

      let payload = Buffer.from(this.rxBuffer.subarray(offset + maskLen, total));
      if (masked) {
        const key = this.rxBuffer.subarray(offset, offset + 4);
        for (let i = 0; i < payloadLen; i++) {
          payload[i] ^= key[i & 3];
        }
      }

      this.rxBuffer = total < this.rxBuffer.length
        ? Buffer.from(this.rxBuffer.subarray(total))
        : Buffer.alloc(0);

      const frame = { fin, opcode, masked, payload };
      if (opcode === OP_TEXT) {
        frame.text = payload.toString('utf8');
        try {
          frame.json = JSON.parse(frame.text);
        } catch {
          frame.json = null;
        }
      } else if (opcode === OP_CLOSE) {
        frame.closeCode = payload.length >= 2 ? payload.readUInt16BE(0) : 1005;
        frame.closeReason = payload.length > 2 ? payload.subarray(2).toString('utf8') : '';
      }

      this.#pushFrame(frame);
    }
  }

  #pushFrame(frame) {
    for (let i = 0; i < this.waiters.length; i++) {
      const w = this.waiters[i];
      if (w.predicate(frame)) {
        this.waiters.splice(i, 1);
        clearTimeout(w.timer);
        w.resolve(frame);
        return;
      }
    }
    this.frames.push(frame);
  }

  waitForFrame(predicate, timeoutMs = 2000, label = 'frame') {
    for (let i = 0; i < this.frames.length; i++) {
      if (predicate(this.frames[i])) {
        const [matched] = this.frames.splice(i, 1);
        return Promise.resolve(matched);
      }
    }
    if (this.socketClosed) {
      return Promise.reject(new Error(`Socket already closed while waiting for ${label}`));
    }
    return new Promise((resolve, reject) => {
      const waiter = { predicate, resolve, reject, timer: null };
      waiter.timer = setTimeout(() => {
        const idx = this.waiters.indexOf(waiter);
        if (idx >= 0) this.waiters.splice(idx, 1);
        reject(new Error(`Timed out after ${timeoutMs}ms waiting for ${label}`));
      }, timeoutMs);
      this.waiters.push(waiter);
    });
  }

  async waitForJson(predicate, timeoutMs = 2000, label = 'json message') {
    const frame = await this.waitForFrame(
      (f) => f.opcode === OP_TEXT && f.json !== null && predicate(f.json),
      timeoutMs,
      label,
    );
    return frame.json;
  }

  waitForCloseFrame(timeoutMs = 2000) {
    return this.waitForFrame((f) => f.opcode === OP_CLOSE, timeoutMs, 'close frame');
  }

  waitForSocketClose(timeoutMs = 2000) {
    if (this.socketClosed) return Promise.resolve();
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        const idx = this.closeWaiters.indexOf(onClose);
        if (idx >= 0) this.closeWaiters.splice(idx, 1);
        reject(new Error(`Timed out after ${timeoutMs}ms waiting for socket close`));
      }, timeoutMs);
      const onClose = () => {
        clearTimeout(timer);
        resolve();
      };
      this.closeWaiters.push(onClose);
    });
  }

  sendFrame(opts) {
    this.socket.write(buildClientFrame(opts));
  }

  sendJson(obj) {
    this.sendFrame({ opcode: OP_TEXT, payload: JSON.stringify(obj), masked: true, fin: true });
  }

  sendClose(code = 1000, reason = '') {
    const reasonBuf = reason ? Buffer.from(reason, 'utf8') : Buffer.alloc(0);
    const body = Buffer.allocUnsafe(2 + reasonBuf.length);
    body.writeUInt16BE(code, 0);
    if (reasonBuf.length > 0) reasonBuf.copy(body, 2);
    this.sendFrame({ opcode: OP_CLOSE, payload: body, masked: true, fin: true });
  }

  destroy() {
    if (!this.socket.destroyed) {
      this.socket.destroy();
    }
  }
}

function wsHandshake({
  port,
  path = PVP_WS_DEFAULT_PATH,
  query = '',
  method = 'GET',
  headers = {},
  includeDefaultKey = true,
  includeDefaultUpgrade = true,
  includeDefaultVersion = true,
  timeoutMs = 2000,
}) {
  return new Promise((resolve, reject) => {
    const socket = net.createConnection({ host: '127.0.0.1', port });
    socket.setNoDelay(true);

    const key = headers['Sec-WebSocket-Key'] ?? headers['sec-websocket-key'] ?? crypto.randomBytes(16).toString('base64');
    const hdrMap = new Map();
    hdrMap.set('Host', `127.0.0.1:${port}`);
    if (includeDefaultUpgrade) {
      hdrMap.set('Upgrade', 'websocket');
      hdrMap.set('Connection', 'Upgrade');
    }
    if (includeDefaultVersion) {
      hdrMap.set('Sec-WebSocket-Version', '13');
    }
    if (includeDefaultKey) {
      hdrMap.set('Sec-WebSocket-Key', key);
    }
    for (const [k, v] of Object.entries(headers)) {
      if (v === undefined || v === null) {
        hdrMap.delete(k);
      } else {
        hdrMap.set(k, String(v));
      }
    }

    const requestTarget = query ? `${path}?${query}` : path;
    const lines = [`${method} ${requestTarget} HTTP/1.1`];
    for (const [k, v] of hdrMap.entries()) {
      lines.push(`${k}: ${v}`);
    }
    lines.push('', '');

    let raw = Buffer.alloc(0);
    let settled = false;

    const timer = setTimeout(() => {
      if (settled) return;
      settled = true;
      socket.destroy();
      reject(new Error(`Handshake timed out after ${timeoutMs}ms for ${requestTarget}`));
    }, timeoutMs);

    const onError = (err) => {
      if (settled) return;
      settled = true;
      clearTimeout(timer);
      reject(err);
    };

    const onData = (chunk) => {
      raw = raw.length === 0 ? Buffer.from(chunk) : Buffer.concat([raw, chunk]);
      const sepIdx = raw.indexOf('\r\n\r\n');
      if (sepIdx === -1) return;

      settled = true;
      clearTimeout(timer);
      socket.off('data', onData);
      socket.off('error', onError);

      const headerBlock = raw.subarray(0, sepIdx).toString('ascii');
      const trailing = raw.subarray(sepIdx + 4);
      const headerLines = headerBlock.split('\r\n');
      const statusMatch = /^HTTP\/1\.\d\s+(\d{3})\s*(.*)$/.exec(headerLines[0] || '');
      const statusCode = statusMatch ? Number(statusMatch[1]) : 0;
      const reason = statusMatch ? statusMatch[2] : '';
      const respHeaders = {};
      for (let i = 1; i < headerLines.length; i++) {
        const colon = headerLines[i].indexOf(':');
        if (colon <= 0) continue;
        const hk = headerLines[i].slice(0, colon).trim().toLowerCase();
        const hv = headerLines[i].slice(colon + 1).trim();
        respHeaders[hk] = hv;
      }

      if (statusCode === 101) {
        resolve({
          statusCode,
          reason,
          headers: respHeaders,
          requestKey: hdrMap.get('Sec-WebSocket-Key') || '',
          client: new RawWsClient(socket, trailing),
        });
        return;
      }

      const bodyChunks = trailing.length > 0 ? [Buffer.from(trailing)] : [];
      const contentLen = Number.parseInt(respHeaders['content-length'] || '', 10);
      const finishError = () => {
        socket.destroy();
        resolve({
          statusCode,
          reason,
          headers: respHeaders,
          requestKey: hdrMap.get('Sec-WebSocket-Key') || '',
          bodyText: Buffer.concat(bodyChunks).toString('utf8'),
          client: null,
        });
      };

      const totalReceived = bodyChunks.reduce((sum, b) => sum + b.length, 0);
      if (Number.isFinite(contentLen) && totalReceived >= contentLen) {
        finishError();
        return;
      }
      const errTimer = setTimeout(finishError, 200);
      socket.on('data', (more) => {
        bodyChunks.push(Buffer.from(more));
        const sum = bodyChunks.reduce((acc, b) => acc + b.length, 0);
        if (Number.isFinite(contentLen) && sum >= contentLen) {
          clearTimeout(errTimer);
          finishError();
        }
      });
      socket.once('end', () => {
        clearTimeout(errTimer);
        finishError();
      });
      socket.once('close', () => {
        clearTimeout(errTimer);
        finishError();
      });
    };

    socket.on('error', onError);
    socket.on('data', onData);
    socket.once('connect', () => {
      socket.write(lines.join('\r\n'));
    });
  });
}

async function waitUntil(predicate, timeoutMs = 1500, label = 'condition') {
  const start = Date.now();
  while (Date.now() - start < timeoutMs) {
    if (predicate()) return;
    await new Promise((r) => setTimeout(r, 15));
  }
  throw new Error(`Timed out after ${timeoutMs}ms waiting for ${label}`);
}

async function startTestServer(extraOptions = {}) {
  const db = openAccountDatabase(':memory:');
  const accountStore = createAccountStore(db);
  const state = createPvPServerState();
  const app = createMatchApp(state, async () => {}, {
    accountHandler: createAccountHttpHandler(accountStore),
    accountStore,
    ...extraOptions,
  });
  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const { port } = app.address();
  const baseUrl = `http://127.0.0.1:${port}`;

  async function api(method, reqPath, body, token = null) {
    const headers = { 'Content-Type': 'application/json' };
    if (token) headers.Authorization = `Bearer ${token}`;
    const res = await fetch(`${baseUrl}${reqPath}`, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    return { status: res.status, body: await res.json() };
  }

  async function registerAccount(slug) {
    const res = await api('POST', '/api/account/register', {
      email: `${slug}@planet.test`,
      username: slug,
      password: 'Password123!',
    });
    assert.equal(res.status, 201, `Failed to register ${slug}: ${JSON.stringify(res.body)}`);
    const id = res.body.account.accountId;
    assert.ok(typeof id === 'string' && id.length > 0, `Missing accountId in ${JSON.stringify(res.body)}`);
    return { id, username: res.body.account.username, token: res.body.token };
  }

  async function closeServer() {
    app.pvpWs.close();
    await new Promise((resolve) => app.close(() => resolve()));
    if (typeof db.close === 'function') db.close();
  }

  return { app, port, baseUrl, state, db, accountStore, api, registerAccount, closeServer };
}

test('pvp_websocket exports match RFC 6455 constants, accept key vector, and frame lengths', () => {
  assert.equal(PVP_WS_DEFAULT_PATH, '/ws/pvp');
  assert.equal(PVP_WS_MAX_PAYLOAD_BYTES, 16384);
  assert.equal(PVP_WS_MAX_CONNECTIONS_PER_KEY, 4);

  // RFC 6455 Section 1.3 canonical test vector
  assert.equal(
    computeWebSocketAcceptKey('dGhlIHNhbXBsZSBub25jZQ=='),
    's3pPLMBiTxaQ9kYGzzhZRbK+xOo=',
  );

  const shortFrame = encodeWebSocketFrame(OP_TEXT, 'hello');
  assert.equal(shortFrame[0], 0x81);
  assert.equal(shortFrame[1], 5);
  assert.equal(shortFrame.subarray(2).toString('utf8'), 'hello');

  const medPayload = Buffer.alloc(300, 0x41);
  const medFrame = encodeWebSocketFrame(OP_TEXT, medPayload);
  assert.equal(medFrame[0], 0x81);
  assert.equal(medFrame[1], 126);
  assert.equal(medFrame.readUInt16BE(2), 300);
  assert.equal(medFrame.length, 4 + 300);

  const bigPayload = Buffer.alloc(65536, 0x42);
  const bigFrame = encodeWebSocketFrame(OP_TEXT, bigPayload);
  assert.equal(bigFrame[0], 0x81);
  assert.equal(bigFrame[1], 127);
  assert.equal(bigFrame.readBigUInt64BE(2), 65536n);
  assert.equal(bigFrame.length, 10 + 65536);
});

test('handshake validation enforces 401 auth, 426 version, 400 key/headers, and 101 Sec-WebSocket-Accept', async () => {
  const prevDev = process.env.PD_ENABLE_DEV_ROUTES;
  delete process.env.PD_ENABLE_DEV_ROUTES;

  const srv = await startTestServer();
  const sockets = [];
  try {
    const p1 = await srv.registerAccount('ws_auth_p1');

    // 401 when unauthenticated
    const unauth = await wsHandshake({ port: srv.port });
    assert.equal(unauth.statusCode, 401);

    // 401 when invalid Bearer token
    const badBearer = await wsHandshake({
      port: srv.port,
      headers: { Authorization: 'Bearer invalid_token_1234567890' },
    });
    assert.equal(badBearer.statusCode, 401);

    // 401 when invalid query token
    const badQuery = await wsHandshake({
      port: srv.port,
      query: 'token=not_a_real_session_token_999',
    });
    assert.equal(badQuery.statusCode, 401);

    // 426 when wrong Sec-WebSocket-Version
    const badVer = await wsHandshake({
      port: srv.port,
      headers: {
        Authorization: `Bearer ${p1.token}`,
        'Sec-WebSocket-Version': '12',
      },
    });
    assert.equal(badVer.statusCode, 426);
    assert.equal(badVer.headers['sec-websocket-version'], '13');

    // 400 when bad Sec-WebSocket-Key
    const badKey = await wsHandshake({
      port: srv.port,
      headers: {
        Authorization: `Bearer ${p1.token}`,
        'Sec-WebSocket-Key': 'too-short',
      },
    });
    assert.equal(badKey.statusCode, 400);

    // 400 when invalid Upgrade header (still triggers HTTP upgrade event)
    const badUpgrade = await wsHandshake({
      port: srv.port,
      headers: {
        Authorization: `Bearer ${p1.token}`,
        Upgrade: 'notwebsocket',
        Connection: 'Upgrade',
      },
    });
    assert.equal(badUpgrade.statusCode, 400);

    // 405 when non-GET method
    const badMethod = await wsHandshake({
      port: srv.port,
      method: 'POST',
      headers: { Authorization: `Bearer ${p1.token}` },
    });
    assert.equal(badMethod.statusCode, 405);

    // 101 valid via Bearer header
    const okBearer = await wsHandshake({
      port: srv.port,
      headers: { Authorization: `Bearer ${p1.token}` },
    });
    assert.equal(okBearer.statusCode, 101);
    assert.equal(okBearer.headers.upgrade.toLowerCase(), 'websocket');
    assert.equal(okBearer.headers.connection.toLowerCase(), 'upgrade');
    assert.equal(
      okBearer.headers['sec-websocket-accept'],
      computeWebSocketAcceptKey(okBearer.requestKey),
    );
    sockets.push(okBearer.client);

    // 101 valid via ?token= query parameter
    const okQuery = await wsHandshake({
      port: srv.port,
      query: `token=${encodeURIComponent(p1.token)}`,
    });
    assert.equal(okQuery.statusCode, 101);
    assert.equal(
      okQuery.headers['sec-websocket-accept'],
      computeWebSocketAcceptKey(okQuery.requestKey),
    );
    sockets.push(okQuery.client);

    // Dev mode permits anonymous only when no token is provided; bad token still gets 401
    process.env.PD_ENABLE_DEV_ROUTES = '1';
    const devAnon = await wsHandshake({ port: srv.port });
    assert.equal(devAnon.statusCode, 101);
    sockets.push(devAnon.client);

    const devBadToken = await wsHandshake({
      port: srv.port,
      headers: { Authorization: 'Bearer bogus_token_0123456789abcdef' },
    });
    assert.equal(devBadToken.statusCode, 401);
  } finally {
    for (const c of sockets) c.destroy();
    if (prevDev === undefined) delete process.env.PD_ENABLE_DEV_ROUTES;
    else process.env.PD_ENABLE_DEV_ROUTES = prevDev;
    await srv.closeServer();
  }
});

test('two authenticated accounts play a full real-time match over /ws/pvp using payload and Unity payloadJson', async () => {
  const prevDev = process.env.PD_ENABLE_DEV_ROUTES;
  delete process.env.PD_ENABLE_DEV_ROUTES;

  const srv = await startTestServer();
  let c1 = null;
  let c2 = null;
  try {
    const p1 = await srv.registerAccount('ws_match_p1');
    const p2 = await srv.registerAccount('ws_match_p2');

    const q1 = await srv.api('POST', '/api/pvp/matchmake', { playerId: p1.id, displayName: 'Kael', squadJson: '[]' }, p1.token);
    assert.equal(q1.status, 200);
    assert.equal(q1.body.status, 'queued');

    const q2 = await srv.api('POST', '/api/pvp/matchmake', { playerId: p2.id, displayName: 'Vega', squadJson: '[]' }, p2.token);
    assert.equal(q2.status, 200);
    assert.equal(q2.body.status, 'matched');
    const matchId = q2.body.match.matchId;

    const hs1 = await wsHandshake({ port: srv.port, headers: { Authorization: `Bearer ${p1.token}` } });
    const hs2 = await wsHandshake({ port: srv.port, query: `token=${encodeURIComponent(p2.token)}` });
    assert.equal(hs1.statusCode, 101);
    assert.equal(hs2.statusCode, 101);
    c1 = hs1.client;
    c2 = hs2.client;

    c1.sendJson({ type: 'subscribe', matchId, playerId: p1.id, sinceSeq: 0 });
    const s1 = await c1.waitForJson((m) => m.type === 'match_state');
    assert.equal(s1.matchId, matchId);
    assert.equal(s1.seq, 0);
    assert.deepEqual(s1.eventsSince, []);

    c2.sendJson({ type: 'subscribe', matchId, playerId: p2.id, sinceSeq: 0 });
    const [s2, p2Online] = await Promise.all([
      c2.waitForJson((m) => m.type === 'match_state'),
      c1.waitForJson((m) => m.type === 'presence' && m.playerId === p2.id),
    ]);
    assert.equal(s2.matchId, matchId);
    assert.equal(s2.seq, 0);
    assert.equal(p2Online.online, true);
    assert.equal(p2Online.connections, 2);
    assert.equal(srv.app.pvpWs.getConnectionCount(), 2);
    assert.equal(srv.app.pvpWs.getRoomConnectionCount(matchId), 2);

    // Action 1: standard object payload
    c1.sendJson({
      type: 'action',
      matchId,
      playerId: p1.id,
      action: 'move',
      seq: 1,
      payload: { unitId: 'hero_captain', targetX: 2, targetZ: 4 },
    });
    const [a1OnP1, a1OnP2] = await Promise.all([
      c1.waitForJson((m) => m.type === 'action_applied' && m.seq === 1),
      c2.waitForJson((m) => m.type === 'action_applied' && m.seq === 1),
    ]);
    assert.equal(a1OnP1.event.playerId, p1.id);
    assert.equal(a1OnP1.event.actionType, 'move');
    assert.equal(a1OnP2.event.unitId, 'hero_captain');
    assert.equal(a1OnP2.event.targetX, 2);
    assert.equal(a1OnP2.event.targetZ, 4);

    // Action 2: Unity payloadJson string with PascalCase fields
    c2.sendJson({
      type: 'action',
      matchId,
      playerId: p2.id,
      action: 'skill',
      seq: 2,
      payloadJson: JSON.stringify({
        UnitId: 'hero_aria',
        SkillId: 'solar_pulse',
        TargetX: 5,
        TargetZ: -1,
      }),
    });
    const [a2OnP1, a2OnP2] = await Promise.all([
      c1.waitForJson((m) => m.type === 'action_applied' && m.seq === 2),
      c2.waitForJson((m) => m.type === 'action_applied' && m.seq === 2),
    ]);
    assert.equal(a2OnP1.event.playerId, p2.id);
    assert.equal(a2OnP1.event.actionType, 'skill');
    assert.equal(a2OnP1.event.unitId, 'hero_aria');
    assert.equal(a2OnP1.event.skillId, 'solar_pulse');
    assert.equal(a2OnP1.event.targetX, 5);
    assert.equal(a2OnP1.event.targetZ, -1);
    assert.equal(a2OnP2.match.actions.length, 2);

    // Action 3: finish -> match_finished with exact ELO delta
    const expectedElo = computeEloUpdate(1000, 1000, 1);
    c1.sendJson({
      type: 'action',
      matchId,
      playerId: p1.id,
      action: 'finish',
      seq: 3,
      payload: { declaredWinnerId: p1.id },
    });
    const [a3OnP1, finOnP1, a3OnP2, finOnP2] = await Promise.all([
      c1.waitForJson((m) => m.type === 'action_applied' && m.seq === 3),
      c1.waitForJson((m) => m.type === 'match_finished'),
      c2.waitForJson((m) => m.type === 'action_applied' && m.seq === 3),
      c2.waitForJson((m) => m.type === 'match_finished'),
    ]);
    assert.equal(a3OnP1.match.status, 'finished');
    assert.equal(a3OnP2.match.status, 'finished');
    assert.equal(finOnP1.winnerId, p1.id);
    assert.equal(finOnP2.winnerId, p1.id);
    assert.deepEqual(finOnP1.eloDelta, {
      player1Id: p1.id,
      player1Delta: expectedElo.newRatingA - 1000,
      player1Elo: expectedElo.newRatingA,
      player2Id: p2.id,
      player2Delta: expectedElo.newRatingB - 1000,
      player2Elo: expectedElo.newRatingB,
      winnerDelta: expectedElo.newRatingA - 1000,
      loserDelta: expectedElo.newRatingB - 1000,
    });
    assert.deepEqual(finOnP2.eloDelta, finOnP1.eloDelta);

    // Unsubscribe notifies remaining peer with offline presence
    c1.sendJson({ type: 'unsubscribe', matchId });
    const p1Offline = await c2.waitForJson((m) => m.type === 'presence' && m.playerId === p1.id);
    assert.equal(p1Offline.online, false);
    assert.equal(p1Offline.connections, 1);

    // Leaderboard reflects updated ratings
    const lb = await srv.api('GET', '/api/pvp/leaderboard');
    assert.equal(lb.status, 200);
    assert.equal(lb.body.leaderboard[0].playerId, p1.id);
    assert.equal(lb.body.leaderboard[0].elo, 1016);
    assert.equal(lb.body.leaderboard[0].wins, 1);
  } finally {
    if (c1) c1.destroy();
    if (c2) c2.destroy();
    if (prevDev === undefined) delete process.env.PD_ENABLE_DEV_ROUTES;
    else process.env.PD_ENABLE_DEV_ROUTES = prevDev;
    await srv.closeServer();
  }
});

test('hybrid HTTP POST /api/pvp/match/:matchId/action broadcasts to subscribed WS peer', async () => {
  const prevDev = process.env.PD_ENABLE_DEV_ROUTES;
  delete process.env.PD_ENABLE_DEV_ROUTES;

  const srv = await startTestServer();
  let c2 = null;
  try {
    const p1 = await srv.registerAccount('ws_hybrid_p1');
    const p2 = await srv.registerAccount('ws_hybrid_p2');

    await srv.api('POST', '/api/pvp/matchmake', { playerId: p1.id, displayName: 'P1', squadJson: '[]' }, p1.token);
    const matched = await srv.api('POST', '/api/pvp/matchmake', { playerId: p2.id, displayName: 'P2', squadJson: '[]' }, p2.token);
    const matchId = matched.body.match.matchId;

    const hs2 = await wsHandshake({ port: srv.port, headers: { Authorization: `Bearer ${p2.token}` } });
    assert.equal(hs2.statusCode, 101);
    c2 = hs2.client;
    c2.sendJson({ type: 'subscribe', matchId, playerId: p2.id, sinceSeq: 0 });
    await c2.waitForJson((m) => m.type === 'match_state');

    const httpAct = await srv.api(
      'POST',
      `/api/pvp/match/${matchId}/action`,
      { playerId: p1.id, actionType: 'move', unitId: 'knight_01', targetX: 7, targetZ: 3 },
      p1.token,
    );
    assert.equal(httpAct.status, 200);
    assert.deepEqual(httpAct.body, { ok: true, seq: 1, matchStatus: 'active', winnerId: null });

    const pushed = await c2.waitForJson((m) => m.type === 'action_applied' && m.seq === 1);
    assert.equal(pushed.matchId, matchId);
    assert.equal(pushed.event.playerId, p1.id);
    assert.equal(pushed.event.unitId, 'knight_01');
    assert.equal(pushed.event.targetX, 7);
    assert.equal(pushed.event.targetZ, 3);

    const httpFin = await srv.api(
      'POST',
      `/api/pvp/match/${matchId}/action`,
      { playerId: p1.id, actionType: 'finish', declaredWinnerId: p2.id },
      p1.token,
    );
    assert.equal(httpFin.status, 200);
    assert.equal(httpFin.body.matchStatus, 'finished');
    assert.equal(httpFin.body.winnerId, p2.id);

    const finMsg = await c2.waitForJson((m) => m.type === 'match_finished');
    assert.equal(finMsg.winnerId, p2.id);
    assert.equal(finMsg.eloDelta.player1Delta, -16);
    assert.equal(finMsg.eloDelta.player2Delta, 16);
    assert.equal(finMsg.eloDelta.winnerDelta, 16);
    assert.equal(finMsg.eloDelta.loserDelta, -16);
  } finally {
    if (c2) c2.destroy();
    if (prevDev === undefined) delete process.env.PD_ENABLE_DEV_ROUTES;
    else process.env.PD_ENABLE_DEV_ROUTES = prevDev;
    await srv.closeServer();
  }
});

test('reconnect catch-up with sinceSeq delivers only missed events in order', async () => {
  const prevDev = process.env.PD_ENABLE_DEV_ROUTES;
  delete process.env.PD_ENABLE_DEV_ROUTES;

  const srv = await startTestServer();
  let c2 = null;
  let c2Reconnect = null;
  try {
    const p1 = await srv.registerAccount('ws_rec_p1');
    const p2 = await srv.registerAccount('ws_rec_p2');

    await srv.api('POST', '/api/pvp/matchmake', { playerId: p1.id, displayName: 'P1', squadJson: '[]' }, p1.token);
    const matched = await srv.api('POST', '/api/pvp/matchmake', { playerId: p2.id, displayName: 'P2', squadJson: '[]' }, p2.token);
    const matchId = matched.body.match.matchId;

    const hs2 = await wsHandshake({ port: srv.port, headers: { Authorization: `Bearer ${p2.token}` } });
    c2 = hs2.client;
    c2.sendJson({ type: 'subscribe', matchId, playerId: p2.id, sinceSeq: 0 });
    await c2.waitForJson((m) => m.type === 'match_state');

    for (let i = 1; i <= 3; i++) {
      await srv.api('POST', `/api/pvp/match/${matchId}/action`, {
        playerId: p1.id,
        actionType: 'move',
        unitId: `u_${i}`,
        targetX: i,
        targetZ: 0,
      }, p1.token);
      await c2.waitForJson((m) => m.type === 'action_applied' && m.seq === i);
    }

    // Disconnect p2 cleanly
    c2.sendClose(1000, 'reconnect_test');
    const closeAck = await c2.waitForCloseFrame();
    assert.equal(closeAck.closeCode, 1000);
    await c2.waitForSocketClose();
    await waitUntil(() => srv.app.pvpWs.getRoomConnectionCount(matchId) === 0, 1500, 'room empty');

    // Emit actions 4 and 5 while p2 is offline
    for (let i = 4; i <= 5; i++) {
      const r = await srv.api('POST', `/api/pvp/match/${matchId}/action`, {
        playerId: p1.id,
        actionType: 'wait',
        unitId: `u_${i}`,
      }, p1.token);
      assert.equal(r.body.seq, i);
    }

    // Reconnect and catch up sinceSeq=3
    const hsRec = await wsHandshake({ port: srv.port, headers: { Authorization: `Bearer ${p2.token}` } });
    assert.equal(hsRec.statusCode, 101);
    c2Reconnect = hsRec.client;
    c2Reconnect.sendJson({ type: 'subscribe', matchId, playerId: p2.id, sinceSeq: 3 });

    const caughtUp = await c2Reconnect.waitForJson((m) => m.type === 'match_state');
    assert.equal(caughtUp.seq, 5);
    assert.deepEqual(caughtUp.eventsSince.map((e) => e.seq), [4, 5]);
    assert.deepEqual(caughtUp.eventsSince.map((e) => e.unitId), ['u_4', 'u_5']);
    assert.equal(caughtUp.match.actions.length, 5);

    // Re-subscribing with sinceSeq=5 returns empty delta
    c2Reconnect.sendJson({ type: 'subscribe', matchId, playerId: p2.id, sinceSeq: 5 });
    const upToDate = await c2Reconnect.waitForJson((m) => m.type === 'match_state');
    assert.equal(upToDate.seq, 5);
    assert.deepEqual(upToDate.eventsSince, []);
  } finally {
    if (c2) c2.destroy();
    if (c2Reconnect) c2Reconnect.destroy();
    if (prevDev === undefined) delete process.env.PD_ENABLE_DEV_ROUTES;
    else process.env.PD_ENABLE_DEV_ROUTES = prevDev;
    await srv.closeServer();
  }
});

test('non-participant subscribe/action and malformed envelopes return structured error messages', async () => {
  const prevDev = process.env.PD_ENABLE_DEV_ROUTES;
  delete process.env.PD_ENABLE_DEV_ROUTES;

  const srv = await startTestServer();
  let c1 = null;
  let c3 = null;
  try {
    const p1 = await srv.registerAccount('ws_err_p1');
    const p2 = await srv.registerAccount('ws_err_p2');
    const p3 = await srv.registerAccount('ws_err_p3');

    await srv.api('POST', '/api/pvp/matchmake', { playerId: p1.id, displayName: 'P1', squadJson: '[]' }, p1.token);
    const matched = await srv.api('POST', '/api/pvp/matchmake', { playerId: p2.id, displayName: 'P2', squadJson: '[]' }, p2.token);
    const matchId = matched.body.match.matchId;

    const hs3 = await wsHandshake({ port: srv.port, headers: { Authorization: `Bearer ${p3.token}` } });
    const hs1 = await wsHandshake({ port: srv.port, headers: { Authorization: `Bearer ${p1.token}` } });
    c3 = hs3.client;
    c1 = hs1.client;

    c3.sendJson({ type: 'subscribe', matchId, playerId: p3.id, sinceSeq: 0 });
    const subErr = await c3.waitForJson((m) => m.type === 'error');
    assert.equal(subErr.code, 'not_participant');
    assert.equal(subErr.matchId, matchId);
    assert.equal(srv.app.pvpWs.getRoomConnectionCount(matchId), 0);

    c3.sendJson({ type: 'action', matchId, playerId: p3.id, action: 'wait', payload: {} });
    const actErr = await c3.waitForJson((m) => m.type === 'error');
    assert.equal(actErr.code, 'not_participant');
    assert.equal(srv.state.matches[matchId].actions.length, 0);

    c1.sendJson({ type: 'subscribe', matchId, playerId: p2.id, sinceSeq: 0 });
    const mismatchErr = await c1.waitForJson((m) => m.type === 'error');
    assert.equal(mismatchErr.code, 'account_mismatch');

    c1.sendJson({ type: 'subscribe', matchId: 'does_not_exist', playerId: p1.id, sinceSeq: 0 });
    const notFoundErr = await c1.waitForJson((m) => m.type === 'error');
    assert.equal(notFoundErr.code, 'match_not_found');

    c1.sendFrame({ opcode: OP_TEXT, payload: '{not-valid-json', masked: true, fin: true });
    const jsonErr = await c1.waitForJson((m) => m.type === 'error');
    assert.equal(jsonErr.code, 'invalid_json');

    c1.sendJson({ type: 'action', matchId, playerId: p1.id, action: 'move', payloadJson: '{bad' });
    const payloadErr = await c1.waitForJson((m) => m.type === 'error');
    assert.equal(payloadErr.code, 'invalid_payload');
  } finally {
    if (c1) c1.destroy();
    if (c3) c3.destroy();
    if (prevDev === undefined) delete process.env.PD_ENABLE_DEV_ROUTES;
    else process.env.PD_ENABLE_DEV_ROUTES = prevDev;
    await srv.closeServer();
  }
});

test('RFC 6455 protocol enforcement: unmasked (1002), oversized >16KB (1009), fragmentation+interleaved ping, binary (1003), invalid UTF-8 (1007), RSV (1002)', async () => {
  const prevDev = process.env.PD_ENABLE_DEV_ROUTES;
  delete process.env.PD_ENABLE_DEV_ROUTES;

  const srv = await startTestServer();
  const opened = [];
  const connect = async (token) => {
    const hs = await wsHandshake({ port: srv.port, headers: { Authorization: `Bearer ${token}` } });
    assert.equal(hs.statusCode, 101);
    opened.push(hs.client);
    return hs.client;
  };

  try {
    const p1 = await srv.registerAccount('ws_rfc_p1');

    // 1. Unmasked client frame -> 1002
    const cUnmasked = await connect(p1.token);
    cUnmasked.sendFrame({ opcode: OP_TEXT, payload: '{"type":"ping"}', masked: false });
    assert.equal((await cUnmasked.waitForCloseFrame()).closeCode, 1002);
    await cUnmasked.waitForSocketClose();

    // 2. Oversized single frame (> 16KB) -> 1009
    const cOver = await connect(p1.token);
    cOver.sendFrame({ opcode: OP_TEXT, payload: Buffer.alloc(PVP_WS_MAX_PAYLOAD_BYTES + 1, 0x61), masked: true });
    assert.equal((await cOver.waitForCloseFrame()).closeCode, 1009);
    await cOver.waitForSocketClose();

    // 3. Oversized fragmented message (> 16KB total) -> 1009
    const cFragOver = await connect(p1.token);
    cFragOver.sendFrame({ opcode: OP_TEXT, payload: Buffer.alloc(10000, 0x61), fin: false, masked: true });
    cFragOver.sendFrame({ opcode: OP_CONT, payload: Buffer.alloc(PVP_WS_MAX_PAYLOAD_BYTES - 9999, 0x62), fin: true, masked: true });
    assert.equal((await cFragOver.waitForCloseFrame()).closeCode, 1009);
    await cFragOver.waitForSocketClose();

    // 4. Fragmented continuation + interleaved control ping -> pong, then app pong
    const cFrag = await connect(p1.token);
    const fragJson = JSON.stringify({ type: 'ping', clientTimeMs: 424242 });
    const part1 = fragJson.slice(0, 10);
    const part2 = fragJson.slice(10, 22);
    const part3 = fragJson.slice(22);
    cFrag.sendFrame({ opcode: OP_TEXT, payload: part1, fin: false, masked: true });
    cFrag.sendFrame({ opcode: OP_PING, payload: 'interleaved-ok', fin: true, masked: true });
    const ctrlPong = await cFrag.waitForFrame((f) => f.opcode === OP_PONG);
    assert.equal(ctrlPong.payload.toString('utf8'), 'interleaved-ok');
    cFrag.sendFrame({ opcode: OP_CONT, payload: part2, fin: false, masked: true });
    cFrag.sendFrame({ opcode: OP_CONT, payload: part3, fin: true, masked: true });
    const appPong = await cFrag.waitForJson((m) => m.type === 'pong');
    assert.equal(appPong.clientTimeMs, 424242);
    assert.equal(typeof appPong.serverTimeMs, 'number');
    assert.ok(appPong.serverTimeMs > 0);
    cFrag.sendClose(1000);
    await cFrag.waitForCloseFrame();
    await cFrag.waitForSocketClose();

    // 5. Binary frame -> 1003
    const cBin = await connect(p1.token);
    cBin.sendFrame({ opcode: OP_BINARY, payload: Buffer.from([1, 2, 3, 4]), masked: true });
    assert.equal((await cBin.waitForCloseFrame()).closeCode, 1003);
    await cBin.waitForSocketClose();

    // 6. Invalid UTF-8 text frame -> 1007
    const cUtf = await connect(p1.token);
    cUtf.sendFrame({ opcode: OP_TEXT, payload: Buffer.from([0xff, 0xfe, 0xfd]), masked: true });
    assert.equal((await cUtf.waitForCloseFrame()).closeCode, 1007);
    await cUtf.waitForSocketClose();

    // 7. Non-zero RSV bits -> 1002
    const cRsv = await connect(p1.token);
    cRsv.sendFrame({ opcode: OP_TEXT, payload: '{}', rsv: 0x40, masked: true });
    assert.equal((await cRsv.waitForCloseFrame()).closeCode, 1002);
    await cRsv.waitForSocketClose();
  } finally {
    for (const c of opened) c.destroy();
    if (prevDev === undefined) delete process.env.PD_ENABLE_DEV_ROUTES;
    else process.env.PD_ENABLE_DEV_ROUTES = prevDev;
    await srv.closeServer();
  }
});

test('concurrent connection cap returns 429 on 5th socket and recovers after disconnect', async () => {
  const prevDev = process.env.PD_ENABLE_DEV_ROUTES;
  delete process.env.PD_ENABLE_DEV_ROUTES;

  const srv = await startTestServer();
  const sockets = [];
  try {
    const p1 = await srv.registerAccount('ws_cap_p1');
    for (let i = 0; i < PVP_WS_MAX_CONNECTIONS_PER_KEY; i++) {
      const hs = await wsHandshake({ port: srv.port, headers: { Authorization: `Bearer ${p1.token}` } });
      assert.equal(hs.statusCode, 101, `Socket ${i + 1} should succeed`);
      sockets.push(hs.client);
    }
    assert.equal(srv.app.pvpWs.getConnectionCount(), 4);

    const fifth = await wsHandshake({ port: srv.port, headers: { Authorization: `Bearer ${p1.token}` } });
    assert.equal(fifth.statusCode, 429);
    assert.equal(fifth.headers['retry-after'], '10');

    // Close one socket and confirm a new slot opens up
    const dropped = sockets.pop();
    dropped.sendClose(1000);
    await dropped.waitForCloseFrame();
    await dropped.waitForSocketClose();
    await waitUntil(() => srv.app.pvpWs.getConnectionCount() === 3, 1500, 'slot freed');

    const replacement = await wsHandshake({ port: srv.port, headers: { Authorization: `Bearer ${p1.token}` } });
    assert.equal(replacement.statusCode, 101);
    sockets.push(replacement.client);
    assert.equal(srv.app.pvpWs.getConnectionCount(), 4);
  } finally {
    for (const c of sockets) c.destroy();
    if (prevDev === undefined) delete process.env.PD_ENABLE_DEV_ROUTES;
    else process.env.PD_ENABLE_DEV_ROUTES = prevDev;
    await srv.closeServer();
  }
});

test('heartbeat pings and clean close() teardown stop active sockets without dangling timers', async () => {
  const prevDev = process.env.PD_ENABLE_DEV_ROUTES;
  delete process.env.PD_ENABLE_DEV_ROUTES;

  const srv = await startTestServer({ pvpWsHeartbeatMs: 50 });
  let silent = null;
  let active = null;
  try {
    const p1 = await srv.registerAccount('ws_hb_p1');

    // Silent client ignores ping -> dropped by heartbeat loop
    const hsSilent = await wsHandshake({ port: srv.port, headers: { Authorization: `Bearer ${p1.token}` } });
    silent = hsSilent.client;
    const pingFrame = await silent.waitForFrame((f) => f.opcode === OP_PING, 1000, 'heartbeat ping');
    assert.equal(pingFrame.opcode, OP_PING);
    await waitUntil(() => srv.app.pvpWs.getConnectionCount() === 0, 1000, 'unresponsive client dropped');
    await silent.waitForSocketClose(1000);

    // Active client sends app-level ping -> pong, then receives 1001 on explicit server close()
    const hsActive = await wsHandshake({ port: srv.port, headers: { Authorization: `Bearer ${p1.token}` } });
    active = hsActive.client;
    active.sendJson({ type: 'ping', clientTimeMs: 987654 });
    const pong = await active.waitForJson((m) => m.type === 'pong');
    assert.equal(pong.clientTimeMs, 987654);
    assert.equal(typeof pong.serverTimeMs, 'number');

    const closeFramePromise = active.waitForCloseFrame(1000);
    const socketClosePromise = active.waitForSocketClose(1000);
    srv.app.pvpWs.close();
    // Idempotent second close
    srv.app.pvpWs.close();

    const serverCloseFrame = await closeFramePromise;
    assert.equal(serverCloseFrame.closeCode, 1001);
    await socketClosePromise;
    assert.equal(srv.app.pvpWs.getConnectionCount(), 0);
  } finally {
    if (silent) silent.destroy();
    if (active) active.destroy();
    if (prevDev === undefined) delete process.env.PD_ENABLE_DEV_ROUTES;
    else process.env.PD_ENABLE_DEV_ROUTES = prevDev;
    await srv.closeServer();
  }
});
