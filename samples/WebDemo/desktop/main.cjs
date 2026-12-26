const { app, BrowserWindow, Menu, dialog, protocol, shell } = require('electron');
const fs = require('node:fs');
const path = require('node:path');

const APP_SCHEME = 'app';
const APP_HOST = 'bundle';
const APP_ORIGIN = `${APP_SCHEME}://${APP_HOST}`;
const SMOKE = process.argv.includes('--smoke-test');
const UPDATE_SMOKE = process.argv.includes('--update-smoke-test');
const smokeOutArg = process.argv.find((arg) => arg.startsWith('--smoke-out='));
const SMOKE_OUT = smokeOutArg
  ? smokeOutArg.slice('--smoke-out='.length)
  : process.env.COMPACTY_SMOKE_OUT || '';

// Chromium disables software WebGL by default; allow the bundled SwiftShader fallback so the 3D
// scene still starts on Linux without a usable GPU (VMs, remote desktops, headless CI).
if (process.platform === 'linux') {
  app.commandLine.appendSwitch('enable-unsafe-swiftshader');
  if (SMOKE) {
    // Xvfb smoke runs have no GPU, so force the software ANGLE backend deterministically.
    app.commandLine.appendSwitch('use-gl', 'angle');
    app.commandLine.appendSwitch('use-angle', 'swiftshader');
    app.commandLine.appendSwitch('ignore-gpu-blocklist');
  }
}

const MIME_TYPES = {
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

let smokeFinished = false;

function writeSmokeResult(payload) {
  const text = JSON.stringify(payload);
  if (SMOKE_OUT) {
    try {
      fs.writeFileSync(SMOKE_OUT, text, 'utf8');
    } catch (error) {
      console.error('Failed to write smoke result:', error);
    }
  }
  console.log(text);
}

function finishSmoke(ok, details) {
  if (smokeFinished) {
    return;
  }
  smokeFinished = true;
  writeSmokeResult({ ok, ...details });
  setTimeout(() => app.exit(ok ? 0 : 1), 50);
}

protocol.registerSchemesAsPrivileged([
  {
    scheme: APP_SCHEME,
    privileges: {
      standard: true,
      secure: true,
      supportFetchAPI: true,
      corsEnabled: true,
      stream: true,
    },
  },
]);

function getDistDir() {
  return path.join(app.getAppPath(), 'dist');
}

function textResponse(body, status, contentType) {
  return new Response(body, {
    status,
    headers: { 'Content-Type': contentType ?? 'text/plain; charset=utf-8' },
  });
}

function registerAppProtocol() {
  const distDir = getDistDir();
  const distPrefix = distDir.endsWith(path.sep) ? distDir : distDir + path.sep;

  protocol.handle(APP_SCHEME, async (request) => {
    try {
      const url = new URL(request.url);
      if (url.hostname !== APP_HOST) {
        return textResponse('Not Found', 404);
      }
      let pathname = decodeURIComponent(url.pathname);
      if (!pathname || pathname === '/') {
        pathname = '/index.html';
      }
      const relativePath = pathname.replace(/^\/+/, '');
      let filePath = path.resolve(distDir, relativePath);
      if (filePath !== distDir && !filePath.startsWith(distPrefix)) {
        return textResponse('Not Found', 404);
      }
      if (!fs.existsSync(filePath)) {
        if (!path.extname(relativePath)) {
          filePath = path.join(distDir, 'index.html');
        } else {
          return textResponse('Not Found', 404);
        }
      }
      let stat = await fs.promises.stat(filePath);
      if (stat.isDirectory()) {
        filePath = path.join(filePath, 'index.html');
        if (!fs.existsSync(filePath)) {
          return textResponse('Not Found', 404);
        }
        stat = await fs.promises.stat(filePath);
      }
      if (!stat.isFile()) {
        return textResponse('Not Found', 404);
      }
      const data = await fs.promises.readFile(filePath);
      const contentType = MIME_TYPES[path.extname(filePath).toLowerCase()] ?? 'application/octet-stream';
      return new Response(new Uint8Array(data), {
        status: 200,
        headers: {
          'Content-Type': contentType,
          'Content-Length': String(data.length),
          'Cache-Control': 'no-cache',
        },
      });
    } catch (error) {
      console.error('Protocol handler error:', error);
      return textResponse('Internal Error', 500);
    }
  });
}

async function runSmoke(win) {
  const consoleErrors = [];
  win.webContents.on('console-message', (event) => {
    const level = String(event.level ?? '').toLowerCase();
    if (level.includes('error') || level === '3') {
      consoleErrors.push(String(event.message ?? '').slice(0, 400));
    }
  });
  win.webContents.once('did-finish-load', async () => {
    try {
      for (let attempt = 0; attempt < 120; attempt++) {
        const state = await win.webContents.executeJavaScript(`(() => {
          const loading = document.getElementById('loading');
          const menu = document.getElementById('menu-overlay');
          const cards = [...document.querySelectorAll('.level-card')];
          return {
            title: document.title,
            protocol: window.location.protocol,
            loadingVisible: !!loading && loading.classList.contains('visible'),
            loadingText: document.getElementById('loading-text')?.textContent ?? '',
            menuVisible: !!menu && menu.classList.contains('visible'),
            levels: cards.map((card) => card.querySelector('.level-title')?.textContent ?? ''),
            enabledLevels: cards.filter((card) => !card.disabled).length,
            lockedLevels: cards.filter((card) => card.disabled).length,
            summary: document.getElementById('menu-summary')?.textContent ?? '',
            sandboxDisabled: document.getElementById('sandbox-btn')?.disabled ?? null,
          };
        })()`);
        if (!state.loadingVisible && state.menuVisible && state.levels.length > 0) {
          finishSmoke(true, state);
          return;
        }
        await new Promise((resolve) => setTimeout(resolve, 250));
      }
      const loadingText = await win.webContents.executeJavaScript(
        `document.getElementById('loading-text')?.textContent ?? ''`,
      );
      finishSmoke(false, {
        error: 'timeout waiting for application load',
        loadingText,
        consoleErrors: consoleErrors.slice(-5),
      });
    } catch (error) {
      finishSmoke(false, {
        error: String(error && error.stack ? error.stack : error),
        consoleErrors: consoleErrors.slice(-5),
      });
    }
  });
}

function createWindow() {
  const iconPath = path.join(getDistDir(), 'icons', 'icon-512.png');
  const win = new BrowserWindow({
    width: 1280,
    height: 900,
    minWidth: 960,
    minHeight: 640,
    center: true,
    show: false,
    backgroundColor: '#0b1018',
    title: 'Compacty Web — ручная палетизация',
    icon: fs.existsSync(iconPath) ? iconPath : undefined,
    autoHideMenuBar: true,
    webPreferences: {
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: true,
    },
  });

  win.setMenuBarVisibility(false);
  win.once('ready-to-show', () => {
    if (!SMOKE && !UPDATE_SMOKE) {
      win.show();
    }
  });
  win.webContents.setWindowOpenHandler(({ url }) => {
    if (url.startsWith('https://') || url.startsWith('http://')) {
      void shell.openExternal(url);
    }
    return { action: 'deny' };
  });
  win.webContents.on('will-navigate', (event, url) => {
    if (!url.startsWith(`${APP_ORIGIN}/`)) {
      event.preventDefault();
    }
  });
  win.webContents.on('before-input-event', (event, input) => {
    if (input.type === 'keyDown' && input.key === 'F12') {
      win.webContents.toggleDevTools();
      event.preventDefault();
    }
  });
  win.webContents.on('did-fail-load', (_event, code, description, url) => {
    console.error('Failed to load:', code, description, url);
    if (SMOKE) {
      finishSmoke(false, { error: `did-fail-load ${code} ${description}` });
    }
  });

  win.loadURL(`${APP_ORIGIN}/index.html`);
  if (SMOKE) {
    void runSmoke(win);
  }
  return win;
}

function configureUpdater(autoUpdater) {
  const overrideUrl = process.env.COMPACTY_UPDATE_URL;
  if (overrideUrl) {
    autoUpdater.setFeedURL({ provider: 'generic', url: overrideUrl });
  }
}

async function runUpdateSmoke() {
  let autoUpdater;
  try {
    ({ autoUpdater } = require('electron-updater'));
  } catch (error) {
    finishSmoke(false, { error: `electron-updater unavailable: ${error && error.message ? error.message : error}` });
    return;
  }

  const timeout = setTimeout(() => {
    finishSmoke(false, { error: 'timeout waiting for update check' });
  }, 20000);

  const done = (ok, details) => {
    clearTimeout(timeout);
    finishSmoke(ok, details);
  };

  try {
    configureUpdater(autoUpdater);
    autoUpdater.autoDownload = false;
    autoUpdater.autoInstallOnAppQuit = false;
    autoUpdater.once('update-available', (info) => {
      done(true, { updateAvailable: true, version: info && info.version ? info.version : null });
    });
    autoUpdater.once('update-not-available', (info) => {
      done(true, { updateAvailable: false, version: info && info.version ? info.version : null });
    });
    autoUpdater.once('error', (error) => {
      done(false, { error: error && error.message ? error.message : String(error) });
    });
    await autoUpdater.checkForUpdates();
  } catch (error) {
    done(false, { error: error && error.message ? error.message : String(error) });
  }
}

function initAutoUpdate(win) {
  if (SMOKE || UPDATE_SMOKE || !app.isPackaged || process.env.COMPACTY_DISABLE_UPDATES === '1') {
    return;
  }

  let autoUpdater;
  try {
    ({ autoUpdater } = require('electron-updater'));
  } catch (error) {
    console.warn('Auto-update unavailable:', error && error.message ? error.message : error);
    return;
  }

  configureUpdater(autoUpdater);
  autoUpdater.autoDownload = true;
  autoUpdater.autoInstallOnAppQuit = true;

  autoUpdater.on('error', (error) => {
    console.warn('Auto-update error:', error && error.message ? error.message : error);
  });
  autoUpdater.on('update-available', (info) => {
    console.log(`Update available: ${info && info.version ? info.version : ''}`);
  });
  autoUpdater.on('update-not-available', () => {
    console.log('No updates available');
  });
  autoUpdater.on('update-downloaded', (info) => {
    const options = {
      type: 'info',
      buttons: ['Установить и перезапустить', 'Позже'],
      defaultId: 0,
      cancelId: 1,
      noLink: true,
      title: 'Обновление Compacty',
      message: `Доступна версия ${info && info.version ? info.version : ''}`,
      detail: 'Обновление загружено. Перезапустить приложение и установить его сейчас?',
    };
    const dialogPromise =
      win && !win.isDestroyed()
        ? dialog.showMessageBox(win, options)
        : dialog.showMessageBox(options);
    dialogPromise
      .then(({ response }) => {
        if (response === 0) {
          setImmediate(() => autoUpdater.quitAndInstall(false, true));
        }
      })
      .catch((error) => {
        console.warn('Failed to show update dialog:', error && error.message ? error.message : error);
      });
  });

  setTimeout(() => {
    autoUpdater.checkForUpdates().catch((error) => {
      console.warn('Update check failed:', error && error.message ? error.message : error);
    });
  }, 4000);
}

app.whenReady().then(() => {
  app.setAppUserModelId('com.compacty.web');
  Menu.setApplicationMenu(null);
  registerAppProtocol();

  if (UPDATE_SMOKE) {
    void runUpdateSmoke();
    return;
  }

  const win = createWindow();
  initAutoUpdate(win);

  app.on('activate', () => {
    if (BrowserWindow.getAllWindows().length === 0) {
      createWindow();
    }
  });
});

app.on('window-all-closed', () => {
  if (process.platform !== 'darwin') {
    app.quit();
  }
});
