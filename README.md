# Compacty — Palletization Engine

Независимое от Godot и графики алгоритмическое ядро трёхмерной палетизации прямоугольных товаров.

> **Статус:** MVP реализован (обновлено 2026-12-23, итерация 51). Библиотека `Compacty.Palletization`
> (`net11.0`, без внешних зависимостей) и 155 тестов готовы и проходят в Debug и Release. Интеграция со
> стандартным Godot через sidecar-хост `Compacty.Palletization.Host` (JSON-контракт, выбор стратегии
> `--optimizer`, проверка ручной раскладки `--layout`) и игровое демо на чистом GDScript
> (`samples/GodotDemo`): только ручная укладка на демо-наборе со счётом, рекордами и сравнением с
> авторасчётом после финиша, минимальный HUD без кнопок вместо текстового окна, управление мышью
> (ЛКМ — поставить, ПКМ — подсветить и убрать коробку с обязательной повторной установкой),
> `R` — рестарт с подтверждением, `Shift+Q`/`Shift+E` — поворот вокруг вертикальной оси, `Q`/`E` —
> наклон вокруг горизонтальной (после поворота автопоиск ищет допустимое место, включая другие уровни
> палеты; если ось запрещена или не меняет габариты, выбирается другая разрешённая ось, поэтому
> повороты работают на всех товарах); отмена хода и пропуск товаров удалены; при недопустимом
> наведении призрак сам ищет ближайшую подходящую позицию, при уходе курсора за палету не пропадает,
> а прижимается к её краю и при необходимости находит место на другом уровне палеты; поворот и
> перемещение плавно анимируются; после финиша компактная карточка показывает только счёт, переключатель
> «Подсветить отличия», кнопки смены раскладки («Показать авторасчёт»/«Показать мою раскладку») и
> «Начать заново», а также подсвечивает розовым различия между раскладками (одинаковые коробки
> сопоставляются по месту, допуск сдвига 2 см, подсветка строго по своей стороне); демо-набор собран из
> транспортных паков продуктов Żabka (12 конкретных SKU ×2 в базовом наборе и 4 сезонных набора по
> 8 уникальных SKU ×2, всего 32 уникальных сезонных SKU без базовых якорей, автовыбор по месяцу;
> реальные форматы упаковок и каталоги коробов, справочный вес без критериев, см.
> `docs/PACK_SIZES.md`) (ADR-020…ADR-050); плюс тонкий прототип сканирования
> `samples/ScannerPrototype` (справочник JSON/CSV из WMS-выгрузки, GTIN-14/SSCC/GS1 и иерархия
> штука → короб → паллета, запрос к хосту через `--stdio`, вывод раскладки и `pickingPlan`) и
> PWA-клиент ТСД с сессией сбора `samples/ScannerTerminal` (DataWedge/клавиатурный ввод,
> подтверждение шагов `pickingPlan`, проверка через `--layout`, HTTPS/self-signed dev-сертификат,
> сохранение сессий на диск и офлайн-очередь сканов). Бенчмарк-инфраструктура (`benchmarks/`,
> Baseline-отчёт M-01…M-09, время ≤ 10 с), Beam Search (стратегия по умолчанию, ширина 4) и Layer-Based
> готовы; `--compare` сохраняет отчёт сравнения стратегий; в Phase 5 действуют правила `food` (только
> наверху), `water` (не на `water`) и `fragile` (только upright) (ADR-017…ADR-019);
> см. [docs/ROADMAP.md](docs/ROADMAP.md).

## Назначение

Движок получает палету (или несколько палет) и полный список товаров (экземпляров с индивидуальными
правилами), рассчитывает конечную раскладку, проверяет её корректность, оценивает качество и формирует
план комплектации последовательными чанками. Ядро используется игрой на Godot (3D-головоломка) и
другими приложениями; для стандартного Godot без C# есть sidecar-хост (см. раздел «Интеграция с Godot»).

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
Конвейер: проверка входа → `IPlacementOptimizer` (по умолчанию `BeamSearchOptimizer` ширины 4; для
сравнения и явного выбора доступны `GreedyExtremePointsOptimizer` и `LayerBasedOptimizer`) → `FinalLayout` (все палеты, включая пустые)
→ `INoteRule` → независимый `LayoutValidator` → `LayoutAnalyzer` → `EvaluationPolicy` → `PickingPlanner`.
Ошибки входа возвращаются как `InvalidInput` с `InputErrors`; отмена — `Cancelled`; ожидаемые ошибки не
бросаются исключениями. Для расширения можно передать свой `IPlacementOptimizer` в конструктор движка
и/или свой `RuleSet` (правила размещения, финальные правила, note-правила).

## Интеграция с Godot (sidecar)

Ядро не зависит от Godot, поэтому со стандартным Godot (без C#) оно работает через sidecar-хост:

- **Хост** `src/Compacty.Palletization.Host/` — консольное .NET-приложение `net11.0`, которое принимает
  JSON-запрос и возвращает JSON-ответ, вызывая `PalletizationEngine` как есть. Режимы: файловый
  (`Host request.json response.json [--pretty] [--optimizer <spec>]` или `--layout <layout.json>` для
  проверки/оценки ручной раскладки через `PalletizationEngine.EvaluateLayout`) и `--stdio`.
  `--optimizer` принимает `beam[:N]` (по умолчанию `beam:4`), `greedy` или `layer`; выбранная стратегия
  возвращается в ответе как `optimizer` (`{id, beamWidth}`), при `--layout` — `optimizer = null`.
  Протокольные ошибки — `ok=false` с кодом `InvalidJson`/`InvalidRequest`/`InternalError`; ошибки входа
  движка — `ok=true`, `status="InvalidInput"`, `inputErrors`; обычное решение — `ok=true` +
  `finalLayout`/`evaluation`/`unplaced`/`pickingPlan`/`diagnostics`, нарушения ручного хода — в
  `evaluation.violations`.
- **Демо** `samples/GodotDemo/` — игровой проект на чистом GDScript (GL Compatibility), только ручная
  укладка: при запуске автоматически загружается сезонный набор по месяцу (`data/seasonal_*.json`),
  fallback — `data/sample_request.json`; выбора пресетов/стратегий, авторасчёта, плана комплектации,
  загрузки JSON из окна и текстового окна отчёта нет. Вместо окна — минимальный HUD (товар, габариты,
  справочный вес, время, `Размещено: N / M`, рекорд, строка
  сообщений; кнопок в HUD нет, без полей XYZ/паллеты/ориентации/лимита) и легенда управления справа
  снизу. Товар ставится мышью с магнитной привязкой к сетке 10 мм, краям палеты и граням коробок
  (радиус 25 мм), призрачным предпросмотром и возможностью опоры на две коробки одной высоты; активная
  паллета определяется наведением. Если наведённая позиция недопустима (пересечение, мало опоры и
  т.п.), призрак автоматически переходит в ближайшую подходящую позицию на том же уровне — клик ставит
  туда; если на текущем уровне места нет (в том числе при уводе курсора за край палеты), проверяются
  другие уровни активной палеты — пол и верхушки коробок — и выбирается ближайшая допустимая точка;
  красный призрак остаётся только когда подходящего места на палете нет, и тогда клик игнорируется без
  предупреждений. При удержании ПКМ коробка под курсором подсвечивается; отпускание ПКМ на ней убирает
  коробку. Убранный товар нужно поставить снова, пока он не поставлен, другие коробки убирать нельзя.
  Отмена хода по `S` и пропуск товаров удалены. `R` открывает окно подтверждения рестарта (`Enter` —
  подтвердить, `Esc` — отменить), таймер на это время останавливается. Повороты: `Shift+Q`/`Shift+E` —
  вокруг вертикальной оси, `Q`/`E` — вокруг горизонтальной; если ось запрещена или не меняет габариты
  (симметричные стороны), выбирается другая разрешённая ось с видимым поворотом, поэтому клавиши
  работают на всех товарах демо-набора. После поворота автопоиск заново ищет допустимое место рядом с
  курсором, а при необходимости — на другом уровне палеты. При уводе курсора за палету призрак не
  пропадает, а прижимается к ближайшему краю активной паллеты; если на полу у края места нет,
  автопоиск поднимается на верхушки коробок (второй, третий и т.д. уровень). Поворот и подтягивание
  призрака (включая автопоиск позиции) плавно анимируются.
  Ход проверяет хост `--layout`, в конце считаются очки (размещённые, ворота, время); карточка финиша —
  компактная панель сверху без разворачиваемого текста и подробностей: только счёт (`Очки: N`),
  переключатель «Подсветить отличия», кнопка смены раскладки «Показать авторасчёт» / «Показать мою
  раскладку» (переключает 3D-сцену между ручной и автоматической; ручные размещения, счёт и рекорд не
  меняются; появляется после готовности авторасчёта) и кнопка «Начать заново». Подсветка отличий
  розовым: только реально несовпавшие коробки текущей раскладки — смещённые больше чем на 2 см, с
  другой ориентацией/типом или без пары в другой раскладке; одинаковые коробки сопоставляются по
  фактическому положению, а не по `itemId`, поэтому совпавшая коробка не подсвечивается из-за чужого
  `itemId`. Окно подтверждения рестарта центрируется через `CenterContainer` (до 360 px) и не
  растягивается. Рекорд хранится в `user://compacty_game_records.json`. Путь к хосту — через
  `COMPACTY_HOST` или по поиску `artifacts/host/…` и `src/…/bin/{Release,Debug}/net11.0/…`.
- **Прототип сканирования** `samples/ScannerPrototype/` — тонкий консольный клиент: код сканера →
  справочник JSON/CSV из WMS-выгрузки → JSON-запрос → хост `--stdio` → раскладка и пошаговый
  `pickingPlan`. Поддерживаются EAN/UPC, GTIN-14, SSCC-18, GS1-строки (`(01)`, `(00)`, FNC1,
  `]C1`/`]d2`/`]Q3`), проверка контрольных цифр и иерархия `unit`/`case`/`pallet` (штука → короб →
  паллета); в демо-справочнике подтверждённые EAN и коды `DEMO:<typeId>`, для WMS-выгрузки —
  `wms_export.csv`. Общая логика справочника/GS1/запроса/хоста вынесена в `samples/ScannerCore`.
- **Терминал сбора (ТСД/PWA)** `samples/ScannerTerminal/` — веб-клиент (DataWedge/клавиатурный
  ввод) и сервер сессий: сессия хранит сканы, метки паллет SSCC, план `pickingPlan` и подтверждения
  шагов; после подтверждения всех шагов сборка проверяется через хост `--layout`. Поддерживаются
  HTTPS (`--listen https://...`, свой `--cert` или auto self-signed dev-сертификат с `.crt` для
  доверия на Android), сохранение сессий в `--data-dir` (переживают перезапуск сервера) и
  офлайн-очередь сканов в PWA (localStorage + service worker, автодосылка при связи). PWA-манифест,
  service worker (оболочка), иконки; API `/api/sessions/...`. Ядро и Godot-демо не меняет.

Сборка и headless-проверка демо:

```powershell
dotnet build Compacty.slnx -c Debug
$env:COMPACTY_AUTOTEST = "1"
& "D:\Steam\steamapps\common\Godot Engine\godot.exe" --headless --path samples/GodotDemo
```

Запуск прототипа сканирования:

```powershell
dotnet run --project samples/ScannerPrototype -- `
  --scan 5903228103162 --scan 8437027051364 --scan DEMO:tomcio-cezar

# пример с WMS-выгрузкой (штука → короб → паллета, GTIN-14 и SSCC)
dotnet run --project samples/ScannerPrototype -- `
  --catalog samples/ScannerPrototype/wms_export.csv `
  --scan 15903228103169 --scan "(01)18437027051361" --scan 359032281031600003
```

Запуск терминала сбора (PWA + API, HTTPS/офлайн-очередь/сохранение сессий):

```powershell
dotnet run --project samples/ScannerTerminal
# HTTP: http://localhost:5080/ на ПК
# HTTPS для Android/PWA (self-signed dev-сертификат создаётся автоматически):
dotnet run --project samples/ScannerTerminal -- --listen http://0.0.0.0:5080 --listen https://0.0.0.0:5443

# проверка без сканера (E2E через API): сервер, сканы, подтверждения, --layout, undo/reset
powershell -ExecutionPolicy Bypass -File samples/ScannerTerminal/test_without_scanner.ps1
```

Подробности — в [samples/GodotDemo/README.md](samples/GodotDemo/README.md),
[samples/ScannerPrototype/README.md](samples/ScannerPrototype/README.md),
[samples/ScannerTerminal/README.md](samples/ScannerTerminal/README.md) и
[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) (§15).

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

Кандидатные координаты вынесены в `ICandidateGenerator` с реализацией
`ExtremePointCandidateGenerator`; все стратегии используют её по умолчанию. Генератор заполняет
переиспользуемый список координат, сохраняет порядок перебора и не отвечает за допустимость —
проверки границ, высоты, опоры и пересечений остаются в общем `PlacementEvaluator` и правилах.
Состояние палеты вынесено в клонируемый `PalletSearchState`, состояние ветки поиска — в `SearchBranch`.
`BeamSearchOptimizer(beamWidth: 4)` — стратегия по умолчанию (ADR-016) поверх того же генератора и
проверок: ширина 1 точно воспроизводит Greedy, жадное продолжение всегда остаётся в луче, поэтому число
размещённых товаров не меньше, чем у Greedy. `LayerBasedOptimizer` упаковывает товары в горизонтальные
слои с одинаковой базовой высотой и высотой слоя не меньше высоты товара; на `homogeneous-200` он
размещает 200/200 со статусом `Solved`, но на смешанных наборах уступает Greedy по числу товаров.
`--compare 4` сохраняет сравнение трёх стратегий в `compare.md`/`compare.json`; `--baseline` и
`EngineBenchmarks` измеряют стратегию по умолчанию (Beam-4). Greedy остаётся доступным явно:
`new PalletizationEngine(new GreedyExtremePointsOptimizer())`.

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
├── docs/                               # ARCHITECTURE, ALGORITHMS, DECISIONS, ROADMAP, PACK_SIZES и др.
├── samples/
│   ├── GodotDemo/                       # игровое демо на GDScript (GL Compatibility): только ручная укладка
│       ├── project.godot, main.tscn
│       ├── scripts/palletization_client.gd   # запуск хоста, опрос, таймаут, отмена
│       ├── scripts/main.gd                   # 3D-сцена, HUD, легенда, ручная укладка, карточка финиша
│       └── data/                             # sample_request.json, seasonal_*.json и примеры JSON для хоста/доков
│   ├── ScannerCore/                      # общая логика сканеров: справочник JSON/CSV, GS1, запрос, хост
│   ├── ScannerPrototype/                 # тонкий прототип «скан → запрос → раскладка»
│   │   ├── catalog.json                      # демо-справочник кодов (EAN / DEMO:<typeId>)
│   │   ├── wms_export.csv                    # пример выгрузки WMS: unit → case → pallet (GTIN-14/SSCC)
│   │   └── Program.cs, README.md
│   └── ScannerTerminal/                  # PWA-клиент ТСД (DataWedge) + сервер сессий сбора
│       ├── Program.cs, SessionService.cs, SessionModels.cs
│       └── wwwroot/                          # index.html, app.js, styles.css, manifest, sw.js, иконки
├── src/
│   ├── Compacty.Palletization/          # ядро, без NuGet-зависимостей
│   │   ├── Domain/                      # id, размеры, Ratio, ориентации, товары, палеты,
│   │   │                                # настройки, Placement, FinalLayout, статусы
│   │   ├── Geometry/                    # Box3, BoxGeometry, OrientationGeometry, SupportGeometry, HeightField
│   │   ├── Rules/                       # IPlacementRule/IFinalLayoutRule/INoteRule, RuleSet,
│   │   │                                # OrientationRule, SupportRule, PadNoteRule
│   │   ├── Optimization/                # IPlacementOptimizer, ICandidateGenerator, GreedyExtremePointsOptimizer,
│   │   │                                # BeamSearchOptimizer, LayerBasedOptimizer, PalletSearchState,
│   │   │                                # SearchBranch, PlacementSolution, UnplacedItem, диагностика
│   │   ├── Analysis/                    # LayoutAnalyzer: Free Space, Perimeter, Top Surface, баланс
│   │   ├── Scoring/                     # EvaluationPolicy, SolutionComparer, ворота, статусы
│   │   ├── Validation/                  # независимый LayoutValidator и ViolationCodes
│   │   ├── Picking/                     # PickingPlanner: чанки по V_chunk, шаги, пометки
│   │   └── Api/                         # PalletizationEngine, Request/Result, InputErrorCodes
│   └── Compacty.Palletization.Host/     # sidecar-хост: JSON-запрос → PalletizationEngine → JSON-ответ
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
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Компоненты, модели данных, контракты API, тестирование, интеграция с Godot |
| [docs/ALGORITHMS.md](docs/ALGORITHMS.md) | Формальная постановка, эвристика Greedy+EP, метрики, многокритериальность |
| [docs/ROADMAP.md](docs/ROADMAP.md) | Этапы разработки, задачи MVP и их состояние |
| [docs/DECISIONS.md](docs/DECISIONS.md) | Архитектурные решения (ADR), закрытые вопросы Q-01…Q-15 |

## Текущее состояние

- **Реализовано (MVP-00…MVP-10):** ядро и публичный API, сценарии TS-01…TS-09, контрактные тесты,
  тест производительности на 100 и 300 товарах (порог 10 с; стратегия по умолчанию укладывается с запасом).
- **Интеграция с Godot (sidecar):** хост `Compacty.Palletization.Host` (JSON-контракт, выбор стратегии
  `--optimizer`, тесты `Host/`) и игровое демо `samples/GodotDemo` на чистом GDScript для стандартного
  Godot 4.7.2: только ручная укладка на демо-наборе, минимальный HUD и легенда вместо текстового окна,
  управление мышью, поворот коробки кнопками `⟲`/`⟳` и `Q`/`E`, лимит пропуска 10%, счёт, рекорды и
  сравнение с авторасчётом после финиша; headless-проверка (`COMPACTY_AUTOTEST=1`) стартует ручную игру
  и проверяет первый ход через хост (`MANUAL_OK`/`OK`, код 0).
- **Бенчмарки (MVP-11):** `benchmarks/Compacty.Palletization.Benchmarks` — BenchmarkDotNet и
  `--baseline`-отчёт (M-01…M-09) по 7 детерминированным наборам для стратегии по умолчанию; время —
  десятки–сотни мс (запас до 10 с), нарушений жёстких ограничений 0.
- **Тесты:** 155/155 проходят в Debug и Release (`xUnit 2.9.3`, анализаторы xUnit включены как ошибки).
- **Phase 4:** генерация кандидатов и состояние ветки выделены; `BeamSearchOptimizer`,
  `LayerBasedOptimizer` и `--compare` с отчётом готовы. Стратегия по умолчанию — Beam Search ширины 4
  (ADR-016): не уступает Greedy по числу товаров и укладывается в бюджет; Greedy и Layer-Based доступны
  явно. EMS не реализован (отложен до подтверждённой нехватки плотности EP).
- **Phase 5:** в `RuleSet.Default` действуют три правила: `food` — ничего нельзя ставить сверху
  (`NoStackOnTaggedRule("food")`, ADR-017); `water` — пак с водой нельзя ставить на пак с водой
  (`NoStackOnSameTagRule("water")`, ADR-018); `fragile` — разрешены только `WDH`/`DWH`, поворот
  в горизонтальной плоскости (`UprightTaggedOrientationRule("fragile")`, ADR-019). В демо добавлены
  пресеты `Вода (3)` (2/3), `Еда наверху (15)` (13/15) и `Хрупкое (2)` (1/2), у неразмещённых
  `rule > 0` (примеры JSON остаются в `samples/GodotDemo/data/` для хоста и документации).
  Правила `incompatible:` и запрет штабелирования на `fragile` удалены.
- **Phase 6:** интеграция с Godot через sidecar и игровой слой — ручная укладка в демо на демо-наборе
  (ход проверяется хостом `--layout`), магнитная привязка и опора на две коробки, автопоиск ближайшей
  допустимой позиции при недопустимом наведении (пересечение/опора исключаются, текстовых причин нет),
  осевые повороты `Shift+Q`/`Shift+E` (вертикальная ось) и `Q`/`E` (горизонтальная) без кнопок поворота
  (все разрешённые ориентации хранятся по именам; после поворота автопоиск ищет допустимое место,
  включая другие уровни палеты; при запрещённой оси или одинаковых габаритах выбирается другая
  разрешённая ось, дающая видимый поворот), удаление поставленных коробок ПКМ с подсветкой при удержании и
  обязательной повторной установкой убранного товара, `R` — рестарт с подтверждением и без кнопки в
  HUD (`S`-отмена и пропуск товаров удалены), удержание призрака у края палеты при уходе курсора и
  межуровневый автопоиск (пол и верхушки коробок) при отсутствии места на текущем уровне, плавная
  анимация призрака, легенда, минимальный HUD без кнопок, таймер, счёт
  `100×placed + 25×placed при воротах + 500 за Solved − штраф за время`, победа — `Solved`, сравнение с
  авторасчётом после финиша, переключение 3D-сцены между ручной и автоматической раскладкой по кнопке
  (с сохранением счёта/рекорда и одинаковыми цветами типов), компактная карточка финиша без
  разворачиваемого текста (только счёт, «Подсветить отличия», смена раскладки и «Начать заново»),
  подсветка различий между ручной и автоматической раскладкой (розовым, со сравнением одинаковых
  коробок по месту, допуском сдвига 2 см и подсветкой только несовпавших коробок текущей раскладки),
  центрированное нерастягивающееся окно подтверждения рестарта, рекорды на набор в
  `user://compacty_game_records.json`; базовый набор — 24 пака 12 SKU Żabka, плюс 4 сезонных набора
  по 16 паков 8 уникальных SKU (всего 32 уникальных сезонных SKU, без базовых якорей; автовыбор
  по месяцу: `seasonal-winter/spring/summer/autumn`), веса паков (`weightGrams`) выводятся в HUD
  только как справка, без критериев/ограничений по весу (`docs/PACK_SIZES.md`)
  (ADR-020…ADR-050). Godot .NET edition не требуется.
- **Прототип сканирования (Phase 6, ADR-047, ADR-048):** `samples/ScannerPrototype` — отдельный
  консольный клиент «скан → запрос → раскладка»: справочник JSON или CSV из WMS-выгрузки, разбор и
  проверка EAN/UPC/GTIN-14/SSCC/GS1-строк, иерархия `unit`/`case`/`pallet` (штука → короб → паллета),
  сборка JSON-запроса, вызов хоста через `--stdio` и вывод `status`, паллет и шагов `pickingPlan`.
  Ядро, хост и Godot-демо не менялись; веса остаются справочными.
- **Терминал сбора ТСД/PWA (Phase 6, ADR-049):** `samples/ScannerTerminal` — ASP.NET Core minimal API
  и PWA-страница (`wwwroot/`): DataWedge/клавиатурный ввод, очередь сканов, состояние сессии
  (товары, метки паллет SSCC, шаги `pickingPlan` с подтверждением, отмена последнего скана, сброс),
  проверка собранной раскладки через `--layout` после завершения; ошибки `400/404/409/502` в JSON.
  PWA-манифест, service worker (кэш оболочки) и иконки; API также пригодно для Intent-output/автоматизации.
  Общая логика вынесена в `samples/ScannerCore`. Ядро, хост и Godot-демо не менялись.
- **HTTPS, PWA, сохранение сессий и офлайн-очередь (Phase 6, ADR-050):** `samples/ScannerTerminal`
  поддерживает несколько `--listen` (HTTP и HTTPS), PFX `--cert`/`--cert-password` или авто-генерацию
  self-signed dev-сертификата (`dev-cert.pfx` + `dev-cert.crt` в `%LOCALAPPDATA%\Compacty\ScannerTerminal`,
  SAN: localhost/имя ПК/локальные IP); сессии сохраняются в `--data-dir` JSON-файлами (атомарная
  запись) и переживают перезапуск сервера; PWA-клиент кэширует последнее состояние и очередь сканов
  в `localStorage`, показывает «В очереди: N», досылает автоматически при связи/каждые 4 с/по кнопке,
  а офлайн-перезагрузка страницы работает из service worker. Проверено: HTTPS health по
  самоподписанному сертификату, восстановление сессии после рестарта, офлайн-очередь с перезагрузкой
  страницы без сервера и автосинхронизацией после возврата сервера; 155 тестов ядра проходят.
- Локальная эвристика оптимизатора: доля опоры ↓ больше → `z` меньше → дисбаланс после установки
  (по всем палетам) меньше → индекс палеты → `y` → `x` → ориентация; причины отказа и счётчики
  (`bounds`, `height`, `overlap`, `support`, `rule`) доступны в `Unplaced`.
