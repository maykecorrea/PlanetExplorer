// Servidor HTTP mínimo com suporte a Range (simula o CDN do GitHub Releases) — só para testes.
import http from 'node:http'; import fs from 'node:fs'; import path from 'node:path';
const root = process.argv[2], port = Number(process.argv[3] || 8099);
let bytesServed = 0, reqs = 0;
http.createServer((req, res) => {
  const url = decodeURIComponent(req.url.split('?')[0]);
  if (url === '/__stats') { res.end(JSON.stringify({ bytesServed, reqs })); bytesServed = 0; reqs = 0; return; }
  const f = path.join(root, url);
  if (!f.startsWith(root) || !fs.existsSync(f) || !fs.statSync(f).isFile()) { res.writeHead(404); res.end(); return; }
  const size = fs.statSync(f).size; const m = /bytes=(\d+)-(\d*)/.exec(req.headers.range || '');
  reqs++;
  if (m) { const s = +m[1], e = m[2] ? Math.min(+m[2], size - 1) : size - 1;
    res.writeHead(206, { 'Content-Range': `bytes ${s}-${e}/${size}`, 'Content-Length': e - s + 1, 'Accept-Ranges': 'bytes' });
    bytesServed += e - s + 1; fs.createReadStream(f, { start: s, end: e }).pipe(res);
  } else { res.writeHead(200, { 'Content-Length': size, 'Accept-Ranges': 'bytes' }); bytesServed += size; fs.createReadStream(f).pipe(res); }
}).listen(port, '127.0.0.1');
