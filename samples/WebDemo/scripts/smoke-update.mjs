import { spawn } from 'node:child_process';
import { createServer } from 'node:http';
import {
  existsSync,
  mkdtempSync,
  readFileSync,
  rmSync,
} from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = dirname(dirname(fileURLToPath(import.meta.url)));
const releaseDir = join(root, 'release');
const appExe = join(releaseDir, 'Compacty-win32-x64', 'Compacty.exe');
const latestYmlPath = join(releaseDir, 'latest.yml');
const packageJson = JSON.parse(readFileSync(join(root, 'package.json'), 'utf8'));

if (!existsSync(appExe)) {
  console.error(`Packaged app not found: ${appExe}. Run "npm run desktop:pack" first.`);
  process.exit(1);
}
if (!existsSync(latestYmlPath)) {
  console.error(`Update metadata not found: ${latestYmlPath}. Run "npm run desktop:pack" first.`);
  process.exit(1);
}

const latestYml = readFileSync(latestYmlPath, 'utf8');
if (!/^version:\s*/m.test(latestYml)) {
  console.error('latest.yml has no version field.');
  process.exit(1);
}

const currentVersion = packageJson.version;
const newerVersion = currentVersion.replace(/(\d+)$/, (value) => String(Number(value) + 1));
const newerYml = latestYml.replace(/^version:\s*.*$/m, `version: ${newerVersion}`);

const MIME_TYPES = {
  '.yml': 'text/yaml; charset=utf-8',
  '.yaml': 'text/yaml; charset=utf-8',
  '.exe': 'application/octet-stream',
  '.blockmap': 'application/octet-stream',
};

let feedMode = 'current';
const server = createServer((req, res) => {
  try {
    const url = new URL(req.url ?? '/', 'http://127.0.0.1');
    const pathname = decodeURIComponent(url.pathname);
    if (pathname === '/latest.yml') {
      const body = Buffer.from(feedMode === 'newer' ? newerYml : latestYml, 'utf8');
      res.writeHead(200, {
        'Content-Type': MIME_TYPES['.yml'],
        'Content-Length': body.length,
        'Cache-Control': 'no-store',
      });
      res.end(body);
      return;
    }
    const relative = normalize(pathname.replace(/^\/+/, ''));
    const filePath = join(releaseDir, relative);
    if (!filePath.startsWith(releaseDir) || !existsSync(filePath)) {
      res.writeHead(404, { 'Content-Type': 'text/plain; charset=utf-8' });
      res.end('Not Found');
      return;
    }
    const body = readFileSync(filePath);
    res.writeHead(200, {
      'Content-Type': MIME_TYPES[extname(filePath).toLowerCase()] ?? 'application/octet-stream',
      'Content-Length': body.length,
      'Cache-Control': 'no-store',
    });
    res.end(body);
  } catch (error) {
    res.writeHead(500, { 'Content-Type': 'text/plain; charset=utf-8' });
    res.end(String(error));
  }
});

function listen() {
  return new Promise((resolve, reject) => {
    server.once('error', reject);
    server.listen(0, '127.0.0.1', () => resolve(server.address().port));
  });
}

function runUpdateCheck(port, tempDir, label) {
  const outPath = join(tempDir, `${label}.json`);
  const env = {
    ...process.env,
    COMPACTY_UPDATE_URL: `http://127.0.0.1:${port}/`,
  };
  return new Promise((resolve, reject) => {
    const child = spawn(appExe, ['--update-smoke-test', `--smoke-out=${outPath}`], {
      cwd: root,
      env,
      stdio: 'inherit',
      windowsHide: true,
    });
    const timeout = setTimeout(() => {
      child.kill();
      reject(new Error(`${label}: update smoke test timed out`));
    }, 30000);
    child.once('error', (error) => {
      clearTimeout(timeout);
      reject(error);
    });
    child.once('close', (code) => {
      clearTimeout(timeout);
      try {
        if (!existsSync(outPath)) {
          reject(new Error(`${label}: update smoke test produced no result (exit ${code ?? 'null'})`));
          return;
        }
        const payload = JSON.parse(readFileSync(outPath, 'utf8'));
        if (!payload.ok) {
          reject(new Error(`${label}: update smoke test failed: ${JSON.stringify(payload)}`));
          return;
        }
        resolve(payload);
      } catch (error) {
        reject(error);
      }
    });
  });
}

const tempDir = mkdtempSync(join(tmpdir(), 'compacty-update-smoke-'));
try {
  const port = await listen();

  feedMode = 'current';
  const currentResult = await runUpdateCheck(port, tempDir, 'current');
  console.log('Update smoke (current):', JSON.stringify(currentResult));
  if (currentResult.updateAvailable !== false) {
    throw new Error(`expected updateAvailable=false for version ${currentVersion}`);
  }

  feedMode = 'newer';
  const newerResult = await runUpdateCheck(port, tempDir, 'newer');
  console.log('Update smoke (newer):', JSON.stringify(newerResult));
  if (newerResult.updateAvailable !== true || newerResult.version !== newerVersion) {
    throw new Error(`expected updateAvailable=true for version ${newerVersion}`);
  }

  console.log('Update smoke test passed.');
} catch (error) {
  console.error(error instanceof Error ? error.message : String(error));
  process.exitCode = 1;
} finally {
  server.close();
  rmSync(tempDir, { recursive: true, force: true });
}
