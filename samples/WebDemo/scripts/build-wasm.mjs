import { cpSync, existsSync, mkdirSync, rmSync } from 'node:fs';
import { spawnSync } from 'node:child_process';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = dirname(dirname(fileURLToPath(import.meta.url)));
const publishDir = join(root, '.wasm-publish');
const source = join(publishDir, 'wwwroot', '_framework');
const destination = join(root, 'public', 'wasm', '_framework');

function remove(path) {
  rmSync(path, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}

// Publish output and Release intermediates must be clean: stale hashed assets
// from earlier builds (for example trimmed vs untrimmed) break the runtime manifest.
remove(publishDir);
remove(join(root, 'wasm', 'obj', 'Release'));
remove(join(root, 'wasm', 'bin', 'Release'));

const result = spawnSync(
  'dotnet',
  ['publish', join('wasm', 'Compacty.Wasm.csproj'), '-c', 'Release', '-o', publishDir],
  { cwd: root, stdio: 'inherit' },
);

if (result.error) {
  console.error(result.error.message);
  process.exit(1);
}
if (result.status !== 0) {
  process.exit(result.status ?? 1);
}

if (!existsSync(source)) {
  console.error(`WASM publish output not found: ${source}`);
  process.exit(1);
}

remove(join(root, 'public', 'wasm'));
mkdirSync(destination, { recursive: true });
cpSync(source, destination, {
  recursive: true,
  filter: (path) => !path.endsWith('.br') && !path.endsWith('.gz'),
});

console.log(`Copied WASM assets to ${destination}`);
