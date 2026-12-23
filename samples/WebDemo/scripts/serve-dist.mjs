import { createReadStream, existsSync, statSync } from 'node:fs';
import { createServer } from 'node:http';
import { dirname, extname, join, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(dirname(fileURLToPath(import.meta.url))), 'dist');
const args = process.argv.slice(2);
const portArgIndex = args.indexOf('--port');
const port = Number(portArgIndex >= 0 ? args[portArgIndex + 1] : process.env.PORT ?? 4173);
const hostArgIndex = args.indexOf('--host');
const host = hostArgIndex >= 0 ? args[hostArgIndex + 1] : '127.0.0.1';

if (!existsSync(root)) {
  console.error(`dist/ not found: ${root}. Run "npm run build" first.`);
  process.exit(1);
}

const mimeTypes = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.mjs': 'text/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.webmanifest': 'application/manifest+json; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
  '.wasm': 'application/wasm',
  '.ico': 'image/x-icon',
  '.txt': 'text/plain; charset=utf-8',
};

function resolveFile(urlPath) {
  let decoded;
  try {
    decoded = decodeURIComponent(urlPath);
  } catch {
    return null;
  }
  if (decoded.endsWith('/')) {
    decoded += 'index.html';
  }
  const target = resolve(root, `.${decoded.startsWith('/') ? decoded : `/${decoded}`}`);
  if (target !== root && !target.startsWith(root + sep)) {
    return null;
  }
  if (!existsSync(target)) {
    return null;
  }
  const info = statSync(target);
  if (info.isDirectory()) {
    const index = join(target, 'index.html');
    return existsSync(index) ? index : null;
  }
  return target;
}

function pickEncoding(request, filePath) {
  const accept = String(request.headers['accept-encoding'] ?? '');
  const accepts = (name) => accept.split(',').some((part) => part.trim().split(';')[0] === name);
  if (accepts('br') && existsSync(`${filePath}.br`)) {
    return { path: `${filePath}.br`, encoding: 'br' };
  }
  if (accepts('gzip') && existsSync(`${filePath}.gz`)) {
    return { path: `${filePath}.gz`, encoding: 'gzip' };
  }
  return { path: filePath, encoding: null };
}

function cacheControl(relPath) {
  if (
    relPath === 'sw.js' ||
    relPath === 'index.html' ||
    relPath === 'manifest.webmanifest' ||
    relPath.startsWith('data/') ||
    relPath === 'wasm/_framework/dotnet.js'
  ) {
    return 'no-cache';
  }
  if (relPath.startsWith('assets/') || relPath.startsWith('wasm/_framework/')) {
    return 'public, max-age=31536000, immutable';
  }
  return 'no-cache';
}

const server = createServer((request, response) => {
  if (request.method !== 'GET' && request.method !== 'HEAD') {
    response.writeHead(405, { Allow: 'GET, HEAD' });
    response.end();
    return;
  }

  let pathname;
  try {
    pathname = new URL(request.url ?? '/', 'http://localhost').pathname;
  } catch {
    response.writeHead(400);
    response.end('Bad Request');
    return;
  }

  let filePath = resolveFile(pathname);
  if (!filePath) {
    const acceptsHtml = String(request.headers.accept ?? '').includes('text/html');
    if (acceptsHtml && !extname(pathname)) {
      filePath = join(root, 'index.html');
    }
  }
  if (!filePath || !existsSync(filePath)) {
    response.writeHead(404, { 'Content-Type': 'text/plain; charset=utf-8' });
    response.end('Not Found');
    return;
  }

  const relPath = filePath.slice(root.length + 1).split(sep).join('/');
  const selected = pickEncoding(request, filePath);
  const headers = {
    'Content-Type': mimeTypes[extname(filePath).toLowerCase()] ?? 'application/octet-stream',
    'Content-Length': statSync(selected.path).size,
    'Cache-Control': cacheControl(relPath),
    Vary: 'Accept-Encoding',
  };
  if (selected.encoding) {
    headers['Content-Encoding'] = selected.encoding;
  }
  response.writeHead(200, headers);
  if (request.method === 'HEAD') {
    response.end();
    return;
  }
  createReadStream(selected.path).pipe(response);
});

server.listen(port, host, () => {
  console.log(`Compacty Web preview (PWA + precompressed): http://${host}:${port}/`);
});
