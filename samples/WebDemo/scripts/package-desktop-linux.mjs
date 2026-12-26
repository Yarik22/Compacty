import { spawnSync } from 'node:child_process';
import { chmodSync, existsSync, readdirSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = dirname(dirname(fileURLToPath(import.meta.url)));
const distDir = join(root, 'dist');
const releaseDir = join(root, 'release');
const builderCli = join(root, 'node_modules', 'electron-builder', 'cli.js');

if (process.platform !== 'linux') {
  console.error(
    `AppImage can be built only on Linux (current platform: ${process.platform}). ` +
      'Use GitHub Actions ubuntu-latest or WSL2.',
  );
  process.exit(1);
}

if (!existsSync(join(distDir, 'index.html'))) {
  console.error('dist/index.html not found. Run "npm run build" first.');
  process.exit(1);
}

if (!existsSync(builderCli)) {
  console.error('electron-builder is not installed. Run "npm install" first.');
  process.exit(1);
}

const result = spawnSync(
  process.execPath,
  [
    builderCli,
    '--linux',
    'AppImage',
    '--x64',
    '--publish',
    'never',
    '--config',
    'electron-builder.config.cjs',
  ],
  {
    cwd: root,
    env: process.env,
    stdio: 'inherit',
  },
);

if (result.error) {
  console.error('Failed to start electron-builder:', result.error);
  process.exit(1);
}
if (result.status !== 0) {
  process.exit(result.status ?? 1);
}

const packageJson = JSON.parse(readFileSync(join(root, 'package.json'), 'utf8'));
const appImageName = `Compacty-${packageJson.version}-x86_64.AppImage`;
const appImagePath = join(releaseDir, appImageName);

if (!existsSync(appImagePath)) {
  console.error(`AppImage was not produced: ${appImagePath}`);
  process.exit(1);
}
chmodSync(appImagePath, 0o755);

const latestLinuxYmlPath = join(releaseDir, 'latest-linux.yml');
if (!existsSync(latestLinuxYmlPath)) {
  console.error(`Update metadata was not produced: ${latestLinuxYmlPath}`);
  process.exit(1);
}
const latestLinuxYml = readFileSync(latestLinuxYmlPath, 'utf8');
if (!/^version:\s*/m.test(latestLinuxYml) || !latestLinuxYml.includes(appImageName)) {
  console.error(`Update metadata does not describe ${appImageName}: ${latestLinuxYmlPath}`);
  process.exit(1);
}

console.log(`Linux AppImage: ${appImagePath}`);
console.log(`Update metadata: ${latestLinuxYmlPath}`);

const artifacts = readdirSync(releaseDir)
  .filter((name) => name.startsWith('Compacty'))
  .sort();
console.log(`Release artifacts: ${artifacts.join(', ')}`);
