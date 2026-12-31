import test from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const moduleUrl = pathToFileURL(path.resolve(__dirname, '../game_database.mjs')).href;

function importWithEnv(overrides, script) {
  const env = { ...process.env };
  delete env.NODE_ENV;
  delete env.ANU_DB_MASTER_PEPPER;
  for (const [key, value] of Object.entries(overrides)) {
    if (value !== undefined) env[key] = value;
  }
  return spawnSync(process.execPath, ['--input-type=module', '-e', script], {
    env,
    encoding: 'utf8',
  });
}

const PROBE_SCRIPT = `
  const mod = await import(${JSON.stringify(moduleUrl)});
  const hmac = mod.computeHmacHex('probe-payload', 'PEPPER-TEST');
  const envelope = mod.encryptAes256Gcm({ ok: true }, 'PEPPER-TEST');
  const decoded = mod.decryptAes256Gcm(envelope, 'PEPPER-TEST', true);
  if (!decoded.ok || decoded.data?.ok !== true) {
    throw new Error('AES round-trip failed');
  }
  console.log(hmac);
`;

test('NODE_ENV=production refuses boot when ANU_DB_MASTER_PEPPER is unset, empty, or whitespace', () => {
  const cases = [
    ['unset', { NODE_ENV: 'production' }],
    ['empty', { NODE_ENV: 'production', ANU_DB_MASTER_PEPPER: '' }],
    ['whitespace', { NODE_ENV: 'production', ANU_DB_MASTER_PEPPER: '   \t\n  ' }],
  ];

  for (const [label, env] of cases) {
    const res = importWithEnv(env, PROBE_SCRIPT);
    assert.notEqual(res.status, 0, `expected non-zero exit when pepper is ${label}`);
    assert.match(res.stderr, /ANU_DB_MASTER_PEPPER/, `missing var name for ${label}`);
    assert.match(res.stderr, /NODE_ENV=production/, `missing NODE_ENV context for ${label}`);
  }
});

test('dev and test environments keep the fallback pepper unchanged', () => {
  const unsetRes = importWithEnv({}, PROBE_SCRIPT);
  assert.equal(unsetRes.status, 0, unsetRes.stderr);

  const devRes = importWithEnv({ NODE_ENV: 'development', ANU_DB_MASTER_PEPPER: '' }, PROBE_SCRIPT);
  assert.equal(devRes.status, 0, devRes.stderr);

  const testRes = importWithEnv({ NODE_ENV: 'test', ANU_DB_MASTER_PEPPER: '   ' }, PROBE_SCRIPT);
  assert.equal(testRes.status, 0, testRes.stderr);

  const unsetHmac = unsetRes.stdout.trim();
  assert.match(unsetHmac, /^[0-9a-f]{64}$/);
  assert.equal(devRes.stdout.trim(), unsetHmac);
  assert.notEqual(testRes.stdout.trim(), unsetHmac);
});

test('NODE_ENV=production boots cleanly with a non-empty ANU_DB_MASTER_PEPPER distinct from dev fallback', () => {
  const devRes = importWithEnv({}, PROBE_SCRIPT);
  assert.equal(devRes.status, 0, devRes.stderr);

  const prodRes = importWithEnv(
    { NODE_ENV: 'production', ANU_DB_MASTER_PEPPER: 'test-only-strong-prod-pepper-9f8e7d' },
    PROBE_SCRIPT
  );
  assert.equal(prodRes.status, 0, prodRes.stderr);

  const prodHmac = prodRes.stdout.trim();
  assert.match(prodHmac, /^[0-9a-f]{64}$/);
  assert.notEqual(prodHmac, devRes.stdout.trim());
});
