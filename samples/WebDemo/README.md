# Compacty Web Demo

Web-first прототип ручной палетизации: **TypeScript + Vite + Three.js + C# WASM**.
Алгоритмическое ядро `Compacty.Palletization` не переписывалось — оно собирается в
WebAssembly и вызывается из браузера через JSON-контракт sidecar-хоста. Приложение является
статической SPA без серверной части; в дальнейшем ту же сборку можно упаковать в Tauri/Electron
для десктопа.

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
- Ручная укладка:
  - наведение мыши на пол/верх коробки → призрак с шагом 10 мм, выравнивание по границам палеты;
  - **ЛКМ / тап** — поставить коробку, если ход допустим;
  - призрак зелёный/красный; допустимость каждого хода проверяет **C# WASM**
    (`EvaluateLayout`: границы, высота, пересечения, опора, правила `food`/`water`/`fragile`);
  - **Q / E** или кнопки `⟲`/`⟳` — перебор разрешённых ориентаций;
  - **Отменить** — снять последнюю поставленную коробку;
  - **Завершить** — завершить сборку досрочно и получить оценку;
  - **Заново** — сбросить набор.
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
│   ├── Compacty.Wasm.csproj   # Microsoft.NET.Sdk.WebAssembly, PublishTrimmed=false
│   └── CompactyWasm.cs        # [JSExport]: Ping, SolveDefault, Solve, EvaluateLayout
├── src/
│   ├── main.ts                # состояние игры, проверка ходов/финиш/рекорды/UI
│   ├── wasm.ts                # загрузка dotnet.js и получение JSExport-методов
│   ├── scene.ts               # Three.js: палеты, коробки, призрак, raycast, камера
│   ├── types.ts               # DTO хоста, ориентации, наборы, утилиты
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
  JSON-контракта из `src/Compacty.Palletization.Host` (`HostContract*.cs`, `HostMapping.cs`,
  `HostParsing.cs` и т.д., кроме `Program.cs`) как связанные `Compile`-файлы. Так сохраняется один
  источник истины для JSON-контракта без ссылки на Exe-проект хоста.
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

- `PublishTrimmed=false`, потому что `HostContract` использует reflection-based `System.Text.Json`
  (анонимные типы/DTO). Из-за этого `_framework` занимает ~24,3 МБ (187 файлов) без сжатия; следующий
  шаг — source-generated JSON или лёгкий собственный WASM-мост, чтобы включить trimming и уменьшить
  загрузку до нескольких МБ.
- PWA/service worker пока не подключены (только статическая SPA); для офлайн-режима нужно добавить
  precache ассетов и `_framework`.
- Десктоп-обёртка (Tauri/Electron) пока не добавлена; код не использует серверные API и готов к
  упаковке в Tauri (WebView2) или Electron.
- Это отдельный web-прототип: в нём нет полного набора функций Godot-демо (сравнение/подсветка
  отличий, `PickingPlan` и т.п.); `docs/ALGORITHMS.md` не изменялся.

## Проверка

```powershell
npm run build
```

Ожидаемо: `dotnet publish` собирает `Compacty.Wasm` (187 файлов `_framework`, ~24,3 МБ), `tsc --noEmit`
проходит, `vite build` пишет `dist/` с `dist/wasm/_framework/dotnet.js`,
`dist/data/sample_request.json` и `dist/assets/index-*.js`. Проверено в браузере (dev и preview):
загрузка наборов, валидный/невалидный ход, повороты, отмена, финиш, сравнение с авторасчётом,
переключение раскладок, рестарт и переключение наборов.
