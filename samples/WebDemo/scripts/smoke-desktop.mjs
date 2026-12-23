import { spawnSync } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = dirname(dirname(fileURLToPath(import.meta.url)));
const distDir = join(root, 'dist');

if (!existsSync(join(distDir, 'index.html'))) {
  console.error('dist/index.html not found. Run "npm run build" first.');
  process.exit(1);
}

const electronCli = join(root, 'node_modules', 'electron', 'cli.js');
if (!existsSync(electronCli)) {
  console.error('Electron is not installed. Run "npm install" first.');
  process.exit(1);
}

const tempDir = mkdtempSync(join(tmpdir(), 'compacty-desktop-smoke-'));
const resultPath = join(tempDir, 'result.json');
const env = { ...process.env, COMPACTY_SMOKE_OUT: resultPath };

try {
  const result = spawnSync(
    process.execPath,
    [electronCli, root, '--smoke-test', `--smoke-out=${resultPath}`],
    { cwd: root, env, stdio: 'inherit' },
  );

  if (!existsSync(resultPath)) {
    console.error(`Desktop smoke test produced no result (exit ${result.status ?? 'null'}).`);
    process.exit(1);
  }

  const payload = JSON.parse(readFileSync(resultPath, 'utf8'));
  console.log('Desktop smoke result:', JSON.stringify(payload));
  if (!payload.ok) {
    console.error('Desktop smoke test failed.');
    process.exit(1);
  }
  console.log('Desktop smoke test passed.');
} finally {
  rmSync(tempDir, { recursive: true, force: true });
}
