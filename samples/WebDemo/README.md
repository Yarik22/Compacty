# Compacty Web Demo

Web-first прототип ручной палетизации: **TypeScript + Vite + Three.js + C# WASM**.
Алгоритмическое ядро `Compacty.Palletization` не переписывалось — оно собирается в
WebAssembly и вызывается из браузера через JSON-контракт sidecar-хоста. Приложение является
статической SPA без серверной части; в дальнейшем ту же сборку можно упаковать в Tauri/Electron
для десктопа. WASM-бандл собран с полным trimming и source-generated JSON и занимает ~3,9 МБ
(15 файлов `_framework`) вместо ~24 МБ без trimming.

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

Production-сборка:

```powershell
npm run build
npm run preview
```

`npm run build` пересобирает WASM, проверяет TypeScript (`tsc --noEmit`) и кладёт статику в `dist/`.
Vite использует `base: './'`, поэтому `dist/` можно размещать как с корня домена, так и в подкаталоге
(и позже открывать из Tauri/Electron).

## Что умеет прототип

- Наборы: базовый `sample_request.json` и 4 сезонных набора (`seasonal_*.json`) — те же данные,
  что в `samples/GodotDemo/data/`.
- 3D-сцена на Three.js: палеты с рамкой предельной высоты, коробки цветов типов, призрак текущей
  коробки, орбитальная камера (перетаскивание мышью/пальцем, колесо — масштаб).
- Понятный интерфейс:
  - карточка текущего товара с цветом типа, артикулом, габаритами и справочным весом;
  - блок ориентации: человекочитаемое название («Стоя», «На боку», «На торце» и т.п.), номер
    состояния `N / 6` и ряд чипов всего цикла ориентаций с подсветкой текущей;
  - прогресс-бар размещения, время, рекорд набора;
  - нижняя подсказка-статус: зелёная «Можно ставить · примагничено к граням / к грани / сетка
    10 мм», жёлто-синяя «прижат к краю палеты», «автопоиск: ближайшее свободное место / другой
    уровень» или красная «Нельзя: недостаточно опоры / пересечение…»;
  - **одна кнопка «Повернуть»** в нижней панели: перебирает все разрешённые ориентации по кругу
    (`WDH → DWH → WHD → HWD → DHW → HDW`). Клавиатура: **`R`** — вперёд, **`Shift+R`** — назад;
    после последнего состояния цикл возвращается к первому. Призрак плавно меняет размер.
- Механика примагничивания (порт логики Godot-демо в `src/placement.ts`):
  - сетка 10 мм по полу и верхушкам коробок;
  - магнитный радиус 25 мм к граням/краям палеты и соседних коробок (кандидаты — выравнивание
    левой/правой и передней/задней грани); при возможности выбирается позиция с примагничиванием
    сразу по обеим осям (например, угол коробки к углу палеты или стопка ровно по граням);
  - если позиция под курсором недопустима (пересечение, малая опора и т.п.), локальный автопоиск
    ищет ближайшую допустимую точку: сначала по граням палеты/коробок, затем кольцами сетки 10 мм
    (до 10 шагов), а при отсутствии места на текущем уровне — другие уровни палеты (пол и верхушки
    коробок), выбирая ближайшую по XY;
  - при уводе курсора за палету призрак прижимается к её краю (луч пересекает плоскость пола
    активной палеты);
  - призрак плавно подтягивается к цели (`lerp`), зелёный — обычная допустимая позиция, жёлтый —
    примагничен к граням, красный — допустимого места нет; итоговую допустимость хода проверяет
    **C# WASM** (`EvaluateLayout`: границы, высота, пересечения, опора, правила `food`/`water`/`fragile`).
- Ручная укладка: **ЛКМ / тап** — поставить коробку, если ход допустим; **Отменить** — снять
  последнюю поставленную коробку; **Завершить** — завершить сборку досрочно; **Заново** — сбросить
  набор.
- Подсчёт очков как в Godot-демо: `100 × размещено + 25 × размещено` при пройденных воротах
  `+ 500` за `Solved` `− 1` за каждые полные 100 мс свыше 2 с; рекорд набора хранится в
  `localStorage` (`compacty-web-records-v1`).
- После финиша C# WASM запускает авторасчёт `Beam-4 + EMS` (`Solve`) и показывает сравнение в
  карточке результата. Кнопка **«Показать авторасчёт»** скрывает карточку, показывает раскладку
  алгоритма и компактную нижнюю панель с переключателем **«Показать авторасчёт» / «Показать мою
  раскладку»**, кнопками **«Результат»** (вернуть карточку) и **«Начать заново»**.
- Управление адаптировано под мышь и touch: тап ставит коробку, перетаскивание вращает камеру,
  двухпальцевый жест/колесо меняет масштаб; интерфейс перестраивается на узких экранах.

## Архитектура

```text
samples/WebDemo/
├── wasm/
│   ├── Compacty.Wasm.csproj   # Microsoft.NET.Sdk.WebAssembly: full trim, source-gen JSON
│   └── CompactyWasm.cs        # [JSExport]: Ping, SolveDefault, Solve, EvaluateLayout
├── src/
│   ├── main.ts                # состояние игры, проверка ходов/финиш/рекорды/UI
│   ├── placement.ts           # локальная геометрия, магнит 25 мм, автопоиск позиции/уровня
│   ├── wasm.ts                # загрузка dotnet.js и получение JSExport-методов
│   ├── scene.ts               # Three.js: палеты, коробки, призрак, raycast, камера
│   ├── types.ts               # DTO хоста, ориентации, наборы, цвета, утилиты
│   ├── styles.css
│   └── vite-env.d.ts
├── scripts/build-wasm.mjs     # чистая публикация WASM + копирование _framework в public/wasm
├── public/data/               # sample_request.json и seasonal_*.json
├── index.html
├── package.json / package-lock.json
├── tsconfig.json / vite.config.ts
└── .gitignore
```

### Как работает C# WASM

- `wasm/Compacty.Wasm.csproj` ссылается на `src/Compacty.Palletization` и подключает исходники
  JSON-контракта из `src/Compacty.Palletization.Host` (`HostContract.cs`, `HostDtos.cs`,
  `HostResponseDtos.cs`, `HostJsonContext.cs`, `HostMapping.cs`, `HostManualLayout.cs`,
  `HostParsing.cs`, `HostRequestParsing.cs`, `HostOptimizer.cs`, `HostProtocolException.cs`,
  кроме `Program.cs`/`HostCli.cs`/`HostSerialization.cs`) как связанные `Compile`-файлы. Так
  сохраняется один источник истины для JSON-контракта без ссылки на Exe-проект хоста.
- JSON-контракт хоста переведён на **source-generated `System.Text.Json`**:
  `HostJsonContext` (`JsonSerializerContext`) покрывает `SolveRequestDto`, `ManualLayoutDto` и
  типизированные DTO ответа (`HostResponseDtos.cs`), а `HostJson` пишет компактный/`--pretty` JSON
  через `Utf8JsonWriter` с `UnsafeRelaxedJsonEscaping`. Reflection-based сериализация в WASM
  отключена (`JsonSerializerIsReflectionEnabledByDefault=false`); тот же код использует и
  sidecar-хост, поведение контракта сохранено.
- `wasm/Compacty.Wasm.csproj` собирается с `PublishTrimmed=true`, `TrimMode=full`,
  `InvariantGlobalization=true`, `StackTraceSupport=false`, `WasmEnableSIMD=false` и
  отключёнными EventSource/Metrics/MetadataUpdater/Debugger — `_framework` содержит 15 файлов
  общим размером ~3,86 МБ.
- `[JSExport]`-методы `CompactyWasm`:
  - `Ping()` — проверка загрузки;
  - `SolveDefault(requestJson)` — авторасчёт стратегией по умолчанию (Beam-4 + EMS);
  - `Solve(requestJson, optimizerSpec, generatorSpec)` — явный выбор стратегии/генератора;
  - `EvaluateLayout(requestJson, layoutJson)` — проверка/оценка ручной раскладки.
- `npm run build:wasm` запускает `scripts/build-wasm.mjs`: очищает `.wasm-publish` и Release-выходы
  `wasm/bin`, `wasm/obj`, выполняет `dotnet publish -c Release -o .wasm-publish`, затем переносит
  `wwwroot/_framework/*` в `public/wasm/_framework/` (без `.br`/`.gz`, чтобы не раздувать прототип).
  Очистка обязательна: иначе хешированные ассеты от прежних сборок (например, после экспериментов с
  trimming) остаются в `_framework` и манифест `dotnet.js` может ссылаться на несовместимый
  `System.Private.CoreLib`.
- `src/wasm.ts` динамически импортирует `./wasm/_framework/dotnet.js`, вызывает `dotnet.create()`,
  получает `getAssemblyExports('Compacty.Wasm')` и возвращает `CompactyWasm`.

### Ограничения прототипа

- Основную часть оставшихся ~3,86 МБ занимают нативный runtime (~1,48 МБ) и `System.Private.CoreLib`
  (~1,28 МБ); дальнейшее уменьшение — сжатие `.br`/`.gz` на сервере (сейчас копируются только
  несжатые файлы) или лёгкий кастомный WASM-мост без `System.Text.Json`.
- PWA/service worker пока не подключены (только статическая SPA); для офлайн-режима нужно добавить
  precache ассетов и `_framework`.
- Десктоп-обёртка (Tauri/Electron) пока не добавлена; код не использует серверные API и готов к
  упаковке в Tauri (WebView2) или Electron.
- Это отдельный web-прототип: в нём нет подсветки отличий раскладок и `PickingPlan` из
  Godot-демо; `docs/ALGORITHMS.md` не изменялся.

## Проверка

```powershell
npm run build
```

Ожидаемо: `dotnet publish` собирает `Compacty.Wasm` (15 файлов `_framework`, ~3,86 МБ), `tsc --noEmit`
проходит, `vite build` пишет `dist/` с `dist/wasm/_framework/dotnet.js`,
`dist/data/sample_request.json` и `dist/assets/index-*.js`. Проверено в Node-смоуке (`Ping → pong`,
`SolveDefault` решает все 5 наборов, `EvaluateLayout` возвращает раскладку/нарушения,
`Solve(..., 'beam:4', 'ems')` и ошибки протокола работают) и в браузере (dev и preview): загрузка
наборов, примагничивание к граням/палете, автопоиск позиции и другого уровня, поворот одной кнопкой
`R`/`Shift+R` по кругу всех 6 состояний, валидные/невалидные ходы, отмена, финиш, сравнение с
авторасчётом, переключение раскладок, рестарт и смена набора.
