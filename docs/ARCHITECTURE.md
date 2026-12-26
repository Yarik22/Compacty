# Architecture

> **Статус:** архитектура согласована и синхронизирована с реализацией MVP (обновлено 2026-12-26, итерация 87). Требования — из брифа и ответов заказчика; закрыты Q-01…Q-15 (см. `DECISIONS.md`). Бенчмарк-инфраструктура MVP-11 — §14 (`benchmarks/`). В Phase 4 генерация координат вынесена в `ICandidateGenerator`, состояние палеты — в клонируемый `PalletSearchState`, добавлены `BeamSearchOptimizer`, `LayerBasedOptimizer` и отчёт сравнения `--compare`; стратегия по умолчанию — SurfaceAwareOptimizer (ADR-067), Beam Search ширины 4 (ADR-016) сохранён явной стратегией и в итерации 48 усилен контактной эвристикой, box-top якорями и портфелем эвристик (ADR-047); в итерации 49 добавлен отдельный EMS-генератор `EmptyMaximalSpaceCandidateGenerator` (ADR-048), в итерации 50 — best-fit EMS по остаточному объёму пространства и портфель из трёх профилей `ContactFirst` (ADR-049), в итерации 51 EMS выбран генератором кандидатов по умолчанию (ADR-050). В Phase 5 добавлены правила `food` (ADR-017), `water` (ADR-018) и `fragile` (ADR-019). В итерации 52 добавлен web-first прототип `samples/WebDemo` на TypeScript + Vite + Three.js с ядром, собранным в C# WASM, и тем же JSON-контрактом sidecar-хоста (ADR-051); в итерации 53 JSON-контракт переведён на source-generated `System.Text.Json`, включён полный trimming WASM (бандл ~3,85 МБ вместо ~24,3 МБ), добавлены магнит 25 мм с автопоиском позиции/уровня, понятный HUD и поворот одной кнопкой `R`/`Shift+R` по кругу всех ориентаций (ADR-052); в итерации 54 прототип стал PWA с precache/офлайн-режимом и `.br`/`.gz`-предсжатием (4,43 МБ → 1,26 МБ Brotli), оставлена одна база продуктов, упрощён HUD, добавлены ПКМ-удаление коробки, подтверждение сброса и ручной финиш только после 24/24 (ADR-053); в итерации 55 удалён плавающий контейнер-подсказка и добавлена десктоп-упаковка на Electron 45 (`desktop/main.cjs` с протоколом `app://bundle/`, `@electron/packager`, ASAR, smoke-проверка dev и упакованного `Compacty.exe`) (ADR-054); в итерации 56 удалены отдельный движковый демо-клиент и все связанные с ним материалы (ADR-055); в итерации 57 в WebDemo добавлена подсветка отличий ручной и автоматической раскладок (`src/diff.ts`, допуск 20 мм, максимальное паросочетание, розовые несовпавшие коробки, переключатель «Подсветить отличия» и сводка; ADR-056); в итерации 58 добавлены отображение `PickingPlan` и пошаговая авто-анимация комплектации после завершения (панель плана, чанки, пауза/шаги/скорость, клавиатура; ADR-057); в итерации 59 упрощены карточка финиша (только счёт, статус, «Размещено», «Время» и кнопки) и панель плана (без выбора чанка и строки-подсказки, сокращённые сведения шага), а web-сборка использует только алгоритм по умолчанию `SolveDefault` без `HostOptimizer` и выбора стратегий/генераторов (ADR-058); в итерации 60 удаление коробки переведено на `Ctrl+Z`/«Отменить» (ПКМ больше не удаляет коробку, а перетаскиванием передвигает камеру), удалены подсветка удаляемой коробки и неиспользуемые `pickBox`/`setHighlightedItem` (ADR-059); в итерации 61 Electron-клиент переведён на `electron-builder` с NSIS-установщиком, поддержкой подписи кода через `CSC_LINK`/`CSC_KEY_PASSWORD` и авто-обновлением через `electron-updater` (generic-фид, `latest.yml`/`app-update.yml`) (ADR-060); в итерации 62 утверждены режимы уровней/песочницы и визуальные дефолты, добавлены меню 5 уровней, прогресс `compacty-web-progress-v1`, 50-товарная база (25 SKU × 2, дубликаты подряд) и группировка последовательных дубликатов в `PickingPlanner` (ADR-061); в итерации 63 база уточнена до 70 уникальных товаров (25 прежних + 45 новых, включая 20 малых), кампания — до 9 уровней-отделов от 10 до 150 товаров и 1–2 палет (дубликаты на уровне идут подряд) (ADR-062); в итерации 64 счёт очищен от штрафа за время (таймер остаётся на экране), а сверху справа добавлен дашборд «Следующие» из 5 ближайших позиций с `xN`-группировкой дубликатов и сводкой «N позиций · M товаров» (ADR-063); в итерации 65 введён бонус за качество укладки (ADR-064), в итерации 66 — мультипликативный учёт промежутков между товарами и строка «Промежутки между товарами» в карточке финиша (ADR-065), в итерации 67 — портфель эвристик Beam Search и выбор автораскладки по качеству без глубоких впадин и промежутков (ADR-066), в итерации 68 — стратегия по умолчанию `SurfaceAwareOptimizer` с авто-ориентациями `WDH`/`DWH`, метриками `SurfaceQuality`, столбцовым планировщиком и локальной доводкой (ADR-067), в итерации 69 — чанковая сборка снизу вверх (перестановка только внутри чанка), метрики покрытия площади/периметра палеты, `SurfaceChunkRepair` и оптимизация WASM-бюджета (ADR-068), в итерации 70 — лоадер расчёта автораскладки (ADR-069), в итерации 71 — песочница с выбором палет/товаров и случайной генерацией и оптимизация ручной укладки больших наборов (ADR-070), в итерации 72 — полный UX песочницы: выбор оставшегося товара, удаление произвольной коробки с каскадным возвратом потерявших опору и «Новый набор» без выхода в меню (ADR-071), в итерации 73 — процедурные текстуры коробок и паллет, low-poly склад с динамикой, свет/тени/туман и настройка «Меньше движения» (ADR-072), в итерации 74 — полировка WebDemo: онбординг, процедурные WebAudio-звуки, мобильный layout/touch и доступность модальных окон/фокуса (ADR-073), в итерации 75 — конфигурируемая кнопка «Скачать приложение» (ADR-074), в итерации 76 — GitHub Actions CI, деплой Web/PWA на GitHub Pages и публикация Electron-релиза по тегу (ADR-075), в итерации 77 — стрелки ориентации на призраке и поворот текстуры коробки вместе с ориентацией (ADR-076), в итерации 78 — плашка ограничений food/water/fragile в карточке текущего товара (ADR-077), в итерации 79 — разметка каталога тегами food/water/fragile и учёт стековых ограничений в `SurfaceColumnPlanner` (ADR-078), в итерации 80 — подсказка причины запрета для красного призрака (ADR-079), в итерации 81 — прицельная позиция остаётся красной при запрете food/water/fragile и сокращённый текст fragile (ADR-080), в итерации 82 — спиннер лоадеров продолжает вращаться при «Меньше движения» (ADR-081), в итерации 83 — мобильные touch-жесты: перетаскивание предмета с коробки, камера с пустого места и двумя пальцами (ADR-082), в итерации 84 — призрак виден сразу без касания, drag коробки/призрака, зум щипком и поворот камеры одним пальцем вне коробки (ADR-083), в итерации 85 — фоновая музыка, WASD-камера в ограниченной области вместо ПКМ и крыша склада (ADR-084), в итерации 86 — Linux AppImage, раздельные ссылки скачивания Windows/Linux и Linux-джобы workflow (ADR-085), в итерации 87 — исправление Linux smoke: SwiftShader/WebGL2 и явная ошибка недоступности WebGL2 (ADR-086).
> Язык и технологическая основа утверждены (C# / .NET, Q-01). Контракты в разделах 5, 7–11 соответствуют коду `src/Compacty.Palletization`; расширения, помеченные «план», в MVP не реализованы.

## 1. Принципы

1. **Ядро — чистая библиотека.** Никаких зависимостей от игровых движков, графики, UI, БД, сети. Только стандартная библиотека языка и, при необходимости, тестовые/бенчмарк-пакеты.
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
| **C# / .NET** (принято, Q-01) | Сильная типизация, records, отличные тесты (xUnit) и бенчмарки (BenchmarkDotNet); чистая библиотека без движка; компиляция в WASM для web/PWA и Electron | Установлен SDK 11.0.101 (`net11.0`) |
| Rust | Максимальная производительность, безопасность памяти | Нет тулчейна в окружении; медленная итерация, сложнее FFI и отладка |
| TypeScript / Node | Быстрый старт, удобные тесты | Меньше подходит для тяжёлого поиска в ядре; используется отдельно для UI (Three.js + WASM) |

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

- Встроенные стратегии — `SurfaceAwareOptimizer` (`Id = "surface-aware"`; стратегия по умолчанию, ADR-067/ADR-068), `BeamSearchOptimizer` (`Id = "beam-search"`, ширина луча `beamWidth`, по умолчанию 4; явная стратегия, ADR-016; для ширины > 1 использует портфель эвристик, ADR-047/ADR-049/ADR-066), `GreedyExtremePointsOptimizer` (`Id = "greedy-extreme-points"`) и `LayerBasedOptimizer` (`Id = "layer-based"`). `PalletizationEngine(IPlacementOptimizer? optimizer = null)` позволяет подставить любую реализацию; при `null` используется `SurfaceAwareOptimizer`. Все оптимизаторы принимают `ICandidateGenerator`: по умолчанию `EmptyMaximalSpaceCandidateGenerator` (реализует `IEmptySpaceCandidateGenerator` и работает по пустым максимальным пространствам, ADR-048/ADR-050); `ExtremePointCandidateGenerator` доступен явно (реализует также `IBoxAwareCandidateGenerator` для box-top якорей). Выбор в хосте/API: `--generator ems|ep` или передача генератора в конструктор оптимизатора. Правила в `Domain` не входят и передаются оптимизатору отдельным аргументом `rules`.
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
- локальные эвристики — `SearchHeuristics.IsBetterGreedy` для Greedy/Beam (профили `ContactFirst`, `SupportFirst`, `SupportAboveHeight`; общий признак — площадь контакта кандидата с палетой и коробками) и отдельный `IsBetterCandidate` для Layer-Based (см. 8.3). Для EMS дополнительно считается `ResidualSpaceVolume` — минимальный остаточный объём среди содержащих кандидата максимальных пустых пространств; предпочтение `Smallest`/`None`/`Largest` задаётся в `IsBetterGreedy` (для EP пространства не ведутся, поэтому метрика не влияет на EP-раскладки). Перегрузка с `CandidateOrdering` добавляет предпочтение высоты (`HeightPreference`: `None`, `MinHeight`, `HeightSquareDelta` по `2·z + height`, `MaxTop`) и обращение детерминированного порядка `Y`/`X`/ориентации; значения по умолчанию сохраняют прежнее поведение (ADR-066).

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
- Локальная эвристика выбора кандидата — **не** оценка качества решения. Первая решает, куда поставить следующий товар; вторая сравнивает готовые раскладки по иерархии из раздела 9.2. Дисбаланс в локальной эвристике Beam/Greedy/Layer считается по всем переданным палетам (пустая палета — доля 0), чтобы задействовать все палеты; `SurfaceAwareOptimizer` может использовать меньше палет (FR-03), а итоговые метрики по-прежнему исключают пустые.
- Товар, не поместившийся ни на одну палету, не является ошибкой входа — он попадает в `Unplaced` с кодом, сообщением и счётчиками отказов (Q-02).
- Многопалетность встроена в перебор: кандидат = палета × позиция × ориентация; товары на разных палетах не взаимодействуют, но выбор палеты влияет на дисбаланс (Q-13).
- Beam Search (`BeamSearchOptimizer`) — явная стратегия (ADR-016; до итерации 68 — стратегия по умолчанию) — применяет те же шаги 4a–4e к каждой ветке луча, оставляя до `beamWidth` лучших допустимых кандидатов по локальной эвристике на ветку и до `beamWidth` веток по оценке: больше размещено → меньше дисбаланс → меньше худший Free Space → меньше максимальная высота → порядок появления ветки. Жадное продолжение всегда резервируется в луче (элита), поэтому число размещённых товаров не меньше, чем у Greedy; при `beamWidth = 1` результат и диагностика совпадают с Greedy (`ContactFirst` + `Smallest` для EMS-пространств). Для `beamWidth > 1` выполняется детерминированный портфель (ADR-047/ADR-049/ADR-066):
  - с EMS-генератором (по умолчанию): семь прогонов `ContactFirst` — `Smallest`/`None`/`Largest` с обычным порядком; `Smallest` с обратным `X`; `Smallest` с `MinHeight`; `Smallest` и `Largest` с `HeightSquareDelta` + обратным `X`;
  - с EP-генератором: `ContactFirst` с box-top якорями, `SupportFirst` с ними, `SupportAboveHeight` с ними и `ContactFirst` без box-top якорей.
  Итоговый кандидат портфеля выбирается по числу размещённых товаров → числу задействованных палет → качеству раскладки по `HeightField` (ADR-066): `gapFree^1.4 · (0.45·fill + 0.55·flatness) · balance`, где `flatness = (1 − worstTopDeviation) · (1 − min(1, 2·worstDropRatio))`, `balance` считается по всем переданным палетам (пустая — доля 0). При равном качестве остаётся более ранний прогон. Ранжирование веток внутри прогона то же (размещено → дисбаланс → худший Free Space → высота → порядок); диагностика относится к итоговой выбранной ветке.
- Layer-Based (`LayerBasedOptimizer`) держит у каждой палеты один открытый горизонтальный слой: первый товар открывает слой на высоте текущего верха палеты и задаёт высоту слоя, последующие товары принимаются только на той же базовой высоте и с высотой не больше высоты слоя. Кандидаты внутри слоя берутся из того же `ICandidateGenerator` с фильтром `z == baseZ` и проверяются `PlacementEvaluator`; локальная эвристика: ниже база слоя → существующий слой вместо нового → больше доля опоры → ориентация с большим числом копий на полу → меньше дисбаланс → палета/y/x/ориентация. Если ни один открытый слой не принимает товар, открывается новый слой над верхом палеты; старый слой закрывается.
- EMS (`EmptyMaximalSpaceCandidateGenerator`) — отдельный генератор кандидатов (ADR-048), подключаемый к любой стратегии; при `--generator ems` оптимизаторы создают состояние с отслеживанием `EmptySpaces`. `BeamSearchOptimizer` при ширине > 1 и EMS-генераторе прогоняет портфель из семи профилей `ContactFirst` с разными `ResidualSpacePreference`, `HeightPreference` и обратным порядком `X` и выбирает лучшую ветку по качеству раскладки (ADR-049/ADR-066); Greedy и Beam-1 используют `ContactFirst` + `Smallest`. Прямой вызов старого метода `ICandidateGenerator.Generate` без списка пространств использует EP-кандидаты.

### 8.4. Поверхностно-ориентированная автораскладка (`SurfaceAwareOptimizer`, ADR-067/ADR-068)

- **Ориентации.** `AutoOrientationPolicy` для автораскладки разрешает только `WDH`/`DWH`, если у типа
  или экземпляра нет явного `allowedOrientations` (`ItemType.AllowedOrientationsExplicit` выставляется
  host-парсером только при наличии поля); при явном списке используются только перечисленные
  ориентации. `LayoutValidator`, `EvaluateLayout` и ручная укладка не изменены.
- **Чанки и сборка снизу вверх.** `ChunkSplitter` (общая логика с `PickingPlanner`) режет исходную
  последовательность по `V_chunk`; автораскладка обрабатывает чанки по порядку и допускает
  перестановку только внутри одного чанка. Каждый товар может опираться только на палету/пол или на
  товары того же/более раннего чанка: это проверяют `SurfacePlacementBuilder` (для шортлиста
  кандидатов), `SurfaceColumnPlanner` (кирпичи формируются только внутри чанка, колонны выкладываются
  по индексу чанка) и `SurfaceLocalSearch`; остатки после колоночного ядра докомпоновываются
  constrained-greedy и/или unconstrained-greedy с `SurfaceChunkRepair` — обменом вертикальных слоёв
  при точном совпадении оснований (например, 600×400 ↔ 4×300×200) с сохранением верхней поверхности.
- **Метрики `SurfaceQuality`.** В `Optimization` (через `HeightField`, без зависимости от
  `Analysis`/`Scoring`) считаются по палете и агрегатам: `MaxDropMm`, `worstTopDeviation(ε=50)`,
  доля впадин >150 мм, `lateralGapRatio`, `fill`, `PalletCoverage` (доля площади палеты под
  штабелем), `PerimeterCoverage`, `WorstPalletCoverage`, `Coverage`, баланс, максимальная высота и
  число использованных палет. Пустое место вне габарита штабеля не считается дырой. `EvaluatePallet`/
  `Combine` позволяют переиспользовать метрики неизменённых палет; `SurfacePlacementBuilder` кеширует
  текущие метрики палет между товарами.
- **Конструктор.** `SurfaceAwareOptimizer` запускает 4 детерминированных конструктивных прогона
  (порядок — по чанкам, внутри чанка — FootprintHeightDesc/HeightFootprintDesc/InputOrder/
  TopDeviationFirst) и `SurfaceColumnPlanner`: совместимые товары одной высоты одного чанка
  группируются в «кирпичи» клеточного следа (400×300/600×400 и повороты), столбцы складываются на
  прямоугольном следе, найденном точным укладчиком на 50-мм сетке; высоты столбцов балансируются
  детерминированным жадным стартом, annealing-шагами и O(1)-полировкой перестановок, остатки
  докомпоновываются поверхностно-ориентированной доводкой, а для доминирующего класса перебираются
  варианты исключения части кирпичей одной частой высоты. При наличии в активных правилах
  `NoStackOnTaggedRule`/`NoStackOnSameTagRule` кирпичи получают флаги `BlocksAbove`/
  `ConflictsWithPeers` (ADR-078), а `TryOrderColumn` проверяет и строит порядок колонны снизу вверх:
  чанки не убывают, `BlocksAbove`-кирпич только верхний, конфликтующие кирпичи разделяются
  нейтральными; `GreedyAssign` ставит нейтральные кирпичи первыми среди равных высот, а
  `QuickEvaluate`/`SearchPartition`/`PolishAssignment`/`EmitCore` не допускают неупорядочиваемых
  колонн. Для запросов без тегов сохраняется прежний быстрый путь. Затем `SurfaceLocalSearch` выполняет
  ограниченную доводку переносом верхних блоков (бюджет — число операций/кандидатов, не время;
  `CancellationToken` проверяется).
- **Выбор качества.** Для конструирования/поиска `CompareQuality` сначала избегает глубоких впадин,
  затем среди проходящих V1 раскладок предпочитает `WorstPalletCoverage` → `Coverage` →
  `PerimeterCoverage` → ровность/плотность/высоту; для завершённых кандидатов
  `CompareQualityForSelection` сравнивает число пройденных порогов V1 и сохраняет лучшие достижимые
  компромиссы исключений. Публичные JSON-контракт, формула очков и ручная укладка не менялись.
- **Стратегия по умолчанию и совместимость.** `PalletizationEngine()`, `HostContract.SolveToJson` и
  `TryCreateOptimizer(null)` используют `SurfaceAwareOptimizer`; `optimizer.id="surface-aware"`,
  `beamWidth=null`; JSON-поля не менялись. `BeamSearchOptimizer`, `GreedyExtremePointsOptimizer`,
  `LayerBasedOptimizer` доступны явно (`--optimizer beam[:N]|greedy|layer`). Допускается использовать
  одну палету из переданных, если все товары помещаются (FR-03).
- **Проверка качества и бюджеты.** `npm run verify:auto-layout` проверяет 9 уровней (валидность,
  `Solved` 10/10…150/150, ориентации, порядок плана, чанковую опору, пороги V1, покрытие `cov`/`perim`):
  PASS на `dairy`, `grocery`, `confectionery`, `household`, `evening`, `central-warehouse`; для
  `bakery`, `drinks`, `beer-snacks` зафиксированы документированные исключения по геометрии оснований
  и потолки регрессии. В Chromium/WASM (production preview, interpreted, без AOT) все 9 уровней
  решаются за 0,4–5,3 с, на хосте CLI — за 0,2–1,5 с; `PerformanceTests` (100/300 товаров) проходят;
  повторные запуски дают тот же `TieBreakKey`, отмена возвращает `Cancelled`.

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
- Размер чанка определяется объёмом: накапливать очередные товары, пока суммарный объём с очередным товаром ≤ `V_chunk` (настройка); иначе начать новый чанк. Товар больше `V_chunk` образует чанк из одного товара. Последовательные размещённые дубликаты одного `ItemTypeId` держатся вместе в одном чанке, если суммарный объём группы ≤ `V_chunk` (текущий чанк при необходимости закрывается перед группой); группа больше `V_chunk` делится по объёму.
- Каждая запись плана содержит `ItemId`, палету и ссылку на позицию в `FinalLayout`.
- Информационные пометки (прокладки) идут в чанке вместе со своим товаром (Q-06).
- Рост высоты — мягкое требование (C): обеспечивается выбором позиций в оптимизаторе (снизу вверх, без башен); план лишь отражает результат.
- План — это **порядок размещения**, а не план движений погрузчика.

Реализованный алгоритм (`PickingPlanner.Build`):

1. Взять фиксированную последовательность товаров; неразмещённые товары пропустить (они перечисляются в результате отдельно).
2. Сформировать чанки последовательным накоплением по `V_chunk` (`Chunk.MaxChunkVolumeMm3`). Очередной товар добавляется, если суммарный объём с ним `≤ V_chunk`; иначе текущий чанк закрывается. Точное попадание в лимит закрывает чанк сразу; товар больше `V_chunk` образует отдельный чанк из одного шага. Если подряд идут размещённые товары одного `ItemTypeId` (дубликаты одного товара), они рассматриваются как группа: при объёме группы `≤ V_chunk` группа целиком попадает в один чанк (текущий чанк закрывается перед ней, если не хватает места), при объёме группы `> V_chunk` она делится по объёму обычным порядком.
3. Каждому шагу сопоставить `InputIndex`, палету и `Placement` из `FinalLayout`; прикрепить пометки с `RelatedItemId == itemId` (пометки без привязки к товару остаются только в `PickingPlan.Notes`, куда входит весь `layout.Notes`).
4. Для нескольких палет — **один общий поток чанков**; в одном чанке могут быть товары для разных палет (Q-13.4). Каждый товар указывает свою палету и позицию.

## 11. Публичный API и конвейер

```csharp
public sealed class PalletizationEngine
{
    public PalletizationEngine(IPlacementOptimizer? optimizer = null);   // по умолчанию SurfaceAwareOptimizer (ADR-067);
                                                                         // Beam/Greedy/Layer-Based передаются явно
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
| Unit | `DomainTests` (инварианты id/размеров/ориентаций/пометок, `Ratio`, настройки), `GeometryTests` (пересечения, касания, повороты, площадь опоры, допуски выхода и высоты, карты высот), `AnalysisTests` (метрики на вручную посчитанных раскладках, включая Perimeter по модулю и общий знаменатель, `TopDeviation`, дисбаланс, сводные агрегаты, пустые палеты), `ValidationTests` (валидные/невалидные раскладки и коды нарушений), `ScoringTests` (ворота, статусы, иерархия `SolutionComparer`, tie-break, точность сравнения), `PickingTests` (чанки, oversized, точное попадание в лимит, пометки, группировка последовательных дубликатов и деление слишком большой группы по объёму) |
| Integration | `ScenarioTests` — TS-01…TS-09 (включая TS-08a/08b и TS-09a–e: несколько палет, пустые палеты, опора, допуски выхода и высоты, ворота и статусы вне ворот); `EngineContractTests` — детерминизм, палета и правила по умолчанию, пустой список товаров, `InvalidInput`, пометки, кастомные правила, отмена, инъекция оптимизатора, ворота на двух используемых палетах. Во всех сценариях раскладка повторно проверяется независимым `LayoutValidator` |
| Host contract | `HostContractTests` — JSON-контракт sidecar: `Solved` 8/8 и один чанк, pad-пометки в раскладке и плане, неразмещённые со счётчиками отказов, `InvalidJson`, `EmptyPallets`, `MissingSettings`, форматы `Ratio` (`"1/10"`, `"0.1"`, `"1/4"`) и `SolvedBelowTolerance` с `GateViolation`, пустая палета в многопалетном режиме (`usedPalletCount=1`), пустое `allowedOrientations` → ошибка протокола; парсинг `--optimizer`, метаданные выбранной стратегии и совпадение ответа с явным оптимизатором |
| Determinism | `Solve_IsDeterministic_AcrossRunsAndEngineInstances` сравнивает статус, раскладку, диагностику, метрики, нарушения ворот и шаги плана |
| Performance | `PerformanceTests`: смешанный набор 100 и 300 товаров на 3 палетах 1200×800×1800, 8 типов, порог 10 с (проверяется стратегия по умолчанию) |
| Property / Benchmark | BenchmarkDotNet 0.16.0-preview.2 (поддержка `net11.0`) в `benchmarks/`: `EngineBenchmarks` (время по 7 наборам); `--baseline` пишет отчёт M-01…M-09 (Markdown+JSON) и проверяет цель ≤ 10 с, `--compare [beamWidth]` сравнивает Greedy, Beam Search и Layer-Based на тех же наборах и пишет `compare.md`/`compare.json` (Markdown+JSON). Property-тестов (Fuzz/Property-библиотека) нет — план |

Всего 207 тестов (xUnit 2.9.3, анализаторы xUnit включены как ошибки сборки); проходят в Debug и Release. `AutoLayoutQualityTests` дополнительно проверяют чанковую сборку снизу вверх, покрытие/периметр палеты (`SurfaceQuality`) и `SurfaceChunkRepair`; `TaggedStackingTests` — порядок кирпичей в колонне с `BlocksAbove`/`ConflictsWithPeers` и автораскладку с тегами `food`/`water`/`fragile` (ADR-078). `PortfolioHeuristicTests` проверяют предпочтения `MinHeight`, `HeightSquareDelta` и `ReverseX` в `CandidateOrdering`. Тесты `CandidateGeneratorTests` фиксируют порядок и уникальность кандидатов, якоря при допуске нависания, box-top якоря с дедупликацией и отсечением выхода за границы, контракт переиспользуемого выходного списка и подключение пользовательского генератора к Greedy-оптимизатору. `EmptyMaximalSpaceTests` проверяют начальный контейнер с допусками, деление и чистку вложенных пространств, независимое клонирование `EmptySpaces`, расчёт остаточного объёма пространства, выдачу нижних углов подходящих пространств и совпадение Greedy/Beam-1 с EMS-генератором, детерминизм EMS-портфеля Beam и использование EMS всеми оптимизаторами по умолчанию; сценарии TS-09c/d/e проверяют допуски высоты/нависания и диагностические счётчики отказов на EMS. `PalletSearchStateTests` проверяет независимое клонирование индексов и метрик состояния палеты. `BeamSearchOptimizerTests` фиксируют совпадение с Greedy при ширине 1, детерминизм и валидность раскладок, отсутствие регрессии по числу размещённых товаров, инъекцию генератора, отмену, проверку ширины луча и стратегию по умолчанию (SurfaceAwareOptimizer, ADR-067). `LayerBasedOptimizerTests` проверяют укладку однородных товаров слоями, открытие нового слоя более высоким товаром, детерминизм и валидность, причины неразмещения и отмену. `NoStackOnTaggedRuleTests` проверяют запрет всего сверху на `food`, допустимость бокового/реберного касания, теги типа и экземпляра, настраиваемый тег, игнорирование собственного бокса, нарушение в валидаторе и блокировку штабелирования движком. `NoStackOnSameTagRuleTests` проверяют запрет `water` на `water`, разрешение других товаров на `water`, боковое касание, `ExtraTags`, настраиваемый тег, валидатор и движок. `UprightTaggedOrientationRuleTests` проверяют разрешённые `WDH`/`DWH` и запрет `WHD`/`HWD`/`DHW`/`HDW` для `fragile`, `ExtraTags`, настраиваемый тег, валидатор и движок (с контрастным RuleSet без правила). `HostContractTests` дополнительно проверяют разбор `--optimizer` и `--layout`, метаданные выбранной стратегии в ответе, использование выбранного оптимизатора, правила `food`/`water`/`fragile` через JSON и `EvaluateLayoutToJson` (валидная ручная раскладка и отклонение хода с нарушением).
В их числе `Host/HostContractTests` — контракт JSON sidecar (решение, пометки, неразмещённые, ошибки
протокола, `InvalidInput`, форматы `Ratio`, несколько палет, пустое множество ориентаций, round-trip
`SerializeRequest` → `BuildRequest`). Тестовые данные — код (фабрики в `TestHelpers`); наборы данных
бенчмарков — детерминированные JSON-фикстуры в `benchmarks/.../Datasets/`.

## 15. Sidecar-хост, JSON-контракт и web-приложение

Ядро не зависит от игровых движков и графики (ADR-001), поэтому интеграция с другими стеками выполнена
через sidecar-хост с JSON-контрактом (ADR-015), а web-first приложение `samples/WebDemo` собирает то же
ядро и контракт в C# WASM.

- **`src/Compacty.Palletization.Host`** — консольное .NET-приложение `net11.0`, единственная зависимость
  — ядро `Compacty.Palletization`. Режимы: файловый `Host <request.json> <response.json> [--pretty]
  [--optimizer <spec>] [--generator ep|ems]`, `--layout <layout.json>` (проверка/оценка ручной раскладки
  через `HostContract.EvaluateLayoutToJson` и `PalletizationEngine.EvaluateLayout`) и `--stdio`.
  `--optimizer` (`HostCli` + `HostContract.TryCreateOptimizer`) принимает `surface-aware`/`surface`
  (по умолчанию), `beam[:N]`, `greedy`/`greedy-extreme-points`, `layer`/`layer-based`; `--generator` выбирает
  `ems`/`empty-maximal-spaces` (по умолчанию) или `ep`/`extreme-points`; неверная спецификация — код
  выхода `2`. Коды выхода: `0` — успех (ответ всегда JSON, включая ошибки протокола), `1` — ошибка
  ввода-вывода, `2` — неверная командная строка.
- **Контракт JSON** (camelCase, `UnsafeRelaxedJsonEscaping`). Запрос: `pallets?`, `itemTypes?`, `items?`,
  `settings?` (подсекции `support`, `boundaries`, `gates`, `chunk`). `Ratio` — строка `"N/D"`, целое `"1"`
  или десятичное `"0.8"`; ориентации — имена enum (регистронезависимо, числовые запрещены); пустой
  `allowedOrientations` — ошибка протокола. Ответ: `{ ok, error:{code,message}|null, status, optimizer:
  {id, beamWidth}|null, finalLayout, evaluation, unplaced, inputErrors, diagnostics, pickingPlan }`.
  При `--layout` вход — `{ placements:[{itemId,palletId,orientation,origin:{x,y,z}}], unplaced:[itemId] }`;
  ответ тот же, `optimizer = null`, `diagnostics = null`, нарушения — в `evaluation.violations`.
  Сериализация/десериализация — source-generated (`HostJsonContext`, типизированные `HostResponseDtos`),
  без reflection; это позволяет включать trimming в WASM-сборке.
- **Семантика ошибок.** Ошибки протокола (не JSON / неверная форма / доменные исключения конструкторов)
  → `ok=false`, `error.code` ∈ `InvalidJson`/`InvalidRequest`/`InternalError`. Ошибки входа движка →
  `ok=true`, `status="InvalidInput"`, `inputErrors`, остальные поля null / пустой `unplaced`.
  Отсутствующие верхнеуровневые `itemTypes`/`items`/`settings` передаются как `null` и дают штатный
  `Missing*`; `pallets` отсутствует → палета по умолчанию, `pallets: []` → `EmptyPallets`.
- **Визуализация.** Хост кладёт в `finalLayout.pallets[].placements[]` размер после применения ориентации
  (`OrientationGeometry.Apply`) и `typeId` для раскраски; клиент читает JSON и рисует коробки.

### Web-first PWA + десктоп (`samples/WebDemo`, ADR-051…ADR-058)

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
  `HostRequestParsing.cs`, `HostProtocolException.cs`; без `Program.cs`/`HostCli.cs`/
  `HostSerialization.cs`/`HostOptimizer.cs`) связанными `Compile`-файлами; `HostOptimizer.cs` с
  выбором нестандартных стратегий/генераторов остаётся только в sidecar-хосте. Так контракт остаётся единым
  источником истины без ссылки на Exe-проект хоста (иначе `NETSDK1150`). JSON-контракт хоста
  использует source-generated `System.Text.Json`: `HostJsonContext` (`JsonSerializerContext`)
  покрывает DTO запроса, ручной раскладки и типизированный ответ (`HostResponseDtos.cs`), а
  `HostJson` пишет компактный/`--pretty` JSON через `Utf8JsonWriter` с `UnsafeRelaxedJsonEscaping`.
  Reflection-based сериализация в WASM отключена. `CompactyWasm` экспортирует `[JSExport]`:
  `Ping()`, `SolveDefault(requestJson)` (авторасчёт по умолчанию — `SurfaceAwareOptimizer` + EMS,
  ADR-067), `EvaluateLayout(requestJson, layoutJson)`; выбора стратегий/генераторов в web-сборке нет.
- **Размер бандла.** `_framework` содержит 15 файлов общим размером ~4,1 МБ (4 102 996 байт;
  shipped WASM остаётся interpreted-сборкой, `RunAOTCompilation=false`, по бюджету 0,4–5,3 с на
  уровень); PWA precompressed 4,58 МБ → 1,31 МБ br / 1,62 МБ gz, `sw.js` precache 23 URL.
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
  сжимает 21 сжимаемый файл в `.br` (Brotli quality 11) и `.gz` (gzip level 9): 4,58 МБ → 1,31 МБ
  Brotli / 1,62 МБ gzip (оригиналы остаются для серверов без предсжатия). `scripts/serve-dist.mjs`
  (`npm run preview`) отдаёт `.br` → `.gz` → оригинал по `Accept-Encoding`, с `Vary: Accept-Encoding`,
  корректными MIME (включая `application/wasm`, `application/manifest+json`) и `Cache-Control`
  (`immutable` для `assets/*` и `wasm/_framework/*`, `no-cache` для `sw.js`, `index.html`,
  `manifest.webmanifest`, `data/*`, `wasm/_framework/dotnet.js`). `src/pwa.ts` вызывает
  `registration.update()` и перезагружает страницу по `controllerchange`, если страницей уже управлял
  старый SW, чтобы новая сборка подхватывалась без ручной чистки кэша; при протоколе не `http(s)`
  (Electron `app://`) регистрация пропускается.
- **Десктоп-упаковка (Electron, ADR-054/ADR-060/ADR-085).** Tauri не используется из-за отсутствия
  Rust-тулчейна в окружении; выбран Electron 45 (`desktop/main.cjs`) с `electron-builder` 26.18.0
  (`electron-builder.config.cjs`). Main-процесс регистрирует привилегированную схему `app://bundle/`
  (`standard`, `secure`, `supportFetchAPI`, `corsEnabled`, `stream`) и отдаёт файлы из `dist/` (в
  упакованной версии — из `resources/app.asar`) с MIME (`application/wasm` и т.д.), что снимает
  ограничения `file://` для `fetch`, ES-модулей и WASM. Окно 1280×900 (минимум 960×640),
  `contextIsolation: true`, `nodeIntegration: false`, `sandbox: true`, меню скрыто, `F12` — DevTools,
  внешние ссылки открываются системным браузером. Конфигурация `electron-builder`: `appId:
  com.compacty.web`, `productName: Compacty`, `asar: true`, `win.target = nsis (x64)`, `files` —
  `dist/` без `sw.js`/`.br`/`.gz`, `desktop/main.cjs`, `package.json` (production-зависимость
  `electron-updater` с транзитивными пакетами попадает в `app.asar/node_modules`; `three` перенесён в
  `devDependencies`, так как встроен Vite). NSIS: `oneClick: false`, `perMachine: false`, выбор
  каталога установки, ярлыки рабочего стола/меню «Пуск», деинсталлятор; поддержка `/S /D=...` и
  `Uninstall Compacty.exe /S`. `scripts/package-desktop.mjs` запускает electron-builder
  (`--win nsis --x64 --publish never`) и переименовывает `release/win-unpacked` в
  `release/Compacty-win32-x64`. Артефакты: `release/Compacty-win32-x64/Compacty.exe` (ASAR ~6,5 МБ;
  папка ~364 МБ из-за Chromium), `release/Compacty-Setup-0.1.0.exe` (~117 МБ),
  `Compacty-Setup-0.1.0.exe.blockmap`, `release/latest.yml`, `resources/app-update.yml`, zip ~153 МБ
  (`release/` в `.gitignore`). Linux (ADR-085): `linux.target = AppImage (x64)`,
  `icon: 'desktop/icon.png'` (512×512 PNG), `category: 'Game'`, `executableName: 'compacty'`,
  `syncDesktopName: true` (`desktopName: 'compacty.desktop'` в `package.json`),
  `artifactName: 'Compacty-${version}-${arch}.${ext}'` → `Compacty-0.1.0-x86_64.AppImage`;
  `scripts/package-desktop-linux.mjs` (`desktop:pack:linux`/`desktop:build:linux`) запускает
  `--linux AppImage --x64 --publish never`, проверяет наличие AppImage и `latest-linux.yml`
  (версия и имя файла) и выставляет `chmod 755`. В AppImage встраиваются `app-update.yml`,
  `.desktop`-запись и иконка; AppRun из electron-builder 26 сам добавляет `--no-sandbox`, если
  `unshare -Ur` недоступен. Собирать AppImage можно только на Linux (CI `ubuntu-latest`).
  На Linux `desktop/main.cjs` добавляет `--enable-unsafe-swiftshader` (SwiftShader-фолбэк WebGL для
  машин без GPU), а в `--smoke-test` — `--use-gl=angle --use-angle=swiftshader
  --ignore-gpu-blocklist` (детерминированный программный ANGLE под Xvfb); `runSmoke()` при
  падении добавляет в JSON последние `consoleErrors` (ADR-086).
- **Подпись кода и авто-обновление (ADR-060).** `electron-builder` подписывает `Compacty.exe`,
  uninstaller и установщик через `signtool.exe`, если заданы `CSC_LINK`/`CSC_KEY_PASSWORD` (или
  `WIN_CSC_LINK`/`WIN_CSC_KEY_PASSWORD`); опционально `COMPACTY_PUBLISHER_NAME`,
  `COMPACTY_TIMESTAMP_URL` (default `http://timestamp.digicert.com`), `COMPACTY_REQUIRE_SIGNING=1`
  (ранняя ошибка без сертификата). При подписи `publisherName` из сертификата попадает в
  `app-update.yml`. Проверено временным самоподписанным сертификатом `CN=Compacty Test`: подписи и
  timestamp есть, `Get-AuthenticodeSignature` возвращает `UnknownError` (недоверенный корень) — для
  распространения нужен доверенный сертификат. `desktop/main.cjs` в упакованном приложении (кроме
  smoke/`--update-smoke-test`, при `COMPACTY_DISABLE_UPDATES !== '1'`) загружает `electron-updater`,
  применяет generic-фид из `app-update.yml` или `COMPACTY_UPDATE_URL`, ставит `autoDownload` и
  `autoInstallOnAppQuit`, через 4 с вызывает `checkForUpdates()`; ошибки только логируются. На
  `update-downloaded` показывается диалог «Установить и перезапустить»/«Позже» →
  `quitAndInstall(false, true)`. Обновление проверяется по SHA-512 и подписи (если в `app-update.yml`
  есть `publisherName`). `--update-smoke-test` + `--smoke-out` и `scripts/smoke-update.mjs`
  (`desktop:update-smoke`) проверяют локальный generic-фид: текущий `latest.yml` → обновлений нет,
  подменённый `version: 0.1.1` → `updateAvailable: true`. Для Linux в релиз публикуется
  `latest-linux.yml`, а `electron-updater` обновляет AppImage из того же generic-фида (ADR-085);
  автоматизированный `desktop:update-smoke` для Linux пока не добавлен. `scripts/smoke-desktop.mjs` и
  `--smoke-test` запускают скрытое окно, ждут загрузку (протокол `app:`, `loadingVisible: false`,
  `menuVisible: true`, 9 уровней, 1 открыт / 8 закрыты, `sandboxDisabled: true`) и пишут JSON-результат;
  проверено для dev, упакованной папки и установленного из NSIS приложения (код 0).
- **Игровой слой, управление и правила финиша.** `src/main.ts` загружает единственную базу продуктов
  `public/data/sample_request.json` (70 уникальных товаров: 25 прежних + 45 новых, включая 20 малых;
  по одному экземпляру на тип; 3 палеты 1200×800×1800 в каталожном запросе; дополнительные наборы
  удалены), ведёт состояние ручной укладки и показывает упрощённый HUD: цвет типа, название, габариты, справочный вес (без
  артикула, блока ориентации и кнопки поворота), прогресс-бар, время, рекорд; плавающего
  контейнера-подсказки нет — допустимость показывает сам призрак (зелёный/жёлтый/красный),
  недопустимый клик игнорируется; легенда — `ЛКМ — поставить коробку`,
  `WASD — двигать камеру`, `R — повернуть`, `Ctrl+Z — убрать коробку`, перетаскивание/колесо —
  вращение камеры/масштаб. Поворот `R` перебирает все разрешённые ориентации по кругу
  (`WDH → DWH → WHD → HWD → DHW → HDW`), `Shift+R` вращает в обратную сторону (в легенде не указан);
  габариты в карточке обновляются. `Ctrl+Z` (и кнопка «Отменить») снимает последний ход из `placements`
  (`mouseButtons.RIGHT = null` — ПКМ отключена; левая с перетаскиванием — вращение, колесо —
  масштаб, `WASD` — `panCamera` в ограниченной `panBounds` области паллет + 1,6 м с rAF-циклом
  1,9 м/с; ADR-084); текущим становится первый неразмещённый товар в
  порядке базы, и его нужно вернуть (проверка выбранного хода идёт через `EvaluateLayout`;
  неразмещённые вычисляются по фактическому набору `itemId`, а не по длине списка). `Завершить` активна только после размещения
  всех товаров уровня; автозавершения нет — финиш только по кнопке (таймер останавливается на
  последнем товаре и возобновляется, если коробку убрали до финиша). `Заново` (и «Начать заново»
  после финиша) открывает модальное подтверждение «Начать заново?» с «Отмена»/«Сбросить»; выход из
  незавершённой сборки кнопкой «Уровни» — подтверждение «Выйти к уровням?» / «Выйти»; таймер на время
  диалога приостанавливается. Счёт учитывает качество укладки и промежутки между товарами, но не
  время (`src/scoring.ts`, метрики `evaluation.aggregate` и `evaluation.pallets`): для каждой
  использованной палеты `V_gap = max(0, boundingVolumeMm3 − footprintAreaMm2·topHeightMm)`,
  `lateralGapRatio = ΣV_gap / ΣboundingVolumeMm3`, `gapFree = 1 − lateralGapRatio`,
  `fill = ΣoccupiedVolumeMm3 / Σ(footprintAreaMm2·topHeightMm)`; `edgeAlignment = 1 − worstPerimeter`,
  `flatness = 1 − worstTopDeviation`, `balance = 1 − imbalance` (доли клампятся в `[0,1]`). Для одной
  палеты `neatness = 0.45·fill + 0.30·edgeAlignment + 0.25·flatness` (баланс перенормируется), для
  нескольких — `0.40·fill + 0.25·edgeAlignment + 0.20·flatness + 0.15·balance`. Пустые колонны
  между товарами — жёсткий множитель: `Q = gapFree × neatness`; затем
  `round(placed × (20 + 200·Q)) + 500` при статусе `Solved`; таймер и «Время» по-прежнему
  отображаются в HUD и карточке финиша, но в очках не участвуют; карточка показывает `Качество
  укладки: N%` и `Промежутки между товарами: N%`; прогресс и рекорды по уровням — в `localStorage`
  (`compacty-web-progress-v1`). Дашборд
  `#upcoming-panel` сверху справа (`updateUpcoming`/`upcomingGroups` в `main.ts`) показывает до 5
  ближайших позиций после текущего товара: подряд идущие дубликаты одного `typeId` объединяются в
  одну строку с подписью `xN`, в заголовке — `pluralRu`-сводка «N позиций · M товаров»; панель
  обновляется при каждом `updateHud` (укладка/отмена) и скрыта в меню/`viewing-auto`/`viewing-plan`/
  `finished`, на узких экранах (`≤900px`) смещается под HUD.
- **Уровни, меню и прогресс (ADR-061/ADR-062).** `src/levels.ts` описывает 9 уровней-отделов
  (`LEVELS` с `products: { typeId, count }[]`: «Хлебный отдел» 10 товаров/1 палета, «Молочный отдел»
  16/1, «Отдел напитков» 24/1, «Пиво и снеки» 32/1, «Бакалея» 44/2, «Кондитерский отдел» 60/2,
  «Бытовая химия» 80/2, «Вечерний заказ» 108/2, «Центральный склад» 150/2, сложность от «Легко» до
  «Эксперт»); `buildLevelRequest` разворачивает `products` в `items` с уникальными id
  `${typeId}-NN` — копии одного товара идут подряд (дубликаты), — подставляет палеты по `palletIds`
  (1–2 палеты) и полный список `itemTypes` (стабильные цвета), `levelStats` считает товары/типы/
  палеты. `src/progress.ts` хранит
  `ProgressState { completed: string[]; records: Record<string, LevelRecord> }` в
  `compacty-web-progress-v1`; `isLevelUnlocked` открывает уровень 0 сразу и `i` после завершения
  `i-1`; `recordLevelResult` обновляет лучший счёт и `completed` при `Solved`/`SolvedBelowTolerance`;
  `formatLevelRecord` выводит рекорд. `main.ts` при старте показывает меню `#menu-overlay`
  (`renderLevelMenu`: карточки с номером, сложностью, описанием, статистикой, рекордом и статусом
  «Играть/Пройден/Закрыт»; склонение числительных через `pluralRu` — «24 товара», «34 типа», «2
  палеты»; `#sandbox-btn` открывает песочницу). `startLevel` загружает
  запрос уровня и сбрасывает сессию, `startNextLevel` открывает следующий после победы,
  `showMenu`/`requestMenu` возвращают в меню (с подтверждением при наличии коробок), `finishGame`
  сохраняет рекорд/завершение, показывает «Решено · открыт уровень «…»» и кнопки «Следующий уровень»,
  «К уровням», «Показать авторасчёт», «План комплектации», «Начать заново». В меню HUD/тулбар/легенда
  скрыты (`body.in-menu`), на фоне видны палеты базы; бейдж HUD показывает `N. Название уровня`.
- **Песочница (`src/sandbox.ts`, `src/sandboxSetup.ts`, ADR-070/ADR-071).** `#sandbox-overlay`
  настраивает 1–2 палеты из пресетов «Европаллета» 1200×800×1800, «Индустриальная» 1200×1000×1800,
  «Половина Европаллеты» (компактная) 600×800×1500. Вкладка «Выбрать из списка» показывает 70 типов
  каталога с поиском, чекбоксами и счётчиками (до 200 товаров, проверка объёма/вместимости и
  габаритов); вкладка «Случайные товары» генерирует 1–30 типов с разбросом размеров 0–100% (кратно
  50 мм) и авто-количеством товаров под заполнение ~36–64% объёма палет (≤72% и ≤200 товаров).
  `startSandbox` запускает обычную сцену и ручную укладку без таймера/очков/рекордов
  (`body.sandbox-mode`, прогресс не пишется, карточка финиша показывает «Песочница», статус,
  «Размещено» и число использованных палет); автораскладка, план и лоадер доступны. `finishGame` для
  песочницы не вызывает `score`/`progress`. В песочнице правая панель меняет заголовок на «Товары» и
  показывает все оставшиеся типы кнопками `.upcoming-select` с `xN`, `aria-pressed` и выделением
  выбранного: клик `selectSandboxType` делает тип текущим (`sandboxSelectedTypeId`), сбрасывает
  ориентацию и обновляет призрак; при исчерпании копий выбор автоматически переходит к первому
  оставшемуся типу, список сохраняет прокрутку и фокус, а пустой список показывает «Все товары
  размещены» (в уровнях панель «Следующие» по-прежнему содержит 5 позиций без выбора). Кнопка
  «Удалить» (`#delete-box-btn`) включает режим удаления: `PackingScene.setDeleteHover` подсвечивает
  коробку под курсором, `PickedPoint.itemId` из `pickOrPlane` позволяет кликом вернуть товар в список;
  потерявшие опору верхние коробки возвращаются каскадно (`collapsedAfterRemoval` проходит раскладку
  снизу вверх и проверяет опору через `isCandidateValid`), режим выключается по `Esc`, повторному
  нажатию, опустошению раскладки или выходу из песочницы и скрыт в уровнях. `SandboxStartInfo.regenerate`
  для случайного набора создаёт новый набор с теми же палетами/типами/разбросом без выхода в меню
  (кнопки «Новый набор» `#regenerate-sandbox-btn` и `#new-sandbox-btn`); ручной набор показывает только
  «Заново». Подписи «Меню»/«В меню» и подтверждения «Выйти в меню?» / «Текущая сборка песочницы…»
  адаптированы, статическая кнопка `#sandbox-btn` в `index.html` активна.
- **Примагничивание и проверка.** `src/placement.ts` реализует механику примагничивания: сетка 10 мм,
  магнитный радиус 25 мм к граням палеты и соседних коробок (приоритет — совмещение по обеим осям),
  при недопустимой позиции автопоиск идёт по граням/кольцам сетки (до 10 шагов), затем по другим
  уровням палеты (пол и верхушки коробок), при уводе курсора за палету призрак прижимается к краю
  (луч пересекает плоскость пола активной палеты). Допустимость хода при наведении проверяет
  клиентская `isCandidateValid` (границы, высота, пересечения, опора, `food`/`water`/`fragile`) по
  кэшированным `PlacedBoxInfo`; проход по коробкам объединён, якоря граней ограничены ближайшими 16
  (далее кольцевой поиск), автоподбор уровня — 16 ближайшими уровнями. Итоговая оценка/валидация
  раскладки по-прежнему выполняется C# WASM `EvaluateLayout` при финише; призрак плавно
  подтягивается, зелёный — сетка, жёлтый — примагничен, красный — нельзя; недопустимый клик
  игнорируется. `PackingScene.renderPlacements` обновляет коробки инкрементально (кэш `BoxGeometry`/
  `EdgesGeometry` по размеру, переиспользование мешей по `itemId`, обновление только подсветки/цветов),
  поэтому укладка и анимация плана не пересоздают сцену на каждый ход. После финиша
  `SolveDefault(requestJson)` считает автораскладку по умолчанию
  (SurfaceAwareOptimizer + EMS, ADR-067); `src/diff.ts` сопоставляет ручную и автоматическую раскладки: совместимы коробки на
  одной палете с одинаковым типом (если известен) и точными габаритами, сдвиг по каждой оси ≤ 20 мм;
  кандидаты сортируются по квадрату расстояния и id, применяется максимальное двудольное
  паросочетание (алгоритм Куна), поэтому одинаковые коробки сопоставляются по месту, а не по `itemId`;
  возвращаются раздельные наборы несовпавших id для ручной и автоматической стороны.
  `scene.renderPlacements(..., highlight?)` принимает `RenderHighlightStyle` (`ids`, цвет/эмиссия/
  рёбра): несовпавшие коробки текущей стороны рисуются розовым (`#f472d0`, эмиссия 0.55, светлые
  рёбра), а без стиля — обычными цветами типов. Карточка финиша показывает только счёт, статус,
  «Размещено», «Время» и кнопки («Показать авторасчёт», «План комплектации», «Начать заново») — без
  строк про ворота/нарушения, авторасчёт и переключателя отличий. В нижней панели сравнения есть
  переключатель «Отличия» (по умолчанию включён); он перерисовывает текущий вид, режим сравнения
  удерживает нижнюю панель и для ручной раскладки, «Результат» возвращает карточку и ручной вид;
  сводка отличий не выводится.
- **Лоадер автораскладки.** Во время синхронного расчёта `SolveDefault` в WASM поверх карточки
  финиша показывается оверлей `#algo-loading` («Считаем автораскладку…», CSS-спиннер на
  compositor-слое); после расчёта или сброса/выхода лоадер скрывается, устаревшие отложенные
  расчёты отменяются по токену. Исключение `body.reduce-motion .spinner` (ADR-081) сохраняет
  вращение спиннеров `#loading`/`#algo-loading` даже при включённом «Меньше движения».
- **План комплектации и авто-анимация (`PickingPlan`, ADR-057/ADR-058).** `SolveDefault` возвращает
  `pickingPlan` (`chunks[].number`/`steps[]` с `placement`, `notes`); в `src/types.ts` оставлены
  используемые поля (`HostPickingPlan`/`HostPickingChunk`/`HostPickingStep`/`HostNote`). После
  готовности авторасчёта кнопки «План комплектации» в карточке финиша и нижней панели
  (`#open-plan-btn`, `#bar-plan-btn`) открывают режим `viewing-plan`: `main.ts` разворачивает чанки в
  плоский список шагов (`planSteps` + `planStepChunkIndex`), автоматически запускает показ с шага 1
  (интервал `1000 / planSpeed` мс, скорости `1×/2×/4×`) и рисует в сцене только коробки `steps[0..i]`
  с тёплой бело-жёлтой подсветкой текущей (`#fff1a8`, эмиссия `#ffb020`, белые рёбра). Панель
  `#plan-panel` показывает `Шаг i / N`, `Чанк k · p / q`, сведения шага
  (`Тип · pallet (x; y; z) мм · Ш×Г×В мм`, без `Поз.`, `itemId` и ориентации) и заметки, прогресс-бар
  (`role="progressbar"`, `aria-valuenow`) и кнопки «Назад»/«Вперёд»/«Пауза»/«Авто»/«Повторить»/
  «1×»/«Результат»; выбора чанка и строки-подсказки нет. Ручные шаги останавливают таймер; на
  последнем шаге анимация останавливается и кнопка предлагает «Повторить» (перезапуск с шага 1);
  клавиши в режиме плана — `←`/`→`, `Пробел`, `Esc` (без строки-подсказки). В режиме плана скрыты
  HUD, тулбар, легенда, нижняя панель и карточка финиша; ввод сцены заблокирован (`finished`),
  `cleanupPlanMode` сбрасывает таймер, подписи, прогресс и списки; «Результат»/`Esc`/рестарт
  возвращают карточку финиша с ручной раскладкой. `src/scene.ts` строит сцену Three.js: палеты с
  рамками предельной высоты и подписями, коробки цветов типов, призрак с плавной анимацией, raycast
  по полу/коробкам и плоскости пола, орбитальная камера (`OrbitControls`: ЛКМ-перетаскивание —
  вращение, колесо — масштаб, ПКМ отключена, WASD — `panCamera` в `panBounds`; touch: один палец вне
  коробки/призрака — вращение, палец на коробке или призраке (`hitsGhost`) — drag предмета, два
  пальца — `TOUCH.DOLLY_PAN` (щипок-масштаб и панорама), `setTouchOneFingerRotate` переключает
  `touches.ONE`; в `animate` высота камеры ограничена 5,35 м под крышей; ADR-083/ADR-084).
  `PackingScene` создаёт canvas и WebGL2-контекст явно (`getContext('webgl2', { alpha: false,
  antialias: true })`, при `null` — повтор без атрибутов) и передаёт `canvas`/`context` в
  `THREE.WebGLRenderer`; при недоступности WebGL2 показывается понятная ошибка «WebGL2
  недоступен. Обновите драйверы видеокарты или включите аппаратное ускорение.» вместо
  маскирующего баг Three.js r181 `v is not a function` (ADR-086).
- **Визуал WebDemo (`src/textures.ts`, `src/warehouse.ts`, ADR-072).** Все текстуры процедурные
  (`CanvasTexture`, без внешних ассетов): коробка 128×128 с цветом типа, гофрой, волокнами, скотчем,
  баркод-этикеткой и стрелками; деревянная паллета; бетонный пол; панельные стены; ворота дока;
  вывеска; разметка зоны; лента конвейера; пыль; защитные полосы. Текстура коробки создаётся лениво
  по `typeId`, кэшируется и освобождается в `clearLayout`; геометрии/рёбра по-прежнему шарятся по
  размеру. `warehouse.ts` добавляет low-poly ангар: пол 30×30 м с разметкой, четыре стены, двускатную
  крышу (профнастил `createRoofTexture`, фермы, прогоны, конёк, фронтоны, подвесные светильники;
  ADR-084), два дока со статусными огнями и вывеской, защитные стойки, два боковых стеллажа 3 секции × 3 яруса
  (`InstancedMesh` для стоек, балок, настилов и коробок), конвейер с движущейся лентой и коробками,
  низкополигональный погрузчик с проездом/разворотом/маячком/фейковой тенью и 90 частиц пыли
  (`Points`). Освещение: `HemisphereLight`, ключевой `DirectionalLight` с `PCFSoftShadowMap`
  (карта 1024², `shadowMap.autoUpdate=false`, `needsUpdate` только при смене запроса/раскладки),
  заполняющий и два тёплых `PointLight`, `ACESFilmicToneMapping` (экспозиция 1.14), туман
  `Fog(0x0c121b, 10, 29)`. В футере меню — `#motion-toggle` («Меньше движения», `aria-pressed`,
  `localStorage`-ключ `compacty-web-motion-v1`, начально из `prefers-reduced-motion`): через
  `PackingScene.setReducedMotion` останавливает `motionTime` склада (конвейер, погрузчик, пыль и
  пульсация огней/маячка), скрывает пыль и отключает пульсацию призрака; красная подсветка удаления
  ограничена классом `.toggle-danger`. Класс `body.reduce-motion` дополнительно отключает CSS-анимации
  и переходы, кроме функциональных спиннеров загрузки `.spinner` (ADR-081).
- **Полировка и доступность (`src/onboarding.ts`, `src/audio.ts`, ADR-073).** `onboarding.ts` управляет
  `#onboarding-overlay` из 4 шагов (установка, поворот, камера, отмена/удаление): счётчик, иконка,
  точки прогресса, «Пропустить»/«Назад»/«Далее», `Escape` и `←`/`→`, чекбокс «Больше не показывать»
  (по умолчанию отмечен, ключ `compacty-web-onboarding-v1`; при снятом чекбоксе ключ удаляется).
  Онбординг вызывается из `startLevel`/`startSandbox` при первом старте, блокирует ввод сцены и
  горячие клавиши, а после закрытия возвращает фокус на инициатор или canvas. `audio.ts` — WebAudio
  без файлов: ленивый `AudioContext` после первого `pointerdown`/`keydown`, мастер-гейн, синтез
  `click/toggle/select/place/error/undo/delete/finish` осцилляторами и шумовым буфером; кнопка
  «Звук» в футере меню (`#sound-toggle`, `aria-pressed`, иконка, `compacty-web-sound-v1`).
  Независимая фоновая музыка (`setMusicEnabled`, `musicGain` + lowpass 760 Гц, 4-тактовый цикл
  Am9/Fmaj7/Cmaj7/G6/9, пэд и колокольчики, lookahead 1,5 с) и кнопка «Музыка» (`#music-toggle`,
  `compacty-web-music-v1`; ADR-084). В `main.ts`
  общий focus trap (`trapTabKey`/`currentModalContainer`) для меню, песочницы, подтверждения, финиша
  и онбординга, начальный фокус и восстановление фокуса, прогресс-бар с `role="progressbar"`/
  `aria-valuemin/max/now/valuetext`, `aria-label` панели «Остальные товары» для песочницы,
  `role="dialog"` у финиша, `role="status"` у загрузки, `tabindex="-1"`/`aria-label` у canvas;
  в `sandboxSetup.ts` вкладки получили roving tabindex и управление `←`/`→`/`Home`/`End`. Мобильный
  layout (`max-width: 700px`): компактный HUD, горизонтальная лента «Следующие»/«Товары» над
  тулбаром с высотой из CSS-переменной `--toolbar-height` (`ResizeObserver`), safe-area, кнопка
  «Повернуть» (`#rotate-btn`) на coarse pointer/узких экранах, сенсорная легенда `.hint-touch`
  (короткий тап по коробке — поставить, перетаскивание коробки — двигать предмет, зажатие вне
  коробки — поворот камеры, два пальца — масштаб; ADR-083); `viewport-fit=cover` с разрешённым
  масштабом. Touch-события обрабатываются отдельно от мыши: capture-listener на `pointerdown` до
  `OrbitControls` определяет старт на коробке/призраке, drag обновляет призрак через `scheduleHover`,
  `pointercancel`/смена уровня/меню/финиш/сброс вызывают `resetTouchGestures`; `showDefaultGhost`
  показывает призрак на первой паллете сразу при старте (и после онбординга/смены типа/поворота). В футере меню — две независимые ссылки скачивания (ADR-085):
  `#download-windows-link` («⬇ Скачать для Windows», `title` «…для Windows x64») и
  `#download-linux-link` («⬇ Скачать для Linux», `title` «…для Linux x64 (AppImage)»),
  `target="_blank"`, `rel="noopener noreferrer"`, скрытые по умолчанию и без `href`.
  `setupDownloadLinks()`/`applyDownloadLink()` читают `VITE_DESKTOP_WINDOWS_DOWNLOAD_URL` (с
  запасным legacy `VITE_DESKTOP_DOWNLOAD_URL`, ADR-074) и `VITE_DESKTOP_LINUX_DOWNLOAD_URL`
  (`ImportMetaEnv` в `vite-env.d.ts`, шаблон `.env.example`), валидируют `http(s)`-URL и показывают
  ссылки только в веб-версии; без переменной/при ошибке и в Electron (`app:`/`file:`) они остаются
  скрытыми.
- **Ориентация коробок и призрака (ADR-076).** `PackingScene` хранит `typeSizes` из
  `request.itemTypes`; `BoxGeometry` строится по исходным габаритам (X=W, Y=H, Z=D), а меш и рёбра
  поворачиваются кватернионом `orientationQuaternion(orientation)` (буквы ориентации отображаются
  на мировые оси X/Z/Y, знак локальной Z исправляется при отрицательном определителе). Благодаря
  этому текстура со скотчем, этикетками и стрелками поворачивается вместе с товаром; в ключ
  визуала входит `orientation`, а центр по-прежнему считается по `placement.size`. У призрака
  `GhostPlacement` содержит `baseSize`/`orientation`; `ghostArrowRoot` несёт 9 стрелок
  (`BufferGeometry`): по две стрелки «вверх» на четырёх боковых гранях (к локальному +Y) и одну на
  верхней грани (к локальной −Z), как в текстуре; цвет стрелок совпадает с цветом рёбер
  (валидность/примагничивание), группа следует за плавным движением призрака и перестраивается при
  смене типа/ориентации.
- **Плашка ограничений товара (ADR-077).** В `.item-card` размещён `#item-constraints`
  (`aria-live="polite"`); `updateHud` через `updateItemConstraints` берёт `tagsForItem`
  (`type.tags` + `item.extraTags`) и показывает цветные строки для `food` (только наверх),
  `water` (не ставить на другой water) и `fragile` (только вертикально, нельзя на бок или торец);
  при нескольких тегах —
  несколько строк, контейнер получает `aria-label`, при отсутствии тегов скрывается. DOM
  пересобирается только при изменении набора тегов. В `sample_request.json` с итерации 79
  проставлены теги `water` (3 типа воды), `fragile` (3 типа) и `food` (6 мягких/готовых продуктов,
  ADR-078), поэтому на стандартных уровнях и в песочнице плашка отображается для размеченных типов.
- **Подсказка причины запрета (ADR-079).** `src/placement.ts` экспортирует `checkPlacement(...)`
  (`{ valid, issue }`), а `isCandidateValid` делегирует ей; `PlacementIssue` кодирует `on-food`,
  `water-on-water`, `fragile-orientation`, `insufficient-support`, `overlap`, `bounds`, `height`,
  `below-floor`. В HUD добавлен `#placement-reason` (`role="status"`, `aria-live="polite"`);
  `updateHover` сохраняет `issue` в `HoverCandidate`, `updateSceneGhost` показывает русский текст
  причины только при красном призраке (`!ghost.valid`) и скрывает при валидной позиции, уходе
  курсора, смене товара, повороте, размещении, меню/финише/удалении. Клик в красную позицию
  блокируется; на touch `updateHover` вызывается на `pointerup`.
- **Прицельная позиция при запрете (ADR-080).** `findMagnetPlacement` проверяет прицельную позицию
  под курсором (`gridX/gridY/surfaceZ`) через `checkPlacement` до магнита/автопоиска уровня; при
  `on-food`/`water-on-water`/`fragile-orientation` возвращает её без смещения — призрак остаётся
  красным на прицеле с подсказкой причины (ADR-079). Магнит/автопоиск валидной позиции сохранён для
  промахов, опоры, занятого места и границ; текст `fragile` сокращён до «только вертикально, нельзя
  на бок или торец».
- **CI и публикация (`.github/workflows/`, ADR-075/ADR-085).** `ci.yml` (push `master`/`main`, PR,
  `workflow_dispatch`) запускает `core` (ubuntu: setup-dotnet 11.0.x + кэш, `dotnet restore`,
  `dotnet test` Debug/Release), `web` (ubuntu: wasm-tools, setup-node 24 + кэш npm, `npm ci`,
  `verify:auto-layout`, `npm run build` с `VITE_DESKTOP_WINDOWS_DOWNLOAD_URL`,
  `VITE_DESKTOP_DOWNLOAD_URL` и `VITE_DESKTOP_LINUX_DOWNLOAD_URL` из repository variables,
  artifact `web-demo-dist`), `desktop` (windows-latest: скачивает `dist`, `npm ci`,
  `desktop:smoke`) и `desktop-linux` (ubuntu-latest, `needs: web`: скачивает `dist`, `npm ci`,
  `desktop:pack:linux`, smoke AppImage под `xvfb-run -a` с `--appimage-extract-and-run --smoke-test`
  и принудительным SwiftShader в `desktop/main.cjs`, artifact `compacty-linux`; ADR-086). `pages.yml` собирает Web/PWA, создаёт `dist/.nojekyll` (Jekyll не
  должен трогать `wasm/_framework`), загружает artifact через `configure-pages@v5` +
  `upload-pages-artifact@v3` и деплоит `deploy-pages@v4` в environment `github-pages` при
  `permissions: pages: write, id-token: write`. `release.yml` по тегу `v*` или вручную: job
  `release` (windows-latest) собирает Windows-установщик с
  `COMPACTY_UPDATE_URL=https://github.com/<owner>/<repo>/releases/latest/download/`,
  опциональными secrets `CSC_LINK`/`CSC_KEY_PASSWORD` и variables `COMPACTY_PUBLISHER_NAME`/
  `COMPACTY_REQUIRE_SIGNING`, выгружает artifact `compacty-windows` и публикует
  `Compacty-Setup-*.exe`, `.blockmap`, `latest.yml` в GitHub Release через `gh` с `GITHUB_TOKEN`;
  job `linux` (`ubuntu-latest`, `needs: release`) собирает Web/PWA и AppImage
  (`desktop:pack:linux` с тем же `COMPACTY_UPDATE_URL`), прогоняет smoke AppImage и добавляет в
  релиз `Compacty-*-x86_64.AppImage` и `latest-linux.yml` (artifact `compacty-linux`).
  Для публичных кнопок скачивания используются repository variables `VITE_DESKTOP_LINUX_DOWNLOAD_URL`
  и `VITE_DESKTOP_WINDOWS_DOWNLOAD_URL` (или прежняя `VITE_DESKTOP_DOWNLOAD_URL` для Windows) с URL
  последнего релиза; реальный запуск Actions требует GitHub remote и настройки Pages/Variables.
- **Ограничения.** По сети с Brotli передаётся ~1,31 МБ (плюс `index.html` и `sw.js`); Electron-пакет
  занимает ~364 МБ в папке (~117 МБ NSIS-установщик, ~153 МБ zip) из-за Chromium; Windows x64
  собирается локально (`desktop:pack`), Linux x64 AppImage — в CI на `ubuntu-latest`
  (`desktop:pack:linux`), локально на Windows AppImage не собирается. Доверенный сертификат подписи кода и хостинг update-фида в репозиторий не входят
  (текущий установщик подписан временным самоподписанным сертификатом). Ядро не менялось;
  JSON-контракт хоста (source-gen DTO) покрыт тестами `Host/`.

- **Единственный клиент.** `samples/WebDemo` (web/PWA + Electron) — основной клиент Compacty; прежний
  отдельный движковый демо-клиент и его данные удалены в итерации 56 (ADR-055), поэтому в репозитории
  остались ядро, sidecar-хост, тесты, бенчмарки и `samples/WebDemo`.

## 16. Структура проекта (фактическая)

```text
.github/workflows/                       # ci.yml, pages.yml, release.yml (GitHub Actions)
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
                  SurfaceAwareOptimizer (по умолчанию), SurfaceColumnPlanner, SurfaceLocalSearch,
                  SurfaceChunkRepair, SurfaceQuality, AutoOrientationPolicy,
                  PalletSearchState, SearchBranch, PlacementEvaluator, CandidateRejectionCounter,
                  SearchHeuristics, UnplacedItemFactory
  Analysis/      LayoutAnalyzer, LayoutMeasurements, PalletMetrics, AggregateMetrics,
                 PerimeterMeasurement, TopSurfaceMeasurement
  Scoring/       EvaluationPolicy, SolutionEvaluation, SolutionComparer, GateViolation, GateNames
  Validation/    LayoutValidator, ValidationResult, Violation, ViolationCodes
  Picking/       PickingPlanner, PickingPlan, PickingChunk, PickingStep, ChunkSplitter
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
samples/WebDemo/                          # web-first PWA + Electron: TypeScript + Vite + Three.js + C# WASM
  wasm/Compacty.Wasm.csproj, wasm/CompactyWasm.cs  # JSExport-мост; full trim + source-gen JSON
  src/main.ts, levels.ts, progress.ts, placement.ts, diff.ts, pwa.ts, scene.ts, textures.ts, warehouse.ts,
  wasm.ts, types.ts, sandbox.ts, sandboxSetup.ts, audio.ts, onboarding.ts, styles.css
                                           # уровни, прогресс, магнит, отличия, план, песочница, текстуры/склад,
                                           # звук, онбординг, Three.js
  desktop/main.cjs, desktop/icon.ico, desktop/icon.png  # Electron: app://bundle, окно, безопасность, авто-обновление, smoke, иконки
  scripts/build-wasm.mjs, pwa-postbuild.mjs, serve-dist.mjs, smoke-desktop.mjs, smoke-update.mjs,
  scripts/package-desktop.mjs, package-desktop-linux.mjs, verify-auto-layout.mjs
                                           # упаковка NSIS/AppImage и приёмка качества 9 уровней
  electron-builder.config.cjs              # NSIS, AppImage (Linux), ASAR, files, подпись (signtool), generic publish
  public/data/sample_request.json          # единственная база продуктов
  public/manifest.webmanifest, public/icons/icon-192.png, icon-512.png  # PWA-манифест и иконки
  index.html, package.json, tsconfig.json, vite.config.ts, README.md, .env.example
  (release/ — артефакт упаковки, в .gitignore)
tests/Compacty.Palletization.Tests/      # xUnit: Domain, Geometry, Analysis, Scoring, Validation,
                                         # Picking, Optimization/* (включая SurfaceAware/SurfaceQuality/AutoOrientationPolicy),
                                         # Integration/{ScenarioTests, EngineContractTests, AutoLayoutQualityTests,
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
- Anytime-режим и автоматический выбор стратегии; стратегия по умолчанию зафиксирована — `SurfaceAwareOptimizer` (ADR-067), Beam Search, Greedy и Layer-Based передаются явно.
- Плагины/рефлексию/DI-контейнеры.
- Персистентность, БД, сетевой API.
- Оптимизацию под конкретный движок или рендер.
