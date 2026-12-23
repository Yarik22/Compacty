import { spawnSync } from 'node:child_process';
import { existsSync, readdirSync, readFileSync, renameSync, rmSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = dirname(dirname(fileURLToPath(import.meta.url)));
const distDir = join(root, 'dist');
const releaseDir = join(root, 'release');
const unpackedDir = join(releaseDir, 'win-unpacked');
const portableDir = join(releaseDir, 'Compacty-win32-x64');
const builderCli = join(root, 'node_modules', 'electron-builder', 'cli.js');

if (!existsSync(join(distDir, 'index.html'))) {
  console.error('dist/index.html not found. Run "npm run build" first.');
  process.exit(1);
}

if (!existsSync(builderCli)) {
  console.error('electron-builder is not installed. Run "npm install" first.');
  process.exit(1);
}

const hasCertificate = Boolean(
  process.env.CSC_LINK ||
    process.env.WIN_CSC_LINK ||
    process.env.AZURE_TENANT_ID ||
    process.env.AZURE_CLIENT_ID,
);

if (process.env.COMPACTY_REQUIRE_SIGNING === '1' && !hasCertificate) {
  console.error(
    'COMPACTY_REQUIRE_SIGNING=1 requires a code-signing certificate: set CSC_LINK (or WIN_CSC_LINK) and CSC_KEY_PASSWORD.',
  );
  process.exit(1);
}

if (process.env.CSC_LINK || process.env.WIN_CSC_LINK) {
  console.log('Code signing: enabled (CSC_LINK/WIN_CSC_LINK).');
} else {
  console.log(
    'Code signing: skipped (set CSC_LINK and CSC_KEY_PASSWORD to sign the app executable and installer).',
  );
}

const result = spawnSync(
  process.execPath,
  [
    builderCli,
    '--win',
    'nsis',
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

if (!existsSync(unpackedDir)) {
  console.error(`electron-builder did not produce ${unpackedDir}.`);
  process.exit(1);
}
if (existsSync(portableDir)) {
  rmSync(portableDir, { recursive: true, force: true });
}
renameSync(unpackedDir, portableDir);

const packageJson = JSON.parse(readFileSync(join(root, 'package.json'), 'utf8'));
const installerName = `Compacty-Setup-${packageJson.version}.exe`;
const installerPath = join(releaseDir, installerName);
const latestYmlPath = join(releaseDir, 'latest.yml');
const blockmapPath = `${installerPath}.blockmap`;

console.log(`Desktop package: ${join(portableDir, 'Compacty.exe')}`);
if (existsSync(installerPath)) {
  console.log(`Desktop installer: ${installerPath}`);
  if (existsSync(blockmapPath)) {
    console.log(`Installer blockmap: ${blockmapPath}`);
  }
} else {
  console.error(`Installer was not produced: ${installerPath}`);
  process.exit(1);
}
if (existsSync(latestYmlPath)) {
  console.log(`Update metadata: ${latestYmlPath}`);
} else {
  console.error(`Update metadata was not produced: ${latestYmlPath}`);
  process.exit(1);
}

const artifacts = readdirSync(releaseDir)
  .filter((name) => name.startsWith('Compacty'))
  .sort();
console.log(`Release artifacts: ${artifacts.join(', ')}`);
