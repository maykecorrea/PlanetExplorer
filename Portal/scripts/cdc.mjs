/**
 * Chunker de conteúdo variável (gear hash, estilo FastCDC com máscaras normalizadas).
 * Os cortes dependem só dos últimos ~32 bytes => inserir/remover bytes no meio de um arquivo grande
 * só muda os blocos vizinhos; o resto continua com o mesmo SHA-256 (e é reaproveitado, não re-enviado).
 *
 * ATENÇÃO: precisa ser BIT-A-BIT igual a Portal/src/PlanetDiscoverPortal/Services/ContentDefinedChunker.cs
 * (o Portal reaproveita blocos varrendo o arquivo local com o mesmo algoritmo). Não altere sem alterar os dois.
 */
import crypto from 'node:crypto';

const GEAR = new Uint32Array(256);
{
  let s = 0x9E3779B1 >>> 0;
  for (let i = 0; i < 256; i++) {
    s ^= s << 13; s >>>= 0;
    s ^= s >>> 17;
    s ^= s << 5; s >>>= 0;
    GEAR[i] = s;
  }
}

/** onChunk(len, sha256hex, pieces[]) — pieces são Buffers que, concatenados, formam o bloco. */
export function makeChunker({ min, avg, max }, onChunk) {
  const bits = Math.round(Math.log2(avg));
  const maskS = (((2 ** (bits + 1)) - 1) * 2 ** (31 - bits)) >>> 0;
  const maskL = (((2 ** (bits - 1)) - 1) * 2 ** (33 - bits)) >>> 0;
  let h = 0, len = 0;
  let hash = crypto.createHash('sha256');
  let pieces = [];
  return {
    push(buf) {
      let start = 0;
      const n = buf.length;
      for (let i = 0; i < n; i++) {
        if (len < min - 64) {
          const sk = Math.min(min - 64 - len, n - i);
          len += sk; i += sk;
          if (i >= n) break;
        }
        h = ((h << 1) + GEAR[buf[i]]) >>> 0;
        len++;
        if (len < min) continue;
        if (len >= max || (h & (len < avg ? maskS : maskL)) === 0) {
          const piece = buf.subarray(start, i + 1);
          hash.update(piece); pieces.push(piece);
          start = i + 1;
          const sha = hash.digest('hex');
          const p = pieces;
          hash = crypto.createHash('sha256'); pieces = []; h = 0;
          const l = len; len = 0;
          onChunk(l, sha, p);
        }
      }
      if (start < n) {
        const piece = buf.subarray(start, n);
        hash.update(piece); pieces.push(piece);
      }
    },
    end() {
      if (len > 0) {
        const sha = hash.digest('hex');
        const p = pieces; const l = len;
        hash = crypto.createHash('sha256'); pieces = []; h = 0; len = 0;
        onChunk(l, sha, p);
      }
    }
  };
}
