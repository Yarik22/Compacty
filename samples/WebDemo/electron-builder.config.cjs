'use strict';

const updateUrl = process.env.COMPACTY_UPDATE_URL || 'https://updates.compacty.invalid/';
const requireSigning = process.env.COMPACTY_REQUIRE_SIGNING === '1';
const timestampServer = process.env.COMPACTY_TIMESTAMP_URL || 'http://timestamp.digicert.com';
const publisherName = process.env.COMPACTY_PUBLISHER_NAME;

const signtoolOptions = {
  rfc3161TimeStampServer: timestampServer,
  timeStampServer: timestampServer,
};

if (publisherName) {
  signtoolOptions.publisherName = publisherName
    .split(',')
    .map((name) => name.trim())
    .filter(Boolean);
}

module.exports = {
  appId: 'com.compacty.web',
  productName: 'Compacty',
  copyright: 'Compacty',
  directories: {
    output: 'release',
    buildResources: 'desktop',
  },
  files: [
    'dist/**/*',
    '!dist/sw.js',
    '!dist/**/*.br',
    '!dist/**/*.gz',
    'desktop/main.cjs',
    'package.json',
  ],
  asar: true,
  npmRebuild: false,
  buildDependenciesFromSource: false,
  win: {
    icon: 'desktop/icon.ico',
    target: [
      {
        target: 'nsis',
        arch: ['x64'],
      },
    ],
    artifactName: 'Compacty-Setup-${version}.${ext}',
    forceCodeSigning: requireSigning,
    signtoolOptions,
  },
  nsis: {
    oneClick: false,
    perMachine: false,
    allowToChangeInstallationDirectory: true,
    createDesktopShortcut: true,
    createStartMenuShortcut: true,
    shortcutName: 'Compacty',
    uninstallDisplayName: 'Compacty',
    deleteAppDataOnUninstall: false,
    artifactName: 'Compacty-Setup-${version}.${ext}',
  },
  linux: {
    icon: 'desktop/icon.png',
    category: 'Game',
    executableName: 'compacty',
    syncDesktopName: true,
    artifactName: 'Compacty-${version}-${arch}.${ext}',
    target: [
      {
        target: 'AppImage',
        arch: ['x64'],
      },
    ],
  },
  publish: [
    {
      provider: 'generic',
      url: updateUrl,
    },
  ],
};
