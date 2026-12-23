import { packager } from '@electron/packager';
import {
  cpSync,
  existsSync,
  mkdirSync,
  readFileSync,
  rmSync,
  writeFileSync,
} from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = dirname(dirname(fileURLToPath(import.meta.url)));
const distDir = join(root, 'dist');
const desktopDir = join(root, 'desktop');
const stagingDir = join(root, '.desktop-stage');
const releaseDir = join(root, 'release');
const packageJson = JSON.parse(readFileSync(join(root, 'package.json'), 'utf8'));
const electronPackageJson = JSON.parse(
  readFileSync(join(root, 'node_modules', 'electron', 'package.json'), 'utf8'),
);

if (!existsSync(join(distDir, 'index.html'))) {
  console.error('dist/index.html not found. Run "npm run build" first.');
  process.exit(1);
}

rmSync(stagingDir, { recursive: true, force: true });
mkdirSync(join(stagingDir, 'desktop'), { recursive: true });

cpSync(distDir, join(stagingDir, 'dist'), {
  recursive: true,
  filter: (source) =>
    !source.endsWith('.br') &&
    !source.endsWith('.gz') &&
    !source.endsWith('sw.js'),
});
cpSync(join(desktopDir, 'main.cjs'), join(stagingDir, 'desktop', 'main.cjs'));

writeFileSync(
  join(stagingDir, 'package.json'),
  JSON.stringify(
    {
      name: 'compacty',
      productName: 'Compacty',
      version: packageJson.version,
      private: true,
      main: 'desktop/main.cjs',
    },
    null,
    2,
  ),
);

const iconPath = join(desktopDir, 'icon.ico');
const platform = process.platform;
const arch = process.arch;
const packagerOptions = {
  dir: stagingDir,
  name: 'Compacty',
  appVersion: packageJson.version,
  electronVersion: electronPackageJson.version,
  platform,
  arch,
  out: releaseDir,
  overwrite: true,
  asar: true,
  prune: false,
};

if (platform === 'win32' && existsSync(iconPath)) {
  packagerOptions.icon = iconPath;
  packagerOptions.win32metadata = {
    CompanyName: 'Compacty',
    FileDescription: 'Compacty Web — ручная палетизация',
    ProductName: 'Compacty',
    OriginalFilename: 'Compacty.exe',
    InternalName: 'Compacty',
  };
}

try {
  const appPaths = await packager(packagerOptions);
  for (const appPath of appPaths) {
    console.log(`Desktop package: ${appPath}`);
  }
} finally {
  rmSync(stagingDir, { recursive: true, force: true });
}
