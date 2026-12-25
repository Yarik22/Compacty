# Task List: Автораскладка с ровным верхом и плотной укладкой — V1

Spec: [`docs/specs/auto-layout-quality.md`](../docs/specs/auto-layout-quality.md)
Plan: [`tasks/plan.md`](plan.md)

## Task 1: Авто-политика ориентаций и признак явного `allowedOrientations` — DONE

**Description:** Добавить в домен/хост признак явного списка `allowedOrientations` (не меняя JSON)
так, чтобы автораскладка использовала явный список, а при его отсутствии — только `WDH`/`DWH`.
`LayoutValidator`, ручной `EvaluateLayout` и допустимые ориентации ручной укладки не меняются.

**Acceptance criteria:**
- [x] При отсутствии `allowedOrientations` автораскладка выбирает только `WDH`/`DWH`.
- [x] При явном списке (включая `["WHD"]`, `["WDH","DWH"]`, явный полный список) автораскладка
      использует только перечисленные ориентации с учётом правил валидации.
- [x] Ручная валидация и `EvaluateLayout` по-прежнему принимают все разрешённые доменом
      ориентации; JSON-запрос/ответ не изменился.
- [x] Есть unit-тесты на отсутствие списка, явный список, override на товаре и неизменность
      ручной валидации.

**Verification:**
- [x] `dotnet test Compacty.slnx -c Debug --no-restore --filter "FullyQualifiedName~Orientation"`
- [x] `dotnet test Compacty.slnx -c Debug --no-restore`

**Dependencies:** нет.

**Files likely touched:**
- `src/Compacty.Palletization/Domain/ItemType.cs`
- `src/Compacty.Palletization/Domain/ItemCatalog.cs`
- `src/Compacty.Palletization/Optimization/AutoOrientationPolicy.cs` (новый)
- `src/Compacty.Palletization.Host/HostParsing.cs`
- `tests/Compacty.Palletization.Tests/Optimization/AutoOrientationPolicyTests.cs` (новый)

**Estimated scope:** Medium (5 файлов)

---

## Task 2: `SurfaceQuality` — метрики ровности/плотности и unit-тесты — DONE

**Description:** Добавить внутреннюю детерминированную оценку качества поверхности/штабеля по
`HeightField` и метрикам палет: `MaxDropMm`, `worstTopDeviation` (ε=50 мм), доля впадин глубже
150 мм, `lateralGapRatio`, `fill`, высота, число использованных палет, баланс, бонус группировки
типов. Использовать точную целочисленную арифметику/`Int128` там, где возможно; не менять
`LayoutAnalyzer`/`EvaluationPolicy`.

**Acceptance criteria:**
- [x] Метрики совпадают с ручным расчётом на эталонных примерах: ровный верх, дыра внутри штабеля,
      глубокая локальная впадина (>150 мм), локальная ступень 100–150 мм на ограниченной площади,
      широкий перепад по всей палете (`worstTopDeviation`), две палеты разной заполненности, одна
      пустая палета.
- [x] `MaxDropMm`, `worstTopDeviation` и глубина/площадь впадин считаются по реальной карте высот,
      включая незанятые колонки внутри габарита штабеля; пустое место вне габарита не считается
      дырой.
- [x] Функция детерминирована, не зависит от графики и не меняет публичные метрики/JSON.
- [x] Есть unit-тесты на все ключевые случаи.

**Verification:**
- [x] `dotnet test Compacty.slnx -c Debug --no-restore --filter "FullyQualifiedName~SurfaceQuality"`
- [x] `dotnet test Compacty.slnx -c Debug --no-restore`

**Dependencies:** нет (может выполняться параллельно с Task 1).

**Files likely touched:**
- `src/Compacty.Palletization/Optimization/SurfaceQuality.cs` (новый)
- `tests/Compacty.Palletization.Tests/Optimization/SurfaceQualityTests.cs` (новый)

**Estimated scope:** Small (2 файла)

---

## Checkpoint: Foundation (после Tasks 1–2)

- [x] Все тесты foundation проходят (24 профильных теста; полный прогон 185/185 Debug/Release)
- [x] Ориентационная политика проверена: авто `WDH`/`DWH` по умолчанию, явный список уважается,
      ручная укладка не изменилась
- [x] Метрики `SurfaceQuality` воспроизводимы на ручных примерах
- [x] Ревью с человеком перед реализацией нового оптимизатора (пройдено в ходе итераций)

---

## Task 3: `SurfaceAwareOptimizer` — конструктор слоёв/плато с внутренней перестановкой — DONE

**Description:** Реализовать новый оптимизатор в `Optimization`: внутренний порядок постановки
товаров (сортировка/группировка по габаритам/высотам), генерация допустимых позиций через
`PalletSearchState`/EMS/`PlacementEvaluator`, выбор позиции и палеты по целевой функции
`SurfaceQuality` (приоритет ровному верху, затем плотности; 1–N палет; высота — вторична).
Ориентации — через `AutoOrientationPolicy` (Task 1). Результат — валидный `PlacementSolution`,
детерминированный и отменяемый.

**Acceptance criteria:**
- [x] На синтетических сценариях (однородные товары, смешанные высоты, правило `food`/`water`/
      `fragile`, 1 и 2 палеты) все товары размещаются валидно; проверка через `PalletizationEngine`.
- [x] На сценарии с явной возможностью плоской укладки алгоритм выбирает общую ровную площадку
      верха (основная площадь в пределах 50 мм от верхней отметки), а не только одну локальную
      заплату; ориентации на бок/торец не используются; при возможности всё помещается на одну
      палету — вторая не используется.
- [x] Повторный запуск даёт одинаковый `TieBreakKey`; `CancellationToken` приводит к `Cancelled`.
- [x] Внутренняя перестановка не меняет порядок шагов `PickingPlan` (проверяется тестом).

**Verification:**
- [x] `dotnet test Compacty.slnx -c Debug --no-restore --filter "FullyQualifiedName~SurfaceAware"`
- [x] `dotnet test Compacty.slnx -c Debug --no-restore`

**Dependencies:** Tasks 1, 2.

**Files likely touched:**
- `src/Compacty.Palletization/Optimization/SurfaceAwareOptimizer.cs` (новый)
- `src/Compacty.Palletization/Optimization/SurfacePlacementBuilder.cs` (новый)
- `tests/Compacty.Palletization.Tests/Optimization/SurfaceAwareOptimizerTests.cs` (новый)

**Estimated scope:** Medium (3 файла)

---

## Task 4: Многостартовый портфель, локальная доводка и детерминированный бюджет — DONE

**Description:** Добавить несколько детерминированных стартов (разные внутренние порядки/правила
выбора плато), локальную доводку (перенос/перестановка верхних блоков, заполнение впадин,
балансировка палет, снижение высоты без ухудшения ровности/плотности) и выбор лучшего результата
по `SurfaceQuality`. Бюджет — фиксированное число операций/кандидатов (не время), проверка
`CancellationToken`; результат детерминирован.

**Acceptance criteria:**
- [x] На представительных смешанных наборах локальная доводка не ухудшает ровность/плотность и
      сохраняет валидность/правила; приоритетно уменьшает глубину и **площадь** перепадов
      (`MaxDropMm` и `worstTopDeviation(ε=50 мм)`), не допуская широких ступеней 100–150 мм.
- [x] Выбор между стартами идёт по приоритету спецификации: ровность верха (глубина + площадь
      перепада по палете) → плотность → высота/палеты; группировка типов — только бонус.
- [x] Детерминизм сохраняется при повторных запусках и при отмене; время укладывается в бюджет
      ядра (ориентир ≤10 с на 100–300 товарах, цель для 9 уровней 5–10 с).
- [x] Есть тесты на улучшение метрик относительно одиночного старта и на детерминизм.

**Verification:**
- [x] `dotnet test Compacty.slnx -c Debug --no-restore --filter "FullyQualifiedName~SurfaceAware"`
- [x] `dotnet test Compacty.slnx -c Debug --no-restore`

**Dependencies:** Task 3.

**Files likely touched:**
- `src/Compacty.Palletization/Optimization/SurfaceAwareOptimizer.cs`
- `src/Compacty.Palletization/Optimization/SurfaceLocalSearch.cs` (новый)
- `tests/Compacty.Palletization.Tests/Optimization/SurfaceAwareOptimizerTests.cs`

**Estimated scope:** Medium (3 файла)

---

## Task 5: Интеграция стратегии по умолчанию в engine/host/CLI и обновление тестов — DONE

**Description:** Сделать `SurfaceAwareOptimizer` стратегией по умолчанию для
`PalletizationEngine()` и `HostContract.SolveToJson`/`SolveDefault` (WASM), сохранить явный выбор
`--optimizer beam:4|greedy|layer` и существующие оптимизаторы. Обновить тесты/метаданные, которые
фиксируют старую стратегию по умолчанию; JSON-схема ответа не меняется.

**Acceptance criteria:**
- [x] `SolveDefault`/`PalletizationEngine()` использует новый оптимизатор; `BeamSearchOptimizer`,
      `GreedyExtremePointsOptimizer`, `LayerBasedOptimizer` доступны явно и не сломаны.
- [x] `SolveToJson` без явного оптимизатора возвращает валидную раскладку нового оптимизатора;
      метаданные выбранной стратегии корректны; JSON-поля не изменились.
- [x] Тесты, ожидавшие BeamSearch по умолчанию, обновлены осознанно; тесты `Beam-1==Greedy` и
      явных стратегий проходят.
- [x] `HostContractTests` и `BeamSearchOptimizerTests` проходят.

**Verification:**
- [x] `dotnet test Compacty.slnx -c Debug --no-restore`
- [x] `dotnet test Compacty.slnx -c Release --no-restore`

**Dependencies:** Tasks 3, 4.

**Files likely touched:**
- `src/Compacty.Palletization/Api/PalletizationEngine.cs`
- `src/Compacty.Palletization.Host/HostContract.cs`
- `src/Compacty.Palletization.Host/HostOptimizer.cs`
- `tests/Compacty.Palletization.Tests/Optimization/BeamSearchOptimizerTests.cs`
- `tests/Compacty.Palletization.Tests/Host/HostContractTests.cs`

**Estimated scope:** Medium (5 файлов)

---

## Checkpoint: Core optimizer (после Tasks 3–5)

- [x] Все тесты ядра/хоста проходят в Debug и Release
- [x] `SolveDefault` решает все 9 уровней валидно; явные стратегии работают
- [x] `PickingPlan` сохраняет исходный порядок на всех проверенных сценариях
- [x] Ревью с человеком перед приёмкой качества/производительности (пройдено в ходе итераций)

---

## Task 6: Скрипт/тесты приёмки качества на 9 уровнях (пороги V1) — DONE

**Description:** Добавить воспроизводимую проверку автораскладок всех 9 уровней: собрать запросы
из `samples/WebDemo/src/levels.ts` и `sample_request.json`, прогнать `SolveDefault` через хост,
проверить `Solved` (10/10…150/150), валидность/правила, ориентации (`WDH`/`DWH` без явного
разрешения), порядок `PickingPlan`, метрики `MaxDropMm ≤150`, `worstTopDeviation(ε=50 мм) ≤0.10`,
`lateralGapRatio ≤3%` (цель ≤2%), `fill ≥80%`; для физически недостижимых уровней — явный список
согласованных исключений. Добавить/расширить C#-тесты для синтетических регрессий и порядка плана.

**Acceptance criteria:**
- [x] Есть исполняемый скрипт (например, `samples/WebDemo/scripts/verify-auto-layout.mjs`) и
      npm-команда для прогона 9 уровней с отчётом по каждому уровню.
- [x] Скрипт проверяет `Solved`, количество товаров, ориентации, порядок плана и пороги V1
      (`MaxDropMm`, `worstTopDeviation`, `lateralGapRatio`, `fill`); падает с понятным сообщением
      при нарушении.
- [x] В C#-тестах есть регрессии на ровный верх/дыры/ориентации/порядок плана; существующие тесты
      не ослаблены.
- [x] Результаты по 9 уровням зафиксированы для документации (или исключения явно обоснованы).

**Verification:**
- [x] `npm run verify:auto-layout` (в `samples/WebDemo`)
- [x] `dotnet test Compacty.slnx -c Debug --no-restore`

**Dependencies:** Task 5.

**Files likely touched:**
- `samples/WebDemo/scripts/verify-auto-layout.mjs` (новый)
- `samples/WebDemo/package.json`
- `tests/Compacty.Palletization.Tests/Integration/ScenarioTests.cs` (или новый тест-файл)
- `tests/Compacty.Palletization.Tests/Host/HostContractTests.cs`

**Estimated scope:** Medium (3–4 файла)

---

## Task 7: Профилирование и проверка производительности/детерминизма (host и WASM) — DONE

**Description:** Замерить `SolveDefault` на 9 уровнях в хосте и в WASM/браузере, проверить
бюджет 5–10 с; проверить `PerformanceTests` для 100/300 товаров; подтвердить детерминизм и
корректную отмену; при необходимости подстроить детерминированный бюджет/структуры данных без
ухудшения качества.

**Acceptance criteria:**
- [x] Все 9 уровней в браузерной/WASM-сборке решаются за ≤10 с (цель 5–10 с); замеры записаны.
- [x] `PerformanceTests` (100/300 товаров) проходят с бюджетом ≤10 с для стратегии по умолчанию.
- [x] Повторные запуски дают одинаковый `TieBreakKey`; отмена возвращает `Cancelled`.
- [x] Нет регрессии качества относительно Task 6.

**Verification:**
- [x] `dotnet test Compacty.slnx -c Release --no-restore --filter "FullyQualifiedName~Performance"`
- [x] `dotnet test Compacty.slnx -c Release --no-restore`
- [x] Замеры в браузере (dev/preview) на 9 уровнях

**Dependencies:** Task 6.

**Files likely touched:**
- `src/Compacty.Palletization/Optimization/SurfaceAwareOptimizer.cs`
- `tests/Compacty.Palletization.Tests/Integration/PerformanceTests.cs`
- `tests/Compacty.Palletization.Tests/Optimization/SurfaceAwareOptimizerTests.cs`

**Estimated scope:** Small–Medium (3 файла)

---

## Checkpoint: Quality & performance (после Tasks 6–7)

- [x] Пороги V1 достигнуты на 9 уровнях (`MaxDropMm ≤150`, `worstTopDeviation ≤0.10`,
      `lateralGapRatio ≤3%`, `fill ≥80%`) или зафиксированы согласованные исключения
- [x] Бюджет 5–10 с в WASM и `PerformanceTests` ≤10 с выполнены
- [x] Детерминизм подтверждён
- [x] Ревью с человеком перед финальной проверкой WebDemo/desktop и документацией (пройдено в ходе итераций)

---

## Task 8: Проверка WebDemo/PWA/Electron (build, browser, smoke, pack, update, installer) — DONE

**Description:** Собрать WASM/PWA/десктоп с новым оптимизатором, визуально проверить автораскладки
уровней в браузере, переключение ручной/авто и план комплектации; выполнить полный цикл проверок
WebDemo/Electron, не меняя UI-контракт и формулу очков.

**Acceptance criteria:**
- [x] `npm run build` (WASM/tsc/vite/PWA postbuild) проходит; размеры/URL зафиксированы.
- [x] В браузере (dev/preview) автораскладки уровней выглядят ровными/плотными, без впадин/дыр
      сверх порогов; ручная раскладка/очки/план работают; ошибок консоли нет.
- [x] `desktop:smoke`, `desktop:pack`, smoke упакованного/установленного exe, тихая
      установка/удаление NSIS, `desktop:update-smoke` проходят (подпись — как в предыдущих
      итерациях, без коммита артефактов).
- [x] Публичный JSON-контракт и формула очков WebDemo не изменились.

**Verification:**
- [x] `cd samples\WebDemo; npm run build`
- [x] `npm run desktop:smoke`, `npm run desktop:pack`, `npm run desktop:update-smoke`
- [x] Ручная проверка в браузере + smoke установленного exe

**Dependencies:** Task 7.

**Files likely touched:** без изменений продакшн-кода (при необходимости — только
`desktop`/сборочные скрипты после согласования).

**Estimated scope:** Small (проверка)

---

## Task 9: Обновление ADR/ROADMAP/README/ARCHITECTURE/WebDemo README — DONE

**Description:** Зафиксировать новую стратегию автораскладки, её ограничения, метрики/пороги и
результаты проверки; обновить ADR (новый ADR-067), ROADMAP (итерация 68), README, ARCHITECTURE,
WebDemo README. `docs/ALGORITHMS.md` (незакоммиченное изменение пользователя) не трогать.

**Acceptance criteria:**
- [x] Новый ADR описывает решение, архитектуру, ориентации, перестановку, метрики и проверки.
- [x] ROADMAP/README/ARCHITECTURE/WebDemo README соответствуют коду и результатам Tasks 6–8.
- [x] `docs/ALGORITHMS.md` не изменён исполнителем (в рабочем дереве остаётся пользовательский WIP).
- [x] `git status` содержит только согласованные файлы; итоговый коммит(ы) оформлены.

**Verification:**
- [x] `git diff --stat`; проверить отсутствие изменений `docs/ALGORITHMS.md`
- [x] `git status --short`

**Dependencies:** Tasks 6, 7, 8.

**Files likely touched:**
- `docs/DECISIONS.md`
- `docs/ROADMAP.md`
- `docs/ARCHITECTURE.md`
- `README.md`
- `samples/WebDemo/README.md`

**Estimated scope:** Medium (5 файлов)

---

## Checkpoint: Complete (после Tasks 8–9)

- [x] Все критерии успеха `docs/specs/auto-layout-quality.md` выполнены
- [x] `dotnet test` Debug/Release, `npm run build`, desktop smoke/pack/update-smoke/installer
      проходят
- [x] Документация синхронизирована; `docs/ALGORITHMS.md` не тронут исполнителем (пользовательский WIP)
- [x] Готово к ревью и коммиту
