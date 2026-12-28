import test from 'node:test';
import assert from 'node:assert/strict';
import { computeEloUpdate, createMatchApp, createPvPServerState } from '../server.mjs';

test('cálculo ELO atualiza ratings simetricamente', () => {
  const res = computeEloUpdate(1000, 1000, 1);
  assert.equal(res.newRatingA, 1016);
  assert.equal(res.newRatingB, 984);
});

test('matchmaking PvP, ações em tempo real, ranking ELO e cloud save funcionam ponta a ponta', async () => {
  const state = createPvPServerState();
  const app = createMatchApp(state);
  await new Promise((resolve) => app.listen(0, '127.0.0.1', resolve));
  const { port } = app.address();
  const base = `http://127.0.0.1:${port}`;

  try {
    // 1. Jogador 1 entra na fila pública
    const q1 = await fetch(`${base}/api/pvp/matchmake`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'p1', displayName: 'Kael', squadJson: '[]' }),
    }).then((r) => r.json());
    assert.equal(q1.ok, true);
    assert.equal(q1.status, 'queued');

    // 2. Jogador 2 entra na fila -> pareamento automático!
    const q2 = await fetch(`${base}/api/pvp/matchmake`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'p2', displayName: 'Vega', squadJson: '[]' }),
    }).then((r) => r.json());
    assert.equal(q2.ok, true);
    assert.equal(q2.status, 'matched');
    const matchId = q2.match.matchId;

    // 3. Jogador 1 envia ação de movimento; Jogador 2 consulta via sinceSeq=0
    const act1 = await fetch(`${base}/api/pvp/match/${matchId}/action`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'p1', actionType: 'move', unitId: 'hero_captain', targetX: 2, targetZ: 4 }),
    }).then((r) => r.json());
    assert.equal(act1.ok, true);
    assert.equal(act1.seq, 1);

    const poll = await fetch(`${base}/api/pvp/match/${matchId}?sinceSeq=0`).then((r) => r.json());
    assert.equal(poll.match.actions.length, 1);
    assert.equal(poll.match.actions[0].unitId, 'hero_captain');

    // 4. Finaliza partida declarando p1 vencedor -> atualiza ELO + Leaderboard
    const fin = await fetch(`${base}/api/pvp/match/${matchId}/action`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ playerId: 'p1', actionType: 'finish', declaredWinnerId: 'p1' }),
    }).then((r) => r.json());
    assert.equal(fin.matchStatus, 'finished');
    assert.equal(fin.winnerId, 'p1');

    const lb = await fetch(`${base}/api/pvp/leaderboard`).then((r) => r.json());
    assert.equal(lb.leaderboard[0].playerId, 'p1');
    assert.equal(lb.leaderboard[0].wins, 1);
    assert.ok(lb.leaderboard[0].elo > 1000);

    // 5. Cloud Save legado protegido por auth Bearer ou PD_ENABLE_DEV_ROUTES=1
    const unauthCloud = await fetch(`${base}/api/cloud/save/p1`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ snapshot: { Gold: 999, Chapter: 3 } }),
    });
    assert.equal(unauthCloud.status, 401);

    const prevDev = process.env.PD_ENABLE_DEV_ROUTES;
    process.env.PD_ENABLE_DEV_ROUTES = '1';
    try {
      const saveRes = await fetch(`${base}/api/cloud/save/p1`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ snapshot: { Gold: 999, Chapter: 3 } }),
      }).then((r) => r.json());
      assert.equal(saveRes.ok, true);

      const loadRes = await fetch(`${base}/api/cloud/save/p1`).then((r) => r.json());
      assert.equal(loadRes.snapshot.Gold, 999);
    } finally {
      if (prevDev === undefined) delete process.env.PD_ENABLE_DEV_ROUTES;
      else process.env.PD_ENABLE_DEV_ROUTES = prevDev;
    }
  } finally {
    app.close();
  }
});
