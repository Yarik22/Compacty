# Compacty — Palletization Engine

Независимое от Godot и графики алгоритмическое ядро трёхмерной палетизации прямоугольных товаров.

> **Статус:** MVP реализован (обновлено 2026-12-23, итерация 55). Библиотека `Compacty.Palletization`
> (`net11.0`, без внешних зависимостей) и 168 тестов готовы и проходят в Debug и Release. Интеграция со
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
> `docs/PACK_SIZES.md`) (ADR-020…ADR-046). Бенчмарк-инфраструктура (`benchmarks/`,
> Baseline-отчёт M-01…M-09, время ≤ 10 с), Beam Search (стратегия по умолчанию, ширина 4; контактная
> эвристика, box-top якоря и портфель эвристик — ADR-047), Layer-Based и отдельный EMS-генератор
> кандидатов (`EmptyMaximalSpaceCandidateGenerator`, ADR-048; best-fit по остаточному объёму
> пустого пространства, портфель профилей и статус генератора по умолчанию — ADR-049/ADR-050) готовы;
> `--compare` сохраняет отчёт сравнения стратегий и генераторов EP/EMS; в итерации 52 добавлен
> web-first прототип `samples/WebDemo` — TypeScript + Vite + Three.js + C# WASM (ADR-051): та же
> библиотека ядра и JSON-контракт хоста собираются в WebAssembly, статическая SPA готова к
> размещению на любом хостинге и будущей упаковке в Tauri/Electron; в итерации 53 JSON-контракт
> переведён на source-generated `System.Text.Json`, включён полный trimming (WASM-бандл уменьшен
> с ~24,3 до ~3,9 МБ), добавлены магнит 25 мм с автопоиском позиции/уровня, понятный HUD и поворот
> одной кнопкой `R`/`Shift+R` по кругу всех ориентаций (ADR-052); в итерации 54 web-прототип стал
> PWA (manifest, иконки, service worker с precache и офлайн-режимом, `.br`/`.gz`-предсжатие: 4,41 МБ
> → 1,26 МБ Brotli), оставлена одна база продуктов (без сезонных наборов), упрощён HUD, добавлено
> удаление коробки ПКМ, подтверждение «Заново», а «Завершить» активна только после размещения всех
> товаров и запускается вручную (ADR-053); в итерации 55 убран плавающий контейнер-подсказка и
> добавлена десктоп-упаковка на Electron 45 (`desktop/main.cjs`, `app://bundle`, ASAR, скрипты
> `desktop`/`desktop:smoke`/`desktop:pack`/`desktop:build`, smoke-проверка упакованного
> `Compacty.exe`; Tauri не выбран из-за отсутствия Rust) (ADR-054); в Phase 5 действуют правила `food` (только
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

Сборка и headless-проверка демо:

```powershell
dotnet build Compacty.slnx -c Debug
$env:COMPACTY_AUTOTEST = "1"
& "D:\Steam\steamapps\common\Godot Engine\godot.exe" --headless --path samples/GodotDemo
```

Подробности — в [samples/GodotDemo/README.md](samples/GodotDemo/README.md) и
[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) (§15).

## Web-first прототип (TypeScript + Three.js + C# WASM)

`samples/WebDemo/` — статическая SPA с ручной палетизацией; ядро `Compacty.Palletization` не
переписывалось и вызывается из браузера через C# WASM (`Microsoft.NET.Sdk.WebAssembly`) и тот же
JSON-контракт, что у sidecar-хоста (`EvaluateLayout`, `Solve`, авторасчёт Beam-4 + EMS). Код не
использует серверные API; та же сборка упакована в десктоп-приложение на Electron
(`desktop/main.cjs`, `@electron/packager`, ADR-054) и при необходимости может быть обёрнута в Tauri
(ADR-051). JSON-контракт хоста переведён на source-generated `System.Text.Json` (`HostJsonContext`,
`HostResponseDtos`), WASM собирается с `PublishTrimmed=true` и
`JsonSerializerIsReflectionEnabledByDefault=false`: `_framework` занимает ~3,86 МБ (15 файлов) вместо
~24,3 МБ без trimming (ADR-052). Это PWA: `manifest.webmanifest`, иконки 192/512 и генерируемый
после сборки service worker кешируют все 23 файла `dist/` для офлайн-запуска; сжимаемые файлы
предсжаты в `.br` и `.gz` (4,40 МБ → 1,26 МБ Brotli / 1,56 МБ gzip), а `npm run preview` отдаёт их
по `Accept-Encoding` (ADR-053). Десктоп-сборка работает через привилегированный протокол
`app://bundle/` (файлы из `dist/`/ASAR, без ограничений `file://`), с `contextIsolation`,
`sandbox` и `nodeIntegration: false`; smoke-тест проверяет загрузку приложения в скрытом окне и
упакованном `Compacty.exe` (ADR-054).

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
npm run desktop:pack   # упаковка в release/Compacty-win32-x64/Compacty.exe
npm run desktop:build  # build + desktop:pack
```

В прототипе одна база продуктов `sample_request.json` (24 пака; сезонные наборы удалены), 3D-сцена
Three.js (палеты, коробки, призрак, орбитальная камера), ручная укладка с сеткой 10 мм. Интерфейс
упрощён: карточка товара без артикула (цвет типа, название, габариты, вес), прогресс-бар, время,
рекорд; плавающего контейнера-подсказки («Можно ставить» / «Наведите на палету») нет — допустимость
показывает сам призрак, недопустимый клик игнорируется. Блока описания ориентации и кнопки поворота
нет — `R` перебирает все разрешённые ориентации по кругу
(`WDH → DWH → WHD → HWD → DHW → HDW`), `Shift+R` вращает в обратную сторону (в легенде указан
только `R`). Механика примагничивания (`placement.ts`) притягивает коробку к граням палеты и
соседних коробок в радиусе 25 мм, при недопустимой позиции автопоиском находит ближайшее свободное
место (включая другие уровни палеты), при уводе курсора за палету прижимает призрак к краю; жёлтый
призрак — примагничен, зелёный — сетка, красный — нельзя, а итоговую проверку хода выполняет
`EvaluateLayout` C# WASM. **ПКМ** по коробке подсвечивает и убирает её (товар возвращается в
текущие); **Завершить** активна только после размещения всех 24 товаров и запускается вручную
(автозавершения нет), после неё — счёт, рекорды в `localStorage`, авторасчёт `Beam-4 + EMS` и
переключение вида между своей и автоматической раскладкой. **Заново** спрашивает подтверждение
сброса и приостанавливает таймер. Для десктопа `desktop:pack` собирает
`release/Compacty-win32-x64/Compacty.exe` (ASAR ~4,6 МБ; папка ~362 МБ из-за Chromium, zip ~153 МБ);
Electron выбран вместо Tauri, так как Rust-тулчейн в окружении отсутствует. Подробности, архитектура
и ограничения — в [samples/WebDemo/README.md](samples/WebDemo/README.md).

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
`Largest`); `BeamSearchOptimizer` при `beamWidth > 1` и EMS-генераторе прогоняет портфель из трёх
профилей `ContactFirst` с этими предпочтениями и выбирает лучшую ветку по ранжированию. Генератор
выбирается через `--generator ems|ep` (по умолчанию `ems`) или передаётся в оптимизатор явно.
Состояние палеты вынесено в клонируемый `PalletSearchState`, состояние ветки поиска — в `SearchBranch`.
`BeamSearchOptimizer(beamWidth: 4)` — стратегия по умолчанию (ADR-016) поверх того же генератора и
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
(Beam-4 с EMS). Greedy остаётся доступным явно:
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
│   │   ├── project.godot, main.tscn
│   │   ├── scripts/palletization_client.gd   # запуск хоста, опрос, таймаут, отмена
│   │   ├── scripts/main.gd                   # 3D-сцена, HUD, легенда, ручная укладка, карточка финиша
│   │   └── data/                             # sample_request.json, seasonal_*.json и примеры JSON для хоста/доков
│   └── WebDemo/                         # web-first PWA + Electron: TypeScript + Vite + Three.js + C# WASM
│       ├── wasm/Compacty.Wasm.csproj, wasm/CompactyWasm.cs  # JSExport-мост; full trim + source-gen JSON
│       ├── src/                              # main.ts, placement.ts, pwa.ts, scene.ts, wasm.ts, types.ts, styles.css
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
- **Web-first PWA + десктоп (ADR-051…ADR-054):** `samples/WebDemo/` — TypeScript + Vite + Three.js +
  C# WASM; ядро и JSON-контракт хоста переиспользуются через `[JSExport]`-мост `CompactyWasm` (`Ping`,
  `SolveDefault`, `Solve`, `EvaluateLayout`). JSON-контракт переведён на source-generated
  `System.Text.Json` (`HostJsonContext` + типизированные ответы `HostResponseDtos`), WASM собирается
  с `PublishTrimmed=true`, `TrimMode=full`, `JsonSerializerIsReflectionEnabledByDefault=false`,
  `InvariantGlobalization=true` и отключёнными EventSource/Metrics/MetadataUpdater/Debugger:
  `_framework` уменьшен с ~24,3 МБ (187 файлов) до **~3,86 МБ (15 файлов)**. Оставлена одна база
  продуктов `sample_request.json` (без сезонных наборов). Реализованы 3D-сцена, ручная укладка с
  сеткой 10 мм, магнит 25 мм к граням палеты/коробок, автопоиск ближайшего свободного места и
  другого уровня, прижатие призрака к краю палеты, жёлтый призрак при примагничивании, удаление
  коробки ПКМ с подсветкой, упрощённый HUD (без артикула, блока ориентации и кнопки поворота;
  поворот `R` по кругу, `Shift+R` в обратную сторону), отмена, подтверждение сброса «Заново» с
  паузой таймера, активация «Завершить» только после 24/24 и ручной финиш (без автозавершения), счёт
  и рекорды в `localStorage`, авторасчёт `Beam-4 + EMS` и переключение раскладок через компактную
  нижнюю панель. Плавающий контейнер-подсказка («Можно ставить» / «Наведите на палету») удалён:
  допустимость показывает сам призрак, недопустимый клик игнорируется. Добавлены PWA:
  `manifest.webmanifest`, иконки 192/512, `src/pwa.ts` (включая авто-перезагрузку при обновлении
  service worker), генерируемый `scripts/pwa-postbuild.mjs` service worker с precache всех 23 файлов
  `dist/`, очисткой старых кэшей и `.br`/`.gz`-предсжатием (21 файл: 4,40 МБ → 1,26 МБ Brotli /
  1,56 МБ gzip); `scripts/serve-dist.mjs` (`npm run preview`) отдаёт предсжатие по
  `Accept-Encoding`. Десктоп-упаковка: Electron 45 (`desktop/main.cjs`, привилегированный
  `app://bundle/` протокол, `contextIsolation`/`sandbox`, без `nodeIntegration`), `@electron/packager`
  (`scripts/package-desktop.mjs`), скрипты `desktop`, `desktop:smoke`, `desktop:pack`, `desktop:build`;
  собран `release/Compacty-win32-x64/Compacty.exe` (ASAR ~4,6 МБ, папка ~362 МБ, zip ~153 МБ).
  Проверено: `npm run build`, service worker активен и кэширует 23 URL, офлайн-открытие при
  остановленном сервере, HTTP `br`/`gzip`; Node-смоук (`Solved 24/24`, `EvaluateLayout`, `Solve`,
  ошибки протокола); браузерные сценарии (магнит/автопоиск, `R`/`Shift+R`, ПКМ-удаление,
  подтверждение сброса, ручной финиш на 24/24, авторасчёт/переключение раскладок, отсутствие
  контейнера-подсказки); `npm run desktop:smoke` и smoke-запуск упакованного `Compacty.exe` (код 0,
  `app://`, WASM/данные из ASAR). Ядро не менялось; все 168 тестов проходят. Ограничения:
  Electron-пакет только Windows x64 без инсталлятора/подписи/автообновления; подсветка отличий и
  `PickingPlan` не переносились.
- **Бенчмарки (MVP-11):** `benchmarks/Compacty.Palletization.Benchmarks` — BenchmarkDotNet и
  `--baseline`-отчёт (M-01…M-09) по 7 детерминированным наборам для стратегии по умолчанию; время —
  от 0,07 до ~0,52 с на набор (запас до 10 с), нарушений жёстких ограничений 0.
- **Тесты:** 168/168 проходят в Debug и Release (`xUnit 2.9.3`, анализаторы xUnit включены как ошибки).
- **Phase 4:** генерация кандидатов и состояние ветки выделены; `BeamSearchOptimizer`,
  `LayerBasedOptimizer` и `--compare` с отчётом готовы. Стратегия по умолчанию — Beam Search ширины 4
  (ADR-016): не уступает Greedy по числу товаров и укладывается в бюджет; Greedy и Layer-Based доступны
  явно. Итерация 48 (ADR-047): контактная эвристика, box-top якоря и портфель эвристик Beam-4;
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
  (ADR-020…ADR-046). Godot .NET edition не требуется.
- Локальная эвристика оптимизатора: профиль по умолчанию `ContactFirst` — `z` меньше → площадь
  контакта с палетой/коробками больше → доля опоры больше → дисбаланс после установки (по всем палетам)
  меньше → индекс палеты → `y` → `x` → ориентация; в портфеле Beam-4 с EP также используются
  `SupportFirst` (`z` → опора → контакт → дисбаланс) и `SupportAboveHeight` (опора → `z` → контакт →
  дисбаланс). Для EMS между `z` и контактом/опорой сравнивается остаточный объём содержащего пустого
  пространства (`Smallest`/`None`/`Largest` в трёх профилях EMS-портфеля). Причины отказа и счётчики
  (`bounds`, `height`, `overlap`, `support`, `rule`) доступны в `Unplaced`.
