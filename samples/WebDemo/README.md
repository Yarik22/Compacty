# Compacty Web Demo

Web-first прототип ручной палетизации: **TypeScript + Vite + Three.js + C# WASM**.
Алгоритмическое ядро `Compacty.Palletization` не переписывалось — оно собирается в
WebAssembly и вызывается из браузера через JSON-контракт sidecar-хоста. Приложение — статическая
SPA/PWA без серверной части; та же сборка упаковывается в десктоп-приложение на Electron 45
(`electron-builder`: NSIS-установщик, опциональная подпись кода и `electron-updater` для
авто-обновлений). WASM-бандл собран с полным trimming и source-generated JSON (~3,85 МБ, 15 файлов),
статика предсжата Brotli/gzip (суммарно ~1,26 МБ `.br` для сжимаемых файлов).

## Запуск

Требования:

- .NET SDK 11.0;
- рабочая нагрузка WASM: `dotnet workload install wasm-tools` (один раз);
- Node.js 20+ и npm.

```powershell
cd samples/WebDemo
npm install
npm run dev
# http://127.0.0.1:5173
```

`npm run dev` сначала выполняет чистую публикацию C# WASM (`wasm/Compacty.Wasm.csproj`):
удаляет `.wasm-publish`, `wasm/bin/Release`, `wasm/obj/Release`, публикует проект и копирует
`_framework` в `public/wasm/`, затем запускает Vite. Если WASM уже собран, можно запускать быстрее:

```powershell
npm run dev:fast
```

Production-сборка и preview:

```powershell
npm run build
npm run preview
# http://127.0.0.1:4173
```

`npm run build` пересобирает WASM, проверяет TypeScript (`tsc --noEmit`), собирает `dist/` через
Vite, затем `scripts/pwa-postbuild.mjs` генерирует `dist/sw.js`, `.br`/`.gz`-предсжатия и печатает
статистику. `npm run preview` запускает `scripts/serve-dist.mjs` — локальный статический сервер,
который отдаёт предсжатые `.br`/`.gz` по `Accept-Encoding` и корректные MIME/кэш-заголовки.
Vite использует `base: './'`, поэтому `dist/` можно размещать как с корня домена, так и в подкаталоге
(и позже открывать из Tauri/Electron). Service worker работает только в production-сборке
(`npm run build`/`npm run preview`) и требует HTTPS или `localhost`/`127.0.0.1`.

## Что умеет прототип

- **Одна база продуктов:** `public/data/sample_request.json` — 50 товаров (25 SKU × 2 экземпляра:
  12 SKU Żabka + 13 складских товаров с приближёнными реальными размерами) на двух палетах
  `1200×800×1200`; дубликаты в `items` идут подряд (подробности — `docs/PACK_SIZES.md`).
  Дополнительные наборы из web-прототипа удалены.
- **Уровни, меню и прогресс (`src/levels.ts`, `src/progress.ts`):** при запуске открывается меню
  «Сборка паллет» из 5 уровней — «Разминка» (6 товаров, 1 палета), «Витрина» (16, 1), «Срочный
  заказ» (24, 2), «Ночная поставка» (36, 2), «Полная смена» (50, 2); уровни — подмножества типов
  одной базы, следующий открывается после победы на предыдущем. Прогресс и лучшие рекорды хранятся
  в `localStorage` (`compacty-web-progress-v1`), карточки показывают сложность, статистику, статус
  «Играть/Пройден/Закрыт» и рекорд; в HUD есть бейдж `N. Название уровня` и кнопка «Уровни»;
  после победы — «Решено · открыт уровень «…»», кнопки «Следующий уровень» и «К уровням»; выход из
  незавершённой сборки — через подтверждение «Выйти к уровням?». Кнопка «Песочница · скоро» пока
  отключена (следующая итерация).
- **Понятный интерфейс:**
  - карточка текущего товара: цвет типа, название, габариты и справочный вес (без артикула);
  - прогресс-бар размещения, время, рекорд;
  - плавающего контейнера-подсказки («Можно ставить» / «Наведите на палету») нет: допустимость
    показывает сам призрак (зелёный/жёлтый/красный), недопустимый клик просто игнорируется;
  - отдельного блока ориентации и кнопки поворота нет — поворот выполняется клавишей `R`.
- **Управление:**
  - **ЛКМ** — поставить коробку (ход проверяет C# WASM `EvaluateLayout`);
  - **ПКМ** (перетаскивание) — передвинуть камеру (панорама); **ЛКМ** с перетаскиванием — вращение
    камеры, **колесо** — масштаб; правая кнопка без перетаскивания коробку не удаляет;
  - **`R`** — повернуть: перебор всех разрешённых ориентаций по кругу
    (`WDH → DWH → WHD → HWD → DHW → HDW`); в легенде показан только `R`, `Shift+R` по-прежнему
    вращает в обратную сторону; при повороте обновляются габариты в карточке товара и плавно
    меняется размер призрака;
  - **`Ctrl+Z`** или кнопка **«Отменить»** — снять последний ход; убранный товар становится текущим
    (первый неразмещённый в порядке базы) и его нужно вернуть на палету;
  - **Завершить** — активна только после размещения всех товаров уровня; конец сборки не
    автоматический: нужно нажать кнопку, чтобы увидеть счёт, результат, открыть следующий уровень и
    запустить авторасчёт; таймер останавливается в момент размещения последнего товара и
    возобновляется, если коробку убрали до завершения;
  - **Заново** — открывает окно подтверждения «Начать заново?» («Текущая сборка и прогресс будут
    сброшены») с кнопками «Отмена» и «Сбросить»; таймер на время диалога приостанавливается;
    то же подтверждение используется для «Начать заново» после финиша; **Уровни** во время
    незавершённой сборки открывает подтверждение «Выйти к уровням?» / «Выйти».
- **Механика примагничивания (`src/placement.ts`):**
  - сетка 10 мм по полу и верхушкам коробок;
  - магнитный радиус 25 мм к граням/краям палеты и соседних коробок (выравнивание левой/правой и
    передней/задней грани), приоритет — примагничивание сразу по обеим осям;
  - если позиция под курсором недопустима (пересечение, малая опора и т.п.), локальный автопоиск
    ищет ближайшую допустимую точку по граням палеты/коробок, затем кольцами сетки 10 мм (до 10
    шагов), а при отсутствии места на текущем уровне — другие уровни палеты (пол и верхушки
    коробок), выбирая ближайшую по XY;
  - при уводе курсора за палету луч пересекает плоскость пола активной палеты, и призрак прижимается
    к краю;
  - призрак плавно подтягивается к цели: зелёный — сетка, жёлтый — примагничен, красный — нельзя;
    итоговую допустимость хода проверяет **C# WASM** (`EvaluateLayout`: границы, высота, пересечения,
    опора, правила `food`/`water`/`fragile`).
- **3D-сцена Three.js:** палеты с рамками предельной высоты и подписями, коробки цветов типов,
  орбитальная камера (`OrbitControls`: перетаскивание мышью/пальцем, колесо — масштаб).
- **Финиш и рекорды:** счёт `100 × размещено + 25 × размещено` при пройденных воротах `+ 500` за
  `Solved` `− 1` за каждые полные 100 мс свыше 2 с; прогресс и рекорды по уровням хранятся в
  `localStorage` (`compacty-web-progress-v1`: `{completed, records}`). После нажатия «Завершить» C#
  WASM запускает авторасчёт по умолчанию (`SolveDefault`, Beam-4 + EMS); карточка результата
  показывает только счёт, статус (при победе — с открытым следующим уровнем), «Размещено» и «Время»
  (без строк про ворота/нарушения, авторасчёт и без переключателя отличий). Кнопки: «Следующий
  уровень» (если есть и открыт), «Показать авторасчёт», «План комплектации», «К уровням», «Начать
  заново». «Показать авторасчёт» скрывает карточку, показывает раскладку алгоритма и нижнюю панель с
  переключателем «Показать авторасчёт» / «Показать мою раскладку», переключателем «Отличия»,
  кнопками «План комплектации», «Результат» и «Начать заново».
- **Подсветка отличий (`src/diff.ts`):** после готовности авторасчёта коробки сопоставляются с
  ручной раскладкой по палете, типу (если известен), точным габаритам и положению с допуском **20 мм
  по каждой оси**; одинаковые коробки сопоставляются по месту (не по `itemId`) максимальным
  паросочетанием. Несовпавшие коробки **текущей** раскладки (ручной или автоматической — отдельные
  наборы) подсвечиваются розовым (`#f472d0` с эмиссией). В нижней панели сравнения есть
  переключатель **«Отличия»** (по умолчанию включён; сводка отличий из карточки финиша удалена); при
  выключенном переключателе коробки рисуются обычными цветами типов. В режиме сравнения нижняя
  панель остаётся видимой и для ручной, и для автоматической раскладки, а «Результат» возвращает
  карточку финиша.
- **План комплектации (`PickingPlan`) и пошаговая авто-анимация:** после готовности авторасчёта
  кнопки **«План комплектации»** в карточке финиша и нижней панели открывают пошаговый просмотр
  `pickingPlan` из ответа `SolveDefault` (если план есть в ответе). Коробки появляются по одной в
  порядке входного списка с разбиением на чанки (`maxChunkVolumeMm3`); последовательные дубликаты
  одного товара идут подряд и не разрываются между чанками, если их объём ≤ `V_chunk`. Текущая
  коробка подсвечивается тёплым бело-жёлтым (`#fff1a8`, эмиссия `#ffb020`, белые рёбра). Панель
  показывает `Шаг i / N`,
  `Чанк k · p / q`, сведения шага (`Тип · pallet (x; y; z) мм · Ш×Г×В мм`, без `Поз.`, `itemId` и
  ориентации) и заметки шага, прогресс-бар (`role="progressbar"`) и управление:
  «Назад»/«Вперёд», «Пауза»/«Авто»/«Повторить», скорость `1×/2×/4×`, «Результат». Выбора чанка и
  строки-подсказки в панели нет. При входе автоматически запускается анимация с шага 1 (1× — 1 шаг/с);
  клавиши `←`/`→`, `Пробел` (пауза/продолжить) и `Esc` (возврат к результату) продолжают работать,
  но подсказка не выводится. Ручные шаги ставят анимацию на паузу, по достижении последнего шага
  кнопка становится «Повторить» и перезапускает показ с начала. В режиме плана скрыты HUD, тулбар,
  легенда и нижняя панель; ввод сцены заблокирован (`finished`), а «Результат»/`Esc` очищают таймер и
  состояние плана и возвращают карточку финиша с ручной раскладкой.

## PWA и предсжатие

- `public/manifest.webmanifest` + иконки `public/icons/icon-192.png` и `icon-512.png` (в `index.html`
  подключены manifest, apple-touch-icon и мета-теги standalone-режима).
- `src/pwa.ts` регистрирует `sw.js` только в production-сборке.
- `scripts/pwa-postbuild.mjs` после `vite build`:
  - удаляет старые `.br`/`.gz`, считает хеш содержимого `dist/` и генерирует `dist/sw.js` с
    `CACHE_NAME = compacty-web-<hash>` и списком всех 23 файлов сборки для precache (оболочка,
    `assets/*`, `data/sample_request.json`, manifest, иконки, `wasm/_framework/*`);
  - service worker в `install` кеширует весь список и вызывает `skipWaiting()`, в `activate` удаляет
    старые кэши `compacty-web-*` и вызывает `clients.claim()`, в `fetch` отдаёт навигацию из
    `index.html`-кэша и ассеты cache-first с дозаписью в runtime-кэш;
  - сжимает 21 сжимаемый файл (`.html`, `.js`, `.css`, `.json`, `.webmanifest`, `.svg`, `.wasm`) в
    Brotli (quality 11) и gzip (level 9): исходно **4,41 МБ** → **1,26 МБ** `.br` / **1,56 МБ** `.gz`
    (оригиналы остаются рядом для серверов без предсжатия).
- `scripts/serve-dist.mjs` (`npm run preview`) поддерживает `Accept-Encoding`: сначала `.br`, затем
  `.gz`, иначе оригинал; выставляет `Content-Encoding`, `Vary: Accept-Encoding`, `Content-Type`
  (включая `application/wasm` и `application/manifest+json`) и `Cache-Control` (хешированные ассеты
  и `wasm/_framework/*` — `immutable`, `index.html`/`sw.js`/`manifest`/`data`/`dotnet.js` — `no-cache`).
  При размещении на другом статическом хостинге нужно либо настроить отдачу `.br`/`.gz` по
  `Accept-Encoding`, либо хостинг будет отдавать оригиналы (работает, но больше по сети).
- `src/pwa.ts` также вызывает `registration.update()` и при смене активного service worker
  (`controllerchange`, если страницей уже управлял старый SW) перезагружает страницу, чтобы новая
  сборка подхватилась без ручного сброса кэша.

## Десктоп-упаковка (Electron, NSIS, подпись и авто-обновление)

Tauri требует Rust-тулчейн (в окружении сборки его нет), поэтому десктоп-обёртка сделана на
Electron 45 с упаковкой через `electron-builder` 26.18.0 и обновлениями через `electron-updater`
6.8.11:

```powershell
cd samples/WebDemo
npm run desktop               # запустить уже собранный dist/ в Electron (нужен npm run build)
npm run desktop:smoke         # скрытый smoke-тест: app://, загрузка WASM/данных, проверка HUD
npm run desktop:pack          # electron-builder: папка Compacty-win32-x64 + NSIS-установщик + latest.yml
npm run desktop:update-smoke  # проверка авто-обновления на локальном update-фиде
npm run desktop:build         # полный цикл: npm run build + desktop:pack
```

**Сборка и артефакты.** `electron-builder.config.cjs` задаёт `appId: com.compacty.web`,
`productName: Compacty`, `asar: true`, `win.target = nsis (x64)` и состав приложения: `dist/` без
`sw.js`/`.br`/`.gz`, `desktop/main.cjs`, `package.json` и production-зависимость `electron-updater`
(она попадает в `app.asar/node_modules`; `three` перенесён в `devDependencies`, так как Vite
встраивает его в бандл). `scripts/package-desktop.mjs` запускает electron-builder и переименовывает
`release/win-unpacked` в `release/Compacty-win32-x64`. Артефакты (`release/` в `.gitignore`):

- `release/Compacty-win32-x64/Compacty.exe` — портативная папка (~364 МБ из-за Chromium; ASAR ~6,5 МБ
  вместе с `electron-updater` и его зависимостями);
- `release/Compacty-Setup-0.1.0.exe` — NSIS-установщик (~117 МБ / ~123 МБ decimal);
  `oneClick: false`, `perMachine: false` (установка в пользовательский каталог без прав
  администратора), выбор каталога установки, ярлыки на рабочем столе и в меню «Пуск», штатный
  деинсталлятор; поддерживается тихая установка `/S /D=<каталог>` и тихое удаление `Uninstall
  Compacty.exe /S`;
- `release/Compacty-Setup-0.1.0.exe.blockmap` (~130 КБ) и `release/latest.yml` — метаданные
  differential-обновлений и generic-фида;
- `release/Compacty-win32-x64.zip` (~153 МБ) — архив портативной папки (создаётся `tar.exe`/
  вручную при необходимости);
- `resources/app-update.yml` внутри установки/папки — конфигурация обновлений (`provider: generic`,
  `url`, `updaterCacheDirName`, при подписи — `publisherName`).

**Подпись кода.** `electron-builder` подписывает `Compacty.exe`, uninstaller и установщик через
`signtool.exe` (winCodeSign), если заданы `CSC_LINK` (путь или base64 PFX) и `CSC_KEY_PASSWORD` (или
`WIN_CSC_LINK`/`WIN_CSC_KEY_PASSWORD`). Дополнительно: `COMPACTY_PUBLISHER_NAME` (CN сертификата
через запятую для `publisherName` в `app-update.yml`), `COMPACTY_TIMESTAMP_URL` (по умолчанию
`http://timestamp.digicert.com`), `COMPACTY_REQUIRE_SIGNING=1` — сборка падает с понятной ошибкой,
если сертификат не задан. Проверено с временным самоподписанным сертификатом `CN=Compacty Test`:
подписи и timestamp присутствуют у `Compacty.exe` и установщика, `app-update.yml` получает
`publisherName: [Compacty Test]`; статус `Get-AuthenticodeSignature` — `UnknownError` (корень не
доверен), поэтому для распространения нужен доверенный сертификат подписи кода. Текущий артефакт
`release/Compacty-Setup-0.1.0.exe` подписан именно временным тестовым сертификатом.

**Авто-обновление.** `desktop/main.cjs` (только в упакованном приложении и не в smoke-режиме)
загружает `electron-updater`, использует generic-фид из `app-update.yml` или переопределяет его
через `COMPACTY_UPDATE_URL`, включает `autoDownload` и `autoInstallOnAppQuit`, через 4 с после
старта вызывает `checkForUpdates()`. Ошибки сети/фида пишутся в консоль и не мешают работе офлайн;
`COMPACTY_DISABLE_UPDATES=1` отключает проверку. При скачивании обновления показывается диалог
«Установить и перезапустить» / «Позже» (`quitAndInstall(false, true)`), скачанный установщик
проверяется по SHA-512 из `latest.yml` и подписи (если в `app-update.yml` есть `publisherName`).
Публикация обновления: поднять `version` в `package.json`, пересобрать с
`COMPACTY_UPDATE_URL=https://host/compacty/updates/`, выложить на статический хостинг `latest.yml`,
`Compacty-Setup-<version>.exe` и `.blockmap` из `release/`. `npm run desktop:update-smoke`
поднимает локальный HTTP-фид: текущий `latest.yml` → `updateAvailable: false`, подменённый
`version: 0.1.1` → `updateAvailable: true, version: "0.1.1"`; для теста в приложении есть флаг
`--update-smoke-test --smoke-out=<json>` (без скачивания и установки).

- `desktop/main.cjs` регистрирует привилегированную схему `app://bundle/` и отдаёт файлы из
  `dist/` (в упакованной версии — из `resources/app.asar`) с корректными MIME-типами
  (`application/wasm` и т.д.). Это обходит ограничения `file://` для `fetch`, ES-модулей и WASM;
  service worker в Electron не регистрируется (протокол не `http(s)`), офлайн обеспечивается самим
  ASAR. Окно 1280×900 (минимум 960×640), `contextIsolation: true`, `nodeIntegration: false`,
  `sandbox: true`, меню скрыто, `F12` — DevTools, внешние ссылки открываются в системном браузере.
- `scripts/smoke-desktop.mjs` запускает Electron со скрытым окном и `--smoke-test`: main-процесс
  ждёт загрузку приложения и пишет JSON-результат (протокол `app:`, `loadingVisible: false`,
  текущий товар `Zabka Tray`, габариты/вес, `finishDisabled: true`). Проверено для dev-Electron
  (`npm run desktop:smoke`), упакованной папки и установленного из NSIS приложения (код выхода 0).

## Архитектура

```text
samples/WebDemo/
├── wasm/
│   ├── Compacty.Wasm.csproj   # Microsoft.NET.Sdk.WebAssembly: full trim, source-gen JSON
│   └── CompactyWasm.cs        # [JSExport]: Ping, SolveDefault, EvaluateLayout
├── src/
│   ├── main.ts                # меню уровней, сессия игры, ходы/финиш/UI, diff и режим плана
│   ├── levels.ts              # 5 уровней (подмножества типов базы), сборка запроса, статистика
│   ├── progress.ts            # прогресс/рекорды уровней в localStorage (completed, records)
│   ├── placement.ts           # локальная геометрия, магнит 25 мм, автопоиск позиции/уровня
│   ├── diff.ts                # сопоставление раскладок (допуск 20 мм) и наборы отличий
│   ├── pwa.ts                 # регистрация service worker (production)
│   ├── wasm.ts                # загрузка dotnet.js и получение JSExport-методов
│   ├── scene.ts               # Three.js: палеты, коробки, призрак, raycast, подсветка, камера
│   ├── types.ts               # DTO хоста (включая PickingPlan), ориентации, цвета, утилиты
│   ├── styles.css
│   └── vite-env.d.ts
├── desktop/
│   ├── main.cjs               # Electron main: app://bundle, окно, безопасность, авто-обновление, smoke
│   └── icon.ico               # иконка Windows-приложения (из PNG-иконки)
├── scripts/
│   ├── build-wasm.mjs         # чистая публикация WASM + копирование _framework в public/wasm
│   ├── pwa-postbuild.mjs      # dist/sw.js (precache), .br/.gz-предсжатие, статистика
│   ├── serve-dist.mjs         # preview-сервер dist с Accept-Encoding и MIME
│   ├── smoke-desktop.mjs      # скрытая проверка Electron-приложения (dev)
│   ├── smoke-update.mjs       # локальный update-фид и проверка поиска обновлений
│   └── package-desktop.mjs    # electron-builder: папка + NSIS-установщик + latest.yml
├── electron-builder.config.cjs # appId, files, NSIS, подпись, generic publish
├── public/
│   ├── data/sample_request.json   # единственная база продуктов
│   ├── icons/icon-192.png, icon-512.png
│   ├── favicon.svg
│   └── manifest.webmanifest
├── index.html
├── package.json / package-lock.json
├── tsconfig.json / vite.config.ts
└── .gitignore
```

### Как работает C# WASM

- `wasm/Compacty.Wasm.csproj` ссылается на `src/Compacty.Palletization` и подключает исходники
  JSON-контракта из `src/Compacty.Palletization.Host` (`HostContract.cs`, `HostDtos.cs`,
  `HostResponseDtos.cs`, `HostJsonContext.cs`, `HostMapping.cs`, `HostManualLayout.cs`,
  `HostParsing.cs`, `HostRequestParsing.cs`, `HostProtocolException.cs`; без `Program.cs`/`HostCli.cs`/
  `HostSerialization.cs`/`HostOptimizer.cs`) как связанные `Compile`-файлы. Так сохраняется один
  источник истины для JSON-контракта без ссылки на Exe-проект хоста; `HostOptimizer.cs` (выбор
  нестандартных стратегий/генераторов) используется только sidecar-хостом и в WASM не входит.
- JSON-контракт хоста переведён на source-generated `System.Text.Json`: `HostJsonContext`
  (`JsonSerializerContext`) покрывает `SolveRequestDto`, `ManualLayoutDto` и типизированные DTO
  ответа (`HostResponseDtos.cs`), а `HostJson` пишет компактный/`--pretty` JSON через
  `Utf8JsonWriter` с `UnsafeRelaxedJsonEscaping`. Reflection-based сериализация в WASM отключена
  (`JsonSerializerIsReflectionEnabledByDefault=false`); тот же код использует и sidecar-хост.
- `wasm/Compacty.Wasm.csproj` собирается с `PublishTrimmed=true`, `TrimMode=full`,
  `InvariantGlobalization=true`, `StackTraceSupport=false`, `WasmEnableSIMD=false` и отключёнными
  EventSource/Metrics/MetadataUpdater/Debugger — `_framework` содержит 15 файлов общим размером
  ~3,85 МБ.
- `[JSExport]`-методы `CompactyWasm`: `Ping()`, `SolveDefault(requestJson)` (авторасчёт по умолчанию —
  Beam-4 + EMS), `EvaluateLayout(requestJson, layoutJson)`. Варианты стратегий/генераторов в
  web-сборку не входят.
- `npm run build:wasm` запускает `scripts/build-wasm.mjs`: очищает `.wasm-publish` и Release-выходы
  `wasm/bin`, `wasm/obj`, выполняет `dotnet publish -c Release -o .wasm-publish`, затем переносит
  `wwwroot/_framework/*` в `public/wasm/_framework/` (без `.br`/`.gz` — их создаёт postbuild для
  `dist/`). Очистка обязательна, чтобы старые хешированные ассеты не расходились с манифестом
  `dotnet.js`.
- `src/wasm.ts` динамически импортирует `./wasm/_framework/dotnet.js`, вызывает `dotnet.create()`,
  получает `getAssemblyExports('Compacty.Wasm')` и возвращает `CompactyWasm`.

### Ограничения прототипа

- Основную часть оставшихся ~3,85 МБ занимают нативный runtime (~1,48 МБ) и `System.Private.CoreLib`
  (~1,28 МБ); по сети с Brotli передаётся ~1,26 МБ (плюс `index.html` и `sw.js`).
- Electron-сборка значительно больше web-версии (~364 МБ папка, ~117 МБ установщик, ~153 МБ zip)
  из-за Chromium; собран Windows x64-установщик. Доверенный сертификат подписи кода и хостинг
  update-фида в репозиторий не входят (текущий установщик подписан временным самоподписанным
  сертификатом); для другой ОС/архитектуры нужна отдельная настройка `electron-builder`.
- Песочница (свободный выбор товара, удаление произвольной коробки, без таймера/счёта), текстуры
  коробок и low-poly складской фон с динамикой пока не реализованы — это следующие итерации
  (дизайн-дефолты зафиксированы в ADR-061).
- Это отдельный прототип; `docs/ALGORITHMS.md` не изменялся.

## Проверка

```powershell
npm run build
npm run preview
```

Ожидаемо: `dotnet publish` собирает `Compacty.Wasm` (15 файлов `_framework`, ~3,85 МБ), `tsc --noEmit`
проходит, `vite build` пишет `dist/`, postbuild печатает `sw.js precaches 23 files` и
`Precompressed 21 files: raw 4.41 MB -> br 1.26 MB, gz 1.56 MB`. Проверено в Node-смоуке (`Ping →
pong`, `SolveDefault(sample_request) → Solved 50/50` (7 чанков, дубликаты не разрываются),
`EvaluateLayout` и ошибки протокола) и в
браузере (preview): service worker активен, кэш `compacty-web-*` содержит 23 URL, повторное открытие
страницы при остановленном сервере работает офлайн; HTTP-ответы отдаются с `Content-Encoding: br`
(Brotli) и `gzip`; проверены меню из 5 уровней (1 открыт, 4 закрыты, прогресс/рекорды после
перезагрузки, «Песочница · скоро» disabled), прохождение «Разминки» 6/6 → 1250 очков → «Витрина» 0/16,
подтверждение «Выйти к уровням?», «Полная смена» 50/50 → 6750 очков; примагничивание и автопоиск,
поворот `R`/`Shift+R`, отмена/удаление последней коробки `Ctrl+Z` и кнопкой «Отменить», панорама
камеры ПКМ (перетаскивание, клик ПКМ коробку не удаляет), легенда с `ПКМ — передвинуть камеру` и
`Ctrl+Z — убрать коробку`, подтверждение сброса с паузой таймера, активация «Завершить» после
размещения всех товаров уровня, отсутствие автозавершения, финиш по кнопке, авторасчёт,
переключение раскладок и подсветка отличий (розовые коробки на ручной/автоматической стороне,
переключатель «Отличия» в нижней панели; алгоритм `diff.ts` проверен синтетическими кейсами: сдвиг
20/21 мм, тип/габариты/палета, перестановка `itemId`, дубликаты, лишние коробки); режим плана
комплектации проверен в браузере: автозапуск анимации, пауза без продвижения, «Назад»/«Вперёд»,
скорость `1×/2×/4×`, клавиши `←`/`→`/`Пробел`/`Esc`, «Повторить» с шага 1 после последнего шага,
прогресс и `aria-valuenow` 4→100 %, возврат к карточке финиша кнопкой «Результат» и `Esc`, сброс
контролов; карточка финиша содержит только счёт, статус, «Размещено», «Время» и кнопки; панель
плана — без выбора чанка и строки-подсказки, сведения шага в формате
`Тип · pallet (x; y; z) мм · Ш×Г×В мм`; нижняя панель сравнения не менялась; ошибок консоли нет;
плавающий контейнер подсказки отсутствует; `dotnet test` — 170/170 (Debug/Release). Для десктопа
проверено: `npm run desktop:smoke` (dev-Electron: `menuVisible:true`, 5 уровней, 1 открыт / 4
закрыты, `sandboxDisabled:true`), `npm run desktop:pack` (electron-builder 26.18.0: папка `release/Compacty-win32-x64`,
NSIS-установщик `release/Compacty-Setup-0.1.0.exe` ~117 МБ, `.blockmap` и `latest.yml`), smoke
упакованного `release/Compacty-win32-x64/Compacty.exe --smoke-test` (код 0, `app://`, WASM и данные
из ASAR), подпись временным самоподписанным сертификатом (Authenticode-подписи и timestamp у
`Compacty.exe` и установщика, `publisherName: [Compacty Test]` в `app-update.yml`), тихая установка
NSIS `/S /D=<temp>` и smoke установленного `Compacty.exe --smoke-test` (код 0), тихое удаление
`Uninstall Compacty.exe /S` (каталог удалён), `npm run desktop:update-smoke` (текущий фид → нет
обновлений; `version: 0.1.1` → `updateAvailable: true`), а также `COMPACTY_REQUIRE_SIGNING=1` без
сертификата (ранняя ошибка, код 1).
