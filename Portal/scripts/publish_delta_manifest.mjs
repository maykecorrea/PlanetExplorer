#!/usr/bin/env node
/**
 * Gerador de Manifesto & Chunks Diferenciais (SHA-256) para GitHub Releases.
 *
 * Como funciona:
 * 1. Percorre o diretório do build Win64 gerado pelo Unity (ex.: build/StandaloneWindows64).
 * 2. Quebra cada arquivo em blocos (chunks) de até 8 MB, calcula SHA-256 de cada chunk e do arquivo final.
 * 3. Se receber um manifest anterior (--prev-manifest), REAPROVEITA a URL dos chunks idênticos
 *    (não precisa re-enviar nem re-baixar o que não mudou!).
 * 4. Para chunks novos/alterados, gera um arquivo comprimido gzip (`chunk_<sha256_24>.gz`) em `--out-dir`
 *    e aponta a URL para o release versionado atual (`--release-base-url`).
 * 5. Salva `manifest.json` pronto para ser publicado no GitHub Release (`game-win64-latest` e `game-win64-v<ver>`).
 */

import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import zlib from 'node:zlib';

const CHUNK_SIZE_BYTES = 32 * 1024 * 1024; // 32 MB por chunk (~100 chunks em vez de 534, evita rate-limit do GitHub Releases)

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
  const entries = fs.readdirSync(rootDir, { withFileTypes: true });
  for (const entry of entries) {
    const full = path.join(rootDir, entry.name);
    const rel = relBase ? `${relBase}/${entry.name}` : entry.name;
    if (entry.isDirectory()) {
      // Ignora pastas de debug/símbolos pesados se não forem necessárias no cliente final
      if (entry.name.endsWith('_BurstDebugInformation_DoNotShip') ||
          entry.name.endsWith('_BackUpThisFolder_ButDontShipItWithYourGame')) {
        continue;
      }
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
  if (rootExes.length > 0) return rootExes[0].rel;
  return 'PlanetDiscover.exe';
}

function loadPreviousChunkMap(prevManifestPath) {
  const map = new Map();
  if (!prevManifestPath || !fs.existsSync(prevManifestPath)) return map;
  try {
    const prev = JSON.parse(fs.readFileSync(prevManifestPath, 'utf8'));
    for (const file of prev.files || []) {
      for (const ch of file.chunks || []) {
        if (ch.sha256 && ch.url) {
          map.set(ch.sha256, {
            url: ch.url,
            compressedSize: ch.compressedSize || ch.size,
            assetName: ch.assetName || `chunk_${ch.sha256.slice(0, 24)}.gz`
          });
        }
      }
    }
    console.log(`[Delta] Manifesto anterior carregado: ${map.size} chunks reutilizáveis.`);
  } catch (err) {
    console.warn(`[Delta] Aviso ao ler manifesto anterior (${err.message}); gerando completo.`);
  }
  return map;
}

function main() {
  const args = parseArgs(process.argv);
  const buildDir = args['build-dir'];
  const outDir = args['out-dir'];
  const version = args['version'] || '1.0.0';
  const buildNumber = Number(args['build-number'] || '1');
  const releaseBaseUrl = (args['release-base-url'] || '').replace(/\/+$/, '');
  const prevManifestPath = args['prev-manifest'] || '';
  const changelog = args['changelog'] || 'Atualização do Planet Discover.';

  if (!buildDir || !outDir || !releaseBaseUrl) {
    console.error('Uso: node publish_delta_manifest.mjs --build-dir <dir> --out-dir <dir> --version <ver> --build-number <n> --release-base-url <url> [--prev-manifest <path>] [--changelog <txt>]');
    process.exit(1);
  }

  fs.mkdirSync(outDir, { recursive: true });
  const prevChunks = loadPreviousChunkMap(prevManifestPath);
  const newChunkCache = new Map(); // deduplica chunks idênticos dentro do mesmo build

  const files = walkFiles(buildDir).sort((a, b) => a.rel.localeCompare(b.rel));
  if (files.length === 0) {
    console.error(`[Delta] Nenhum arquivo encontrado em ${buildDir}`);
    process.exit(1);
  }

  const manifestFiles = [];
  let totalBytes = 0;
  let totalCompressedBytes = 0;
  let newChunksCount = 0;
  let newChunksBytes = 0;
  let reusedChunksCount = 0;

  for (const file of files) {
    const stat = fs.statSync(file.full);
    const fileSize = stat.size;
    totalBytes += fileSize;

    const fileHash = crypto.createHash('sha256');
    const chunks = [];

    if (fileSize === 0) {
      const emptySha = crypto.createHash('sha256').update(Buffer.alloc(0)).digest('hex');
      fileHash.update(Buffer.alloc(0));
      chunks.push({
        index: 0,
        offset: 0,
        size: 0,
        compressedSize: 0,
        sha256: emptySha,
        assetName: '',
        url: ''
      });
    } else {
      const fd = fs.openSync(file.full, 'r');
      try {
        let offset = 0;
        let idx = 0;
        while (offset < fileSize) {
          const toRead = Math.min(CHUNK_SIZE_BYTES, fileSize - offset);
          const buf = Buffer.allocUnsafe(toRead);
          const bytesRead = fs.readSync(fd, buf, 0, toRead, offset);
          const slice = bytesRead === toRead ? buf : buf.subarray(0, bytesRead);

          fileHash.update(slice);
          const chunkSha = crypto.createHash('sha256').update(slice).digest('hex');
          const assetName = `chunk_${chunkSha.slice(0, 24)}.gz`;

          let chunkMeta;
          if (prevChunks.has(chunkSha)) {
            chunkMeta = prevChunks.get(chunkSha);
            reusedChunksCount++;
          } else if (newChunkCache.has(chunkSha)) {
            chunkMeta = newChunkCache.get(chunkSha);
          } else {
            const gz = zlib.gzipSync(slice, { level: 6 });
            const outPath = path.join(outDir, assetName);
            fs.writeFileSync(outPath, gz);
            chunkMeta = {
              url: `${releaseBaseUrl}/${assetName}`,
              compressedSize: gz.length,
              assetName
            };
            newChunkCache.set(chunkSha, chunkMeta);
            newChunksCount++;
            newChunksBytes += gz.length;
          }

          totalCompressedBytes += chunkMeta.compressedSize;
          chunks.push({
            index: idx,
            offset,
            size: slice.length,
            compressedSize: chunkMeta.compressedSize,
            sha256: chunkSha,
            assetName: chunkMeta.assetName,
            url: chunkMeta.url
          });

          offset += slice.length;
          idx++;
        }
      } finally {
        fs.closeSync(fd);
      }
    }

    manifestFiles.push({
      path: file.rel,
      size: fileSize,
      sha256: fileHash.digest('hex'),
      chunks
    });
  }

  const manifest = {
    schemaVersion: 1,
    gameId: 'planet-discover',
    version,
    buildNumber,
    releasedAt: new Date().toISOString(),
    changelog,
    executable: detectExecutable(files),
    chunkSizeBytes: CHUNK_SIZE_BYTES,
    totalFiles: manifestFiles.length,
    totalBytes,
    totalCompressedBytes,
    deltaStats: {
      newChunksCount,
      newChunksBytes,
      reusedChunksCount
    },
    files: manifestFiles
  };

  const manifestPath = path.join(outDir, 'manifest.json');
  fs.writeFileSync(manifestPath, JSON.stringify(manifest, null, 2), 'utf8');

  console.log(`[Delta] Manifesto gerado: ${manifestPath}`);
  console.log(`[Delta] Arquivos: ${manifestFiles.length} | Total: ${(totalBytes / 1048576).toFixed(1)} MB`);
  console.log(`[Delta] Chunks novos: ${newChunksCount} (${(newChunksBytes / 1048576).toFixed(1)} MB gz) | Reutilizados: ${reusedChunksCount}`);
}

main();
