# Compacty — Palletization Engine

Независимое от игровых движков и графики алгоритмическое ядро трёхмерной палетизации прямоугольных товаров.

> **Статус:** MVP реализован (обновлено 2026-12-26, итерация 87). Библиотека `Compacty.Palletization`
> (`net11.0`, без внешних зависимостей) и 207 тестов готовы и проходят в Debug и Release. Sidecar-хост
> `Compacty.Palletization.Host` (JSON-контракт, `--optimizer`, `--generator ep|ems`, `--layout`)
> и web-first приложение `samples/WebDemo` — TypeScript + Vite + Three.js + C# WASM, PWA с
> офлайн-режимом и `.br`/`.gz`-предсжатием, а также Electron 45-упаковка (ADR-051…ADR-086).
> В итерации 53 JSON-контракт переведён на source-generated `System.Text.Json`, включён полный
> trimming: WASM-бандл ~4,1 МБ (15 файлов) вместо ~24,3 МБ. В итерациях 54–55: одна база продуктов
> `sample_request.json` (70 уникальных товаров, включая 20 малых; `docs/PACK_SIZES.md`, веса
> справочные), упрощённый HUD, меню из 9 уровней-отделов и прогресс, магнит 25 мм и автопоиск
> позиции/уровня, отмена/удаление последней коробки (`Ctrl+Z`), подтверждение сброса, ручной финиш
> после размещения всех товаров уровня, PWA (precache 23 файлов, офлайн-режим, сжатие 4,58 МБ → 1,31 МБ Brotli),
> Electron-пакет `release/Compacty-win32-x64/Compacty.exe`, NSIS-установщик
> `release/Compacty-Setup-0.1.0.exe`, подпись кода (опционально `CSC_LINK`) и авто-обновление
> (`electron-updater`, generic-фид) и smoke-проверки.
> В итерации 56 удалён отдельный движковый демо-клиент и все связанные с ним материалы (ADR-055), в
> итерации 57 в WebDemo добавлена подсветка отличий ручной и автоматической раскладок (розовые
> несовпавшие коробки, допуск 20 мм; ADR-056), в итерации 58 — отображение `PickingPlan` и пошаговая
> авто-анимация комплектации (ADR-057), в итерации 59 интерфейс финиша и плана упрощён, а web-сборка
> использует только алгоритм по умолчанию `SolveDefault` (ADR-058), в итерации 60 удаление коробки
> переведено на `Ctrl+Z` («Отменить»), ПКМ с перетаскиванием передвигает камеру (ADR-059), в итерации
> 61 добавлены NSIS-установщик, поддержка подписи кода и авто-обновление Electron-клиента (ADR-060),
> в итерации 62 утверждены режимы уровней/песочницы и визуальные дефолты, добавлены меню 5 уровней,
> прогресс, 50-товарная база и группировка последовательных дубликатов в `PickingPlanner` (ADR-061),
> а в итерации 63 база исправлена на 70 уникальных товаров (20 малых), кампания — на 9 уровней-отделов
> от 10 до 150 товаров и 1–2 палет с дубликатами на уровне (ADR-062), в итерации 64 счёт очищен от
> штрафа за время и добавлен дашборд «Следующие» из 5 ближайших позиций (ADR-063), в итерации 65
> введён бонус за качество укладки по метрикам `EvaluateLayout` (ADR-064), в итерации 66 добавлен
> мультипликативный учёт промежутков между товарами (ADR-065), в итерации 67 расширен портфель
> эвристик Beam Search и автораскладка выбирается по качеству без глубоких впадин и промежутков
> (ADR-066), а в итерации 68 стратегией по умолчанию стал `SurfaceAwareOptimizer` с
> авто-ориентациями `WDH`/`DWH`, метриками `SurfaceQuality`, столбцовым планировщиком и локальной
> доводкой (ADR-067); в итерации 69 — чанковая сборка снизу вверх (перестановка только внутри чанка),
> метрики покрытия площади/периметра палеты, `SurfaceChunkRepair` и оптимизация WASM-бюджета (ADR-068);
> в итерации 70 в WebDemo добавлен лоадер расчёта автораскладки (ADR-069); в итерации 71 реализована
> песочница (1–2 палеты стандартных размеров, выбор товаров из каталога или случайная генерация с
> дисперсией типов/размеров, до 200 товаров) и оптимизирована ручная укладка больших наборов (ADR-070);
> в итерации 72 доведён полный UX песочницы: свободный выбор следующего товара из панели «Товары»,
> режим удаления произвольной коробки с возвратом потерявших опору верхних коробок и «Новый набор» без
> выхода в меню (ADR-071); в итерации 73 — процедурные текстуры коробок и паллет, low-poly склад
> (стеллажи, доки, конвейер, погрузчик, пыль), свет/тени/туман и настройка «Меньше движения» (ADR-072);
> в итерации 74 — полировка WebDemo: онбординг из 4 шагов с «Больше не показывать», процедурные
> WebAudio-звуки с тумблером, мобильный layout с горизонтальной лентой «Следующие»/«Товары»,
> touch-кнопка «Повернуть» и доступность модальных окон/фокуса/ARIA (ADR-073); в итерации 75
> добавлена конфигурируемая кнопка «Скачать приложение» (`VITE_DESKTOP_DOWNLOAD_URL`, скрыта без
> ссылки и в Electron) (ADR-074); в итерации 76 — GitHub Actions CI, деплой Web/PWA на GitHub Pages
> и публикация Electron-релиза по тегу (ADR-075); в итерации 77 — стрелки ориентации на призраке и
> поворот текстуры коробки вместе с ориентацией (ADR-076); в итерации 78 — плашка ограничений
> food/water/fragile в карточке текущего товара (ADR-077); в итерации 79 — разметка каталога тегами
> `food`/`water`/`fragile` и стековые ограничения в `SurfaceColumnPlanner` (ADR-078); в итерации 80
> — подсказка причины запрета для красного призрака (ADR-079); в итерации 81 — прицельная позиция
> остаётся красной при запрете food/water/fragile, текст fragile сокращён (ADR-080); в итерации 82
> спиннер лоадеров продолжает вращаться при «Меньше движения» (ADR-081); в итерации 83 обновлены
> мобильные touch-жесты: перетаскивание предмета с коробки, камера с пустого места и двумя пальцами
> (ADR-082); в итерации 84 — призрак виден сразу без касания, drag коробки/призрака, зум щипком
> двумя пальцами и поворот камеры одним пальцем вне коробки (ADR-083); в итерации 85 — фоновая
> спокойная музыка с тумблером, WASD-перемещение камеры в ограниченной области вместо ПКМ и крыша
> склада (ADR-084); в итерации 86 — Linux AppImage, две кнопки скачивания (Windows/Linux) и
> Linux-джобы workflow (ADR-085); в итерации 87 — исправление Linux smoke (SwiftShader/WebGL2 в
> headless-среде и явная ошибка недоступности WebGL2, ADR-086).
> Бенчмарк-инфраструктура
> (`benchmarks/`, baseline M-01…M-09, ≤ 10 с), явные стратегии Beam Search ширины 4
> (ADR-016/ADR-047), Layer-Based и EMS-генератор по умолчанию (ADR-048…ADR-050) готовы;
> `--compare` сравнивает стратегии и генераторы EP/EMS. В Phase 5 действуют правила `food` (только наверху), `water` (не на `water`) и
> `fragile` (только upright) (ADR-017…ADR-019); см. [docs/ROADMAP.md](docs/ROADMAP.md).

## Назначение

Движок получает палету (или несколько палет) и полный список товаров (экземпляров с индивидуальными
правилами), рассчитывает конечную раскладку, проверяет её корректность, оценивает качество и формирует
план комплектации последовательными чанками. Ядро используется web-first приложением `samples/WebDemo`
(PWA + Electron) и другими приложениями; для интеграции без ссылки на .NET-код есть sidecar-хост с
JSON-контрактом.

## Согласованные основы

- Язык ядра — **C# / .NET** (SDK 11.0.101, целевая платформа `net11.0`), `Nullable`, `TreatWarningsAsErrors`.
- Целочисленные миллиметры; координаты `int`, площади/объёмы `long`, метрики — точные неотрицательные
  дроби `Ratio` (сравнение перекрёстным умножением).
- Товары — прямоугольные параллелепипеды; экземпляр (`ItemId`) и тип (`ItemTypeId`) различаются.
- Ориентация — **6 вариантов распределения габаритов** по осям (с учётом совпадающих сторон);
  «вверх ногами» не различается.
- **Опора обязательна:** `A_supp / A_base ≥ MinSupportRatio − SupportTolerance`; центр масс не
  проверяется; нависание за палету опорой не считается.
- **Допуски границ:** `OverhangToleranceMm` — на каждую из 4 горизонтальных сторон (одинаково X/Y);
  `HeightToleranceMm` — на превышение `Hmax` (0 — запрет). Касание и зазоры разрешены.
- **Прокладки — информационные пометки**, не геометрия; идут в чанке с товаром.
- **Палета по умолчанию:** 1200×800×1800 мм. Можно передать несколько палет со своими размерами и
  высотой; используются все переданные палеты, пустые остаются в результате, но исключены из ворот,
  баланса и агрегатов.
- **Метрики:** Perimeter Deviation — от граней палеты, выход по модулю, худшая из 4 сторон, общий
  знаменатель `W·D·z_max`; Top Surface Deviation — доля площади с провалом строго глубже `ε_top` от
  максимума стопки + диагностический максимум; Free Space = `1 − V_товаров / V_габарита`;
  Compactness не вводится.
- **Иерархия:** жёсткие ограничения → число размещённых → ворота (Perimeter ≤ `ε_p`, Top ≤ `ε_t` по
  каждой используемой палете) → дисбаланс `max F_k − min F_k` → Free Space худшей палеты → tie-break.
  Если ворота не пройдены, возвращается лучшая раскладка со статусом `SolvedBelowTolerance` /
  `PartiallyPlacedBelowTolerance`, полным отчётом и списком нарушенных ворот.
- **Последовательность товаров фиксирована**; один общий поток чанков по `V_chunk`; неразмещённые
  пропускаются; рост высоты — мягкое требование «снизу вверх, без башен».
- **Ориентир по времени:** 100–300 товаров, ответ до 10 секунд, без anytime-режима.

Закрытые вопросы Q-01…Q-15 и ADR-001…ADR-014 — в [docs/DECISIONS.md](docs/DECISIONS.md).

## Быстрый старт

Требуется .NET SDK 11.0 (проверено на 11.0.101).

```powershell
dotnet build Compacty.slnx
dotnet test Compacty.slnx
dotnet test Compacty.slnx -c Release
```

Пример использования:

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

Публичная точка входа — `PalletizationEngine.Solve(PalletizationRequest?, CancellationToken)`.
Конвейер: проверка входа → `IPlacementOptimizer` (по умолчанию `SurfaceAwareOptimizer`, ADR-067; явно
доступны `BeamSearchOptimizer` ширины 4, `GreedyExtremePointsOptimizer` и `LayerBasedOptimizer`) → `FinalLayout` (все палеты, включая пустые)
→ `INoteRule` → независимый `LayoutValidator` → `LayoutAnalyzer` → `EvaluationPolicy` → `PickingPlanner`.
Ошибки входа возвращаются как `InvalidInput` с `InputErrors`; отмена — `Cancelled`; ожидаемые ошибки не
бросаются исключениями. Для расширения можно передать свой `IPlacementOptimizer` в конструктор движка
и/или свой `RuleSet` (правила размещения, финальные правила, note-правила).

## Sidecar-хост (JSON-контракт)

Ядро не зависит от движков и графики, поэтому для интеграции из других стеков есть sidecar-хост:

- **Хост** `src/Compacty.Palletization.Host/` — консольное .NET-приложение `net11.0`, которое принимает
  JSON-запрос и возвращает JSON-ответ, вызывая `PalletizationEngine` как есть. Режимы: файловый
  (`Host request.json response.json [--pretty] [--optimizer <spec>]` или `--layout <layout.json>` для
  проверки/оценки ручной раскладки через `PalletizationEngine.EvaluateLayout`) и `--stdio`.
  `--optimizer` принимает `surface-aware`/`surface` (по умолчанию), `beam[:N]`, `greedy` или `layer`;
  `--generator`
  принимает `ems` (по умолчанию) или `ep`. Выбранная стратегия возвращается в ответе как `optimizer`
  (`{id, beamWidth}`), при `--layout` — `optimizer = null`. Протокольные ошибки — `ok=false` с кодом
  `InvalidJson`/`InvalidRequest`/`InternalError`; ошибки входа движка — `ok=true`,
  `status="InvalidInput"`, `inputErrors`; обычное решение — `ok=true` +
  `finalLayout`/`evaluation`/`unplaced`/`pickingPlan`/`diagnostics`, нарушения ручного хода — в
  `evaluation.violations`.
- JSON-контракт использует source-generated `System.Text.Json` (`HostJsonContext`, типизированные
  `HostResponseDtos`), без reflection; тот же код контракта переиспользуется в WASM-мосте
  `samples/WebDemo`. Подробности — в [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) (§15).

## Web-first прототип (TypeScript + Three.js + C# WASM)

`samples/WebDemo/` — статическая SPA с ручной палетизацией; ядро `Compacty.Palletization` не
переписывалось и вызывается из браузера через C# WASM (`Microsoft.NET.Sdk.WebAssembly`) и тот же
JSON-контракт, что у sidecar-хоста (`EvaluateLayout`, `SolveDefault` — авторасчёт `SurfaceAwareOptimizer`
+ EMS, ADR-067). Код
не использует серверные API; та же сборка упакована в десктоп-приложение на Electron
(`desktop/main.cjs`, `electron-builder`, ADR-054/ADR-060) с NSIS-установщиком, поддержкой подписи
кода и авто-обновлением через `electron-updater`; при необходимости может быть обёрнута в Tauri
(ADR-051). JSON-контракт хоста переведён на source-generated `System.Text.Json` (`HostJsonContext`,
`HostResponseDtos`), WASM собирается с `PublishTrimmed=true` и
`JsonSerializerIsReflectionEnabledByDefault=false`: `_framework` занимает ~4,1 МБ (15 файлов) вместо
~24,3 МБ без trimming (ADR-052). Это PWA: `manifest.webmanifest`, иконки 192/512 и генерируемый
после сборки service worker кешируют все 23 файла `dist/` для офлайн-запуска; сжимаемые файлы
предсжаты в `.br` и `.gz` (4,58 МБ → 1,31 МБ Brotli / 1,62 МБ gzip), а `npm run preview` отдаёт их
по `Accept-Encoding` (ADR-053). Десктоп-сборка работает через привилегированный протокол
`app://bundle/` (файлы из `dist/`/ASAR, без ограничений `file://`), с `contextIsolation`,
`sandbox` и `nodeIntegration: false`; smoke-тест проверяет загрузку приложения в скрытом окне и
упакованном/установленном `Compacty.exe` (ADR-054). `electron-builder` собирает портативную папку и
NSIS-установщик, подписывает `Compacty.exe`/установщик при наличии `CSC_LINK` и генерирует
`latest.yml`/`app-update.yml` для generic-фида авто-обновлений (ADR-060).

Требования: .NET SDK 11.0 с рабочей нагрузкой WASM (`dotnet workload install wasm-tools` — один раз),
Node.js 20+ и npm.

```powershell
cd samples/WebDemo
npm install
npm run dev        # чистая публикация WASM → public/wasm, затем Vite: http://127.0.0.1:5173
npm run dev:fast   # только Vite, если WASM уже собран
npm run build      # WASM + tsc --noEmit + Vite + sw.js/PWA precache + .br/.gz
npm run preview    # статический сервер dist с Accept-Encoding (br/gzip) → http://127.0.0.1:4173
npm run desktop    # запуск собранного dist/ в Electron
npm run desktop:smoke  # скрытая smoke-проверка Electron (app://, WASM, данные)
npm run desktop:pack   # electron-builder: папка Compacty-win32-x64 + NSIS-установщик + latest.yml
npm run desktop:pack:linux  # electron-builder (только Linux/CI): Compacty-<version>-x86_64.AppImage + latest-linux.yml
npm run desktop:update-smoke  # проверка авто-обновления на локальном update-фиде
npm run desktop:build  # build + desktop:pack
npm run desktop:build:linux  # build + desktop:pack:linux (Linux/CI)
```

В прототипе одна база продуктов `sample_request.json` (70 уникальных товаров, включая 20 малых;
дополнительные наборы удалены), меню из 9 уровней-отделов («Хлебный отдел» 10 → «Центральный склад»
150 товаров, 1–2 палеты), последовательное открытие, прогресс и рекорды по уровням, дубликаты на
уровне идут подряд; сверху справа — дашборд «Следующие» из 5 ближайших позиций с объединёнными
дубликатами (`x1`/`x2`/… и сводка «N позиций · M товаров»); очки считаются с бонусом за качество
укладки (промежутки между товарами как множитель, заполненность, края, ровность верха, баланс
палет) и без учёта времени, таймер остаётся на экране. В песочнице (меню → «Песочница») можно
выбрать 1–2 палеты стандартных размеров (Европаллета 1200×800×1800, Индустриальная EUR 2
1200×1000×1800, Половина Европаллеты 600×800×1500), выбрать товары из каталога (до 200 штук, с поиском и
счётчиками) или сгенерировать случайный набор с настройкой числа типов (1–30) и разброса размеров
(0–100%); количество товаров подбирается под вместимость палет (≤200). Песочница работает без
таймера, очков и рекордов, но с автораскладкой, планом комплектации и лоадером расчёта. При ручной
укладке больших наборов сцена обновляет коробки инкрементально, а допустимость хода проверяется
клиентской геометрией без WASM-вызова на каждый hover; финальная оценка — `EvaluateLayout`.
В песочнице можно выбрать любой оставшийся тип товара кнопкой в панели «Товары», включить режим
«Удалить» и снять кликом конкретную коробку с палеты (потерявшие опору верхние коробки возвращаются в
список автоматически; `Esc` выходит из режима), а для случайного набора — быстро получить «Новый
набор» без возврата в меню. Визуал WebDemo — процедурные `CanvasTexture` без внешних ассетов
(гофрокороба с цветом типа, скотчем, баркод-этикеткой и износом; деревянные паллеты; бетонный пол;
стены, ворота доков, вывеска и разметка) и low-poly склад с двумя стеллажами на `InstancedMesh`,
конвейером с движущейся лентой и коробками, погрузчиком в проезде и пылью; свет с мягкими тенями
(`PCFSoftShadowMap` с ручным обновлением карты), `ACESFilmicToneMapping` и туман. В футере меню есть
кнопка **«Меньше движения»** (`compacty-web-motion-v1`, по умолчанию учитывает
`prefers-reduced-motion`): она замораживает анимацию склада, скрывает пыль, отключает пульсацию
призрака и CSS-анимации (кроме спиннеров загрузки — они остаются вращающимися как индикатор
прогресса, ADR-081). В футере меню также кнопка **«Звук»** (`compacty-web-sound-v1`, по
умолчанию включён) — процедурные WebAudio-эффекты без файлов (клик, выбор, установка, ошибка,
отмена, удаление, финиш) и озвучка действий интерфейса; кнопка **«Музыка»** (`compacty-web-music-v1`,
по умолчанию включена) включает/выключает спокойную процедурную фоновую музыку независимо от звуков
(ADR-084). Камера на десктопе: ЛКМ-перетаскивание вращает, колесо масштабирует, **WASD** двигает
камеру в ограниченной области вокруг паллет (ПКМ-панорама отключена, ADR-084). У склада появилась
двускатная крыша с фермами, прогонами и подвесными светильниками; высота камеры ограничена, чтобы
крыша не перекрывала паллеты. При первом старте уровня/песочницы
показывается онбординг `#onboarding-overlay` из 4 шагов с чекбоксом «Больше не показывать»
(`compacty-web-onboarding-v1`), стрелками и `Escape`. На узких экранах HUD сжимается, панель
«Следующие»/«Товары» становится горизонтальной лентой над тулбаром (высота тулбара через
`--toolbar-height` и `ResizeObserver`), появляется кнопка «Повернуть», учитываются `safe-area`;
на телефоне призрак появляется сразу на паллете без касания; короткий тап по коробке/призраку
ставит предмет, перетаскивание коробки/призрака двигает его, зажатие одного пальца вне коробки
вращает камеру, два пальца — стандартный щипок-масштаб и панорама (ADR-083); модальные окна удерживают фокус, вкладки песочницы управляются стрелками, а
прогресс/панели имеют ARIA-атрибуты. В футере меню есть две независимые кнопки скачивания
(ADR-085): **«Скачать для Windows»** (`#download-windows-link`, читает
`VITE_DESKTOP_WINDOWS_DOWNLOAD_URL`, запасная — прежняя `VITE_DESKTOP_DOWNLOAD_URL`) и
**«Скачать для Linux»** (`#download-linux-link`, `VITE_DESKTOP_LINUX_DOWNLOAD_URL`). Каждая
показывается только в веб-версии и только если при сборке задана прямая http(s)-ссылка на
установщик/AppImage (шаблон — `samples/WebDemo/.env.example`); без ссылки и внутри Electron они
скрыты. Коробка строится из
исходных габаритов типа и поворачивается кватернионом ориентации (`WDH`/`DWH`/…), поэтому текстура
со скотчем, этикеткой и стрелками поворачивается вместе с товаром; на призраке показаны стрелки
ориентации на боковых и верхней гранях. В карточке текущего товара для предметов с тегами
`food`, `water` или `fragile` показывается цветная плашка с ограничением (например, «только
наверх» или «только вертикально»); в базе размечены вода (`water-pack`, `sparkling-water`,
`mineral-water-small`), хрупкие (`beer-bottle-pack`, `chips-box`, `chips-small`) и мягкие/готовые
продукты (`tomcio-cezar`, `tomcio-bagietka`, `croissant-box`, `butter-pack`, `cottage-cheese`,
`sour-cream`) — см. ADR-078. Если призрак красный, в HUD появляется конкретная причина запрета
(`#placement-reason`, `role="status"`: еда, вода на воду, хрупкая ориентация, опора, границы,
высота или занятое место) и скрывается при валидной позиции/уходе курсора — см. ADR-079. При
наведении прямо на Food или на Water воду призрак остаётся на прицеле красным с объяснением, а не
уводится магнитом в свободное место (ADR-080). 3D-сцена
Three.js (палеты, коробки, призрак, орбитальная камера), ручная укладка с сеткой
10 мм. Интерфейс упрощён: карточка товара без артикула (цвет типа, название, габариты, вес), прогресс-бар, время,
рекорд; плавающего контейнера-подсказки («Можно ставить» / «Наведите на палету») нет — допустимость
показывает сам призрак, недопустимый клик игнорируется. Блока описания ориентации и кнопки поворота
нет — `R` перебирает все разрешённые ориентации по кругу
(`WDH → DWH → WHD → HWD → DHW → HDW`), `Shift+R` вращает в обратную сторону (в легенде указан
только `R`). Механика примагничивания (`placement.ts`) притягивает коробку к граням палеты и
соседних коробок в радиусе 25 мм, при недопустимой позиции автопоиском находит ближайшее свободное
место (включая другие уровни палеты), при уводе курсора за палету прижимает призрак к краю; жёлтый
призрак — примагничен, зелёный — сетка, красный — нельзя; ход проверяется клиентской геометрией по
тем же правилам, а итоговая оценка/валидация раскладки — `EvaluateLayout` C# WASM. **Ctrl+Z** (или «Отменить») убирает последнюю коробку и возвращает товар
в текущие; **WASD** двигает камеру в ограниченной области (ПКМ-панорама отключена, ADR-084), **ЛКМ** с
перетаскиванием вращает камеру, колесо — масштаб; **Завершить** активна только после размещения
всех товаров уровня и запускается вручную
(автозавершения нет), после неё — счёт, рекорд уровня в `compacty-web-progress-v1`, открытие
следующего уровня, авторасчёт по умолчанию
(`SolveDefault`, `SurfaceAwareOptimizer` + EMS), переключение вида между своей и автоматической раскладкой и
**подсветка отличий**: одинаковые коробки сопоставляются по палете, типу, габаритам и месту с
допуском 20 мм (независимо от `itemId`), несовпавшие коробки текущей раскладки подсвечиваются
розовым, в нижней панели есть переключатель «Отличия» (карточка финиша содержит только счёт, статус,
«Размещено», «Время» и кнопки). **Заново** спрашивает подтверждение
сброса и приостанавливает таймер. Для десктопа `desktop:pack` (electron-builder) собирает
`release/Compacty-win32-x64/Compacty.exe` (ASAR ~6,5 МБ; папка ~364 МБ из-за Chromium, zip ~153 МБ),
NSIS-установщик `release/Compacty-Setup-0.1.0.exe` (~117 МБ), `.blockmap` и `latest.yml`; подпись
кода включается через `CSC_LINK`/`CSC_KEY_PASSWORD`, авто-обновление использует `electron-updater` и
generic-фид (`COMPACTY_UPDATE_URL`); `desktop:pack:linux` (только Linux/CI) собирает
`release/Compacty-0.1.0-x86_64.AppImage` и `latest-linux.yml` (ADR-085). Electron выбран вместо Tauri, так как Rust-тулчейн в окружении
отсутствует. Подробности, архитектура и ограничения — в
[samples/WebDemo/README.md](samples/WebDemo/README.md).

## CI и публикация

В репозитории настроены GitHub Actions workflows (`.github/workflows/`):

- **`ci.yml`** — на push в `master`/`main`, pull request и ручной запуск:
  - `core`: `dotnet restore` + `dotnet test Compacty.slnx` в Debug и Release (ubuntu-latest);
  - `web`: `wasm-tools`, `npm ci`, `npm run verify:auto-layout`, `npm run build` (с
    `VITE_DESKTOP_WINDOWS_DOWNLOAD_URL`, `VITE_DESKTOP_DOWNLOAD_URL` и
    `VITE_DESKTOP_LINUX_DOWNLOAD_URL` из repository variables) и artifact `web-demo-dist`;
  - `desktop`: на windows-latest скачивает `dist` и запускает `npm run desktop:smoke`;
  - `desktop-linux`: на ubuntu-latest скачивает `dist`, собирает AppImage
    (`npm run desktop:pack:linux`), прогоняет smoke под `xvfb-run -a` (`--appimage-extract-and-run
    --smoke-test`) и выгружает artifact `compacty-linux`.
- **`pages.yml`** — сборка Web/PWA и деплой на **GitHub Pages** через
  `actions/upload-pages-artifact` + `actions/deploy-pages` (с `.nojekyll` для `wasm/_framework`).
  В настройках репозитория нужно выбрать Settings → Pages → Source: **GitHub Actions**.
- **`release.yml`** — по тегу `v*` (или вручную с указанием тега): job `release` на windows-latest
  собирает Windows NSIS-установщик (`npm run desktop:pack`) с
  `COMPACTY_UPDATE_URL=https://github.com/<owner>/<repo>/releases/latest/download/` и публикует в
  GitHub Releases `Compacty-Setup-*.exe`, `.blockmap` и `latest.yml`; job `linux` на ubuntu-latest
  (`needs: release`) собирает AppImage (`npm run desktop:pack:linux`), прогоняет smoke под
  `xvfb-run` и добавляет в тот же релиз `Compacty-*-x86_64.AppImage` и `latest-linux.yml`.

После первого релиза добавьте repository variables
`VITE_DESKTOP_WINDOWS_DOWNLOAD_URL=https://github.com/<owner>/<repo>/releases/latest/download/Compacty-Setup-0.1.0.exe`
(или прежнюю `VITE_DESKTOP_DOWNLOAD_URL`) и
`VITE_DESKTOP_LINUX_DOWNLOAD_URL=https://github.com/<owner>/<repo>/releases/latest/download/Compacty-0.1.0-x86_64.AppImage`
(меняя версию вместе с `package.json`) и перезапустите Pages deploy — появятся кнопки «Скачать для
Windows» и «Скачать для Linux» (независимо друг от друга). Для подписи Windows-сборки задайте secrets
`CSC_LINK`/`CSC_KEY_PASSWORD` и при необходимости repository variable `COMPACTY_REQUIRE_SIGNING=1`.
Пока remote/Settings не настроены, workflows подготовлены и проверены локально, но реальный запуск
Actions ещё не выполнялся.

## Бенчмарки

Проект `benchmarks/Compacty.Palletization.Benchmarks` (BenchmarkDotNet 0.16.0-preview.2 — первая версия
с поддержкой `net11.0`) содержит 7 детерминированных наборов данных (100–300 товаров, несколько палет,
разные профили: однородные, разновысокие, ограниченные ориентации, прокладки). Наборы хранятся как
JSON-фикстуры в `Datasets/*.json` (генерируются `--generate`, читаются `HostContract.BuildRequest`).

```powershell
dotnet run --project benchmarks/Compacty.Palletization.Benchmarks -c Release -- --baseline
# пишет artifacts/benchmarks/baseline.md и baseline.json (M-01…M-09, время ≤ 10 с, нарушения = 0)

dotnet run --project benchmarks/Compacty.Palletization.Benchmarks -c Release -- --generate
# пересоздаёт Datasets/*.json

dotnet run --project benchmarks/Compacty.Palletization.Benchmarks -c Release -- --compare 4
# Greedy, Beam Search заданной ширины и Layer-Based: размещение, статус, M-01…M-09, время;
# пишет artifacts/benchmarks/compare.md и compare.json

dotnet run --project benchmarks/Compacty.Palletization.Benchmarks -c Release -- --filter *mixed-100*
# BenchmarkDotNet: точные замеры времени по наборам
```

Baseline-результаты воспроизводимы и сравнимы между запусками и стратегиями (Phase 4).

## Разработка Phase 4

Кандидатные координаты вынесены в `ICandidateGenerator`. По умолчанию все стратегии используют
EMS-генератор `EmptyMaximalSpaceCandidateGenerator` (ADR-050); EP-генератор
`ExtremePointCandidateGenerator` доступен явно и через `--generator ep`. Генератор заполняет
переиспользуемый список координат, сохраняет порядок перебора и не отвечает за допустимость —
проверки границ, высоты, опоры и пересечений остаются в общем `PlacementEvaluator` и правилах.
EP-генератор реализует `IBoxAwareCandidateGenerator`: к EP и стеновым якорям добавляются
box-top якоря — выравнивание новой коробки по любому углу верхней грани уже стоящей коробки, что
уменьшает фрагментацию на смешанных размерах.
EMS-генератор (интерфейс `IEmptySpaceCandidateGenerator`) работает по пустым максимальным
пространствам: состояние палеты поддерживает список максимальных пустых параллелепипедов (при
фиксации коробки пересекающиеся пространства делятся на до шести частей и лишние вложенные
удаляются), а генератор выдаёт нижние углы подходящих пространств (до четырёх углов основания на
пространство, включая выравнивание по палете при допуске нависания). Если ни одно пространство не
вмещает товар, выдаётся ограниченный набор диагностических origins, чтобы `Unplaced` получил
счётчики `bounds`/`height`/`overlap`/`support`. Для EMS локальная эвристика дополнительно учитывает
остаточный объём содержащего пустого пространства (`ResidualSpacePreference`: `Smallest`, `None`,
`Largest`); `BeamSearchOptimizer` при `beamWidth > 1` и EMS-генераторе прогоняет портфель из семи
прогонов `ContactFirst` (`Smallest`/`None`/`Largest`, обратный порядок `X`, `MinHeight`,
`HeightSquareDelta` + обратный `X`) и выбирает итоговую раскладку по числу размещённых товаров,
числу задействованных палет и качеству `gapFree^1.4 · (0.45·fill + 0.55·flatness) · balance` по
`HeightField`, где `flatness = (1 − worstTopDeviation)·(1 − min(1, 2·worstDropRatio))` (ADR-066).
Генератор
выбирается через `--generator ems|ep` (по умолчанию `ems`) или передаётся в оптимизатор явно.
Состояние палеты вынесено в клонируемый `PalletSearchState`, состояние ветки поиска — в `SearchBranch`.
`BeamSearchOptimizer(beamWidth: 4)` — явная стратегия (ADR-016) поверх того же генератора и
проверок: ширина 1 точно воспроизводит Greedy, жадное продолжение всегда остаётся в луче, поэтому число
размещённых товаров не меньше, чем у Greedy. Для ширины больше 1 выполняется детерминированный портфель
эвристик (`ContactFirst`, `SupportFirst`, `SupportAboveHeight`, а также вариант без box-top якорей) и
выбирается лучшая ветка по ранжированию (размещено → дисбаланс → худший Free Space → высота → порядок),
см. ADR-047. Локальная эвристика учитывает долю опоры, `z`, площадь контакта с палетой и коробками,
баланс палет и детерминированный порядок `палета → y → x → ориентация`.
`LayerBasedOptimizer` упаковывает товары в горизонтальные слои с одинаковой базовой высотой и высотой
слоя не меньше высоты товара; на `homogeneous-200` он размещает 200/200 со статусом `Solved`, но на
смешанных наборах уступает Greedy по числу товаров.
`--compare 4` сохраняет сравнение трёх стратегий с каждым из генераторов (`/ep` и `/ems`) в
`compare.md`/`compare.json`; `--baseline` и `EngineBenchmarks` измеряют стратегию по умолчанию
(`SurfaceAwareOptimizer` с EMS, ADR-067; исторические числа итераций 47–51 получены на Beam-4 + EMS).
Greedy остаётся доступным явно:
`new PalletizationEngine(new GreedyExtremePointsOptimizer())`.

Стратегия по умолчанию с итерации 68 — `SurfaceAwareOptimizer` (`Id = "surface-aware"`, ADR-067):
авто-ориентации только `WDH`/`DWH` без явного `allowedOrientations`; `SurfaceQuality` по
`HeightField` (перепад, доля площади ниже верхней отметки при ε=50 мм, доля впадин >150 мм,
латеральные промежутки, заполненность, покрытие площади и периметра палеты, баланс); 4
детерминированных конструктивных прогона + `SurfaceColumnPlanner` («кирпичи» равной высоты одного
чанка, точная укладка столбцов на 50-мм сетке, балансировка высот, annealing-шаги и досыпка
остатков; при наличии тегов `food`/`water` проверяется порядок кирпичей в колоннах через
`TryOrderColumn`) + `SurfaceChunkRepair`/`SurfaceLocalSearch`. Чанки (`ChunkSplitter`, общий с
`PickingPlanner`) обрабатываются по порядку и собираются снизу вверх; переставлять товары можно
только внутри одного чанка, и товар никогда не опирается на более поздний чанк. Внутренняя
перестановка не меняет порядок `PickingPlan`. `npm run verify:auto-layout` (в `samples/WebDemo`)
проверяет 9 уровней через хост (валидность, чанковая опора, ориентации, `Solved` 10/10…150/150,
пороги V1 и покрытие `cov`/`perim`): PASS на `dairy`, `grocery`, `confectionery`, `household`,
`evening`, `central-warehouse` (`MaxDropMm ≤ 150`, `worstTopDeviation ≤ 0.10`,
`lateralGapRatio ≤ 3%`, `fill ≥ 80%`; household/evening — 100% площади и периметра,
central-warehouse — 85.2% покрытия); для `bakery`, `drinks`, `beer-snacks` зафиксированы
документированные исключения по несовместимой геометрии оснований и потолки регрессии. В
Chromium/WASM (production preview, без AOT) все 9 уровней решаются за 0,4–5,3 с, на хосте CLI — за
0,2–1,5 с; `dotnet test` — 207/207; подробные метрики и обоснования — в ADR-067/ADR-068/ADR-078 и
`docs/specs/auto-layout-quality.md`.

Проверка Phase 4:

```powershell
dotnet test Compacty.slnx -c Debug
dotnet test Compacty.slnx -c Release
dotnet run --project benchmarks/Compacty.Palletization.Benchmarks -c Release -- --baseline
dotnet run --project benchmarks/Compacty.Palletization.Benchmarks -c Release -- --compare 4
```

## Структура репозитория

```text
Compacty/
├── README.md
├── Compacty.slnx
├── Directory.Build.props                # net11.0, nullable, TreatWarningsAsErrors, Deterministic
├── .github/workflows/                  # CI, GitHub Pages deploy и Electron Release
├── docs/                               # ARCHITECTURE, ALGORITHMS, DECISIONS, ROADMAP, PACK_SIZES и др.
├── samples/
│   └── WebDemo/                         # web-first PWA + Electron: TypeScript + Vite + Three.js + C# WASM
│       ├── wasm/Compacty.Wasm.csproj, wasm/CompactyWasm.cs  # JSExport-мост; full trim + source-gen JSON
│       ├── src/                              # main.ts, placement.ts, diff.ts, pwa.ts, scene.ts, wasm.ts, types.ts, styles.css
│       ├── desktop/                          # main.cjs (app://bundle, окно, smoke), icon.ico
│       ├── scripts/                          # build-wasm, pwa-postbuild, serve-dist, smoke-desktop, package-desktop
│       └── public/                           # data/sample_request.json, manifest.webmanifest, icons/
├── src/
│   ├── Compacty.Palletization/          # ядро, без NuGet-зависимостей
│   │   ├── Domain/                      # id, размеры, Ratio, ориентации, товары, палеты,
│   │   │                                # настройки, Placement, FinalLayout, статусы
│   │   ├── Geometry/                    # Box3, BoxGeometry, OrientationGeometry, SupportGeometry, HeightField
│   │   ├── Rules/                       # IPlacementRule/IFinalLayoutRule/INoteRule, RuleSet,
│   │   │                                # OrientationRule, SupportRule, PadNoteRule
│   │   ├── Optimization/                # IPlacementOptimizer, ICandidateGenerator/IBoxAwareCandidateGenerator/
│   │   │                                # IEmptySpaceCandidateGenerator, ExtremePointCandidateGenerator,
│   │   │                                # EmptyMaximalSpaceCandidateGenerator, GreedyExtremePointsOptimizer,
│   │   │                                # BeamSearchOptimizer (портфель эвристик), LayerBasedOptimizer,
│   │   │                                # PalletSearchState, SearchBranch, PlacementSolution, UnplacedItem
│   │   ├── Analysis/                    # LayoutAnalyzer: Free Space, Perimeter, Top Surface, баланс
│   │   ├── Scoring/                     # EvaluationPolicy, SolutionComparer, ворота, статусы
│   │   ├── Validation/                  # независимый LayoutValidator и ViolationCodes
│   │   ├── Picking/                     # PickingPlanner: чанки по V_chunk, шаги, пометки
│   │   └── Api/                         # PalletizationEngine, Request/Result, InputErrorCodes
│   └── Compacty.Palletization.Host/     # sidecar-хост: JSON-запрос → PalletizationEngine → JSON-ответ
│                                        # HostJsonContext/HostResponseDtos (source-gen JSON),
│                                        # --optimizer beam[:N]|greedy|layer, --generator ep|ems, --layout
├── benchmarks/
│   └── Compacty.Palletization.Benchmarks/  # BenchmarkDotNet + baseline-отчёт (MVP-11)
│       └── Datasets/*.json              # 7 детерминированных наборов (JSON-фикстуры)
└── tests/
    └── Compacty.Palletization.Tests/    # xUnit: unit-тесты модулей + Integration (TS-01…TS-09,
                                         # контракт API, тест производительности 100/300 товаров,
                                         # Host/ — контракт JSON sidecar)
```

Бенчмарки — отдельный проект вне ядра и тестов; наборы данных генерируются детерминированно и
хранятся как JSON-фикстуры (`--generate`).

## Документация

| Документ | Содержание |
|---|---|
| [docs/PROJECT_OVERVIEW.md](docs/PROJECT_OVERVIEW.md) | Концепция, цели, границы проекта, глоссарий |
| [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md) | Функциональные и нефункциональные требования, журнал изменений, тестовые сценарии |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Компоненты, модели данных, контракты API, тестирование, sidecar-хост и web-приложение |
| [docs/ALGORITHMS.md](docs/ALGORITHMS.md) | Формальная постановка, эвристика Greedy+EP, метрики, многокритериальность |
| [docs/ROADMAP.md](docs/ROADMAP.md) | Этапы разработки, задачи MVP и их состояние |
| [docs/DECISIONS.md](docs/DECISIONS.md) | Архитектурные решения (ADR), закрытые вопросы Q-01…Q-15 |

## Текущее состояние

- **Реализовано (MVP-00…MVP-10):** ядро и публичный API, сценарии TS-01…TS-09, контрактные тесты,
  тест производительности на 100 и 300 товарах (порог 10 с; стратегия по умолчанию укладывается с запасом).
- **Sidecar-хост:** `Compacty.Palletization.Host` (JSON-контракт, `--optimizer`, `--generator ep|ems`,
  `--layout`, source-gen DTO, тесты `Host/`).
- **Web-first PWA + десктоп (ADR-051…ADR-066):** `samples/WebDemo/` — TypeScript + Vite + Three.js +
  C# WASM; ядро и JSON-контракт хоста переиспользуются через `[JSExport]`-мост `CompactyWasm` (`Ping`,
  `SolveDefault`, `EvaluateLayout`). JSON-контракт переведён на source-generated
  `System.Text.Json` (`HostJsonContext` + типизированные ответы `HostResponseDtos`), WASM собирается
  с `PublishTrimmed=true`, `TrimMode=full`, `JsonSerializerIsReflectionEnabledByDefault=false`,
  `InvariantGlobalization=true` и отключёнными EventSource/Metrics/MetadataUpdater/Debugger:
  `_framework` уменьшен с ~24,3 МБ (187 файлов) до **~4,1 МБ (15 файлов)**; в WASM не входят
  `HostOptimizer.cs` и выбор нестандартных стратегий/генераторов — авторасчёт идёт через
  `SolveDefault` (`SurfaceAwareOptimizer` + EMS, ADR-067/ADR-068). Оставлена одна база
  продуктов `sample_request.json` (70 уникальных товаров: 25 прежних + 45 новых, из них 20 малых;
  по одному экземпляру на тип; в каталожном запросе 3 палеты 1200×800×1800; без дополнительных
  наборов). Реализованы меню из 9 уровней-отделов («Хлебный отдел» 10, «Молочный отдел» 16, «Отдел
  напитков» 24, «Пиво и снеки» 32 — 1 палета; «Бакалея» 44, «Кондитерский отдел» 60, «Бытовая
  химия» 80, «Вечерний заказ» 108, «Центральный склад» 150 — 2 палеты), дубликаты на уровне идут
  подряд, линейное открытие и прогресс/рекорды в `compacty-web-progress-v1`, карточки уровней,
  «Следующий уровень»/«К уровням», подтверждение выхода, песочница (1–2 палеты трёх стандартов,
  ручной выбор товаров из каталога или случайная генерация с настройкой числа типов и разброса
  размеров, ≤200 товаров, без таймера/очков/рекордов; выбор любого оставшегося типа в панели «Товары»,
  режим удаления произвольной коробки с возвратом потерявших опору верхних коробок и «Новый набор» для
  случайного набора без выхода в меню); сверху
  справа дашборд «Следующие» (5 ближайших позиций, дубликаты сгруппированы с `xN`, сводка «N позиций ·
  M товаров»), счёт с бонусом за качество укладки `Q = (1 − промежутки) × neatness`: промежутки
  между товарами — жёсткий множитель (доля пустых вертикальных колонн в габарите штабеля), `neatness`
  — заполненность 45%/40%, края 30%/25%, верх 25%/20%, баланс 0%/15% (для одной палеты веса
  перенормируются); `round(placed × (20 + 200·Q)) + 500` при `Solved`, без штрафа за время (таймер
  остаётся в HUD и карточке финиша). 3D-сцена, ручная укладка с
  сеткой 10 мм, магнит 25 мм к граням палеты/коробок, автопоиск ближайшего свободного места и
  другого уровня, прижатие призрака к краю палеты, жёлтый призрак при примагничивании, удаление
  последней коробки `Ctrl+Z`/«Отменить» (ПКМ с перетаскиванием — панорама камеры), упрощённый HUD
  (без артикула, блока ориентации и кнопки поворота;
  поворот `R` по кругу, `Shift+R` в обратную сторону), подтверждение сброса «Заново» с
  паузой таймера, активация «Завершить» после размещения всех товаров уровня и ручной финиш (без
  автозавершения), счёт и рекорды по уровням в `localStorage`, авторасчёт `SolveDefault`
  (`SurfaceAwareOptimizer` + EMS с портфелем и выбором по `SurfaceQuality`, ADR-067),
  переключение раскладок через компактную нижнюю панель и подсветка отличий (`src/diff.ts`: допуск 20 мм по каждой оси, сопоставление по
  палете/типу/габаритам/месту без привязки к `itemId` и максимальное паросочетание; розовые
  `#f472d0` несовпавшие коробки текущей стороны, переключатель «Отличия» в нижней панели сравнения;
  режим сравнения сохраняет нижнюю панель и для ручной раскладки). Карточка финиша показывает счёт,
  статус, «Размещено», «Качество укладки: N%», «Промежутки между товарами: N%», «Время» и кнопки
  (без строк про ворота/нарушения, авторасчёт и переключателя отличий). После завершения доступен
  **план комплектации** (`pickingPlan` из
  `SolveDefault`): кнопки «План комплектации» в карточке финиша и нижней панели открывают пошаговую
  авто-анимацию — коробки появляются по одной в порядке входа с разбиением на чанки
  (`maxChunkVolumeMm3`), текущая подсвечивается тёплым бело-жёлтым (`#fff1a8`, эмиссия `#ffb020`,
  белые рёбра); последовательные дубликаты одного товара идут подряд и не разрываются между чанками,
  если помещаются в `V_chunk`; панель показывает шаг, `Чанк k · p / q`, сведения шага
  (`Тип · pallet (x; y; z) мм · Ш×Г×В мм`, без `Поз.`, `itemId` и ориентации), заметки шага,
  прогресс-бар, кнопки «Назад»/«Вперёд»/«Пауза»/«Авто»/«Повторить»/«1×/2×/4×»/«Результат» (без
  выбора чанка и строки-подсказки); при входе анимация стартует с шага 1, ручные шаги ставят её на
  паузу, клавиши `←`/`→`/`Пробел`/`Esc` работают без подсказки, а «Результат»/`Esc` возвращают
  карточку финиша. Плавающий контейнер-подсказка («Можно ставить» / «Наведите на палету») удалён:
  допустимость показывает сам призрак, недопустимый клик игнорируется. Добавлены PWA:
  `manifest.webmanifest`, иконки 192/512, `src/pwa.ts` (включая авто-перезагрузку при обновлении
  service worker), генерируемый `scripts/pwa-postbuild.mjs` service worker с precache всех 23 файлов
  `dist/`, очисткой старых кэшей и `.br`/`.gz`-предсжатием (21 файл: 4,58 МБ → 1,31 МБ Brotli /
  1,62 МБ gzip); `scripts/serve-dist.mjs` (`npm run preview`) отдаёт предсжатие по
  `Accept-Encoding`. Десктоп-упаковка: Electron 45 (`desktop/main.cjs`, привилегированный
  `app://bundle/` протокол, `contextIsolation`/`sandbox`, без `nodeIntegration`), `electron-builder`
  26.18.0 (`electron-builder.config.cjs`, `scripts/package-desktop.mjs`: `win.target = nsis x64`,
  `asar`, `oneClick: false`, `perMachine: false`, выбор каталога установки, ярлыки, деинсталлятор),
  `electron-updater` 6.8.11 (generic-фид, проверка через 4 с после старта, автозагрузка, диалог
  «Установить и перезапустить»/«Позже», `COMPACTY_UPDATE_URL`, `COMPACTY_DISABLE_UPDATES=1`);
  подпись кода через `CSC_LINK`/`CSC_KEY_PASSWORD` (плюс `COMPACTY_REQUIRE_SIGNING=1`,
  `COMPACTY_PUBLISHER_NAME`, `COMPACTY_TIMESTAMP_URL`; `publisherName` пишется в `app-update.yml`);
  скрипты `desktop`, `desktop:smoke`, `desktop:pack`, `desktop:update-smoke`, `desktop:build`;
  собраны `release/Compacty-win32-x64/Compacty.exe` (ASAR ~6,5 МБ, папка ~364 МБ, zip ~153 МБ),
  `release/Compacty-Setup-0.1.0.exe` (~117 МБ), `.blockmap` и `latest.yml`. Проверено: `npm run build`,
  service worker активен и кэширует 23 URL, офлайн-открытие при
  остановленном сервере, HTTP `br`/`gzip`; `SolveDefault` для 70-товарного каталога — `Solved`
  70/70 (3 палеты: `pallet-a` 21 / `pallet-b` 29 / `pallet-c` 20, 6 чанков), все 9 уровней решаются
  10/10, 16/16, 24/24, 32/32, 44/44, 60/60, 80/80, 108/108, 150/150; браузерные сценарии (меню 9
  уровней/замки/рекорды/склонения, прогресс после перезагрузки, «Хлебный отдел» 10/10, «Центральный
  склад» 150/150, дашборд «Следующие» (`5 позиций · 9 товаров` с `x2` в «Молочном отделе»,
  обновление при укладке/отмене), финиш «Молочного отдела» с автораскладкой и `elapsedMs = 60000` →
  качество 83%, промежутки 0%, 3460 очков и «Время: 60.0 с» (для «Центрального склада» расчёт по
  метрикам хоста — качество 65%, 22 935 очков; синтетическая раскладка с 40% промежутков — 38% и
  2038 очков), подтверждение выхода к уровням,
  магнит/автопоиск, `R`/`Shift+R`, `Ctrl+Z`/«Отменить» и удаление последней коробки,
  ПКМ-панорама без удаления коробки, подтверждение сброса, ручной финиш, авторасчёт/переключение
  раскладок, подсветка отличий и переключатель «Отличия» в нижней панели, отсутствие
  контейнера-подсказки); `diff.ts` проверен синтетическими кейсами (допуск 20/21 мм,
  тип/габариты/палета, перестановка `itemId`, дубликаты, лишние коробки), а в браузере — сценариями с
  разными стратегиями (0/0, 21/21, 23/23, 24/24) и переключением вида/подсветки; карточка финиша
  содержит счёт, статус, «Размещено», «Качество укладки», «Промежутки между товарами», «Время» и
  кнопки; режим плана комплектации проверен в
  браузере: автозапуск с шага 1, пауза без продвижения, «Назад»/«Вперёд», скорость `1×/2×/4×`,
  клавиши `←`/`→`/`Пробел`/`Esc`, «Повторить» с шага 1 после последнего шага,
  прогресс/`aria-valuenow` 4→100 %, сведения шага в формате
  `Тип · pallet (x; y; z) мм · Ш×Г×В мм`, отсутствие выбора чанка и строки-подсказки, возврат
  «Результат»/`Esc` к карточке финиша и сброс контролов; ошибок консоли нет. В песочнице проверены
  выбор типа из панели «Товары», режим удаления коробки кликом (возврат товара в список, `Esc`),
  завершение `3 / 3` с карточкой финиша без очков и «Новый набор» для случайного набора без выхода в
  меню (26 → 16 товаров). Визуал проверен в Electron production-preview (offscreen): текстурированные
  коробки с цветами типов/скотчем/этикетками, деревянные палеты, бетонный пол с разметкой, стеллажи,
  конвейер, погрузчик, доки и вывеска; переключение «Меньше движения» сохраняется в
  `compacty-web-motion-v1`, разница кадров меню за 900 мс — 1,49% при движении и 0% в уменьшенном
  режиме; нагрузочный прогон 200 `chocolate-small` на двух палетах — 152 размещения, медиана ~6 мс/клик
  (p90 ~7 мс); ошибок консоли нет. Полировка проверена в Electron production-preview (offscreen
  390×844 и 1280×900): онбординг (4 шага, фокус, запоминание/повтор при снятом чекбоксе), кнопка
  «Звук» (`1`/`0`, иконка/`aria-pressed`), `body.reduce-motion`, focus trap меню/онбординга/
  подтверждения/финиша, roving tabindex вкладок песочницы, мобильные размеры (HUD 153 px, тулбар
  108 px, «Следующие» 79 px над тулбаром), поворот `500×350×180 → 350×500×180`, установка касанием
  `1 / 10` с `aria-valuenow=1`. Две кнопки скачивания проверены в Electron production-preview
  (1280×900 и 390×844): с тестовыми URL обе видимы с корректными `href`/`title`/`target`/`rel`, на
  мобильном `scrollWidth = 390`; без переменных окружения обе скрыты и без `href`; legacy
  `VITE_DESKTOP_DOWNLOAD_URL` показывает Windows-ссылку, а `javascript:`-URL для Linux отбрасывается.
  Ориентация проверена в Electron production-preview: призраки `Bread Classic` в `WDH`, `DWH`, `WHD`
  с стрелками на гранях; 3 размещённые коробки в разных ориентациях (`3 / 3`) с повёрнутыми
  текстурами/этикетками; расчёт всех 6 ориентаций на `500×350×180` совпадает с `applyOrientation`.
  Плашка ограничений проверена на временной базе с тегами для `food`, `water`, `fragile` и
  комбинации `food+fragile` (включая мобильный HUD 390×844). Подсказка причины запрета проверена в
  Electron production-preview (1280×900 и 390×844): `beer-bottle-pack` в `WHD` — красный призрак и
  сокращённая причина «только вертикально, нельзя на бок или торец», клик не ставит (0/1), возврат в
  `WDH` скрывает подсказку и ставит (1/1); `water-pack` ×2 на компактной паллете — после 1
  размещения наведение на верх воды сразу даёт красный призрак и «Воду (water) нельзя ставить на
  воду (water).» при свободном месте рядом (клик не меняет 1/2); `tomcio-bagietka` ×2 — после 1
  размещения наведение на верх еды сразу даёт красный призрак и «На еду (food) ничего нельзя ставить
  сверху.» (клик не меняет 1/2), уход на свободное место скрывает подсказку и ставит 2/2; мобильный
  HUD не перекрывает панели; ошибок консоли нет. Спиннер лоадера проверен в Electron
  production-preview при `body.reduce-motion`: `animationName: spin`, `0.9s`, `infinite`,
  `playState: running`, transform меняется за 200/400 мс (вращение), как и в обычном режиме; при
  синхронной блокировке main thread на 1,5 с кадры спиннера продолжают меняться. Мобильные
  touch-жесты проверены CDP-эмуляцией реальных touch-событий в Electron production-preview (390×844):
  зелёный призрак виден на старте без касаний; drag призрака двигает его (progress 0/2, diff 3,9%,
  камера не вращается); тап по призраку ставит 1/2; drag второго предмета (diff 8,9%, причина
  скрыта, 1/2); тап по призраку ставит 2/2; drag вне коробки вращает камеру (diff 81,8%); щипок
  двумя пальцами меняет масштаб (diff 84,9%); ошибок консоли нет. Музыка: после первого жеста 8
  осцилляторов первого такта, выключение пишет `compacty-web-music-v1=0` и за 6,5 с новых нет,
  включение пишет `1` и запускает следующий такт. WASD: удержание `D` меняет кадр (diff 93,3%), на
  границе области diff 0; `W` меняет (diff 87,4%); ПКМ-перетаскивание diff 0. Крыша видна на
  наклонном ракурсе (фермы, прогоны, светильники), а камера над крышей ограничивается высотой
  5,35 м — паллеты остаются видны. Linux-упаковка: локально на Windows
  `electron-builder --linux --x64 --dir` (временный output) собрал `linux-unpacked` с исполняемым
  `compacty`, ASAR 7 073 424 байт и `resources/app-update.yml`; сам AppImage и его smoke выполняются
  в CI `ubuntu-latest` (jobs `desktop-linux`/`linux`), локально на Windows AppImage не собирается.
  Исправление Linux smoke (ADR-086): `desktop/main.cjs` на Linux включает
  `--enable-unsafe-swiftshader`, а в `--smoke-test` — `--use-gl=angle --use-angle=swiftshader
  --ignore-gpu-blocklist`; `PackingScene` создаёт WebGL2-контекст явно и при `null` показывает
  «WebGL2 недоступен. Обновите драйверы видеокарты или включите аппаратное ускорение.». Локально
  проверено: Electron preview с флагами SwiftShader даёт рендерер `ANGLE (Google, Vulkan 1.3.0
  (SwiftShader Device (Subzero)), SwiftShader driver)`, меню из 9 уровней загружается без ошибок
  консоли; без флагов — аппаратный `ANGLE (NVIDIA …)`; с подменой `getContext('webgl2') → null`
  показывается понятная ошибка. `npm run build` после исправления: 21,16 кБ HTML / 25,90 кБ CSS /
  673,58 кБ JS; `npm run desktop:smoke`
  (меню `menuVisible:true`, 9 уровней, 1 открыт / 8 закрыты, кнопка песочницы активна),
  `desktop:pack` (папка `Compacty-win32-x64`, NSIS-установщик `Compacty-Setup-0.1.0.exe` ~117 МБ,
  blockmap, `latest.yml`) и smoke-запуск упакованного `Compacty.exe --smoke-test` (код 0, `app://`,
  WASM/данные из ASAR) проходят; проверены тихая установка NSIS `/S /D=<temp>` и smoke установленного
  `Compacty.exe` (код 0), тихое удаление `Uninstall Compacty.exe /S`, подпись временным
  самоподписанным сертификатом `CN=Compacty Test` (подписи и timestamp у `Compacty.exe` и установщика,
  `publisherName` в `app-update.yml`; статус `UnknownError` из-за недоверенного корня),
  `npm run desktop:update-smoke` (текущий фид → `updateAvailable: false`, подменённый `version: 0.1.1`
  → `updateAvailable: true`) и `COMPACTY_REQUIRE_SIGNING=1` без сертификата (ранняя ошибка, код 1).
  `PickingPlanner` изменён для группировки последовательных дубликатов; все 207 тестов проходят
  (Debug и Release). Ограничения: Windows x64 собирается локально (`desktop:pack`), Linux x64
  AppImage — в CI (`desktop:pack:linux`, `ubuntu-latest`); доверенный сертификат подписи
  кода и хостинг update-фида не входят в репозиторий (текущий установщик подписан временным
  самоподписанным сертификатом); workflows CI/Pages/Release подготовлены в `.github/workflows/`,
  но требуют push в GitHub-репозиторий, включения Pages и настройки variables/secrets; публичные
  ссылки на установщик/AppImage и production-подпись остаются настройками репозитория.
- **Бенчмарки (MVP-11):** `benchmarks/Compacty.Palletization.Benchmarks` — BenchmarkDotNet и
  `--baseline`-отчёт (M-01…M-09) по 7 детерминированным наборам для стратегии по умолчанию
  (`SurfaceAwareOptimizer`); исторические замеры M-01…M-09 на Beam-4 + EMS — от 0,07 до ~0,52 с на
  набор (запас до 10 с), нарушений жёстких ограничений 0.
- **Тесты:** 207/207 проходят в Debug и Release (`xUnit 2.9.3`, анализаторы xUnit включены как ошибки).
- **Phase 4:** генерация кандидатов и состояние ветки выделены; `BeamSearchOptimizer`,
  `LayerBasedOptimizer` и `--compare` с отчётом готовы. Явная стратегия Beam Search ширины 4
  (ADR-016) не уступает Greedy по числу товаров и укладывается в бюджет; с итерации 68 стратегия по
  умолчанию — `SurfaceAwareOptimizer` (ADR-067), Greedy и Layer-Based доступны явно. Итерация 48 (ADR-047): контактная эвристика, box-top якоря и портфель эвристик Beam-4;
  в `--baseline` размещено mixed-100 100/100 (было 97), mixed-300 171/300 (161),
  heights-150 119/150 (113), restricted-100 97/100 (84), multipallet-120 118/120 (107),
  padded-100 100/100 (100), homogeneous-200 200/200 (200). Итерация 49 (ADR-048): EMS-генератор
  кандидатов с инкрементальным списком максимальных пустых пространств и `--generator ep|ems`.
  Итерация 50 (ADR-049): EMS-эвристика получила best-fit по остаточному объёму пустого пространства
  (`Smallest`/`None`/`Largest`) и портфель из трёх профилей `ContactFirst`; `--compare 4` показывает,
  что `beam-4/ems` не уступает EP по числу размещённых и быстрее в 1,6–4 раза: mixed-100 100/100
  (0,21 с против 0,36 с), mixed-300 171/300 (0,49 с против 1,57 с), homogeneous-200 200/200
  (0,36 с против 1,41 с), heights-150 121/150 против 119/150 (0,19 с против 0,61 с),
  restricted-100 98/100 против 97/100 (0,08 с против 0,16 с), multipallet-120 119/120 против
  118/120 (0,26 с против 0,53 с), padded-100 100/100 (0,17 с против 0,35 с).
  Итерация 51 (ADR-050): EMS стал генератором по умолчанию для `BeamSearchOptimizer`,
  `GreedyExtremePointsOptimizer` и `LayerBasedOptimizer`, а также для `--generator` в хосте;
  `--generator ep` оставлен для явного выбора EP. EMS учитывает выравнивание по палете при допуске
  нависания и выдаёт диагностические origins при неразмещаемом товаре; `--baseline` по умолчанию
  (Beam-4 + EMS): mixed-100 100/100 (0,22 с), mixed-300 171/300 (0,52 с), homogeneous-200 200/200
  (0,37 с), heights-150 121/150 (0,22 с), restricted-100 98/100 (0,07 с), multipallet-120
  119/120 (0,25 с), padded-100 100/100 (0,17 с).
- **Phase 5:** в `RuleSet.Default` действуют три правила: `food` — ничего нельзя ставить сверху
  (`NoStackOnTaggedRule("food")`, ADR-017); `water` — пак с водой нельзя ставить на пак с водой
  (`NoStackOnSameTagRule("water")`, ADR-018); `fragile` — разрешены только `WDH`/`DWH`, поворот
  в горизонтальной плоскости (`UprightTaggedOrientationRule("fragile")`, ADR-019). Правила действуют
  в оптимизаторах, валидаторе и sidecar-хосте, покрыты тестами. Правила `incompatible:` и запрет
  штабелирования на `fragile` удалены.
- **Phase 6:** sidecar-хост с JSON-контрактом и web-first приложение `samples/WebDemo` (PWA + Electron):
  ручная укладка, магнит 25 мм и автопоиск позиции/уровня, отмена/удаление последней коробки
  (`Ctrl+Z`/«Отменить»), ПКМ-панорама камеры, поворот `R` по кругу ориентаций, счёт и рекорды,
  авторасчёт по умолчанию `SolveDefault`, переключение раскладок, подтверждение рестарта; база
  продуктов — 70 уникальных товаров (25 прежних + 45 новых, из них 20 малых; `docs/PACK_SIZES.md`,
  веса справочные), дополнительные наборы и
  отдельный движковый демо-клиент удалены (ADR-055); в итерации 57 добавлена подсветка отличий ручной
  и автоматической раскладок (ADR-056), в итерации 58 — просмотр `PickingPlan` с пошаговой
  авто-анимацией комплектации (ADR-057), в итерации 59 — упрощение карточки финиша и панели плана, а
  также удаление из web-сборки нестандартных стратегий/генераторов (ADR-058), в итерации 60 —
  `Ctrl+Z`/панорама ПКМ и удаление подсветки удаляемой коробки (ADR-059), в итерации 61 — NSIS-установщик
  Electron, опциональная подпись кода и авто-обновление через `electron-updater` (ADR-060), в итерации
  62 — меню 5 уровней, прогресс/рекорды, 50-товарная база (25 SKU × 2, дубликаты подряд) и
  группировка последовательных дубликатов в `PickingPlanner` (ADR-061), в итерации 63 — 70
  уникальных товаров (20 малых), 9 уровней-отделов от 10 до 150 товаров и 1–2 палет, дубликаты на
  уровне подряд (ADR-062), в итерации 64 — счёт без времени и дашборд «Следующие» из 5 позиций
  (ADR-063), в итерации 65 — бонус за качество укладки в очках (ADR-064), в итерации 66 —
  мультипликативный учёт промежутков между товарами (ADR-065), в итерации 67 — портфель эвристик
  Beam Search и выбор автораскладки по качеству без глубоких впадин и промежутков (ADR-066), в
  итерации 68 — `SurfaceAwareOptimizer` по умолчанию, авто-ориентации `WDH`/`DWH`, метрики
  `SurfaceQuality`, `SurfaceColumnPlanner`/`SurfaceLocalSearch`, `verify-auto-layout` и
  документированные исключения для 3 уровней (ADR-067), в итерации 69 — чанковая сборка снизу
  вверх через `ChunkSplitter`, чанковая опора в builder/column planner/local search,
  `SurfaceChunkRepair`, метрики покрытия площади/периметра и выбор покрытия среди V1-проходящих
  раскладок (ADR-068), в итерации 70 — лоадер «Считаем автораскладку…» на время синхронного
  `SolveDefault` с отменой устаревших расчётов (ADR-069), в итерации 71 — песочница с выбором палет
  и товаров/случайной генерацией и оптимизация ручной укладки больших наборов (ADR-070), в итерации
  72 — свободный выбор оставшегося товара, удаление произвольной коробки с каскадным возвратом
  потерявших опору, «Новый набор» без выхода в меню и адаптированные подписи песочницы (ADR-071), в
  итерации 73 — процедурные текстуры коробок и паллет, low-poly склад с динамикой, свет/тени/туман и
  настройка «Меньше движения» (ADR-072), в итерации 74 — онбординг, процедурные звуки, мобильный
  layout/touch и доступность модальных окон/фокуса (ADR-073), в итерации 75 — конфигурируемая
  кнопка «Скачать приложение» (ADR-074), в итерации 76 — GitHub Actions CI, деплой Web/PWA на
  GitHub Pages и публикация Electron-релиза по тегу (ADR-075), в итерации 77 — стрелки ориентации
  на призраке и поворот текстуры коробки (ADR-076), в итерации 78 — плашка ограничений
  food/water/fragile в карточке товара (ADR-077), в итерации 79 — разметка каталога тегами и
  стековые ограничения в `SurfaceColumnPlanner` (ADR-078), в итерации 80 — подсказка причины
  запрета для красного призрака (ADR-079), в итерации 81 — прицельная позиция остаётся красной при
  запрете food/water/fragile, текст fragile сокращён (ADR-080), в итерации 82 — спиннер лоадеров
  продолжает вращаться при «Меньше движения» (ADR-081), в итерации 83 — мобильные touch-жесты:
  перетаскивание предмета, камера с пустого места и двумя пальцами (ADR-082), в итерации 84 — призрак
  виден сразу, drag коробки/призрака, зум щипком и поворот камеры одним пальцем вне коробки (ADR-083),
  в итерации 85 — фоновая музыка, WASD-камера в ограниченной области вместо ПКМ и крыша склада
  (ADR-084), в итерации 86 — Linux AppImage, две ссылки скачивания Windows/Linux и Linux-джобы
  workflow (ADR-085), в итерации 87 — исправление Linux smoke: SwiftShader/WebGL2 и явная ошибка
  недоступности WebGL2 (ADR-086).
- Локальная эвристика оптимизатора: профиль по умолчанию `ContactFirst` — `z` меньше → площадь
  контакта с палетой/коробками больше → доля опоры больше → дисбаланс после установки (по всем палетам)
  меньше → индекс палеты → `y` → `x` → ориентация; в портфеле Beam-4 с EP также используются
  `SupportFirst` (`z` → опора → контакт → дисбаланс) и `SupportAboveHeight` (опора → `z` → контакт →
  дисбаланс). Для EMS между `z` и контактом/опорой сравнивается остаточный объём содержащего пустого
  пространства; в EMS-портфеле 7 прогонов (`Smallest`/`None`/`Largest`, `ReverseX`, `MinHeight`,
  `HeightSquareDelta` + `ReverseX`), итог выбирается по качеству раскладки (ADR-066). Причины отказа и счётчики
  (`bounds`, `height`, `overlap`, `support`, `rule`) доступны в `Unplaced`.
