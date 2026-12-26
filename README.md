# Compacty — палетизация товаров в 3D

[![CI](https://github.com/Yarik22/Compacty/actions/workflows/ci.yml/badge.svg)](https://github.com/Yarik22/Compacty/actions/workflows/ci.yml)
[![Deploy Web/PWA](https://github.com/Yarik22/Compacty/actions/workflows/pages.yml/badge.svg)](https://github.com/Yarik22/Compacty/actions/workflows/pages.yml)
[![Release](https://github.com/Yarik22/Compacty/actions/workflows/release.yml/badge.svg)](https://github.com/Yarik22/Compacty/actions/workflows/release.yml)

**Compacty** — алгоритмическое ядро трёхмерной палетизации на C#/.NET и web-first приложение для ручной и автоматической укладки коробок на паллеты.

| | |
|---|---|
| **Веб-версия (PWA)** | [yarik22.github.io/Compacty](https://yarik22.github.io/Compacty/) |
| **Десктоп** | [Windows (NSIS, ~117 МБ)](https://github.com/Yarik22/Compacty/releases/download/v0.1.2/Compacty-Setup-0.1.2.exe) · [Linux (AppImage, ~122 МБ)](https://github.com/Yarik22/Compacty/releases/download/v0.1.2/Compacty-0.1.2-x86_64.AppImage) · [все релизы](https://github.com/Yarik22/Compacty/releases) |
| **Документация** | [Архитектура](docs/ARCHITECTURE.md) · [Алгоритмы](docs/ALGORITHMS.md) · [ADR](docs/DECISIONS.md) · [Roadmap](docs/ROADMAP.md) |

> **Статус:** MVP реализован; **207/207** тестов проходят в Debug и Release; CI, деплой на GitHub Pages и релиз `v0.1.2` (Windows + Linux) проходят успешно. История итераций и подробные отчёты о проверках — в [docs/ROADMAP.md](docs/ROADMAP.md), [docs/DECISIONS.md](docs/DECISIONS.md) и [samples/WebDemo/README.md](samples/WebDemo/README.md).

## Возможности

### Ядро палетизации

- **C# / .NET 11** (`net11.0`), без внешних зависимостей; nullable, `TreatWarningsAsErrors`, детерминированная сборка.
- Целочисленные миллиметры, точные рациональные метрики (`Ratio`), 6 вариантов ориентации, обязательная опора, допуски границ и высоты.
- Одна или несколько палет собственных размеров; по умолчанию 1200×800×1800 мм.
- Правила `food` (ничего сверху), `water` (не на `water`), `fragile` (только вертикально) — в оптимизаторах, валидаторе и sidecar-хосте.
- Стратегия по умолчанию — `SurfaceAwareOptimizer` + EMS: чанковая сборка снизу вверх, авто-ориентации `WDH`/`DWH`, метрики `SurfaceQuality`. Явно доступны `BeamSearchOptimizer`, `GreedyExtremePointsOptimizer`, `LayerBasedOptimizer`.
- Валидация, оценка (Free Space, периметр, верхняя поверхность, баланс), статусы `Solved`, `SolvedBelowTolerance`, `PartiallyPlacedBelowTolerance`, `InvalidInput`, `Cancelled`, план комплектации чанками.
- **Sidecar-хост** с JSON-контрактом (source-generated `System.Text.Json`) для интеграции из любого стека.

### WebDemo (PWA + Electron)

- Ручная укладка в 3D (Three.js): сетка 10 мм, магнит 25 мм, автопоиск места, призрак с причиной запрета, стрелки ориентации, подсветка отличий ручной и автоматической раскладок.
- 9 уровней-отделов (от 10 до 150 товаров, 1–2 палеты), прогресс и рекорды, дашборд «Следующие», счёт с бонусом за качество укладки.
- Песочница: 1–2 палеты трёх стандартов, выбор товаров из каталога (70 типов, до 200 шт.) или случайный набор, удаление произвольной коробки, «Новый набор».
- Автораскладка `SolveDefault` (C# WASM, `PublishTrimmed`, `_framework` 15 файлов ~4,1 МБ) и пошаговая анимация плана комплектации.
- Процедурный визуал и звук без внешних ассетов: склад с крышей, стеллажами, конвейером и погрузчиком; WebAudio-эффекты и спокойная фоновая музыка с отдельными тумблерами.
- PWA: офлайн-режим (precache 23 файлов), `.br`/`.gz`-предсжатие, standalone-режим.
- Мобильный layout, онбординг, доступность (focus trap, ARIA), «Меньше движения», жесты для сенсорных экранов.

### Десктоп (Electron 45)

- **Windows x64:** NSIS-установщик (выбор каталога, ярлыки, деинсталлятор) и портативная папка; опциональная подпись кода (`CSC_LINK`/`CSC_KEY_PASSWORD`).
- **Linux x64:** один самодостаточный `AppImage` (`.desktop`, иконка, `latest-linux.yml`).
- Автообновление через `electron-updater` (generic-фид, `latest.yml` / `latest-linux.yml`).
- Протокол `app://bundle/` (файлы из `dist/`/ASAR), `contextIsolation`, `sandbox`, без `nodeIntegration`.

## Быстрый старт

**Требования:** .NET SDK 11.0 (проверено на 11.0.101), Node.js 20+ и npm — для WebDemo, рабочая нагрузка WASM (`dotnet workload install wasm-tools` — один раз).

### Ядро

```powershell
dotnet build Compacty.slnx
dotnet test Compacty.slnx -c Debug
dotnet test Compacty.slnx -c Release
```

### WebDemo

```powershell
cd samples/WebDemo
npm install
npm run dev        # WASM + Vite: http://127.0.0.1:5173
npm run build      # WASM + tsc + Vite + PWA precache и .br/.gz
npm run preview    # прод-сервер dist: http://127.0.0.1:4173
```

`npm run dev:fast` запускает только Vite, если WASM уже собран.

## Использование ядра

```csharp
using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;

var types = new[]
{
    new ItemType(new ItemTypeId("box"), new Size3(600, 400, 500), OrientationSet.All),
};
var items = Enumerable.Range(1, 8)
    .Select(i => new Item(new ItemId($"box-{i}"), new ItemTypeId("box")))
    .ToArray();
var settings = new PalletizationSettings(
    new SupportSettings(Ratio.One, Ratio.Zero),
    new BoundarySettings(overhangToleranceMm: 0, heightToleranceMm: 0),
    new ToleranceGates(perimeterMax: null, topDeviationMax: null, topEpsilonMm: 0),
    new ChunkSettings(maxChunkVolumeMm3: 500_000_000));

// Pallets = null → одна палета по умолчанию; Rules = null → RuleSet.Default.
var result = new PalletizationEngine().Solve(new PalletizationRequest(types, items, settings));

Console.WriteLine($"{result.Status}: {result.Evaluation?.PlacedCount}/{items.Length}");
// Solved: 8/8 — коробки 600×400×500 точно заполняют палету 1200×800×1000 (2×2×2).
```

Публичная точка входа — `PalletizationEngine.Solve(PalletizationRequest?, CancellationToken)`. Конвейер: проверка входа → `IPlacementOptimizer` → `FinalLayout` (все палеты, включая пустые) → `INoteRule` → независимый `LayoutValidator` → `LayoutAnalyzer` → `EvaluationPolicy` → `PickingPlanner`. Ожидаемые ошибки не бросаются исключениями: вход возвращает `InvalidInput` с `InputErrors`, отмена — `Cancelled`. Можно передать собственный `IPlacementOptimizer` и/или `RuleSet`.

### Модель и допущения

- Товары — прямоугольные параллелепипеды; экземпляр (`ItemId`) и тип (`ItemTypeId`) различаются. Ориентация — 6 вариантов распределения габаритов по осям (совпадающие стороны не различаются); «вверх ногами» не различается.
- **Опора обязательна:** `A_supp / A_base ≥ MinSupportRatio − SupportTolerance`; центр масс не проверяется; нависание за палету опорой не считается.
- **Допуски:** `OverhangToleranceMm` — на каждую из четырёх горизонтальных сторон, `HeightToleranceMm` — на превышение `Hmax` (0 — запрет). Касание и зазоры разрешены. Прокладки — информационные пометки, не геометрия.
- **Палеты:** по умолчанию 1200×800×1800 мм; можно передать несколько палет со своими размерами и высотой. Используются все переданные палеты; пустые остаются в результате, но исключаются из ворот, баланса и агрегатов.
- **Метрики:** Perimeter Deviation (худшая из 4 сторон), Top Surface Deviation (доля площади с провалом глубже `ε_top`), Free Space = `1 − V_товаров / V_габарита`; Compactness не вводится.
- **Иерархия:** жёсткие ограничения → число размещённых → ворота (Perimeter ≤ `ε_p`, Top ≤ `ε_t` по каждой используемой палете) → дисбаланс → Free Space худшей палеты → tie-break. При непройденных воротах возвращается лучшая раскладка со статусом `SolvedBelowTolerance` / `PartiallyPlacedBelowTolerance` и списком нарушений.
- Последовательность товаров фиксирована; общий поток чанков по `V_chunk`; неразмещённые пропускаются; рост высоты — мягкое требование «снизу вверх, без башен».
- Ориентир по времени: 100–300 товаров, ответ до 10 секунд, без anytime-режима.

Закрытые вопросы Q-01…Q-15 и ADR — в [docs/DECISIONS.md](docs/DECISIONS.md); формальная постановка и метрики — в [docs/ALGORITHMS.md](docs/ALGORITHMS.md).

## Sidecar-хост (JSON-контракт)

`src/Compacty.Palletization.Host/` — консольное .NET-приложение, принимающее JSON-запрос и возвращающее JSON-ответ тем же кодом ядра и контракта, что использует WASM-мост WebDemo.

```powershell
dotnet run --project src/Compacty.Palletization.Host -- request.json response.json --pretty
dotnet run --project src/Compacty.Palletization.Host -- request.json response.json --layout layout.json --pretty
```

Режим `--stdio` (построчный JSON для интеграции как процесса, синтаксис перенаправления — POSIX-оболочка):

```bash
dotnet run --project src/Compacty.Palletization.Host -- --stdio --optimizer beam:4 --generator ems < request.json > response.json
```

- `--optimizer`: `surface-aware`/`surface` (по умолчанию), `beam[:N]`, `greedy`, `layer`.
- `--generator`: `ems` (по умолчанию) или `ep`; выбранная стратегия возвращается в ответе как `optimizer` (`{id, beamWidth}`), при `--layout` — `null`.
- Обычный ответ: `ok: true` + `finalLayout`/`evaluation`/`unplaced`/`pickingPlan`/`diagnostics`; ошибки входа движка — `ok: true`, `status: "InvalidInput"`, `inputErrors`; нарушения ручного хода — в `evaluation.violations`.
- Протокольные ошибки — `ok: false` с кодом `InvalidJson` / `InvalidRequest` / `InternalError`.
- Подробности контракта — в [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) (§15).

## WebDemo

`samples/WebDemo/` — статическая SPA с ручной палетизацией. Ядро `Compacty.Palletization` не переписывалось: оно собирается в WebAssembly (`Microsoft.NET.Sdk.WebAssembly`) и вызывается через `[JSExport]`-мост `CompactyWasm` (`Ping`, `SolveDefault`, `EvaluateLayout`). Серверные API не используются; та же сборка упаковывается в Electron.

### Уровни, песочница и автораскладка

- **База продуктов:** `public/data/sample_request.json` — 70 уникальных типов (включая 20 малых), габариты и справочные веса — в [docs/PACK_SIZES.md](docs/PACK_SIZES.md).
- **9 уровней-отделов:** «Хлебный отдел» 10 товаров, «Молочный» 16, «Напитки» 24, «Пиво и снеки» 32 (1 палета); «Бакалея» 44, «Кондитерский» 60, «Бытовая химия» 80, «Вечерний заказ» 108, «Центральный склад» 150 (2 палеты). Уровни открываются последовательно, прогресс и рекорды хранятся в `localStorage` (`compacty-web-progress-v1`).
- **Счёт:** `round(placed × (20 + 200·Q)) + 500` при `Solved`, где `Q` учитывает промежутки между товарами (жёсткий множитель), заполненность, края, ровность верха и баланс палет. Время на очки не влияет и остаётся таймером в HUD.
- **Песочница:** 1–2 палеты трёх стандартов (Европаллета 1200×800×1800, EUR 2 1200×1000×1800, половина 600×800×1500), ручной выбор товаров (до 200 шт.) или случайный набор (1–30 типов, разброс размеров 0–100%); без таймера, очков и рекордов. Доступны выбор любого оставшегося типа в панели «Товары», режим «Удалить» с возвратом потерявших опору коробок и «Новый набор».
- **Автораскладка:** `SolveDefault` (`SurfaceAwareOptimizer` + EMS) с лоадером расчёта и планом комплектации; `npm run verify:auto-layout` проверяет 9 уровней по порогам V1 (`MaxDropMm ≤ 150`, `worstTopDeviation(ε=50) ≤ 0.10`, `lateralGapRatio ≤ 3%`, `fill ≥ 80%`) с документированными исключениями для `bakery`, `drinks`, `beer-snacks`.
- **Сравнение раскладок:** после финиша доступен план комплектации с пошаговой анимацией и подсветка отличий ручной и автоматической раскладок (допуск 20 мм).
- **Визуал и звук:** процедурные текстуры, склад с крышей, стеллажами, доками, конвейером и погрузчиком, тени и туман; WebAudio-эффекты без файлов и процедурная фоновая музыка. Тумблеры в футере меню: «Меньше движения» (`compacty-web-motion-v1`), «Звук» (`compacty-web-sound-v1`), «Музыка» (`compacty-web-music-v1`).

### Управление

| Действие | Мышь и клавиатура | Сенсорный экран |
|---|---|---|
| Поставить коробку | ЛКМ по палете | Короткий тап по коробке или призраку |
| Двигать призрак | Наведение мыши (магнит 25 мм, автопоиск) | Перетаскивание коробки или призрака |
| Вращать камеру | ЛКМ с перетаскиванием | Один палец вне коробки/призрака |
| Двигать камеру | `W`/`A`/`S`/`D` в ограниченной области (ПКМ отключена) | Два пальца (панорама) |
| Масштаб | Колесо мыши | Щипок двумя пальцами |
| Повернуть коробку | `R` (обратно — `Shift+R`) | Кнопка «Повернуть» |
| Убрать последнюю коробку | `Ctrl+Z` или «Отменить» | Кнопка «Отменить» |

В режиме плана комплектации: `←`/`→` — шаги, `Пробел` — пауза/продолжить, `Esc` — выход. Призрак бывает зелёным (сетка), жёлтым (примагничен) и красным (нельзя); для красного показывается причина запрета.

### PWA и сборка

- `npm run build`: `dotnet publish` WASM → `tsc --noEmit` → Vite → `scripts/pwa-postbuild.mjs` (service worker с precache 23 файлов, очистка старых кэшей, `.br`/`.gz`).
- Текущие размеры сборки: `index.html` 21,16 кБ, CSS 25,90 кБ, JS 673,58 кБ; `.br`/`.gz` для 21 файла: 4,63 МБ → 1,32 МБ Brotli / 1,63 МБ gzip.
- `npm run preview` (`scripts/serve-dist.mjs`) отдаёт предсжатые файлы по `Accept-Encoding`; service worker обновляется автоматически при изменении сборки.

### Десктоп-сборка

```powershell
cd samples/WebDemo
npm run desktop             # запуск собранного dist/ в Electron
npm run desktop:smoke       # скрытая smoke-проверка (app://, WASM, данные, меню)
npm run desktop:pack        # Windows: портативная папка + NSIS-установщик + latest.yml
npm run desktop:pack:linux  # Linux/CI: Compacty-<version>-x86_64.AppImage + latest-linux.yml
npm run desktop:update-smoke  # Windows: проверка авто-обновления на локальном фиде
npm run desktop:build       # build + desktop:pack
npm run desktop:build:linux # build + desktop:pack:linux
```

- **Windows:** `release/Compacty-win32-x64/Compacty.exe`, `release/Compacty-Setup-<version>.exe`, `.blockmap`, `latest.yml`. Подпись кода включается через `CSC_LINK`/`CSC_KEY_PASSWORD` (опционально `COMPACTY_PUBLISHER_NAME`, `COMPACTY_REQUIRE_SIGNING=1`).
- **Linux:** `release/Compacty-<version>-x86_64.AppImage` и `latest-linux.yml`. Собирается только на Linux (CI `ubuntu-latest`). Запуск: `chmod +x Compacty-<version>-x86_64.AppImage && ./Compacty-<version>-x86_64.AppImage`; если нет FUSE2 — с флагом `--appimage-extract-and-run`. На Linux без аппаратного WebGL включается SwiftShader-фолбэк; при полной недоступности WebGL2 приложение показывает понятное сообщение.
- **Автообновление:** `electron-updater` с generic-фидом (`COMPACTY_UPDATE_URL`, отключение — `COMPACTY_DISABLE_UPDATES=1`). Актуальные метаданные — `latest.yml` (Windows) и `latest-linux.yml` (Linux) в GitHub Releases.

### Кнопки скачивания на сайте

В футере меню веб-версии есть две независимые ссылки: «Скачать для Windows» (`#download-windows-link`) и «Скачать для Linux» (`#download-linux-link`). Они показываются только в веб-версии и только если при сборке задана прямая `http(s)`-ссылка; в Electron скрыты. Переменные окружения (шаблон — `samples/WebDemo/.env.example`):

- `VITE_DESKTOP_WINDOWS_DOWNLOAD_URL` (запасная — `VITE_DESKTOP_DOWNLOAD_URL`) — ссылка на `Compacty-Setup-<version>.exe`;
- `VITE_DESKTOP_LINUX_DOWNLOAD_URL` — ссылка на `Compacty-<version>-x86_64.AppImage`.

## CI, релизы и публикация

В `.github/workflows/` настроены три workflow:

- **`ci.yml`** (push в `main`, PR, ручной запуск): `core` — `dotnet test` Debug/Release; `web` — `verify:auto-layout`, сборка Web/PWA, artifact `web-demo-dist`; `desktop` — Windows smoke; `desktop-linux` — сборка AppImage, smoke под `xvfb-run` и artifact `compacty-linux`.
- **`pages.yml`** — сборка Web/PWA и деплой на [GitHub Pages](https://yarik22.github.io/Compacty/). В настройках репозитория: **Settings → Pages → Source: GitHub Actions**.
- **`release.yml`** (тег `v*` или ручной запуск): `release` на `windows-latest` собирает NSIS-установщик и публикует `Compacty-Setup-*.exe`, `.blockmap`, `latest.yml`; `linux` на `ubuntu-latest` (`needs: release`) собирает AppImage, прогоняет smoke и добавляет `Compacty-*-x86_64.AppImage` и `latest-linux.yml` в тот же GitHub Release.

**Как выпустить релиз:**

1. Поднимите версию в `samples/WebDemo` (`npm version X.Y.Z --no-git-tag-version`), закоммитьте `package.json` и `package-lock.json`.
2. Отправьте изменения в `main`, поставьте тег `vX.Y.Z` и отправьте его (`git push origin main && git tag vX.Y.Z && git push origin vX.Y.Z`).
3. Дождитесь завершения `release.yml` — Windows- и Linux-артефакты появятся в одном релизе.

Для кнопок на сайте задайте **Settings → Secrets and variables → Actions → Variables**:

- `VITE_DESKTOP_WINDOWS_DOWNLOAD_URL` (или прежняя `VITE_DESKTOP_DOWNLOAD_URL`) = `https://github.com/Yarik22/Compacty/releases/latest/download/Compacty-Setup-<version>.exe`
- `VITE_DESKTOP_LINUX_DOWNLOAD_URL` = `https://github.com/Yarik22/Compacty/releases/latest/download/Compacty-<version>-x86_64.AppImage`

После изменения переменных перезапустите `pages.yml`. Для подписи Windows-сборки задайте secrets `CSC_LINK`/`CSC_KEY_PASSWORD` и при необходимости variables `COMPACTY_PUBLISHER_NAME` / `COMPACTY_REQUIRE_SIGNING=1`.

## Тестирование и бенчмарки

```powershell
dotnet test Compacty.slnx -c Debug     # 207 тестов
dotnet test Compacty.slnx -c Release
cd samples/WebDemo
npm run verify:auto-layout             # качество автораскладки 9 уровней
npm run build
npm run desktop:smoke
```

Бенчмарки (`benchmarks/Compacty.Palletization.Benchmarks`, BenchmarkDotNet, 7 детерминированных наборов 100–300 товаров):

```powershell
dotnet run --project benchmarks/Compacty.Palletization.Benchmarks -c Release -- --baseline
# artifacts/benchmarks/baseline.md и baseline.json (M-01…M-09, ≤ 10 с, нарушения = 0)

dotnet run --project benchmarks/Compacty.Palletization.Benchmarks -c Release -- --generate
# пересоздаёт Datasets/*.json

dotnet run --project benchmarks/Compacty.Palletization.Benchmarks -c Release -- --compare 4
# сравнение Greedy, Beam Search и Layer-Based → artifacts/benchmarks/compare.md

dotnet run --project benchmarks/Compacty.Palletization.Benchmarks -c Release -- --filter *mixed-100*
# точные замеры BenchmarkDotNet
```

## Структура репозитория

```text
Compacty/
├── src/
│   ├── Compacty.Palletization/          # ядро (net11.0, без NuGet-зависимостей):
│   │   ├── Domain/                      #   товары, палеты, размеры, Ratio, ориентации, настройки
│   │   ├── Geometry/                    #   Box3, SupportGeometry, HeightField и др.
│   │   ├── Rules/                       #   правила размещения/финиша/пометок
│   │   ├── Optimization/                #   оптимизаторы и генераторы кандидатов (EMS/EP)
│   │   ├── Analysis/                    #   LayoutAnalyzer: Free Space, Perimeter, Top Surface, баланс
│   │   ├── Scoring/                     #   EvaluationPolicy, SolutionComparer, ворота, статусы
│   │   ├── Validation/                  #   независимый LayoutValidator
│   │   ├── Picking/                     #   PickingPlanner: чанки и шаги комплектации
│   │   └── Api/                         #   PalletizationEngine, Request/Result, InputErrorCodes
│   └── Compacty.Palletization.Host/     # sidecar-хост: JSON-контракт, --optimizer/--generator/--layout/--stdio
├── samples/WebDemo/                     # PWA + Electron: TypeScript, Vite, Three.js, C# WASM
│   ├── src/                             # main.ts, scene.ts, placement.ts, scoring.ts, diff.ts, audio.ts, ...
│   ├── wasm/                            # Compacty.Wasm.csproj, CompactyWasm.cs ([JSExport]-мост)
│   ├── desktop/                         # main.cjs (app://bundle, окно, smoke), icon.ico, icon.png
│   ├── scripts/                         # build-wasm, pwa-postbuild, serve-dist, smoke-*, package-desktop*
│   └── public/                          # data/sample_request.json, manifest.webmanifest, icons/
├── tests/Compacty.Palletization.Tests/  # xUnit: модули, интеграция TS-01…TS-09, Host/ (207 тестов)
├── benchmarks/Compacty.Palletization.Benchmarks/  # BenchmarkDotNet, 7 наборов, --baseline/--compare
├── docs/                                # ARCHITECTURE, ALGORITHMS, DECISIONS, ROADMAP, REQUIREMENTS, ...
├── .github/workflows/                   # ci.yml, pages.yml, release.yml
├── Compacty.slnx
└── Directory.Build.props                # net11.0, nullable, TreatWarningsAsErrors, Deterministic
```

## Документация

| Документ | Содержание |
|---|---|
| [docs/PROJECT_OVERVIEW.md](docs/PROJECT_OVERVIEW.md) | Концепция, цели, границы проекта, глоссарий |
| [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md) | Функциональные и нефункциональные требования, тестовые сценарии |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Компоненты, модели данных, контракты API, sidecar-хост, WebDemo/Electron |
| [docs/ALGORITHMS.md](docs/ALGORITHMS.md) | Формальная постановка, эвристики, метрики, многокритериальность |
| [docs/ROADMAP.md](docs/ROADMAP.md) | Этапы разработки, задачи MVP и журнал итераций |
| [docs/DECISIONS.md](docs/DECISIONS.md) | Архитектурные решения (ADR-001…ADR-086) и закрытые вопросы Q-01…Q-15 |
| [docs/PACK_SIZES.md](docs/PACK_SIZES.md) | Габариты и веса товаров каталога |
| [docs/specs/auto-layout-quality.md](docs/specs/auto-layout-quality.md) | Приёмка качества автораскладки |
| [samples/WebDemo/README.md](samples/WebDemo/README.md) | Подробности WebDemo, десктоп-упаковки, CI и проверок |

## Ограничения

- Десктоп собирается для Windows x64 (NSIS) и Linux x64 (AppImage); другие архитектуры требуют настройки `electron-builder`.
- Windows-установщик собирается локально на Windows (`desktop:pack`), Linux AppImage — только на Linux/в CI (`desktop:pack:linux`, `ubuntu-latest`). Размер определяется в основном Chromium: NSIS ~117 МБ, AppImage ~122 МБ.
- Доверенный сертификат подписи кода и хостинг update-фида в репозиторий не входят; Windows-подпись опциональна через secrets. Автоматический `desktop:update-smoke` есть только для Windows; для Linux публикуется `latest-linux.yml`, а smoke AppImage проверяет запуск и загрузку меню.
- Публичные ссылки на установщики и production-подпись — настройки репозитория (variables/secrets); без них кнопки скачивания на сайте скрыты.
