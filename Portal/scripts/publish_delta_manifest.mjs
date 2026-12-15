#!/usr/bin/env node
/**
 * Publicador de atualização diferencial v2 (manifest.v2.json + packs) para GitHub Releases.
 *
 * O que mudou em relação à v1 (blocos fixos de 32 MB, 1 asset por bloco):
 *  - Cada arquivo do build é cortado em blocos de ~1 MB por CONTEÚDO (CDC). Quando o Unity insere/remove bytes no meio de
 *    resources.assets.resS (2,5 GB) os cortes "ressincronizam" e só os blocos vizinhos mudam (antes: ~70% do arquivo mudava).
 *  - Só os blocos NOVOS (sha256 ainda não presente no manifest.v2.json anterior) são comprimidos (gzip) e anexados a um
 *    "pack" (pack_<build>_<n>.bin, ~1 GB cada). O manifesto guarda (pack, offset, tamanho comprimido) de cada bloco, então o Portal
 *    baixa só as faixas necessárias com HTTP Range. Blocos antigos continuam apontando para os packs das releases anteriores.
 *  - Poucos assets por release (1 a 3 packs + manifest) em vez de centenas.
 *
 * Saídas em --out-dir: pack_<build>_<n>.bin (só se houver blocos novos) e manifest.v2.json.
 *
 * Uso: node publish_delta_manifest.mjs --build-dir <dir> --out-dir <dir> --version <ver> --build-number <n>
 *        --release-base-url <url até /releases/download/<tag>> [--prev-manifest <manifest.v2.json anterior>] [--changelog <txt>]
 *
 * IMPORTANTE: nunca apague releases antigas (game-win64-v*): o manifesto atual referencia packs delas.
 */
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import zlib from 'node:zlib';
import { makeChunker } from './cdc.mjs';

export const CHUNKING = { min: 256 * 1024, avg: 1024 * 1024, max: 4 * 1024 * 1024 };
const PACK_TARGET_BYTES = 1_000_000_000; // < 2 GiB (limite de asset do GitHub)
const READ_BLOCK = 8 * 1024 * 1024;

function parseArgs(argv) {
  const args = {};
  for (let i = 2; i < argv.length; i++) {
    const k = argv[i];
    if (k.startsWith('--')) {
      const key = k.slice(2);
      const val = argv[i + 1] && !argv[i + 1].startsWith('--') ? argv[++i] : 'true';
      args[key] = val;
    }
  }
  return args;
}

function walkFiles(rootDir, relBase = '') {
  const results = [];
  for (const entry of fs.readdirSync(rootDir, { withFileTypes: true })) {
    const full = path.join(rootDir, entry.name);
    const rel = relBase ? `${relBase}/${entry.name}` : entry.name;
    if (entry.isDirectory()) {
      if (entry.name.endsWith('_BurstDebugInformation_DoNotShip') ||
          entry.name.endsWith('_BackUpThisFolder_ButDontShipItWithYourGame')) continue;
      results.push(...walkFiles(full, rel));
    } else if (entry.isFile()) {
      results.push({ full, rel: rel.replace(/\\/g, '/') });
    }
  }
  return results;
}

function detectExecutable(files) {
  const rootExes = files
    .filter(f => !f.rel.includes('/') && f.rel.toLowerCase().endsWith('.exe'))
    .filter(f => !f.rel.toLowerCase().includes('unitycrashhandler'));
  return rootExes.length > 0 ? rootExes[0].rel : 'PlanetDiscover.exe';
}

/** sha256 -> { packUrl, packName, packSize, packOffset, compressedSize } do manifesto anterior (schema 2). */
function loadPrevious(prevPath) {
  const map = new Map();
  if (!prevPath || !fs.existsSync(prevPath)) return map;
  try {
    const prev = JSON.parse(fs.readFileSync(prevPath, 'utf8'));
    if ((prev.schemaVersion || 1) < 2) { console.log('[Delta] Manifesto anterior é schema 1 (blocos fixos); publicando tudo como novo.'); return map; }
    const c = prev.chunking || {};
    if (c.min !== CHUNKING.min || c.avg !== CHUNKING.avg || c.max !== CHUNKING.max)
      console.warn('[Delta] AVISO: parâmetros de chunking mudaram; blocos antigos provavelmente não baterão.');
    for (const f of prev.files || []) for (const ch of f.chunks || []) {
      if (ch.sha256 && ch.pack >= 0 && !map.has(ch.sha256)) {
        const p = prev.packs[ch.pack];
        map.set(ch.sha256, { packUrl: p.url, packName: p.name, packSize: p.size, packOffset: ch.packOffset, compressedSize: ch.compressedSize });
      }
    }
    console.log(`[Delta] Manifesto anterior (v${prev.version}): ${map.size} blocos reutilizáveis.`);
  } catch (e) {
    console.warn(`[Delta] Aviso ao ler manifesto anterior (${e.message}); publicando tudo como novo.`);
  }
  return map;
}

function main() {
  const a = parseArgs(process.argv);
  const buildDir = a['build-dir'], outDir = a['out-dir'];
  const version = a['version'] || '1.0.0';
  const buildNumber = Number(a['build-number'] || '1');
  const releaseBaseUrl = (a['release-base-url'] || '').replace(/\/+$/, '');
  const changelog = a['changelog'] || 'Atualização do Planet Discover.';
  if (!buildDir || !outDir || !releaseBaseUrl) {
    console.error('Uso: node publish_delta_manifest.mjs --build-dir <dir> --out-dir <dir> --version <ver> --build-number <n> --release-base-url <url> [--prev-manifest <path>] [--changelog <txt>]');
    process.exit(1);
  }
  fs.mkdirSync(outDir, { recursive: true });
  const prev = loadPrevious(a['prev-manifest']);

  // packs referenciados por este manifesto (url -> índice)
  const packs = [];
  const packIndexByUrl = new Map();
  const packIdx = (url, name, size) => {
    if (!packIndexByUrl.has(url)) { packIndexByUrl.set(url, packs.length); packs.push({ name, url, size }); }
    return packIndexByUrl.get(url);
  };

  // pack atual (novo)
  let curPackNo = 0, curPackFd = null, curPackName = '', curPackOffset = 0;
  const newPackInfos = []; // {name, size}
  function openPack() {
    curPackNo++;
    curPackName = `pack_${buildNumber}_${curPackNo}.bin`;
    curPackFd = fs.openSync(path.join(outDir, curPackName), 'w');
    curPackOffset = 0;
    newPackInfos.push({ name: curPackName, size: 0 });
  }
  function closePack() {
    if (curPackFd !== null) { fs.closeSync(curPackFd); newPackInfos[newPackInfos.length - 1].size = curPackOffset; curPackFd = null; }
  }

  const files = walkFiles(buildDir).sort((x, y) => x.rel.localeCompare(y.rel));
  if (files.length === 0) { console.error(`[Delta] Nenhum arquivo encontrado em ${buildDir}`); process.exit(1); }

  const newChunks = new Map();   // sha -> {packName, packOffset, compressedSize} (blocos criados neste build)
  const manifestFiles = [];
  const seenForTotals = new Set();
  let totalBytes = 0, totalCompressedBytes = 0, newCount = 0, newRaw = 0, newComp = 0, reusedCount = 0, reusedBytes = 0;

  for (const file of files) {
    const fileSize = fs.statSync(file.full).size;
    totalBytes += fileSize;
    const fileHash = crypto.createHash('sha256');
    const chunks = [];
    let offset = 0;

    const ck = makeChunker(CHUNKING, (len, sha, pieces) => {
      let ref;
      if (prev.has(sha)) {
        const p = prev.get(sha);
        ref = { pack: packIdx(p.packUrl, p.packName, p.packSize), packOffset: p.packOffset, compressedSize: p.compressedSize };
        reusedCount++; reusedBytes += len;
      } else if (newChunks.has(sha)) {
        const p = newChunks.get(sha);
        ref = { pack: -1, packName: p.packName, packOffset: p.packOffset, compressedSize: p.compressedSize };
      } else {
        const gz = zlib.gzipSync(pieces.length === 1 ? pieces[0] : Buffer.concat(pieces), { level: 6 });
        if (curPackFd === null || (curPackOffset > 0 && curPackOffset + gz.length > PACK_TARGET_BYTES)) { closePack(); openPack(); }
        fs.writeSync(curPackFd, gz);
        const info = { packName: curPackName, packOffset: curPackOffset, compressedSize: gz.length };
        curPackOffset += gz.length;
        newChunks.set(sha, info);
        ref = { pack: -1, ...info };
        newCount++; newRaw += len; newComp += gz.length;
      }
      chunks.push({ index: chunks.length, offset, size: len, compressedSize: ref.compressedSize, sha256: sha, pack: ref.pack, packName: ref.packName, packOffset: ref.packOffset });
      offset += len;
      if (!seenForTotals.has(sha)) { seenForTotals.add(sha); totalCompressedBytes += ref.compressedSize; }
    });

    if (fileSize > 0) {
      const fd = fs.openSync(file.full, 'r');
      try {
        let pos = 0;
        while (pos < fileSize) {
          const buf = Buffer.allocUnsafe(Math.min(READ_BLOCK, fileSize - pos)); // buffer novo: os blocos guardam referências
          const n = fs.readSync(fd, buf, 0, buf.length, pos);
          if (n <= 0) break;
          const slice = n === buf.length ? buf : buf.subarray(0, n);
          fileHash.update(slice);
          ck.push(slice);
          pos += n;
        }
      } finally { fs.closeSync(fd); }
      ck.end();
    } else {
      fileHash.update(Buffer.alloc(0));
    }
    manifestFiles.push({ path: file.rel, size: fileSize, sha256: fileHash.digest('hex'), chunks });
  }
  closePack();

  // Resolve packs novos (os blocos "pack:-1" apontam para os packs deste build) e monta a URL final deles
  for (const mf of manifestFiles) for (const ch of mf.chunks) {
    if (ch.pack === -1) {
      const info = newPackInfos.find(p => p.name === ch.packName);
      ch.pack = packIdx(`${releaseBaseUrl}/${info.name}`, info.name, info.size);
    }
    delete ch.packName;
  }

  const manifest = {
    schemaVersion: 2,
    gameId: 'planet-discover',
    version,
    buildNumber,
    releasedAt: new Date().toISOString(),
    changelog,
    executable: detectExecutable(files),
    chunkSizeBytes: CHUNKING.max,
    codec: 'gzip',
    chunking: { algo: 'gear-cdc-v1', ...CHUNKING },
    totalFiles: manifestFiles.length,
    totalBytes,
    totalCompressedBytes,
    deltaStats: { newChunksCount: newCount, newChunksRawBytes: newRaw, newChunksBytes: newComp, reusedChunksCount: reusedCount, reusedRawBytes: reusedBytes },
    packs,
    files: manifestFiles
  };
  fs.writeFileSync(path.join(outDir, 'manifest.v2.json'), JSON.stringify(manifest), 'utf8');

  console.log(`[Delta] manifest.v2.json: ${manifestFiles.length} arquivos | ${(totalBytes / 1048576).toFixed(1)} MB | packs referenciados: ${packs.length}`);
  console.log(`[Delta] Blocos novos: ${newCount} (${(newRaw / 1048576).toFixed(1)} MB brutos -> ${(newComp / 1048576).toFixed(1)} MB gz) | reutilizados: ${reusedCount} (${(reusedBytes / 1048576).toFixed(1)} MB)`);
  console.log(`[Delta] Packs novos: ${newPackInfos.map(p => p.name + ' ' + (p.size / 1048576).toFixed(1) + 'MB').join(', ') || '(nenhum)'}`);
}

main();
