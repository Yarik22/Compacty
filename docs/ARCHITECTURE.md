# Architecture

> **Статус:** архитектура согласована и синхронизирована с реализацией MVP (обновлено 2026-12-23, итерация 55). Требования — из брифа и ответов заказчика; закрыты Q-01…Q-15 (см. `DECISIONS.md`). В итерациях 5–6 добавлены интеграция со стандартным Godot через sidecar-хост (§15, ADR-015) и бенчмарк-инфраструктура MVP-11 (§14, `benchmarks/`); в Phase 4 генерация координат вынесена в `ICandidateGenerator`, состояние палеты — в клонируемый `PalletSearchState`, добавлены `BeamSearchOptimizer`, `LayerBasedOptimizer` и отчёт сравнения `--compare`; стратегия по умолчанию — Beam Search ширины 4 (ADR-016), в итерации 48 усиленная контактной эвристикой, box-top якорями и портфелем эвристик (ADR-047); в итерации 49 добавлен отдельный EMS-генератор `EmptyMaximalSpaceCandidateGenerator` (ADR-048), в итерации 50 — best-fit EMS по остаточному объёму пространства и портфель из трёх профилей `ContactFirst` (ADR-049), в итерации 51 EMS выбран генератором кандидатов по умолчанию (ADR-050). В Phase 5 добавлены правила `food` (ADR-017), `water` (ADR-018) и `fragile` (ADR-019); в итерации 21 начат игровой слой — ручная укладка через `EvaluateLayout`/`--layout`, счёт и рекорды (ADR-020); в итерациях 22–47 Godot-демо сведено к минимальному ручному режиму: HUD без XYZ/паллеты/ориентации/лимита и без кнопок, `R` — рестарт с подтверждением, `Shift+Q`/`Shift+E` — вертикальный поворот, `Q`/`E` — горизонтальный наклон с автопоиском места после поворота (включая другие уровни палеты) и подбором видимой разрешённой оси при симметрии/ограничениях, удаление коробок ПКМ с подсветкой при удержании и обязательной повторной установкой (пропуск и отмена по `S` удалены), автопоиск ближайшей допустимой позиции с межуровневым fallback (включая увод курсора за край палеты), удержание призрака у края палеты, плавная анимация, переключение 3D-сцены между ручной и автоматической раскладкой после финиша, компактная карточка финиша (счёт, «Подсветить отличия», смена раскладки, «Начать заново») и подсветка различий раскладок (сопоставление одинаковых коробок по месту, допуск сдвига 2 см, подсветка строго по своей стороне), базовый набор из 12 SKU Żabka и 4 сезонных набора по 8 уникальных SKU (всего 32 уникальных сезонных SKU, без базовых якорей) с автовыбором по месяцу, справочные веса без критериев (ADR-021…ADR-050). В итерации 52 добавлен web-first прототип `samples/WebDemo` на TypeScript + Vite + Three.js с ядром, собранным в C# WASM, и тем же JSON-контрактом хоста (ADR-051); в итерации 53 JSON-контракт переведён на source-generated `System.Text.Json`, включён полный trimming WASM (бандл ~3,86 МБ вместо ~24,3 МБ), добавлены магнит 25 мм с автопоиском позиции/уровня, понятный HUD и поворот одной кнопкой `R`/`Shift+R` по кругу всех ориентаций (ADR-052); в итерации 54 прототип стал PWA с precache/офлайн-режимом и `.br`/`.gz`-предсжатием (4,41 МБ → 1,26 МБ Brotli), оставлена одна база продуктов, упрощён HUD, добавлены ПКМ-удаление коробки, подтверждение сброса и ручной финиш только после 24/24 (ADR-053); в итерации 55 удалён плавающий контейнер-подсказка («Можно ставить» / «Наведите на палету») и добавлена десктоп-упаковка на Electron 45 (`desktop/main.cjs` с протоколом `app://bundle/`, `@electron/packager`, ASAR, smoke-проверка dev и упакованного `Compacty.exe`) (ADR-054).
> Язык и технологическая основа утверждены (C# / .NET, Q-01). Контракты в разделах 5, 7–11 соответствуют коду `src/Compacty.Palletization`; расширения, помеченные «план», в MVP не реализованы.

## 1. Принципы

1. **Ядро — чистая библиотека.** Никаких зависимостей от Godot, графики, UI, БД, сети. Только стандартная библиотека языка и, при необходимости, тестовые/бенчмарк-пакеты.
2. **Однонаправленные зависимости.** Domain ← Geometry ← Rules ← Optimization; Analysis и Scoring не зависят от оптимизаторов; Picking зависит только от раскладки.
3. **Правила отделены от поиска.** Оптимизатор не содержит знаний о стекле, воде, совместимости; он вызывает правила через узкий интерфейс. Прокладки — информационные пометки, а не геометрия (ADR-012). Опора — правило размещения (ADR-013).
4. **Измерение отделено от оценки.** Анализаторы возвращают сырые величины в физических единицах; политика оценки применяет допуски-ворота и цель.
5. **Независимая проверка.** Финальную раскладку проверяет отдельный валидатор, не использующий внутреннее состояние оптимизатора.
6. **Детерминизм.** Одинаковые вход и настройки дают одинаковый результат; все сортировки имеют полный набор ключей, включая id.
7. **Точная арифметика.** Геометрия — целые миллиметры; площади и объёмы — 64-битные целые; сравнение метрик — точное (рациональные числа), без допущений о равенстве double.
8. **Простота сначала.** Никаких пространственных индексов, плагинных систем и параллелизма, пока измерения не покажут необходимость.

## 2. Технологическая основа (решено, Q-01)

Сравнение вариантов — в [DECISIONS.md](DECISIONS.md), ADR-003. Кратко:

| Вариант | Плюсы | Минусы |
|---|---|---|
| **C# / .NET** (принято, Q-01) | Сильная типизация, records, отличные тесты (xUnit) и бенчмарки (BenchmarkDotNet); официальная поддержка C# в Godot 4; чистая библиотека без движка | Установлен SDK 11.0.101 (`net11.0`); для стандартного Godot — sidecar-хост (ADR-015) |
| Rust + gdext | Максимальная производительность, GDExtension работает со стандартным Godot, безопасность памяти | Нет тулчейна; медленная итерация, сложнее FFI и отладка |
| TypeScript / Node | Быстрый старт, удобные тесты | Слабая интеграция с Godot (нужен GDExtension или sidecar), меньше подходит для тяжёлого поиска |
| GDScript | Встроен в Godot | Нарушает независимость ядра, низкая производительность |

**Решение (Q-01):** C# / .NET, ядро — class library `net11.0` с нулевыми NuGet-зависимостями.
Тесты — xUnit, бенчмарки — BenchmarkDotNet (проект `benchmarks/`, см. §14). См. ADR-003.

## 3. Компоненты и ответственность

| Компонент | Отвечает за | Не знает о |
|---|---|---|
| **Domain** | Товары, типы, палеты (список), ориентации, размещения, информационные пометки, раскладка по палетам, план комплектации; инварианты значений | Геометрии поиска, правилах, метриках |
| **Geometry** | Коробки, пересечения, вложенность, выход за границу, площади контакта и опоры, повороты, координатные сетки, карта высот | Товарах, правилах, стратегиях |
| **Rules** | Проверка требований к размещению/совместимости (допустимые ориентации, опора); информационные пометки (прокладки); контекст размещения | Конкретном оптимизаторе, метриках формы |
| **Optimization** | Стратегии поиска раскладки по фиксированной последовательности; генерация кандидатов (палета × позиция × ориентация); локальные эвристики (включая мягкий рост высоты и баланс) | Оценке качества решения, плане комплектации |
| **Analysis** | Измерение метрик по каждой палете: свободное место, стенки, верхняя поверхность; доля заполнения, дисбаланс палет; сводные агрегаты по непустым палетам | Правилах, стратегиях, допусках |
| **Scoring** | Допуски-ворота по каждой используемой палете, иерархия `число размещённых → ворота → дисбаланс → Free Space`, точное сравнение, статус «допуск превышен» и выбор лучшей раскладки вне ворот | Поиске, геометрии размещения |
| **Picking** | Нарезка фиксированной последовательности на общий поток чанков по объёму, привязка к палете и позиции, пометки; неразмещённые пропускаются | Поиске, метриках формы |
| **Validation** | Независимая проверка раскладки (границы с допуском, высота, пересечения, ориентации, опора, обязательные правила) | Состоянии оптимизатора |
| **Api** | Валидация запроса, оркестрация конвейера, результат и диагностика | Внутренних структурах поиска |

## 4. Слои и зависимости

```text
                        ┌─────────────────────────────┐
                        │        Api (facade)         │
                        └──────────────┬──────────────┘
             ┌───────────────┬─────────┼──────────┬───────────────┐
             ▼               ▼         ▼          ▼               ▼
      ┌────────────┐  ┌────────────┐ ┌────────┐ ┌────────┐ ┌────────────┐
      │Optimization│  │  Analysis  │ │Scoring │ │Picking │ │ Validator  │
      └─────┬──────┘  └─────┬──────┘ └───┬────┘ └───┬────┘ └─────┬──────┘
            │               │            │          │            │
            └───────────────┴────────────┴──────────┴────────────┘
                                    ▼
                              ┌──────────┐
                              │  Rules   │
                              └────┬─────┘
                                   ▼
                              ┌──────────┐
                              │ Geometry │
                              └────┬─────┘
                                   ▼
                              ┌──────────┐
                              │  Domain  │
                              └──────────┘
```

Правила зависимости:

- `Optimization` зависит от `Domain`, `Geometry`, `Rules`; генерация координат отделена контрактом `ICandidateGenerator`. Beam Search ранжирует частичные ветки собственной детерминированной оценкой и от `Scoring` не зависит; итоговая иерархия применяется в `Scoring` к готовым раскладкам.
- `Analysis` зависит от `Domain` и `Geometry`, но не от `Rules` и не от `Optimization`.
- `Scoring` зависит от `Analysis` (типы метрик), `Domain` и `Validation` (тип `ValidationResult`); не зависит от `Optimization`.
- `Picking` зависит от `Domain` (финальная раскладка, настройки и фиксированная последовательность).
- `Validation` зависит от `Domain`, `Geometry`, `Rules`; не использует структуры состояния оптимизатора.
- `Api` — единственный компонент, знающий все остальные.

## 5. Модели данных (синхронизировано с кодом)

### 5.1. Базовые типы

```text
ItemId, ItemTypeId, PalletId           — строго типизированные идентификаторы (значимые типы)
Size3(width, depth, height : int)      — миллиметры, > 0
Vec3(x, y, z : int)                    — миллиметры, начало координат в углу палеты
Box3(min : Vec3, max : Vec3)           — полуинтервалы: [min, max)
Orientation                            — один из 6 вариантов распределения габаритов по осям X/Y/Z
OrientationSet                         — явное множество допустимых ориентаций
Ratio(num, den : long)                 — точная неотрицательная дробь
```

- Ось Z — вверх. Полуинтервалы `[min, max)` дают однозначную семантику касания: касающиеся грани не пересекаются, а суммарная мера пересечения корректна.
- `Box3` не хранит размер отдельно; размер выводится из `max − min`.
- `Orientation` — вариант распределения локальных габаритов (w, d, h) по глобальным осям; всего 6 перестановок, при совпадающих сторонах уникальных вариантов меньше. Различать повороты с одинаковым AABB («вверх ногами») не требуется (Q-08, ADR-008).
- Объёмы и площади считаются в `long` (мм³, мм²): координаты `int` до ~2·10⁹, но произведения быстро выходят за 32 бита.
- Отношения метрик и допусков-долей хранятся как точная дробь `Ratio(num, den : long)`; сравнение — перекрёстным умножением.

### 5.2. Товары

```text
ItemType {
  ItemTypeId Id, Size3 Size, OrientationSet AllowedOrientations,
  IReadOnlySet<string> Tags, IReadOnlyDictionary<string, string> Properties
}

Item {
  ItemId Id, ItemTypeId TypeId,
  OrientationSet? AllowedOrientationsOverride,   // индивидуальное уточнение (null — как у типа)
  IReadOnlySet<string> ExtraTags                   // индивидуальные теги экземпляра
}
```

- Габариты — свойство типа; экземпляр может уточнять допустимые ориентации и теги (Q-08). `ItemCatalog` даёт `GetSize(itemId)` и `GetAllowedOrientations(itemId)` (override экземпляра или ориентации типа).
- Входной список товаров — **фиксированная последовательность**; порядок элементов значим (Q-06).
- Расширяемость — через теги и типизированные свойства, интерпретируемые правилами; ядро не заводит «на всякий случай» поля вроде веса, пока нет требования.

### 5.3. Палеты

```text
PalletSpec {
  PalletId Id;
  int Width, Depth, MaxHeight;
  Extensions : map<string, string>       // будущие ограничения
}
// Палета по умолчанию: 1200 × 800 × 1800 мм
```

- В задаче может быть несколько палет; у каждой свои размеры и `MaxHeight`; параметры задаёт человек (ADR-014).
- Палеты идентифицируются по `PalletId`; порядок палет в списке фиксирован (детерминизм).

### 5.4. Размещение, пометки и раскладка

```text
Placement {
  ItemId ItemId, PalletId PalletId, Orientation Orientation, Vec3 Origin
}

InformationalNote {
  NoteKind Kind,            // General = 0, Pad = 1
  string Text,              // «положить прокладку перед упаковкой X»
  ItemId? RelatedItemId,    // к какому товару относится (если применимо)
  PalletId? PalletId,
  string SourceRuleId
}

PalletLayout {
  PalletSpec Pallet;
  IReadOnlyList<Placement> Placements;
}

FinalLayout {
  IReadOnlyList<PalletLayout> Pallets;      // все переданные палеты, включая пустые
  IReadOnlyList<ItemId> Unplaced;
  IReadOnlyList<InformationalNote> Notes;
}
```

- Информационные пометки (Q-05, ADR-012) — только данные для человека/интерфейса: не имеют геометрии, объёма, толщины; не проверяются валидатором и не участвуют в метриках.
- `FinalLayout` — набор раскладок по палетам (включая пустые палеты, если они переданы) + неразмещённые товары. Каждый экземпляр встречается не более чем в одной `PalletLayout`. Конструкторы `PalletLayout`/`FinalLayout` проверяют инварианты: размещение принадлежит своей палете, экземпляр не дублируется, не может быть одновременно размещённым и неразмещённым.

### 5.5. Проблема, настройки и результат

```text
PalletizationProblem {
  IReadOnlyList<PalletSpec> Pallets,
  IReadOnlyList<ItemType> ItemTypes,
  IReadOnlyList<Item> Items,                  // фиксированная последовательность
  PalletizationSettings Settings,
  ItemCatalog Catalog                        // производный валидированный индекс
}
// RuleSet в Domain не входит: правила передаются отдельно в IPlacementOptimizer.Optimize.

PalletizationSettings {
  SupportSettings   Support    { Ratio MinSupportRatio, Ratio SupportTolerance },   // доли 0…1
  BoundarySettings  Boundaries { int OverhangToleranceMm, int HeightToleranceMm },  // мм; 0 — без допуска
  ToleranceGates    Gates      { Ratio? PerimeterMax, Ratio? TopDeviationMax, int TopEpsilonMm },
  ChunkSettings     Chunk      { long MaxChunkVolumeMm3 }                           // V_chunk
}
// Численные значения порогов и допусков задаёт заказчик; движок их не зашивает.
// EffectiveThreshold = max(0, MinSupportRatio − SupportTolerance).
// Отдельного допуска на дисбаланс нет: баланс — мягкий критерий (Q-13.3).
// SearchSettings/TimeLimit в MVP отсутствуют: расчёт детерминирован и доводится до конца.

PalletizationRequest {                       // публичный вход Api
  IReadOnlyList<ItemType> ItemTypes, IReadOnlyList<Item> Items,
  PalletizationSettings Settings,
  IReadOnlyList<PalletSpec>? Pallets,        // null → [PalletSpec.Default()] (pallet-1, 1200×800×1800)
  RuleSet? Rules                             // null → RuleSet.Default
}

UnplacedReasonCode   { NoAdmissiblePosition, NoAllowedOrientations }
UnplacedItem         { ItemId ItemId, UnplacedReasonCode Code, string Message,
                       IReadOnlyDictionary<string, int> RejectionCounts }
OptimizationDiagnostics { int CandidatesEvaluated, int CandidatesAccepted, long ItemsProcessed }
PlacementSolution    { IReadOnlyList<Placement> Placements,
                       IReadOnlyList<UnplacedItem> Unplaced,
                       OptimizationDiagnostics Diagnostics }

ValidationResult     { IReadOnlyList<Violation> Violations, bool IsValid }
SolutionEvaluation   { bool HardConstraintsValid, bool WithinToleranceGates,
                       IReadOnlyList<Violation> Violations,
                       IReadOnlyList<GateViolation> GateViolations,
                       LayoutMeasurements Measurements,          // PalletMetrics[] + AggregateMetrics
                       int PlacedCount, int TotalItemCount,
                       PalletizationStatus Status, string TieBreakKey }
PalletizationResult  { PalletizationStatus Status, FinalLayout? FinalLayout,
                       SolutionEvaluation? Evaluation, PickingPlan? PickingPlan,
                       IReadOnlyList<UnplacedItem> Unplaced,
                       IReadOnlyList<InputError> InputErrors,
                       OptimizationDiagnostics? Diagnostics }
```

`Status` (Q-14): `Solved | SolvedBelowTolerance | PartiallyPlaced | PartiallyPlacedBelowTolerance | InvalidInput | Cancelled`.

- `Solved` / `PartiallyPlaced` — ворота пройдены (или не заданы). `SolvedBelowTolerance` / `PartiallyPlacedBelowTolerance` — ни одна найденная раскладка не прошла ворота; возвращается лучшая с пометкой «допуск превышен», полным отчётом метрик и перечнем нарушенных ворот (`GateViolation`: палета, `GateNames.Perimeter`/`GateNames.TopDeviation`, факт, лимит, сообщение). Ошибка входа даёт `InvalidInput`; отмена — `Cancelled`.
- Для `InvalidInput` и `Cancelled` поля `FinalLayout`, `Evaluation`, `PickingPlan`, `Diagnostics` равны `null`, а `Unplaced` пуст; для `InvalidInput` заполнен `InputErrors`, для `Cancelled` — пуст.
- Ошибки входа (`InputError(Code, Message)`, коды `InputErrorCodes`): `NullRequest`, `MissingItemTypes`, `MissingItems`, `MissingSettings`, `EmptyPallets`, `NullPallet`, `InvalidPalletId`, `DuplicatePalletId`, `NullItemType`, `InvalidItemTypeId`, `DuplicateItemTypeId`, `NullItem`, `InvalidItemId`, `DuplicateItemId`, `UnknownItemType`, `InvalidModel`. Ошибки собираются за один проход; `ArgumentException`/`OverflowException` из конструкторов Domain отображаются в `InvalidModel`.
- Если ворота не заданы (метрики не ограничены допусками) — раскладка не отбраковывается по форме, метрики приводятся справочно.
- `OverhangToleranceMm` — один параметр на каждую из 4 горизонтальных сторон, одинаково для X и Y (Q-15.5). `HeightToleranceMm` — отдельный параметр превышения `Hmax` (Q-15.1); при `0` превышение запрещено.
- Баланс: `F_k = V_occ,k / (W_k · D_k · H_k)` по непустым палетам, дисбаланс = `max F_k − min F_k` (при одной непустой палете — 0). Мягкий критерий после ворот, перед Free Space; порога дисбаланса нет. `LayoutMeasurements.Aggregate` содержит `UsedPalletCount`, `WorstPerimeter`, `WorstTopDeviation`, `WorstFreeSpace`, `WeightedFreeSpace`, `TotalFreeSpace`, `Imbalance`, `MinOccupancy`, `MaxOccupancy`; `WeightedFreeSpace == TotalFreeSpace` (средневзвешенное по `V(E_k)` математически равно `1 − ΣV_occ / ΣV(E)`).
- Пустая палета (0 товаров) остаётся в `FinalLayout` с пустой раскладкой, но не участвует в воротах, балансе и агрегатах (M-06); её `FreeSpace`, `Perimeter`, `TopSurface` равны `null`. Если непустых палет нет, агрегатные метрики формы и дисбаланс равны `null`, ворота не нарушены.

## 6. Геометрия

Модуль — набор чистых функций без состояния:

- `BoxGeometry.Overlaps(Box3 a, Box3 b)` — пересечение по всем трём осям с положительной длиной; там же `Contains`, `IntersectionVolume`, `HorizontalOverhang` (возвращает `OverhangMeasure` — выход по четырём сторонам), `ExceedsPalletBounds`, `HeightExcess`, `ExceedsHeight`. `Box3` — полуинтервал `[Min, Max]`, `FromOriginSize(origin, size)`. `PalletSide` — `NegativeX, PositiveX, NegativeY, PositiveY`.
- `ExceedsPalletBounds(Box3 box, PalletSpec pallet, int overhangToleranceMm)` — выход за горизонтальные границы (`x < −τ`, `y < −τ`, `x_max > W + τ`, `y_max > D + τ`); один `τ = OverhangToleranceMm` на все 4 стороны, одинаково для X и Y (Q-15.5).
- `ExceedsHeight(Box3 box, PalletSpec pallet, int heightToleranceMm)` — превышение высоты (`z + h > MaxHeight + τ_h`, где `τ_h = HeightToleranceMm`; при `0` превышение запрещено) (Q-15.1).
- `SupportGeometry.SupportArea(Box3 baseBox, PalletSpec pallet, IEnumerable<Box3> placedBoxes)` — площадь объединения пересечений основания с прямоугольником палеты `[0, W] × [0, D]` (при `z = 0`) и верхними гранями нижележащих товаров той же палеты, верх которых равен `z`; нависающая за палету часть основания опорой не считается (Q-15.3). Объединение считается сжатием координат по X и разметкой Y-интервалов; также доступны `SupportRatio`.
- `OrientationGeometry.Apply(Orientation, Size3)` → `Size3`, `Place(Size3, Orientation, Vec3)` → `Box3`, `DistinctAllowed(Size3, OrientationSet)` → список `(Orientation, Size3)` — 6 вариантов распределения габаритов по осям с дедупликацией одинаковых габаритов и сохранением порядка enum; `OrientationSet.All`, `OrientationSet.Upright` (`WDH`, `DWH`).
- `HeightField` — карта высот `h(x, y)` на сжатой сетке; используется анализатором верхней поверхности (`TopDeviation`, `MaxDropMm`, `TopHeightMm`, `FootprintAreaMm2`). Perimeter использует собственную проекционную сетку по рёбрам боксов.
- Отдельного класса `CoordinateGrid` нет: сжатие координат выполняется внутри `SupportGeometry`, `HeightField` и `LayoutAnalyzer`.

Требования к геометрии:

- Все проверки — детерминированные, без плавающей точки.
- Пересечение с положительной мерой запрещено; касание и зазоры разрешены (Q-10); обязательного минимального зазора нет.
- Выход за горизонтальные границы допускается не более чем на `OverhangToleranceMm` на сторону; превышение `MaxHeight` — не более чем на `HeightToleranceMm` (Q-03, Q-15, ADR-013).
- Геометрические примитивы не знают о правилах и товарах.

Арифметика точная: миллиметры — целые, площади/объёмы — `long`, отношения — `Ratio`. Горизонтальные координаты могут быть отрицательными в пределах допуска выхода; это не ошибка модели.

Ускорение (пространственный индекс, sweep-line) — только после профилирования; интерфейс запроса занятости можно ввести позже, не меняя модели данных.

## 7. Rules Engine

> Обновлено по Q-03, Q-05, Q-12: прокладки — информационные пометки (ADR-012); весовые/хрупкостные правила исключены (Q-12); опора — встроенное правило размещения (ADR-013).

### 7.1. Классификация правил

| Вид | Когда проверяется | Пример |
|---|---|---|
| **Placement rule** (жёсткое) | Для каждого кандидата до фиксации | Допустимые ориентации товара (`OrientationSet`); правило опоры (`MinSupportRatio`, `SupportTolerance`) |
| **Final-only rule** (жёсткое) | Только на полной раскладке | Правило, требующее знания всей конфигурации |
| **Note rule** (информационное) | После получения финальной раскладки | «Перед упаковкой воды положить прокладку» — без влияния на геометрию |

Важно: правило, проверяемое только на финальной раскладке, **не может направлять поиск**. Такие правила допускаются как валидационные ворота, но оптимизатор может потратить бюджет впустую. Поэтому:
- по умолчанию правила должны быть выразимы как проверки на этапе размещения;
- final-only правила явно помечаются, и политика решения (повторный запуск/ремонт) обсуждается отдельно.

Информационные пометки не являются ограничениями: их отсутствие не делает раскладку недопустимой; они не проверяются геометрическим валидатором и не участвуют в метриках.

Допуск выхода за границу (`OverhangToleranceMm`) и допуск превышения высоты (`HeightToleranceMm`) — геометрические параметры, общие для оптимизатора и валидатора; опора — правило (`SupportRule`), использующее площадь опоры из `Geometry` и порог `MinSupportRatio − SupportTolerance` (Q-15.6: проверки центра масс нет).

### 7.2. Интерфейсы

```csharp
public sealed record RuleResult(bool IsSatisfied, string? Code = null, string? Message = null)
{
    public static RuleResult Ok { get; }
    public static RuleResult Fail(string code, string message);
}

public sealed record PlacementProposal(ItemId ItemId, PalletId PalletId, Orientation Orientation, Vec3 Origin);

public readonly record struct PlacedBox(ItemId ItemId, Box3 Box);

public interface ILayoutView
{
    IReadOnlyList<Placement> Placements { get; }
    IReadOnlyList<PlacedBox> GetPlacedBoxes(PalletId palletId);
}

public interface IRuleContext
{
    PalletizationProblem Problem { get; }
    PalletizationSettings Settings { get; }
    ItemCatalog Catalog { get; }
}

public interface IPlacementRule
{
    string Id { get; }
    RuleResult Evaluate(PlacementProposal proposal, ILayoutView layout, IRuleContext context);
}

public interface IFinalLayoutRule
{
    string Id { get; }
    RuleResult Evaluate(FinalLayout layout, IRuleContext context);
}

public interface INoteRule
{
    string Id { get; }
    IEnumerable<InformationalNote> Generate(FinalLayout layout, IRuleContext context);
}

public sealed class RuleSet
{
    IReadOnlyList<IPlacementRule> PlacementRules { get; }
    IReadOnlyList<IFinalLayoutRule> FinalLayoutRules { get; }
    IReadOnlyList<INoteRule> NoteRules { get; }
    public static RuleSet Default { get; }   // OrientationRule + SupportRule + NoStackOnTaggedRule("food") + NoStackOnSameTagRule("water") + UprightTaggedOrientationRule("fragile") + PadNoteRule
}
```

`PlacementProposal` = товар + палета + ориентация + координаты; `PlacementProposal.FromPlacement(placement)`.
`ILayoutView` — read-only представление текущего частичного размещения по всем палетам (в поиске — уже зафиксированные товары, в валидаторе — полная раскладка); `LayoutView` — готовая реализация по списку `Placement` и `ItemCatalog`.
`IRuleContext` предоставляет проблему, настройки и каталог; `RuleContext(problem)` — стандартная реализация.

Встроенные правила (`Rules/BuiltInRules.cs`):

- `OrientationRule` — Id `"orientation"`, код отказа `"OrientationNotAllowed"`;
- `SupportRule` — Id `"support"`, код отказа `"SupportBelowThreshold"` (вычисляет площадь опоры через `SupportGeometry.SupportArea` и сравнивает с `EffectiveThreshold` без деления);
- `NoStackOnTaggedRule` — Id `"no-stack-on-tagged"`, код отказа `"StackOnTaggedItem"`, тег по умолчанию `"food"` (конструктор допускает свой тег, проверяет тег типа и экземпляра). Ничего нельзя ставить сверху на такой товар: основание пересекается по X/Y с верхней гранью помеченного товара на том же `z` (любое пересечение > 0); боковое касание и касание только по ребру разрешены, собственный бокс предложения игнорируется при валидации;
- `NoStackOnSameTagRule` — Id `"no-stack-on-same-tag"`, код отказа `"StackOnSameTag"`, тег по умолчанию `"water"` (настраиваемый). Товар с этим тегом нельзя ставить на другой товар с тем же тегом; другие товары на него ставить можно; проверяется прямой контакт сверху/снизу с пересечением X/Y > 0;
- `UprightTaggedOrientationRule` — Id `"upright-tagged"`, код отказа `"OrientationNotUpright"`, тег по умолчанию `"fragile"` (настраиваемый). Для помеченного товара разрешены только ориентации с сохранением высоты на Z (`WDH`, `DWH`); остальные (`WHD`, `HWD`, `DHW`, `HDW`) запрещены, тег проверяется у типа и экземпляра;
- `PadNoteRule` — Id `"pad-note"`, тег по умолчанию `"needs-pad"` (конструктор допускает свой тег). Создаёт `InformationalNote(NoteKind.Pad, "Положить прокладку перед упаковкой товара {id}.", itemId, palletId, "pad-note")` только для размещённых товаров, у которых тег есть у типа или у экземпляра; неразмещённые товары не аннотируются.

`RuleSet.Default` = `OrientationRule`, `SupportRule`, `NoStackOnTaggedRule("food")`, `NoStackOnSameTagRule("water")`, `UprightTaggedOrientationRule("fragile")` в правилах размещения и `PadNoteRule` в note-правилах; final-правил по умолчанию нет. `RuleSet` проверяет уникальность `Id` в пределах каждой категории (префиксы `placement:`, `final:`, `note:`). Все встроенные оптимизаторы проверяют встроенные `OrientationRule`/`SupportRule` эквивалентными геометрическими условиями в общем `PlacementEvaluator` и вызывают через `Evaluate` только остальные правила размещения (включая пользовательские, в том числе правила Phase 5); валидатор вызывает все правила.

### 7.3. Информационные пометки (прокладки)

1. Оптимизатор формирует раскладку без участия пометок.
2. После получения финальной раскладки вызываются `INoteRule`; они возвращают пометки, привязанные к товару и палете.
3. Пометки попадают в результат и в Picking Plan вместе со своим товаром (Q-06).
4. На допустимость, геометрию, метрики и оптимизацию они не влияют.

Толщина, footprint, bundle-модель и прокладки уровня слоя не моделируются (Q-05, ADR-012). Если требование физического учёта вернётся, понадобится новая модель.

Правила не должны иметь побочных эффектов и должны быть детерминированными: одинаковый вход → одинаковый результат. Регистрация правил — явный список в конфигурации, без рефлексии и «магии» в MVP.

### 7.4. Порядок вычисления

- В поиске: сначала дешёвые геометрические проверки (границы с допуском, ориентация, пересечения, высота), затем правила (опора и др.); при первом отказе — кандидат отбрасывается.
- В финальной валидации: собрать **все** нарушения с кодами и идентификаторами, чтобы диагностика была полезной.

## 8. Placement Optimizer

### 8.1. Контракт

```csharp
public interface IPlacementOptimizer
{
    string Id { get; }
    PlacementSolution Optimize(PalletizationProblem problem, RuleSet rules, CancellationToken cancellationToken = default);
}
```

- Встроенные стратегии — `BeamSearchOptimizer` (`Id = "beam-search"`, ширина луча `beamWidth`, по умолчанию 4; выбран стратегией по умолчанию, ADR-016; для ширины > 1 использует портфель эвристик, ADR-047/ADR-049), `GreedyExtremePointsOptimizer` (`Id = "greedy-extreme-points"`) и `LayerBasedOptimizer` (`Id = "layer-based"`). `PalletizationEngine(IPlacementOptimizer? optimizer = null)` позволяет подставить любую реализацию; при `null` используется Beam Search ширины 4. Все три оптимизатора принимают `ICandidateGenerator`: по умолчанию `EmptyMaximalSpaceCandidateGenerator` (реализует `IEmptySpaceCandidateGenerator` и работает по пустым максимальным пространствам, ADR-048/ADR-050); `ExtremePointCandidateGenerator` доступен явно (реализует также `IBoxAwareCandidateGenerator` для box-top якорей). Выбор в хосте/API: `--generator ems|ep` или передача генератора в конструктор оптимизатора. Правила в `Domain` не входят и передаются оптимизатору отдельным аргументом `rules`.
- Оптимизатор возвращает решения, которые **не считаются валидными по определению**; валидация — отдельный шаг. Оптимизатор сам не читает `RuleSet.NoteRules` и `FinalLayoutRules`.
- Отдельных `OptimizationSettings`/`TimeLimit`/seed в MVP нет: стратегия детерминирована, ориентир по времени — 100–300 товаров за ≤ 10 с (Q-11), отмена — только через `CancellationToken` (проверяется на каждом товаре и палете; `OperationCanceledException` превращается движком в статус `Cancelled`).
- Результат (`PlacementSolution`): размещения (`Placement` с палетой, ориентацией и началом) + `Unplaced` (`UnplacedItem` с кодом, сообщением и `RejectionCounts`) + `OptimizationDiagnostics(CandidatesEvaluated, CandidatesAccepted, ItemsProcessed)`.

### 8.2. Состояние раскладки

Инкрементальное состояние отдельной палеты вынесено в `PalletSearchState`; `Clone()` создаёт независимые копии изменяемых коллекций. Все три оптимизатора используют этот тип и общий `PlacementEvaluator`. Состояние целой поисковой ветки — размещения, unplaced-элементы, диагностика и состояния всех палет — инкапсулировано в `SearchBranch` (`Clone(sequence)` копирует ветку для Beam Search). Генерация позиций выделена в `ICandidateGenerator` / `EmptyMaximalSpaceCandidateGenerator` (по умолчанию) / `ExtremePointCandidateGenerator`:

- размещённые боксы палеты (`Boxes`, `PlacedBox`), занятый объём (`OccupiedVolume`);
- точки EP (`ExtremePoints` + `HashSet` для дубликатов), `ZLevels` (0 и все `top`), `BoxesByTop` (индекс боксов по высоте верха для проверки опоры); `ExtremePointCandidateGenerator` добавляет к EP стеновые якоря в детерминированном порядке, исключая уже имеющиеся точки; через `IBoxAwareCandidateGenerator` он также добавляет box-top якоря — выравнивание новой коробки по четырём углам верхней грани каждой уже стоящей коробки (с дедупликацией и проверкой границ);
- для EMS (`IEmptySpaceCandidateGenerator`) состояние дополнительно ведёт `EmptySpaces` — список максимальных пустых параллелепипедов внутри контейнера палеты с учётом `OverhangTolerance`/`HeightTolerance`; при фиксации коробки пересекающиеся пространства делятся на до шести частей (слева/справа/спереди/сзади/снизу/сверху), после чего удаляются вложенные пространства. `EmptyMaximalSpaceCandidateGenerator` выдаёт нижние углы основания каждого подходящего пространства (выравнивания по границам пространства и по палете — для работы `OverhangTolerance`); если ни одно пространство не вмещает товар, выдаётся до четырёх диагностических origins на пространство (ограниченное число пространств) для заполнения `RejectionCounts`. При прямом вызове без пространств откатывается к EP-кандидатам;
- фильтрация кандидата общим `PlacementEvaluator`: пересечения — линейный перебор боксов палеты; границы/высота — `BoxGeometry`; опора — `SupportGeometry` + `EffectiveThreshold`; правила — `customRules` через `Evaluate`;
- фиксация без отката: `PalletSearchState.Add` обновляет боксы, объём, `BoxesByTop`, `ZLevels`, EP и (при EMS-генераторе) `EmptySpaces`;
- локальные эвристики — `SearchHeuristics.IsBetterGreedy` для Greedy/Beam (профили `ContactFirst`, `SupportFirst`, `SupportAboveHeight`; общий признак — площадь контакта кандидата с палетой и коробками) и отдельный `IsBetterCandidate` для Layer-Based (см. 8.3). Для EMS дополнительно считается `ResidualSpaceVolume` — минимальный остаточный объём среди содержащих кандидата максимальных пустых пространств; предпочтение `Smallest`/`None`/`Largest` задаётся в `IsBetterGreedy` (для EP пространства не ведутся, поэтому метрика не влияет на EP-раскладки).

Для многопалетного режима кандидат = палета × позиция на ней × ориентация; состояния палет независимы, а дисбаланс после установки считается по всем палетам.

### 8.3. Конвейер одного решения

```text
1. Проверить вход (палеты, товары, типы, настройки) → InvalidInput с перечнем InputError
2. Построить PalletizationProblem (+ ItemCatalog) и выбрать RuleSet (Rules ?? RuleSet.Default)
3. Сохранить фиксированную последовательность товаров (не сортировать; Q-06)
4. Для каждого товара последовательно:
     a. Взять очередной товар; при отсутствии допустимых ориентаций — Unplaced(NoAllowedOrientations)
     b. Для каждой палеты и каждого различного допустимого габарита ориентации перебрать
        кандидатов: для EP — EP палеты, граничные якоря {0, −τ, W+τ−sx, W−sx} × {0, −τ, D+τ−sy, D−sy}
        на уровнях z ∈ ZLevels (0 и все top), а при поддержке IBoxAwareCandidateGenerator —
        box-top якоря по углам верхних граней уже стоящих коробок; для EMS — нижние углы
        подходящих максимальных пустых пространств (до четырёх углов основания на пространство)
     c. Отфильтровать со счётчиками: горизонтальные границы с OverhangTolerance, высота с
        HeightTolerance, пересечения, опора (EffectiveThreshold), пользовательские правила
     d. Выбрать лучшего по локальной эвристике (профиль): `ContactFirst` — z меньше → (для EMS)
        предпочтение пустого пространства по остаточному объёму → площадь контакта больше → доля
        опоры больше → дисбаланс после установки по всем палетам меньше → палета → y → x →
        ориентация; `SupportFirst` — z → (EMS residual) → опора → контакт → дисбаланс → …;
        `SupportAboveHeight` — опора → z → (EMS residual) → контакт → дисбаланс → …
     e. Зафиксировать на выбранной палете или добавить Unplaced(NoAdmissiblePosition,
        Message, RejectionCounts: bounds/height/overlap/support/rule); последовательность
        продолжается со следующим товаром
5. Вернуть PlacementSolution (возможно, частичное)
```

- Границы чанков (по `V_chunk`) вычисляются от фиксированной последовательности независимо от поиска (по размещённым товарам, в исходном порядке); оптимизатор не использует их как жёсткое ограничение. Жёсткого требования завершать уровень чанком нет (Q-06, вариант C).
- Локальная эвристика выбора кандидата — **не** оценка качества решения. Первая решает, куда поставить следующий товар; вторая сравнивает готовые раскладки по иерархии из раздела 9.2. Дисбаланс в локальной эвристике считается по всем переданным палетам (пустая палета — доля 0), чтобы задействовать все палеты; итоговые метрики по-прежнему исключают пустые.
- Товар, не поместившийся ни на одну палету, не является ошибкой входа — он попадает в `Unplaced` с кодом, сообщением и счётчиками отказов (Q-02).
- Многопалетность встроена в перебор: кандидат = палета × позиция × ориентация; товары на разных палетах не взаимодействуют, но выбор палеты влияет на дисбаланс (Q-13).
- Beam Search (`BeamSearchOptimizer`) — стратегия по умолчанию (ADR-016) — применяет те же шаги 4a–4e к каждой ветке луча, оставляя до `beamWidth` лучших допустимых кандидатов по локальной эвристике на ветку и до `beamWidth` веток по оценке: больше размещено → меньше дисбаланс → меньше худший Free Space → меньше максимальная высота → порядок появления ветки. Жадное продолжение всегда резервируется в луче (элита), поэтому число размещённых товаров не меньше, чем у Greedy; при `beamWidth = 1` результат и диагностика совпадают с Greedy (`ContactFirst` + `Smallest` для EMS-пространств). Для `beamWidth > 1` выполняется детерминированный портфель:
  - с EMS-генератором (по умолчанию): три профиля `ContactFirst` с `ResidualSpacePreference` `Smallest`, `None`, `Largest`;
  - с EP-генератором: `ContactFirst` с box-top якорями, `SupportFirst` с ними, `SupportAboveHeight` с ними и `ContactFirst` без box-top якорей.
  Из результатов выбирается лучшая ветка по тому же ранжированию ветвей (размещено → дисбаланс → худший Free Space → высота → порядок). Диагностика относится к итоговой выбранной ветке.
- Layer-Based (`LayerBasedOptimizer`) держит у каждой палеты один открытый горизонтальный слой: первый товар открывает слой на высоте текущего верха палеты и задаёт высоту слоя, последующие товары принимаются только на той же базовой высоте и с высотой не больше высоты слоя. Кандидаты внутри слоя берутся из того же `ICandidateGenerator` с фильтром `z == baseZ` и проверяются `PlacementEvaluator`; локальная эвристика: ниже база слоя → существующий слой вместо нового → больше доля опоры → ориентация с большим числом копий на полу → меньше дисбаланс → палета/y/x/ориентация. Если ни один открытый слой не принимает товар, открывается новый слой над верхом палеты; старый слой закрывается.
- EMS (`EmptyMaximalSpaceCandidateGenerator`) — отдельный генератор кандидатов (ADR-048), подключаемый к любой стратегии; при `--generator ems` оптимизаторы создают состояние с отслеживанием `EmptySpaces`. `BeamSearchOptimizer` при ширине > 1 и EMS-генераторе прогоняет портфель из трёх профилей `ContactFirst` с разным `ResidualSpacePreference` (`Smallest`, `None`, `Largest`) и выбирает лучшую ветку по ранжированию (ADR-049); Greedy и Beam-1 используют `ContactFirst` + `Smallest`. Прямой вызов старого метода `ICandidateGenerator.Generate` без списка пространств использует EP-кандидаты.

## 9. Analysis и Scoring

### 9.1. Анализаторы

```csharp
public sealed class LayoutAnalyzer
{
    public LayoutMeasurements Analyze(FinalLayout layout, PalletizationProblem problem);
}
```

`LayoutMeasurements` = `PalletMetrics[] Pallets` + `AggregateMetrics Aggregate` (+ `ForPallet(PalletId)`). `PalletMetrics` содержит `Pallet`, `ItemCount`, `OccupiedVolumeMm3`, `BoundingVolumeMm3`, `Occupancy`, `FreeSpace?`, `Perimeter?`, `TopSurface?`; `PerimeterMeasurement` — `NegativeX`, `PositiveX`, `NegativeY`, `PositiveY`, `Worst`, `Average`; `TopSurfaceMeasurement` — `Deviation`, `MaxDropMm`, `TopHeightMm`, `EpsilonMm`, `FootprintAreaMm2`.

- Возвращает **сырые** значения по каждой палете: мм, мм², мм³, штуки, точные дроби. Без нормализации «под политику».
- Не знает о допусках ворот и приоритетах; не зависит от правил и стратегии (единственный параметр из настроек — `TopEpsilonMm`).
- В одном классе `LayoutAnalyzer` реализованы: Free Space (`1 − V_товаров / V_габарита` по AABB стопки), Perimeter (от граней палеты; выход за грань по модулю; 4 стороны + худшая + среднее; общий знаменатель `W·D·z_max`, пустая сторона = 1), Top Surface (доля площади с провалом строго глубже `ε_top` от максимума стопки + `MaxDropMm`), Occupancy (`F_k = V_occ,k / (W_k · D_k · H_k)`) и агрегаты.
- Сводные агрегаты по непустым палетам: `WorstPerimeter`/`WorstTopDeviation` — худшая палета (`max`); `WorstFreeSpace` — целевой `max`; `WeightedFreeSpace` и `TotalFreeSpace` — `1 − ΣV_occ / ΣV(E)` (совпадают математически, `WeightedFreeSpace == TotalFreeSpace`); `Imbalance = MaxOccupancy − MinOccupancy`; при одной непустой палете дисбаланс равен 0. Если непустых палет нет, все агрегатные показатели, кроме `UsedPalletCount = 0`, равны `null`.
- Информационные пометки в метрики не входят (Q-05).
- Для пустой палеты `PalletMetrics` содержит `ItemCount = 0`, `Occupancy = 0`, `FreeSpace = Perimeter = TopSurface = null`; в агрегатах она не участвует (сама палета остаётся в результате с пустой раскладкой).
- Отдельные `ILayoutAnalyzer`/набор анализаторов — план расширения; в MVP класс один.

### 9.2. Политика оценки

```csharp
public sealed class EvaluationPolicy
{
    public SolutionEvaluation Evaluate(
        FinalLayout layout,
        ValidationResult validation,
        LayoutMeasurements measurements,
        PalletizationProblem problem);
}
```

- Применяет допуски-ворота (tolerance gates) **по каждой используемой палете**: `PerimeterDeviation_k ≤ ε_p` и `TopDeviation_k ≤ ε_t` (один общий `ε_p` на все стороны и палеты — Q-15.4). Раскладка проходит ворота, только если их прошли все используемые палеты (Q-14.3). Значения задаёт заказчик; незаданный допуск означает неприменение соответствующего ворот. Пустые палеты ворот не имеют; равенство допуску проходит (`actual > limit` — нарушение).
- `DeriveStatus(placed, total, withinGates)` даёт `Solved`/`SolvedBelowTolerance` при всех размещённых и `PartiallyPlaced`/`PartiallyPlacedBelowTolerance` иначе; `BuildTieBreakKey(layout)` строит детерминированный строковый ключ (палеты в порядке входа, размещения по `ItemId`, ориентации, координатам; затем неразмещённые по `ItemId`). `SolutionComparer.Instance` сравнивает `SolutionEvaluation` по иерархии ниже.
- **Иерархия сравнения (Q-14.2):**

  ```text
  1. жёсткие ограничения (валидатор) — только валидные раскладки;
  2. больше размещённых товаров;
  3. прохождение ворот всеми используемыми палетами;
  4. меньше дисбаланс (max F − min F);
  5. меньше Free Space худшей используемой палеты (max по палетам);
  6. детерминированный tie-break (ADR-011).
  ```

- Веса не используются; сравнение точное, лексикографическое. Целевой Free Space — худшая палета; средневзвешенное и суммарное значения приводятся справочно.
- **Вне ворот (Q-14.1):** если ни одна найденная раскладка не прошла ворота, возвращается лучшая с пометкой «допуск превышен» (`SolvedBelowTolerance` / `PartiallyPlacedBelowTolerance`), полным отчётом и перечнем нарушенных ворот. Среди не прошедших ворота лучшая выбирается по `Perimeter (худшая палета) → Top (худшая палета) → дисбаланс → Free Space → tie-break` (принято в реализации, `SolutionComparer` — проекция согласованной иерархии).
- Возвращает полный вектор метрик (по палетам и сводный) для отчёта и бенчмарков, даже если решение не прошло ворота или невалидно.

### 9.3. Валидатор

`LayoutValidator.Validate(FinalLayout layout, PalletizationProblem problem, RuleSet rules)` возвращает `ValidationResult` со списком `Violation(Code, Message, ItemId?, PalletId?)`. Коды — константы `ViolationCodes`: `DuplicatePlacement`, `UnknownPallet`, `PalletMismatch`, `MissingPallet`, `UnknownItem`, `MissingItem`, `DuplicateUnplaced`, `ItemPlacedAndUnplaced`, `InvalidOrientation`, `BelowPalletBase`, `HorizontalBoundsExceeded`, `HeightExceeded`, `Overlap`, а также `Rule:{ruleId}:{code}` и `FinalRule:{ruleId}:{code}`. Валидатор проверяет:

1. Каждый экземпляр размещён не более одного раза и только на одной палете; неразмещённые перечислены; `PalletId` существует.
2. Для каждого товара палеты: `x ≥ −τ`, `y ≥ −τ`, `x + sx ≤ W + τ`, `y + sy ≤ D + τ` (горизонтальный допуск `τ = OverhangToleranceMm`, один на все 4 стороны); `z ≥ 0`, `z + sz ≤ MaxHeight + τ_h` (допуск превышения высоты `τ_h = HeightToleranceMm`; при `0` превышение запрещено, Q-15.1).
3. Ориентация входит в допустимое множество товара и соответствует габаритам бокса.
4. Нет пересечений товаров с положительной мерой на одной палете; касание и зазоры разрешены.
5. Опора: для каждого товара доля опорной площади ≥ `MinSupportRatio − SupportTolerance` (опора — только палета в пределах `[0, W] × [0, D]` и верхние грани товаров той же палеты на той же высоте; нависание за палету не считается — Q-15.3). Проверки центра масс нет (Q-15.6).
6. Обязательные правила (правила размещения и правила полной раскладки) выполнены.
7. Координаты и размеры корректны (целые; размеры > 0; отрицательные координаты допустимы только в пределах допуска выхода).
8. Пустые палеты допустимы; каждая переданная палета присутствует в `FinalLayout` ровно один раз.

Валидатор не переиспользует кэши и инкрементальные структуры оптимизатора; общими остаются только чистые геометрические примитивы (риск общей ошибки снижается property-тестами).

## 10. Picking Planner

```csharp
public sealed class PickingPlanner
{
    public PickingPlan Build(FinalLayout layout, PalletizationProblem problem);
}

public sealed record PickingStep(
    int InputIndex, ItemId ItemId, PalletId PalletId, Placement Placement,
    IReadOnlyList<InformationalNote> Notes);

public sealed record PickingChunk(int Number, long TotalVolumeMm3, IReadOnlyList<PickingStep> Steps);

public sealed class PickingPlan
{
    IReadOnlyList<PickingChunk> Chunks { get; }
    IReadOnlyList<InformationalNote> Notes { get; }   // = layout.Notes целиком
    int ItemCount { get; }
}
```

`IPickingPlanner`/`PickingSettings` — план расширения; в MVP планировщик один, лимит чанка берётся из `problem.Settings.Chunk.MaxChunkVolumeMm3`.

Требования (Q-06, FR-07):

- Входная последовательность товаров **фиксирована**; чанк — непрерывный отрезок последовательности.
- Размер чанка определяется объёмом: накапливать очередные товары, пока суммарный объём с очередным товаром ≤ `V_chunk` (настройка); иначе начать новый чанк. Товар больше `V_chunk` образует чанк из одного товара.
- Каждая запись плана содержит `ItemId`, палету и ссылку на позицию в `FinalLayout`.
- Информационные пометки (прокладки) идут в чанке вместе со своим товаром (Q-06).
- Рост высоты — мягкое требование (C): обеспечивается выбором позиций в оптимизаторе (снизу вверх, без башен); план лишь отражает результат.
- План — это **порядок размещения**, а не план движений погрузчика.

Реализованный алгоритм (`PickingPlanner.Build`):

1. Взять фиксированную последовательность товаров; неразмещённые товары пропустить (они перечисляются в результате отдельно).
2. Сформировать чанки последовательным накоплением по `V_chunk` (`Chunk.MaxChunkVolumeMm3`). Очередной товар добавляется, если суммарный объём с ним `≤ V_chunk`; иначе текущий чанк закрывается. Точное попадание в лимит закрывает чанк сразу; товар больше `V_chunk` образует отдельный чанк из одного шага.
3. Каждому шагу сопоставить `InputIndex`, палету и `Placement` из `FinalLayout`; прикрепить пометки с `RelatedItemId == itemId` (пометки без привязки к товару остаются только в `PickingPlan.Notes`, куда входит весь `layout.Notes`).
4. Для нескольких палет — **один общий поток чанков**; в одном чанке могут быть товары для разных палет (Q-13.4). Каждый товар указывает свою палету и позицию.

## 11. Публичный API и конвейер

```csharp
public sealed class PalletizationEngine
{
    public PalletizationEngine(IPlacementOptimizer? optimizer = null);   // по умолчанию BeamSearchOptimizer (ширина 4);
                                                                         // Greedy/Layer-Based передаются явно
    public PalletizationResult Solve(
        PalletizationRequest? request,
        CancellationToken cancellationToken = default);

    // Проверка и оценка готовой/ручной раскладки без запуска оптимизатора
    public PalletizationResult EvaluateLayout(
        PalletizationRequest? request,
        IEnumerable<Placement>? placements,
        IEnumerable<ItemId>? unplaced,
        CancellationToken cancellationToken = default);
}
```

```text
PalletizationRequest?
   │  ValidateRequest (собрать все InputError)
   ├── ошибки ──► PalletizationResult.Invalid (InvalidInput; FinalLayout/Evaluation/PickingPlan/Diagnostics = null)
   ▼
PalletizationProblem + RuleSet (request.Rules ?? RuleSet.Default)
   │  optimizer.Optimize(problem, rules, ct)
   ▼
PlacementSolution
   │  разложить Placements по палетам (все переданные палеты, пустые тоже) + Unplaced(ItemId)
   ▼
base FinalLayout ──► INoteRule.Generate для каждого rules.NoteRules ──► FinalLayout (+ Notes)
   │
   ├──► LayoutValidator.Validate(finalLayout, problem, rules) ──► ValidationResult
   ├──► LayoutAnalyzer.Analyze(finalLayout, problem) ──► LayoutMeasurements
   │         │
   │         ▼
   │    EvaluationPolicy.Evaluate(finalLayout, validation, measurements, problem) ──► SolutionEvaluation
   ├──► PickingPlanner.Build(finalLayout, problem) ──► PickingPlan
   ▼
PalletizationResult { Status, FinalLayout, Evaluation, PickingPlan, Unplaced,
                      InputErrors, Diagnostics }
```

- `EvaluateLayout` не вызывает оптимизатор: строит `FinalLayout` из переданных размещений и unplaced, затем проходит тот же путь notes → `LayoutValidator` → `LayoutAnalyzer` → `EvaluationPolicy` → `PickingPlanner`. Используется хостом (`--layout`) для проверки ходов ручной укладки и показа финальной ручной раскладки.
- Ожидаемые ошибки входа и неразмещение — не исключения, а статус + диагностика (Q-02). `OperationCanceledException` (из проверки токена или из оптимизатора) перехватывается и даёт `Cancelled`.
- Отмена — через `CancellationToken`; anytime-режим не требуется (Q-11).
- `PalletizationEngine` — единственная точка входа конвейера; анализатор, валидатор, политика оценки и планировщик создаются внутри движка, подменяем только оптимизатор.
- Логирование/трассировка — минимальная, без внешних зависимостей; в MVP отдельной абстракции логирования нет.

## 12. Точки расширения

| Что расширяем | Как (в MVP) |
|---|---|
| Новое правило размещения | Реализация `IPlacementRule` + передача в `RuleSet(placementRules)` |
| Новое финальное правило | Реализация `IFinalLayoutRule` + передача в `RuleSet(finalLayoutRules)` |
| Новая информационная пометка | Реализация `INoteRule` + передача в `RuleSet(noteRules)` |
| Новый оптимизатор | Реализация `IPlacementOptimizer` + `new PalletizationEngine(optimizer)` |
| Новые свойства товара | `ItemType.Tags/Properties`, `Item.ExtraTags` + правило, интерпретирующее их |
| Новые ограничения палеты | `PalletSpec.Extensions` + правило (пока без встроенной интерпретации) |
| Новая метрика / анализатор | план: выделение `ILayoutAnalyzer`; сейчас метрики в `LayoutAnalyzer` |
| Новый способ порождения позиций | Реализовать `ICandidateGenerator` (и при необходимости `IBoxAwareCandidateGenerator` или `IEmptySpaceCandidateGenerator`); встроенные реализации — `ExtremePointCandidateGenerator` (EP + стеновые и box-top якоря) и `EmptyMaximalSpaceCandidateGenerator` (EMS); подключаются через Greedy, Beam или Layer-Based |
| Новый порядок комплектации | план: `IPickingPlanner`; сейчас один `PickingPlanner` |
| Другая политика сравнения | план: интерфейс политики; сейчас `EvaluationPolicy` + `SolutionComparer.Instance` |

## 13. Детерминизм, лимиты, ошибки

- Все переборы — по упорядоченным коллекциям; запрещены зависимости от порядка `Dictionary`/`HashSet` без явной сортировки (сортировки сеток, `SortedSet<int> ZLevels`, порядок ориентаций по enum, порядок палет и товаров как во входе).
- Детерминированный tie-break: в локальной эвристике после `z`, контакта/опоры, дисбаланса и индекса палеты — `y`, `x`, номер ориентации; в сравнении готовых раскладок — `SolutionEvaluation.TieBreakKey` (строки с длинами, палеты в порядке входа, размещения по `ItemId`/ориентации/координатам, затем неразмещённые по `ItemId`). Валидатор и анализатор сортируют рёбра сеток. Список `EmptySpaces` обновляется детерминированно (фиксированный порядок обхода и разделения пространств), а генератор выдаёт кандидатов в порядке списка с дедупликацией.
- Цель по времени: 100–300 товаров за ≤ 10 с (Q-11); расчёт доводится до конца, без anytime-режима и без настройки `TimeLimit`; отмена — через `CancellationToken`.
- Численные значения допусков (`MinSupportRatio`, `SupportTolerance`, `OverhangToleranceMm`, `HeightToleranceMm`, ε_p, ε_t, ε_top) — за заказчиком; движок не подставляет «магических» чисел. Для включённой опоры и ворот значения должны быть заданы явно. `SupportSettings.EffectiveThreshold = max(0, MinSupportRatio − SupportTolerance)`.
- Ошибки входа: `PalletizationRequest == null`, `null`-списки/настройки, пустой список палет, `null`/дубликаты id, неизвестный тип товара, размеры/высота палеты ≤ 0, пустое множество ориентаций, некорректные настройки (доля вне [0, 1], отрицательный допуск, `V_chunk` ≤ 0), переполнение при расчёте — `InvalidInput` с перечнем `InputErrors` (см. 5.5).
- Товар, не помещающийся ни на одну палету ни в одной ориентации, ошибкой входа не является — он попадает в `Unplaced` (`UnplacedItem`) с кодом `NoAdmissiblePosition`, сообщением и счётчиками отказов.
- Частичное размещение: `PartiallyPlaced` (ворота пройдены) или `PartiallyPlacedBelowTolerance` (ворота не пройдены) + список неразмещённых и причины (Q-02).
- Решение вне допусков: `SolvedBelowTolerance` / `PartiallyPlacedBelowTolerance` + полный отчёт и перечень нарушенных ворот (Q-14.1). Статуса «нет допустимого решения» нет: лучшая найденная раскладка всегда возвращается.

## 14. Тестирование

| Уровень | Что проверяет (фактически в репозитории) |
|---|---|
| Unit | `DomainTests` (инварианты id/размеров/ориентаций/пометок, `Ratio`, настройки), `GeometryTests` (пересечения, касания, повороты, площадь опоры, допуски выхода и высоты, карты высот), `AnalysisTests` (метрики на вручную посчитанных раскладках, включая Perimeter по модулю и общий знаменатель, `TopDeviation`, дисбаланс, сводные агрегаты, пустые палеты), `ValidationTests` (валидные/невалидные раскладки и коды нарушений), `ScoringTests` (ворота, статусы, иерархия `SolutionComparer`, tie-break, точность сравнения), `PickingTests` (чанки, oversized, точное попадание в лимит, пометки) |
| Integration | `ScenarioTests` — TS-01…TS-09 (включая TS-08a/08b и TS-09a–e: несколько палет, пустые палеты, опора, допуски выхода и высоты, ворота и статусы вне ворот); `EngineContractTests` — детерминизм, палета и правила по умолчанию, пустой список товаров, `InvalidInput`, пометки, кастомные правила, отмена, инъекция оптимизатора, ворота на двух используемых палетах. Во всех сценариях раскладка повторно проверяется независимым `LayoutValidator` |
| Host contract | `HostContractTests` — JSON-контракт sidecar: `Solved` 8/8 и один чанк, pad-пометки в раскладке и плане, неразмещённые со счётчиками отказов, `InvalidJson`, `EmptyPallets`, `MissingSettings`, форматы `Ratio` (`"1/10"`, `"0.1"`, `"1/4"`) и `SolvedBelowTolerance` с `GateViolation`, пустая палета в многопалетном режиме (`usedPalletCount=1`), пустое `allowedOrientations` → ошибка протокола; парсинг `--optimizer`, метаданные выбранной стратегии и совпадение ответа с явным оптимизатором |
| Determinism | `Solve_IsDeterministic_AcrossRunsAndEngineInstances` сравнивает статус, раскладку, диагностику, метрики, нарушения ворот и шаги плана |
| Performance | `PerformanceTests`: смешанный набор 100 и 300 товаров на 3 палетах 1200×800×1800, 8 типов, порог 10 с (проверяется стратегия по умолчанию) |
| Property / Benchmark | BenchmarkDotNet 0.16.0-preview.2 (поддержка `net11.0`) в `benchmarks/`: `EngineBenchmarks` (время по 7 наборам); `--baseline` пишет отчёт M-01…M-09 (Markdown+JSON) и проверяет цель ≤ 10 с, `--compare [beamWidth]` сравнивает Greedy, Beam Search и Layer-Based на тех же наборах и пишет `compare.md`/`compare.json` (Markdown+JSON). Property-тестов (Fuzz/Property-библиотека) нет — план |

Всего 168 тестов (xUnit 2.9.3, анализаторы xUnit включены как ошибки сборки); проходят в Debug и Release. Тесты `CandidateGeneratorTests` фиксируют порядок и уникальность кандидатов, якоря при допуске нависания, box-top якоря с дедупликацией и отсечением выхода за границы, контракт переиспользуемого выходного списка и подключение пользовательского генератора к Greedy-оптимизатору. `EmptyMaximalSpaceTests` проверяют начальный контейнер с допусками, деление и чистку вложенных пространств, независимое клонирование `EmptySpaces`, расчёт остаточного объёма пространства, выдачу нижних углов подходящих пространств и совпадение Greedy/Beam-1 с EMS-генератором, детерминизм EMS-портфеля Beam и использование EMS всеми оптимизаторами по умолчанию; сценарии TS-09c/d/e проверяют допуски высоты/нависания и диагностические счётчики отказов на EMS. `PalletSearchStateTests` проверяет независимое клонирование индексов и метрик состояния палеты. `BeamSearchOptimizerTests` фиксируют совпадение с Greedy при ширине 1, детерминизм и валидность раскладок, отсутствие регрессии по числу размещённых товаров, инъекцию генератора, отмену, проверку ширины луча и стратегию по умолчанию (Beam Search ширины 4). `LayerBasedOptimizerTests` проверяют укладку однородных товаров слоями, открытие нового слоя более высоким товаром, детерминизм и валидность, причины неразмещения и отмену. `NoStackOnTaggedRuleTests` проверяют запрет всего сверху на `food`, допустимость бокового/реберного касания, теги типа и экземпляра, настраиваемый тег, игнорирование собственного бокса, нарушение в валидаторе и блокировку штабелирования движком. `NoStackOnSameTagRuleTests` проверяют запрет `water` на `water`, разрешение других товаров на `water`, боковое касание, `ExtraTags`, настраиваемый тег, валидатор и движок. `UprightTaggedOrientationRuleTests` проверяют разрешённые `WDH`/`DWH` и запрет `WHD`/`HWD`/`DHW`/`HDW` для `fragile`, `ExtraTags`, настраиваемый тег, валидатор и движок (с контрастным RuleSet без правила). `HostContractTests` дополнительно проверяют разбор `--optimizer` и `--layout`, метаданные выбранной стратегии в ответе, использование выбранного оптимизатора, правила `food`/`water`/`fragile` через JSON и `EvaluateLayoutToJson` (валидная ручная раскладка и отклонение хода с нарушением).
В их числе `Host/HostContractTests` — контракт JSON sidecar (решение, пометки, неразмещённые, ошибки
протокола, `InvalidInput`, форматы `Ratio`, несколько палет, пустое множество ориентаций, round-trip
`SerializeRequest` → `BuildRequest`). Тестовые данные — код (фабрики в `TestHelpers`); наборы данных
бенчмарков — детерминированные JSON-фикстуры в `benchmarks/.../Datasets/`.

## 15. Интеграция с Godot (sidecar)

Ядро не зависит от Godot (ADR-001), поэтому со стандартным Godot 4.7.2 (без `GodotSharp`) интеграция
выполнена через sidecar-хост, а не через ссылку на библиотеку (ADR-015).

- **`src/Compacty.Palletization.Host`** — консольное .NET-приложение `net11.0`, единственная зависимость
  — ядро `Compacty.Palletization`. Режимы: файловый `Host <request.json> <response.json> [--pretty]
  [--optimizer <spec>] [--generator ep|ems]` (основной для Godot), `--layout <layout.json>` (проверка/оценка ручной
  раскладки через `HostContract.EvaluateLayoutToJson` и `PalletizationEngine.EvaluateLayout`) и
  `--stdio`. `--optimizer` (`HostCli` + `HostContract.TryCreateOptimizer`) принимает `beam[:N]`
  (по умолчанию `beam:4`), `greedy`/`greedy-extreme-points`, `layer`/`layer-based`; `--generator`
  выбирает `ems`/`empty-maximal-spaces` (по умолчанию) или `ep`/`extreme-points`; неверная
  спецификация — код выхода `2`.
  Коды выхода: `0` — успех (ответ всегда JSON, включая ошибки протокола), `1` — ошибка ввода-вывода,
  `2` — неверная командная строка.
- **Контракт JSON** (camelCase, `UnsafeRelaxedJsonEscaping`). Запрос: `pallets?`, `itemTypes?`, `items?`,
  `settings?` (подсекции `support`, `boundaries`, `gates`, `chunk`). `Ratio` — строка `"N/D"`, целое `"1"`
  или десятичное `"0.8"`; ориентации — имена enum (регистронезависимо, числовые запрещены); пустой
  `allowedOrientations` — ошибка протокола. Ответ: `{ ok, error:{code,message}|null, status, optimizer:
  {id, beamWidth}|null, finalLayout, evaluation, unplaced, inputErrors, diagnostics, pickingPlan }`.
  При `--layout` вход — `{ placements:[{itemId,palletId,orientation,origin:{x,y,z}}], unplaced:[itemId] }`;
  ответ тот же, `optimizer = null`, `diagnostics = null`, а нарушения хода/раскладки перечислены в
  `evaluation.violations`. Сериализация/десериализация контракта — source-generated
  (`HostJsonContext`, типизированные `HostResponseDtos`), без reflection; это позволяет включать
  trimming в WASM-сборке (§15, `samples/WebDemo`).
- **Семантика ошибок.** Ошибки протокола (не JSON / неверная форма / доменные исключения конструкторов)
  → `ok=false`, `error.code` ∈ `InvalidJson`/`InvalidRequest`/`InternalError`. Ошибки входа движка →
  `ok=true`, `status="InvalidInput"`, `inputErrors` (канонические коды `InputErrorCodes`), остальные поля
  null / пустой `unplaced`. Отсутствующие верхнеуровневые `itemTypes`/`items`/`settings` передаются как
  `null` и дают штатный `Missing*`; `pallets` отсутствует → палета по умолчанию, `pallets: []` → `EmptyPallets`.
- **Визуализация.** Хост кладёт в `finalLayout.pallets[].placements[]` размер после применения ориентации
  (`OrientationGeometry.Apply`) и `typeId` для раскраски; GDScript лишь читает JSON и рисует коробки.
- **Клиент и демо** — `samples/GodotDemo/`: `scripts/palletization_client.gd` пишет запрос/раскладку во
  временный файл, запускает `OS.create_process` (`--layout` для проверки ручного хода; `--optimizer beam:4`
  только для пост-игрового сравнения), опрашивает в `_process` с таймаутом и отменой (`OS.kill`); файлы
  удаляются. Демо шлёт хосту сырой текст JSON (не `parse→stringify`, т.к. `JSON.parse_string` в Godot
  превращает числа во `float`).
- **Демо — только ручная укладка (ADR-021, ADR-022).** Автоматический расчёт, выбор наборов/стратегий,
  `PickingPlan`, загрузка JSON из окна (`FileDialog`), текстовый отчёт (`RichTextLabel`/`ScrollContainer`)
  и экспорт ответа из демо удалены. При запуске `scripts/main.gd` строит 3D-сцену из кода, центрирует
  палеты, маппит движок→Godot (`X→X`, `Z(вверх)→Y`, `Y→Z`) и автоматически загружает сезонный набор
  по текущему месяцу (`SEASONAL_DEMO_SETS`, `_demo_request_for_current_date`: дек–фев
  `data/seasonal_winter.json`, мар–май `seasonal_spring.json`, июн–авг `seasonal_summer.json`,
  сен–ноя `seasonal_autumn.json`; ключи рекорда `seasonal-winter/-spring/-summer/-autumn`), а при
  отсутствии файла — базовый `data/sample_request.json` (`demo`); поля координат X/Y/Z, выбора паллеты,
  подписи ориентации и лимита в окне нет (активная паллета определяется наведением мыши, паллета по
  умолчанию — первая).
  Интерфейс: минимальный HUD слева сверху (обычные `Label`: товар, габариты и справочный вес или
  «Верните товар: …», время, `Размещено: N / M`, рекорд; кнопок нет, строка сообщений для
  ошибок/подсказок), легенда
  «Управление» справа снизу, окно подтверждения рестарта по центру («Начать заново?», кнопки «Отмена» /
  «Начать заново»; `_restart_confirm_layer` — полноэкранный `Control` с `CenterContainer`, панель до
  360 px, поэтому контейнер не растягивается при любых размерах окна и повторных `_layout_ui`) и
  компактная карточка финиша сверху по центру: только счёт `_finish_score_label` (`Очки: N`),
  переключатель «Подсветить отличия», кнопка смены раскладки «Показать авторасчёт»/«Показать мою
  раскладку» и кнопка «Начать заново»; разворачиваемого текста, подробностей и кнопок
  «Свернуть»/«Развернуть» нет (ADR-040). Во время игры HUD и легенда видны, при финише скрываются. `R`
  открывает подтверждение рестарта (ADR-030): пока оно открыто, таймер стоит, призрак скрыт, ввод в
  сцену и повороты заблокированы; `Enter`/«Начать заново» перезапускают игру, `Esc`/«Отмена» возвращают
  призрак и игру без потери прогресса.
- **Повороты, удаление и мышь.** Повороты разделены по осям (ADR-025, ADR-028):
  `Shift+Q`/`Shift+E` меняют ориентацию вокруг вертикальной оси (X↔Y: `WDH↔DWH`, `WHD↔HWD`,
  `DHW↔HDW`), `Q`/`E` — вокруг горизонтальной (Y↔Z: `WDH↔WHD`, `DWH↔DHW`, `HWD↔HDW`); комбинациями
  достижимы все 6 ориентаций. `_populate_orientations` хранит все разрешённые ориентации по именам (без
  схлопывания по совпадающим габаритам), поэтому переходы не «залипают» у товаров вроде `szamamm`
  600×400×400.
  `_choose_orientation_rotation` перебирает оси-кандидаты (для `yaw`: `yaw → tilt → roll`, для `tilt`:
  `tilt → roll → yaw`), где `roll` — поворот вокруг оси глубины (Godot Z, X↔Z: `WDH↔HDW`, `DWH↔HWD`,
  `WHD↔DHW`), и выбирает первую разрешённую ориентацию, меняющую габариты; если все кандидаты дают
  те же габариты, берётся первый разрешённый (куб/одна ориентация визуально не меняются). Поэтому
  `Q/E` и `Shift+Q/E` не «молчат» ни на одном товаре: запрещённая ось или симметричные стороны
  заменяются другой разрешённой осью с видимым поворотом (ADR-031). Базовый набор
  `sample_request.json` (ADR-041…ADR-046) — 24 пака 12 типов транспортных паков Żabka (по 2):
  `zabka-tray` 400×300×90, `szamamm` 600×400×400, `tomcio-cezar` 400×300×140, `tomcio-bagietka`
  600×400×180, `foodini` 600×400×175, `foodini-750` 400×300×250, `wycisk` 400×300×400, `dobra-karma`
  600×400×180, `good-mood` 400×300×140, `good-mood-bubbly` 400×300×140, `good-mood-wafel`
  400×300×140, `szamamm-pierogi` 400×300×180. Сезонные наборы `seasonal_winter/spring/summer/autumn.json`
  — по 16 паков 8 типов (по 2), **все 8 типов уникальны для сезона** (без базовых якорей и повторов
  между сезонами; всего 32 уникальных сезонных SKU): зима — `szamamm-pierogi-swiateczne`,
  `szamamm-zupa-grzybowa`, `szamamm-piernikowe-pancakes`, `good-mood-winter-cookie`,
  `szamamm-zupa-po-zboju`, `szamamm-pierogi-po-zboju`, `tomcio-bagietka-po-zboju`,
  `dobra-karma-salatka-po-zboju`; весна — `tomcio-wielkanocna`, `szamamm-zurek`,
  `szamamm-mini-pancakes-cytrynowe`, `szamamm-high-protein`, `tomcio-kajzerka`,
  `foodini-antoksydacja`, `wycisk-sok-grejpfrutowy`, `dobra-karma-high-protein`; лето —
  `good-mood-smoothie`, `good-mood-lody-plombir`, `good-mood-kulki-ryzowe`, `good-mood-deser`,
  `good-mood-lod-bez-laktozy`, `wycisk-lemoniada-black-tea`, `dobra-karma-salatka-tunczyk`,
  `wycisk-sok-pomaranczowy-750`; осень — `szamamm-korean-chicken`, `szamamm-zupa-hiszpanska`,
  `szamamm-pancakes-marcinskie`, `foodini-odpornosc`, `szamamm-zupa-pumpkin-spice`,
  `dobra-karma-salatka-dynia`, `tomcio-wrap-cezar`, `tomcio-bulka-klos`. Каждый тип привязан к
  конкретному SKU Żabka; источники, состав сезонов и расчёт содержимого — `docs/PACK_SIZES.md`. В `itemTypes` есть справочное `weightGrams`:
  `_parse_game_request` сохраняет его в `_game_types`/`_game_items`, HUD показывает вес через
  `_format_weight_suffix`, но ни проверка ходов, ни хост, ни правила его не используют (критериев по
  весу нет). У всех типов снято ограничение `allowedOrientations`, но парсер и хост по-прежнему
  поддерживают ограничения; `TYPE_COLORS` расширен до 12 цветов, чтобы все типы базового набора
  различались.
  После поворота
  `_refresh_game_preview_after_rotation` заново запускает `_update_game_hover` в последней позиции мыши
  с `allow_level_fallback = true`: если в новой ориентации коробка не помещается на прежнее место,
  `_find_snap_surface` ищет ближайшую допустимую точку на том же уровне, а при неудаче
  `_game_find_any_level_valid` перебирает пол и верхушки коробок активной палеты. Призрак при этом
  поворачивается в любом случае; красным он остаётся только если допустимого места на палете нет.
  Название ориентации в окне не выводится, кнопок поворота/наклона нет. Пропуск товаров удалён
  (ADR-029): нет `W`, лимита 10% и кнопки «Пропустить». Вместо него ПКМ по поставленной коробке
  (`_pick_placed_item_at` по AABB из `_pick_surfaces` с `item_id`) убирает её: при нажатии ПКМ
  (`_rmb_down`) и движении `_update_removal_hover` подсвечивает коробку под курсором
  (`_removal_highlight_material`, `_highlighted_item_id`), а отпускание на ней вызывает
  `_on_scene_right_clicked` → `_remove_placed_item` (узел меша `queue_free`, материал и pick-surface
  удаляются, товар становится `_game_pending_replacement_id` и текущим через
  `_current_game_item_id`/`_current_game_item`, HUD показывает «Верните товар: …»). Отпускание в пустом
  месте ничего не убирает; пока pending не пуст, другие коробки не подсвечиваются и не удаляются
  (подсказка «Сначала поставьте убранный товар: …»). После установки убранного товара pending
  очищается, последовательность продолжается с `_game_current_index`. Отмена по `S` и история ходов
  удалены (ADR-030): установка, повторная установка и удаление необратимы до рестарта по `R`.
  Победа/финиш наступают, когда все товары размещены (пропусков нет). Луч по палетам/коробкам (AABB
  коробок и плоскости палет) даёт привязку к сетке 10 мм; при
  наведении обновляются активная паллета, позиция в состоянии игры и полупрозрачный призрак. Если луч не
  попал в палету/коробки (курсор уведён за палету), `_find_snap_surface` пересекает луч с плоскостью
  пола активной паллеты (`y = 0`), а координаты прижимаются к её границам `[0, W−w]×[0, D−d]`
  (с последующим автопоиском допустимой позиции) — призрак не исчезает, а плавно стягивается к
  ближайшему краю; `_update_game_hover` при пустом результате оставляет текущий призрак. «Осторожный
  магнит» притягивает к бортам палеты и граням коробок в радиусе 25 мм по каждой оси (только для
  допустимых позиций), а при наведении на верх коробки призрак не ограничивается одной площадью — товар
  может опираться на две и более коробки одной высоты (объединение площадей в `SupportGeometry`).
  Призрак рисуется базовым `BoxMesh` (W×H×D) и поворачивается кватернионом: повороты по осям накапливают
  `_ghost_orientation_quat` (90° вокруг Godot Y для `yaw`, 90° вокруг Godot X для `tilt`), а цель
  позиции/кватерниона хранится в `_ghost_target_position`/`_ghost_target_quaternion`. В `_process`
  позиция плавно подтягивается через `lerp` (скорость `GHOST_MOVE_SPEED = 18`, включая переходы
  автопоиска), ориентация — через `slerp` (`GHOST_ROTATE_SPEED = 18`); при первом появлении призрак
  ставится сразу в цель. Клик ставит товар в целевую позицию (не в промежуточную точку анимации),
  перетаскивание вращает камеру, колесо меняет масштаб.
- **Проверка, автопоиск позиции и обратная связь.** Локальная проверка в GDScript повторяет правила
  ядра (границы/высота с допусками `settings.boundaries`, пересечения, опора с порогом
  `minSupportRatio − supportTolerance`, теги `food`/`water`/`fragile`), хост `--layout` остаётся
  окончательным арбитром. Текстовых причин (`Мало опоры`, `Пересечение`, `Нельзя: …`) нет. Если
  позиция под курсором недопустима, `_game_find_nearest_valid` ищет ближайшую допустимую точку на той же
  паллете и уровне: кандидаты — выравнивания по краям паллеты/коробок и базовой координате
  (`_game_edge_origin_options`), плюс локальное кольцо сетки 10 мм (до 10 шагов); перебор идёт с
  отсечением по расстоянию до курсора, проверка — `_game_evaluate_box_rules` с заранее собранными
  `placed`-коробками. Если на текущем уровне подходящей позиции нет (в том числе при уводе курсора за
  палету: луч пересекает пол на z=0, а пол занят), `_find_snap_surface` с
  `allow_level_fallback = true` (значение по умолчанию для `_update_game_hover`, ADR-033) вызывает
  `_game_find_any_level_valid`: перебираются пол (z=0) и верхушки уже стоящих коробок этой палеты,
  для каждого уровня ищется ближайшая допустимая точка и выбирается ближайшая по XY к курсору.
  Если на текущем уровне место есть, оно остаётся приоритетным (пол не заменяется верхним уровнем без
  необходимости). Найденная точка возвращается в `_find_snap_surface`, поэтому призрак зелёный и клик
  ставит товар именно туда (пересечение/нехватка опоры исключаются). Красный призрак остаётся только если
  подходящей позиции нет; `_on_scene_clicked` и `_on_game_place_pressed` её не пропускают и не
  отправляют ход хосту. Разрешённые установки (включая повторную установку убранного товара)
  отправляются хосту `--layout`; нарушения из `evaluation.violations` отклоняют ход, успешный ход
  добавляет размещение. Удаление ПКМ выполняется локально (без хоста); отмены хода нет.
- **Финиш, счёт и рекорды.** После обработки всех товаров хост оценивает финальную ручную раскладку; очки
  считаются в GDScript (`100×placed + 25×placed при воротах + 500 за Solved − штраф за время`), рекорд на
  ключ `demo` хранится в `user://compacty_game_records.json`. Затем хост запускает авторасчёт `beam:4`;
  его очки/статус/разница больше не выводятся — карточка финиша (ADR-040) показывает только
  `_finish_score_label` (`Очки: N`; во время подсчёта «Подсчёт…», при ошибке «Ошибка подсчёта»),
  переключатель «Подсветить отличия», кнопку смены раскладки и кнопку «Начать заново»
  (`_play_again_button`); `_finish_panel` всегда компактная панель сверху по центру, без
  разворачиваемого текста и без кнопок «Свернуть»/«Развернуть». После успешного авторасчёта
  `_handle_game_finish_response` сохраняет ручной ответ в `_game_manual_layout_response`,
  `_handle_game_compare_response` — автоматический в `_game_auto_layout_response`;
  `_on_layout_toggle_pressed` переключает `_showing_auto_layout` и перерисовывает сцену через
  `_render_response` выбранным ответом (`finalLayout`), не меняя `_game_placements`, счёт, рекорд и
  карточку финиша; подпись кнопки меняется на «Показать мою раскладку». Цвета типов в
  `_render_response` задаются в порядке `_game_types.keys()`, поэтому одинаковы в ручном и
  автоматическом режимах. При ошибке/недоступности авторасчёта, рестарте или «Начать заново»
  сохранённые раскладки очищаются, кнопка скрывается. Подсветка различий (ADR-035, уточнена
  ADR-036, ADR-037, ADR-038 и ADR-039): `_placements_by_item_id` строит карту `itemId → {item_id,
  type_id, pallet_id, x, y, z, width, depth, height}` по `finalLayout` ответа.
  `_placement_match_distance` возвращает -1 или квадрат сдвига: размещения совместимы, если совпадают
  паллета, `type_id` (если задан хотя бы у одного) и габариты, а сдвиг по каждой оси не превышает
  фиксированный `DIFF_POSITION_TOLERANCE_MM = 20` (2 см). `_diff_unmatched_ids` строит двудольный граф
  совместимости между размещениями двух раскладок, сортирует кандидатов по расстоянию и ищет
  максимальное паросочетание алгоритмом Куна (`_try_layout_match`): одинаковые коробки сопоставляются
  по фактическому положению, а не по `itemId`/порядку, поэтому перестановка одинаковых товаров или
  смена их id не создаёт ложных отличий. Результат — **два раздельных набора**:
  `{"first": <несовпавшие id ручной раскладки>, "second": <несовпавшие id авторасчёта>}`. После
  успешного `game_compare` `_recompute_layout_diff` сохраняет наборы в `_layout_diff_manual_ids` и
  `_layout_diff_auto_ids`; `_current_layout_diff_ids` выбирает набор по `_showing_auto_layout`, а
  `_render_finish_layout` при включённом `_diff_highlight_enabled` передаёт именно его в
  `_render_response(response, diff_ids)`. Поэтому совпавшая коробка не подсвечивается из-за того, что
  её `itemId` оказался несовпавшим на другой стороне (раньше общий набор id давал такие ложные
  срабатывания). `_add_box(..., diff_highlighted = true)` ставит `material_override =
  _diff_highlight_material` (розовый с эмиссией) и записывает id в `_diff_render_ids` (сбрасывается в
  `_clear_layout`). `_diff_toggle_button` (`CheckButton` «Подсветить отличия», по умолчанию включён)
  через `_on_diff_toggle_toggled` перерисовывает текущую раскладку со/без подсветки; строки с числом
  отличий больше нет (ADR-040). При отсутствии авторасчёта/ошибке/рестарте
  `_clear_layout_diff_ids` очищает оба набора, переключатель скрывается. Headless-проверка:
  `COMPACTY_AUTOTEST=1` запускает ручную игру на демо-наборе, проверяет первый ход через `--layout`,
  печатает `MANUAL_OK`/`OK` и завершается с кодом 0/1.

### Web-first PWA + десктоп (`samples/WebDemo`, ADR-051…ADR-054)

- **Назначение.** Статическая SPA/PWA без серверной части: TypeScript + Vite + Three.js, ядро
  `Compacty.Palletization` не переписывается, а компилируется в WebAssembly. Та же сборка позже
  упаковывается в Tauri/Electron для десктопа (`base: './'` в Vite, ресурсы по относительным путям).
- **C# WASM-мост и trimming.** `samples/WebDemo/wasm/Compacty.Wasm.csproj` использует
  `Microsoft.NET.Sdk.WebAssembly` (`net11.0`, `OutputType=Exe`, `PublishTrimmed=true`,
  `TrimMode=full`, `JsonSerializerIsReflectionEnabledByDefault=false`, `InvariantGlobalization=true`,
  `StackTraceSupport=false`, `WasmEnableSIMD=false`, отключённые EventSource/Metrics/
  MetadataUpdater/Debugger), ссылается на `src/Compacty.Palletization` и подключает исходники
  JSON-контракта хоста (`HostContract.cs`, `HostDtos.cs`, `HostResponseDtos.cs`,
  `HostJsonContext.cs`, `HostMapping.cs`, `HostManualLayout.cs`, `HostParsing.cs`,
  `HostRequestParsing.cs`, `HostOptimizer.cs`, `HostProtocolException.cs`; без `Program.cs`/
  `HostCli.cs`/`HostSerialization.cs`) связанными `Compile`-файлами. Так контракт остаётся единым
  источником истины без ссылки на Exe-проект хоста (иначе `NETSDK1150`). JSON-контракт хоста
  использует source-generated `System.Text.Json`: `HostJsonContext` (`JsonSerializerContext`)
  покрывает DTO запроса, ручной раскладки и типизированный ответ (`HostResponseDtos.cs`), а
  `HostJson` пишет компактный/`--pretty` JSON через `Utf8JsonWriter` с `UnsafeRelaxedJsonEscaping`.
  Reflection-based сериализация в WASM отключена. `CompactyWasm` экспортирует `[JSExport]`:
  `Ping()`, `SolveDefault(requestJson)`, `Solve(requestJson, optimizerSpec, generatorSpec)`,
  `EvaluateLayout(requestJson, layoutJson)`.
- **Размер бандла.** `_framework` содержит 15 файлов общим размером ~3,86 МБ (нативный runtime
  ~1,48 МБ, `System.Private.CoreLib` ~1,28 МБ) против ~24,3 МБ / 187 файлов без trimming.
- **Загрузка в браузере.** `src/wasm.ts` динамически импортирует
  `${BASE_URL}wasm/_framework/dotnet.js`, вызывает `dotnet.create()`, получает
  `getAssemblyExports('Compacty.Wasm')` и возвращает `CompactyWasm`. `scripts/build-wasm.mjs`
  очищает `.wasm-publish` и Release-выходы `wasm/bin`, `wasm/obj`, публикует WASM и копирует
  `_framework` (без `.br`/`.gz`) в `public/wasm/_framework`; очистка обязательна, чтобы старые
  хешированные ассеты не расходились с манифестом `dotnet.js`.
- **PWA и предсжатие.** `public/manifest.webmanifest` + иконки `icons/icon-192.png` и `icon-512.png`
  подключены в `index.html`; `src/pwa.ts` регистрирует `sw.js` только в production-сборке.
  `scripts/pwa-postbuild.mjs` после `vite build` считает хеш содержимого `dist/`, пишет
  `dist/sw.js` с `CACHE_NAME = compacty-web-<hash>` и precache-списком всех 23 файлов сборки
  (install: `cache.addAll` + `skipWaiting`, activate: очистка старых `compacty-web-*` +
  `clients.claim`, fetch: навигация из `index.html`, ассеты cache-first с runtime-дозаписью), затем
  сжимает 21 сжимаемый файл в `.br` (Brotli quality 11) и `.gz` (gzip level 9): 4,41 МБ → 1,26 МБ
  Brotli / 1,56 МБ gzip (оригиналы остаются для серверов без предсжатия). `scripts/serve-dist.mjs`
  (`npm run preview`) отдаёт `.br` → `.gz` → оригинал по `Accept-Encoding`, с `Vary: Accept-Encoding`,
  корректными MIME (включая `application/wasm`, `application/manifest+json`) и `Cache-Control`
  (`immutable` для `assets/*` и `wasm/_framework/*`, `no-cache` для `sw.js`, `index.html`,
  `manifest.webmanifest`, `data/*`, `wasm/_framework/dotnet.js`). `src/pwa.ts` вызывает
  `registration.update()` и перезагружает страницу по `controllerchange`, если страницей уже управлял
  старый SW, чтобы новая сборка подхватывалась без ручной чистки кэша; при протоколе не `http(s)`
  (Electron `app://`) регистрация пропускается.
- **Десктоп-упаковка (Electron, ADR-054).** Tauri не используется из-за отсутствия Rust-тулчейна в
  окружении; выбран Electron 45 (`desktop/main.cjs`) с `@electron/packager`. Main-процесс регистрирует
  привилегированную схему `app://bundle/` (`standard`, `secure`, `supportFetchAPI`, `corsEnabled`,
  `stream`) и отдаёт файлы из `dist/` (в упакованной версии — из `resources/app.asar`) с MIME
  (`application/wasm` и т.д.), что снимает ограничения `file://` для `fetch`, ES-модулей и WASM.
  Окно 1280×900 (минимум 960×640), `contextIsolation: true`, `nodeIntegration: false`, `sandbox:
  true`, меню скрыто, `F12` — DevTools, внешние ссылки открываются системным браузером. `scripts/
  package-desktop.mjs` собирает staging (`dist/` без `sw.js`/`.br`/`.gz`, `desktop/main.cjs`,
  минимальный `package.json`) и упаковывает в ASAR с `desktop/icon.ico` и метаданными Windows;
  результат — `release/Compacty-win32-x64/Compacty.exe` (ASAR ~4,6 МБ; папка ~362 МБ из-за Chromium,
  zip ~153 МБ; `release/` в `.gitignore`). `scripts/smoke-desktop.mjs` и `--smoke-test` в main
  запускают скрытое окно, ждут загрузку приложения (протокол `app:`, `loadingVisible: false`,
  текущий товар/габариты, `finishDisabled: true`) и пишут JSON-результат; проверено для dev и
  упакованного exe (код 0).
- **Игровой слой, ПКМ и правила финиша.** `src/main.ts` загружает единственную базу продуктов
  `public/data/sample_request.json` (24 пака, 2 палеты; сезонные наборы удалены), ведёт состояние
  ручной укладки и показывает упрощённый HUD: цвет типа, название, габариты, справочный вес (без
  артикула, блока ориентации и кнопки поворота), прогресс-бар, время, рекорд; плавающего
  контейнера-подсказки нет — допустимость показывает сам призрак (зелёный/жёлтый/красный),
  недопустимый клик игнорируется; легенда — `ЛКМ — поставить коробку`,
  `ПКМ — убрать коробку`, `R — повернуть`, перетаскивание/колесо — камера/масштаб. Поворот `R`
  перебирает все разрешённые ориентации по кругу (`WDH → DWH → WHD → HWD → DHW → HDW`), `Shift+R`
  вращает в обратную сторону (в легенде не указан); габариты в карточке обновляются. `ПКМ` по
  коробке при удержании подсвечивает её красным (`scene.pickBox`/`setHighlightedItem`), при отпускании
  убирает из `placements`; текущим становится первый неразмещённый товар в порядке базы, и его нужно
  вернуть (проверка выбранного хода идёт через `EvaluateLayout`; неразмещённые вычисляются по
  фактическому набору `itemId`, а не по длине списка). `Завершить` активна только после размещения
  всех 24 товаров; автозавершения нет — финиш только по кнопке (таймер останавливается на 24/24 и
  возобновляется, если коробку убрали до финиша). `Заново` (и «Начать заново» после финиша)
  открывает модальное подтверждение «Начать заново?» с «Отмена»/«Сбросить»; таймер на время диалога
  приостанавливается. Счёт `100×placed + 25×placed при воротах + 500 за Solved − штраф за время`,
  рекорды в `localStorage` (`compacty-web-records-v1`, ключ `demo`).
- **Примагничивание и проверка.** `src/placement.ts` повторяет механику Godot: сетка 10 мм,
  магнитный радиус 25 мм к граням палеты и соседних коробок (приоритет — совмещение по обеим осям),
  при недопустимой позиции автопоиск идёт по граням/кольцам сетки (до 10 шагов), затем по другим
  уровням палеты (пол и верхушки коробок), при уводе курсора за палету призрак прижимается к краю
  (луч пересекает плоскость пола активной палеты). Итоговую допустимость хода проверяет
  `EvaluateLayout` C# WASM (границы, высота, пересечения, опора, `food`/`water`/`fragile`); призрак
  плавно подтягивается, зелёный — сетка, жёлтый — примагничен, красный — нельзя; недопустимый клик
  игнорируется (первое нарушение переводится на русский только в карточке финиша). После финиша
  `Solve(requestJson, 'beam:4', 'ems')` считает автораскладку; карточка результата показывает
  сравнение, кнопка «Показать авторасчёт» скрывает карточку и открывает компактную нижнюю панель для
  переключения своей/автоматической раскладки и возврата к результату. `src/scene.ts` строит сцену
  Three.js: палеты с рамками предельной высоты и подписями, коробки цветов типов, призрак с плавной
  анимацией, raycast по полу/коробкам и плоскости пола, подсветка удаляемой коробки, орбитальная
  камера (`OrbitControls`) с мышью и touch.
- **Ограничения.** По сети с Brotli передаётся ~1,26 МБ (плюс `index.html` и `sw.js`); Electron-пакет
  занимает ~362 МБ в папке (~153 МБ zip) из-за Chromium, собран только Windows x64 без инсталлятора,
  код-подписи и автообновления; подсветка отличий раскладок и `PickingPlan` в прототипе
  отсутствуют. Ядро не менялось; JSON-контракт хоста (source-gen DTO) покрыт тестами `Host/`.

## 16. Структура проекта (фактическая)

```text
src/Compacty.Palletization/              # class library net11.0, без NuGet-зависимостей
  Domain/        Ids, Size3, Vec3, Ratio, OrientationSet, ItemType, Item + ItemCatalog +
                 PalletizationProblem, PalletSpec, Placement + InformationalNote, PalletLayout +
                 FinalLayout, PalletizationSettings + Status
  Geometry/      Box3, BoxGeometry, OrientationGeometry, SupportGeometry, HeightField
  Rules/         IPlacementRule, IFinalLayoutRule, INoteRule, RuleSet, RuleContext, LayoutView,
                 OrientationRule, SupportRule, NoStackOnTaggedRule, NoStackOnSameTagRule,
                 UprightTaggedOrientationRule, PadNoteRule
  Optimization/  IPlacementOptimizer, PlacementSolution, UnplacedItem, OptimizationDiagnostics,
                  ICandidateGenerator, IBoxAwareCandidateGenerator, IEmptySpaceCandidateGenerator,
                  ExtremePointCandidateGenerator, EmptyMaximalSpaceCandidateGenerator (по умолчанию),
                  CandidateOrigins, GreedyExtremePointsOptimizer, BeamSearchOptimizer, LayerBasedOptimizer,
                  PalletSearchState, SearchBranch, PlacementEvaluator, CandidateRejectionCounter,
                  SearchHeuristics, UnplacedItemFactory
  Analysis/      LayoutAnalyzer, LayoutMeasurements, PalletMetrics, AggregateMetrics,
                 PerimeterMeasurement, TopSurfaceMeasurement
  Scoring/       EvaluationPolicy, SolutionEvaluation, SolutionComparer, GateViolation, GateNames
  Validation/    LayoutValidator, ValidationResult, Violation, ViolationCodes
  Picking/       PickingPlanner, PickingPlan, PickingChunk, PickingStep
  Api/           PalletizationEngine, PalletizationRequest, InputErrorCodes, PalletizationResult
src/Compacty.Palletization.Host/          # sidecar-хост (Exe, net11.0): JSON-контракт
  HostContract.cs  # SolveToJson, конверт { ok, error, ... }, режимы вызова
  HostDtos.cs      # DTO запроса (палеты, типы, товары, настройки)
  HostResponseDtos.cs # типизированные DTO ответа (раскладка, оценка, план, диагностика, optimizer)
  HostJsonContext.cs  # source-generated JsonSerializerContext + HostJson (Utf8JsonWriter, UnsafeRelaxed)
  HostRequestParsing.cs / HostParsing.cs  # DTO → Domain, парсинг Ratio/ориентаций, пути ошибок
  HostMapping.cs   # PalletizationResult → DTO ответа (раскладка, оценка, план, диагностика, optimizer)
  HostSerialization.cs # PalletizationRequest → JSON (round-trip с BuildRequest; только хост)
  HostOptimizer.cs, HostCli.cs            # разбор --optimizer (beam[:N]/greedy/layer), --generator (ep/ems), --layout, CLI
  HostManualLayout.cs                     # EvaluateLayoutToJson: проверка/оценка ручной раскладки
  HostProtocolException.cs, Program.cs    # ошибки протокола; main (file/--stdio, коды выхода)
samples/GodotDemo/                        # игровое демо на GDScript (GL Compatibility), только ручная укладка
  project.godot, main.tscn, README.md
  data/                                   # демо-набор sample_request.json и примеры JSON для хоста/доков
  scripts/palletization_client.gd, scripts/main.gd  # клиент хоста; 3D, HUD, легенда, игра
samples/WebDemo/                          # web-first PWA + Electron: TypeScript + Vite + Three.js + C# WASM
  wasm/Compacty.Wasm.csproj, wasm/CompactyWasm.cs  # JSExport-мост; full trim + source-gen JSON
  src/main.ts, placement.ts, pwa.ts, scene.ts, wasm.ts, types.ts, styles.css  # PWA-регистрация, магнит, Three.js
  desktop/main.cjs, desktop/icon.ico        # Electron: app://bundle, окно, безопасность, smoke, иконка
  scripts/build-wasm.mjs, pwa-postbuild.mjs, serve-dist.mjs, smoke-desktop.mjs, package-desktop.mjs
  public/data/sample_request.json          # единственная база продуктов
  public/manifest.webmanifest, public/icons/icon-192.png, icon-512.png  # PWA-манифест и иконки
  index.html, package.json, tsconfig.json, vite.config.ts, README.md
  (release/ — артефакт упаковки, в .gitignore)
tests/Compacty.Palletization.Tests/      # xUnit: Domain, Geometry, Analysis, Scoring, Validation,
                                         # Picking, Integration/{ScenarioTests, EngineContractTests,
                                         # PerformanceTests, TestDoubles}, Host/{HostContractTests}, TestHelpers
benchmarks/Compacty.Palletization.Benchmarks/  # BenchmarkDotNet + baseline-отчёт (MVP-11)
  DatasetFactory.cs, DatasetStore.cs      # 7 детерминированных наборов; --generate → Datasets/*.json
  BaselineReport.cs, EngineBenchmarks.cs  # --baseline (M-01…M-09, ≤ 10 с); BDN-бенчмарки времени
  Program.cs, RepoLayout.cs, Datasets/    # диспетчер режимов; пути; JSON-фикстуры
```

Бенчмарки — отдельный проект `benchmarks/Compacty.Palletization.Benchmarks` (не входит в ядро и тесты;
единственная внешняя зависимость BenchmarkDotNet). Решение — `Compacty.slnx`, общие свойства сборки —
`Directory.Build.props` (`net11.0`, nullable, `TreatWarningsAsErrors=true`, детерминированная сборка).

Одна библиотека с namespace-модулями выбрана вместо множества проектов: границы видны и проверяемы, но нет лишней инфраструктуры. Выделение отдельных сборок — позже, если появится реальная потребность (например, публикация контрактов).

## 17. Что сознательно не делаем в MVP

- Пространственные индексы и параллельный поиск.
- Моделирование движений погрузчика.
- Взвешенные суммы критериев и автонастройку весов.
- Anytime-режим и автоматический выбор стратегии; стратегия по умолчанию зафиксирована — Beam Search ширины 4 (ADR-016), Greedy и Layer-Based передаются явно.
- Плагины/рефлексию/DI-контейнеры.
- Персистентность, БД, сетевой API.
- Оптимизацию под конкретный движок или рендер.
