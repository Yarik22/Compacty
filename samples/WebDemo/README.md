# Compacty Web Demo

Web-first прототип ручной палетизации: **TypeScript + Vite + Three.js + C# WASM**.
Алгоритмическое ядро `Compacty.Palletization` не переписывалось — оно собирается в
WebAssembly и вызывается из браузера через JSON-контракт sidecar-хоста. Приложение — статическая
SPA/PWA без серверной части; та же сборка упаковывается в десктоп-приложение на Electron 45
(`electron-builder`: NSIS-установщик для Windows, AppImage для Linux, опциональная подпись кода и
`electron-updater` для авто-обновлений). WASM-бандл собран с полным trimming и source-generated JSON (~4,1 МБ, 15 файлов),
статика предсжата Brotli/gzip (суммарно ~1,31 МБ `.br` для сжимаемых файлов). Авторасчёт по
умолчанию — `SurfaceAwareOptimizer` (`SolveDefault`, ADR-067/ADR-068), собирающий чанки снизу вверх
с перестановкой только внутри чанка и стремлением заполнять площадь/периметр палеты.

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
статистику. `npm run verify:auto-layout` прогоняет через sidecar-хост все 9 уровней и проверяет
`Solved`, валидность, ориентации, порядок `PickingPlan`, отсутствие опоры на более поздний чанк и
пороги V1 (`MaxDropMm ≤ 150`, `worstTopDeviation(ε=50) ≤ 0.10`, `lateralGapRatio ≤ 3%`,
`fill ≥ 80%`) с явным списком документированных исключений (`bakery`, `drinks`, `beer-snacks`);
скрипт также печатает покрытие площади/периметра палет (`cov`/`perim`). `npm run preview` запускает
`scripts/serve-dist.mjs` — локальный статический сервер,
который отдаёт предсжатые `.br`/`.gz` по `Accept-Encoding` и корректные MIME/кэш-заголовки.
Vite использует `base: './'`, поэтому `dist/` можно размещать как с корня домена, так и в подкаталоге
(и позже открывать из Tauri/Electron). Service worker работает только в production-сборке
(`npm run build`/`npm run preview`) и требует HTTPS или `localhost`/`127.0.0.1`.

## Что умеет прототип

- **Одна база продуктов:** `public/data/sample_request.json` — 70 уникальных товаров (70 типов, по
  одному экземпляру в каталоге): 25 прежних (12 SKU Żabka + 13 складских) и 45 новых (25 обычных и
  20 малых `*-small`), сгруппированных по отделам; в каталожном запросе — 3 палеты
  `1200×800×1800` (игровые уровни используют 1–2 палеты). Подробности и таблицы размеров —
  `docs/PACK_SIZES.md`; дополнительные наборы из web-прототипа удалены.
- **Уровни, меню и прогресс (`src/levels.ts`, `src/progress.ts`):** при запуске открывается меню
  «Сборка паллет» из 9 уровней-отделов (1 палета: «Хлебный отдел» 10 товаров, «Молочный отдел» 16,
  «Отдел напитков» 24, «Пиво и снеки» 32; 2 палеты: «Бакалея» 44, «Кондитерский отдел» 60, «Бытовая
  химия» 80, «Вечерний заказ» 108, «Центральный склад» 150; сложность от «Легко» до «Эксперт»).
  Уровень задаёт последовательность `products: {typeId, count}`; если товар повторяется, его
  дубликаты идут подряд. Следующий уровень открывается после победы на предыдущем. Прогресс и
  лучшие рекорды хранятся в `localStorage` (`compacty-web-progress-v1`), карточки показывают
  сложность, статистику (с правильным склонением: «24 товара», «34 типа», «2 палеты»), статус
  «Играть/Пройден/Закрыт» и рекорд; в HUD есть бейдж `N. Название уровня` и кнопка «Уровни»;
  после победы — «Решено · открыт уровень «…»», кнопки «Следующий уровень» и «К уровням»; выход из
  незавершённой сборки — через подтверждение «Выйти к уровням?».
- **Песочница (`src/sandbox.ts`, `src/sandboxSetup.ts`, ADR-070/ADR-071):** кнопка «Песочница» в меню
  открывает настройку: 1 или 2 палеты из пресетов «Европаллета» 1200×800×1800, «Индустриальная»
  1200×1000×1800 и «Половина Европаллеты» 600×800×1500 (у каждой палеты свой размер). Вкладка «Случайные
  товары» задаёт число типов (1–30) и разброс размеров (0–100%; 0% — одинаковые, 100% — сильно
  разные), а количество товаров подбирается под выбранные палеты (≈36–64% объёма, ≤72% и ≤200
  товаров). Вкладка «Выбрать из списка» показывает 70 типов каталога с поиском, чекбоксами, `−/+` и
  числовым количеством (до 200 товаров), проверяет объём/вместимость и габариты. В песочнице нет
  таймера, очков и рекордов; ручная укладка, отмена, «Завершить», авторасчёт, план комплектации,
  подсветка отличий и лоадер расчёта работают как в уровнях. В песочнице справа панель «Товары»
  показывает все оставшиеся типы кнопками с `xN`: можно выбрать любой тип текущим (выбранный выделен,
  после исчерпания копий выбор автоматически переходит к первому оставшемуся). Кнопка «Удалить»
  включает режим удаления: коробка под курсором подсвечивается красным, клик снимает её с палеты и
  возвращает товар в список; если верхние коробки потеряли опору, они возвращаются автоматически
  (сообщение показывает число удалённых); `Esc` или повторное нажатие выключает режим. Для случайного
  набора кнопка «Новый набор» в тулбаре и на карточке финиша перегенерирует его с теми же палетами,
  числом типов и разбросом без выхода в меню; для ручного набора остаётся «Заново». Большие наборы
  укладываются быстрее: сцена обновляет коробки инкрементально (кэш геометрий), проверка хода при
  наведении выполняется клиентской геометрией без WASM-вызова, а финальная оценка — `EvaluateLayout`.
- **Визуал (`src/textures.ts`, `src/warehouse.ts`, ADR-072):** все текстуры процедурные
  (`CanvasTexture`, без внешних ассетов): коробки получают цвет типа, гофру, скотч, баркод-этикетку,
  стрелки «верх» и лёгкий износ; паллеты — деревянные доски; пол — бетонные плиты с разметкой зоны
  «ЗОНА ПАЛЛЕТ · A-01». Вокруг паллет — low-poly ангар: стены с панелями, два дока с воротами,
  рамами, защитными полосами, бамперами, док-плитами и статусными огнями, вывеска «COMPACTY · СКЛАД ·
  A-01», защитные стойки, два боковых стеллажа 3×3 (`InstancedMesh`), конвейер с движущейся лентой и
  коробками, низкополигональный погрузчик с проездом/разворотом/маячком и пыль; добавлена
  двускатная крыша ангара (профнастил, фермы, прогоны, конёк, фронтоны и подвесные светильники,
  ADR-084). Свет: ключевой
  направленный с мягкими тенями (`PCFSoftShadowMap`, карта 1024² обновляется только при смене
  запроса/раскладки), заполняющий и два тёплых источника, `ACESFilmicToneMapping` и туман. В футере
  меню кнопка **«Меньше движения»** (состояние в `compacty-web-motion-v1`, по умолчанию учитывает
  `prefers-reduced-motion`) замораживает конвейер/погрузчик/пыль/огни и отключает пульсацию призрака;
  спиннеры загрузки `#loading`/`#algo-loading` при этом продолжают вращаться (ADR-081).
- **Полировка (`src/onboarding.ts`, `src/audio.ts`, ADR-073):**
  - при первом старте уровня или песочницы показывается онбординг из 4 шагов (установка, поворот,
    камера, отмена/удаление) с «Пропустить»/«Назад»/«Далее», `Escape`, стрелками и чекбоксом
    «Больше не показывать» (по умолчанию отмечен; ключ `compacty-web-onboarding-v1`);
  - звуки синтезируются WebAudio без файлов (клик, выбор, установка, ошибка, отмена, удаление, финиш)
    и включаются/выключаются кнопкой «Звук» в футере меню (`compacty-web-sound-v1`, по умолчанию
    включены); кнопка «Музыка» (`#music-toggle`, `aria-pressed`, 🎵/🔇, `compacty-web-music-v1`, по
    умолчанию включена) независимо включает/выключает спокойную процедурную фоновую музыку
    (4-тактовый цикл Am9/Fmaj7/Cmaj7/G6/9, пэд через lowpass и колокольчики; ADR-084);
  - на узких экранах HUD сжимается, панель «Следующие»/«Товары» становится горизонтальной лентой над
    тулбаром (`--toolbar-height` через `ResizeObserver`), учитываются `safe-area`, появляется кнопка
    «Повернуть» (`#rotate-btn`), а на сенсорных устройствах показывается сенсорная легенда; призрак
    текущего товара виден на паллете сразу без касания (ADR-083): короткий тап по коробке/призраку
    ставит предмет; перетаскивание, начатое на коробке или призраке, двигает предмет (после
    отпускания призрак остаётся, размещения нет); зажатие одного пальца вне коробки/призрака
    вращает камеру; два пальца — стандартный щипок-масштаб и панорама;
  - модальные окна удерживают фокус (`Tab`/`Shift+Tab`) и возвращают его после закрытия; вкладки
    песочницы управляются стрелками/`Home`/`End` (roving tabindex); прогресс-бар и панели получили
    ARIA-атрибуты; «Меньше движения» отключает CSS-анимации/переходы, кроме функциональных
    спиннеров загрузки (ADR-081).
- **Скачать приложение (ADR-074, ADR-085):** в футере меню две независимые ссылки
  (`target="_blank"`, `rel="noopener noreferrer"`), скрытые по умолчанию: `#download-windows-link`
  «⬇ Скачать для Windows» (title «…для Windows x64»; читает `VITE_DESKTOP_WINDOWS_DOWNLOAD_URL`,
  запасная — прежняя `VITE_DESKTOP_DOWNLOAD_URL`) и `#download-linux-link` «⬇ Скачать для Linux»
  (title «…для Linux x64 (AppImage)»; `VITE_DESKTOP_LINUX_DOWNLOAD_URL`). Каждая появляется только
  в веб-версии, если при сборке задана прямая `http(s)`-ссылка (шаблон — `.env.example`); без
  ссылки, при ошибке (в том числе `javascript:`) или внутри Electron (`app:`/`file:`) остаётся
  скрытой. Сами установщик и AppImage нужно разместить на внешнем хостинге (GitHub Releases/R2/свой
  сервер) — в `dist/`/PWA-precache они не входят.
- **Ориентация на 3D-моделях (ADR-076):** коробка строится из исходных габаритов типа и
  поворачивается кватернионом выбранной ориентации (`WDH`/`DWH`/`WHD`/…), поэтому текстура со
  скотчем, баркод-этикеткой и стрелками «верх» поворачивается вместе с товаром при постановке,
  в автораскладке и в плане комплектации. На призраке показаны объёмные стрелки: по две «вверх»
  на каждой боковой грани и одна на верхней грани (направлением к локальной −Z, как в текстуре);
  цвет стрелок совпадает с цветом рёбер (зелёный/жёлтый/красный).
- **Плашка ограничений товара (ADR-077):** в карточке текущего товара при наличии тегов
  `food`, `water` или `fragile` (в `type.tags`/`item.extraTags`) показывается цветная плашка с
  понятным ограничением: `food` — «только наверх — сверху ничего нельзя ставить», `water` —
  «нельзя ставить на другой товар с тегом water», `fragile` — «только вертикально,
  нельзя на бок или торец». Несколько тегов дают несколько плашек; при смене текущего товара
  плашка обновляется. С итерации 79 (ADR-078) теги проставлены в `public/data/sample_request.json`:
  `water` — `water-pack`, `sparkling-water`, `mineral-water-small`; `fragile` — `beer-bottle-pack`,
  `chips-box`, `chips-small`; `food` — `tomcio-cezar`, `tomcio-bagietka`, `croissant-box`,
  `butter-pack`, `cottage-cheese`, `sour-cream`; плашка видна на стандартных уровнях и в песочнице
  для этих типов.
- **Причина запрета при красном призраке (ADR-079):** при наведении в недопустимую позицию под
  карточкой товара появляется блок `#placement-reason` (`role="status"`, `aria-live="polite"`) с
  конкретной причиной: «На еду (food) ничего нельзя ставить сверху.», «Воду (water) нельзя ставить
  на воду (water).», «Хрупкий товар (fragile) можно ставить только вертикально, нельзя на
  бок или торец.», «Недостаточная опора: поддерживается X% из Y% основания.», «Здесь уже стоит другой
  товар — место занято.», «Коробка выходит за границы паллеты.», «Коробка выше допустимой высоты
  паллеты.». Проверка `checkPlacement` в `placement.ts` — единый источник правды для валидности и
  причины; клик в красную позицию не ставит коробку, подсказка скрывается при валидной позиции,
  уходе курсора, смене товара, повороте, размещении, меню/финише/удалении.
- **Прицельная позиция при запрете (ADR-080):** если курсор наведён прямо на Food, на Water (для
  воды) или на хрупкий товар в неверной ориентации, `findMagnetPlacement` не уводит призрак в
  свободное место: позиция остаётся под курсором, призрак красный, в HUD показана причина. Магнит и
  автопоиск валидной позиции по-прежнему работают для обычных промахов, опоры, занятого места и
  границ; на свободное место рядом с едой/водой поставить предмет можно. Текст `fragile` сокращён до
  «только вертикально, нельзя на бок или торец».
- **Понятный интерфейс:**
  - карточка текущего товара: цвет типа, название, габариты и справочный вес (без артикула);
  - прогресс-бар размещения, время, рекорд;
  - плавающего контейнера-подсказки («Можно ставить» / «Наведите на палету») нет: допустимость
    показывает сам призрак (зелёный/жёлтый/красный), недопустимый клик просто игнорируется;
  - отдельного блока ориентации и кнопки поворота нет — поворот выполняется клавишей `R`.
- **Управление:**
  - **ЛКМ** — поставить коробку (допустимость хода проверяется клиентской геометрией по тем же
    правилам, что и `EvaluateLayout`; финальная оценка/валидация раскладки — C# WASM `EvaluateLayout`);
  - **WASD** — двигать камеру в ограниченной области вокруг паллет (1,9 м/с, с ограничением по
    границам паллет + 1,6 м; ПКМ-панорама отключена, ADR-084); **ЛКМ** с перетаскиванием — вращение
    камеры, **колесо** — масштаб;
  - **`R`** — повернуть: перебор всех разрешённых ориентаций по кругу
    (`WDH → DWH → WHD → HWD → DHW → HDW`); в легенде показан только `R`, `Shift+R` по-прежнему
    вращает в обратную сторону; при повороте обновляются габариты в карточке товара и плавно
    меняется размер призрака;
  - **`Ctrl+Z`** или кнопка **«Отменить»** — снять последний ход; убранный товар становится текущим
    (первый неразмещённый в порядке базы) и его нужно вернуть на палету;
  - в песочнице **панель «Товары»** — клик по типу выбирает его текущим; кнопка **«Удалить»** —
    включить режим удаления коробки кликом по палете, **`Esc`** — выйти из него; **«Новый набор»**
    (случайный режим) — перегенерировать набор без возврата в меню;
  - в меню **«Меньше движения»** — отключить динамику склада (конвейер, погрузчик, пыль, пульсацию
    огней и призрака) и CSS-анимации; выбор запоминается в `compacty-web-motion-v1`;
  - в меню **«Звук»** — включить/выключить процедурные звуки (`compacty-web-sound-v1`),
    **«Музыка»** — отдельно включить/выключить фоновую музыку (`compacty-web-music-v1`); на сенсорных
    экранах и узких окнах доступна кнопка **«Повернуть»**;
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
    допустимость хода при наведении проверяет клиентская `isCandidateValid` по тем же правилам
    (границы, высота, пересечения, опора, `food`/`water`/`fragile`), а итоговую оценку/валидацию
    раскладки при финише выполняет **C# WASM** (`EvaluateLayout`).
- **3D-сцена Three.js:** палеты с рамками предельной высоты и подписями, коробки цветов типов,
  орбитальная камера (`OrbitControls`: мышью — ЛКМ-вращение, колесо — масштаб, WASD — ограниченное
  перемещение, ПКМ отключена; touch — один палец вне коробки/призрака вращает камеру, палец на
  коробке/призраке двигает предмет, два пальца — `TOUCH.DOLLY_PAN` (щипок-масштаб и панорама);
  высота камеры ≤5,35 м под крышей, ADR-083/ADR-084).
- **Дашборд «Следующие»:** панель `#upcoming-panel` сверху справа показывает до 5 ближайших позиций
  после текущего товара; подряд идущие дубликаты одного товара объединяются в одну позицию с
  подписью `x1`/`x2`/`x3`…, в заголовке — число позиций и суммарное количество товаров
  («5 позиций · 9 товаров»). Дашборд обновляется при укладке/отмене и скрыт в меню, просмотре
  авто/плана и на финише; на узких экранах смещается под HUD.
- **Финиш, качество укладки и рекорды:** в очках учитывается качество раскладки и промежутки
  между товарами, время — нет (таймер и «Время» остаются в HUD и карточке финиша). Качество
  считается в `src/scoring.ts` по `EvaluateLayout` (`evaluation.aggregate` и `evaluation.pallets`;
  в `types.ts` добавлены `HostPalletMetrics`/`HostTopSurfaceMetrics`):
  - `Промежутки` (`lateralGapRatio`) — доля габаритного объёма штабеля, приходящаяся на пустые
    вертикальные колонны между товарами: `1 − Σ(footprintArea·topHeight) / Σ(boundingVolumeMm3)`
    по использованным палетам;
  - `Заполненность` (`fill`) — `ΣoccupiedVolumeMm3 / Σ(footprintArea·topHeight)`: доля объёма под
    «крышей» проекции товаров (воздух над низкими штабелями и внутренние пустоты уменьшают её);
  - `Края` — `1 − worstPerimeter`, `Верх` — `1 − worstTopDeviation`, `Баланс` — `1 − imbalance`
    (баланс учитывается только при 2+ использованных палетах; для одной палеты веса
    перенормируются).
  `Промежутки` — жёсткий множитель: `Q = clamp01((1 − промежутки) × neatness)`, где
  `neatness = 0.45·fill + 0.30·края + 0.25·верх` для одной палеты и
  `0.40·fill + 0.25·края + 0.20·верх + 0.15·баланс` для нескольких. Очки:
  `round(placed × (20 + 200·Q)) + 500`, если статус `Solved`. Пустые колонны между товарами
  уменьшают `Q` мультипликативно, поэтому ровный верх, края или баланс не могут компенсировать
  промежутки. Карточка финиша показывает строки `Качество укладки: N%` и
  `Промежутки между товарами: N%`.
  Прогресс и рекорды по уровням хранятся в
  `localStorage` (`compacty-web-progress-v1`: `{completed, records}`). После нажатия «Завершить» C#
  WASM запускает авторасчёт по умолчанию (`SolveDefault`, `SurfaceAwareOptimizer` + EMS: авто-ориентации
  `WDH`/`DWH`, чанковая сборка снизу вверх, `SurfaceQuality` с покрытием палеты, портфель + столбцовый
  планировщик + `SurfaceChunkRepair`/локальная доводка, ADR-067/ADR-068); на время расчёта
  `SolveDefault` поверх карточки показывается оверлей-лоадер `#algo-loading` («Считаем
  автораскладку…», анимированный спиннер, который продолжает вращаться и при «Меньше движения»,
  ADR-081) и скрывается после получения результата или сброса/выхода;
  карточка результата
  показывает счёт, статус (при победе — с открытым следующим уровнем), «Размещено», «Качество
  укладки», «Промежутки между товарами» и «Время» (без строк про ворота/нарушения, авторасчёт и без
  переключателя отличий). Кнопки: «Следующий
  уровень» (если есть и открыт), «Показать авторасчёт», «План комплектации», «К уровням», «Начать
  заново». «Показать авторасчёт» скрывает карточку, показывает раскладку алгоритма и нижнюю панель с
  переключателем «Показать авторасчёт» / «Показать мою раскладку», переключателем «Отличия»,
  кнопками «План комплектации», «Результат» и «Начать заново».
- **Качество автораскладки V1 (итерация 68–69, 79; ADR-067/ADR-068/ADR-078):** на 9 уровнях
  `verify:auto-layout` даёт PASS для `dairy` (drop 40, dev 0.000, gap 0%, fill 95.3%, cov 50.0%),
  `grocery` (30, 0.000, 0%, 98.0%, cov 59.4%), `confectionery` (20, 0.000, 0%, 98.8%, cov 81.3%),
  `household` (20, 0.000, 0%, 99.7%, cov 100%), `evening` (20, 0.000, 0%, 99.1%, cov 100%),
  `central-warehouse` (150, 0.081, 2.8%, 98.8%, cov 85.2%) и документированные геометрические
  исключения для `bakery` (70, 0.298, 16.1%, 90.0%), `drinks` (250, 0.153, 24.7%, 96.3%) и
  `beer-snacks` (150, 0.571, 0%, 93.5%). С итерации 79 база размечена тегами `food`/`water`/`fragile`,
  а `SurfaceColumnPlanner` учитывает стековые ограничения (`TryOrderColumn`), поэтому `drinks`
  остаётся в прежних метриках и потолках исключения; `evening` с тегом `food` у `croissant-box`
  даёт drop 20 и fill 99.1% (PASS). Нарушений чанковой опоры нет; перестановка товаров допускается
  только внутри чанка. В Chromium/Electron на production-preview WASM (interpreted, без AOT) все 9
  уровней решаются за 0,4–5,3 с; повторные запуски дают тот же `TieBreakKey`; на хосте CLI — 0,2–1,5 с.
  Пороги, покрытие и обоснования исключений — в `docs/specs/auto-layout-quality.md`,
  `docs/DECISIONS.md` (ADR-067/ADR-068/ADR-078) и `scripts/verify-auto-layout.mjs`.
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
    Brotli (quality 11) и gzip (level 9): исходно **4,58 МБ** → **1,31 МБ** `.br` / **1,62 МБ** `.gz`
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

## Десктоп-упаковка (Electron, NSIS, AppImage, подпись и авто-обновление)

Tauri требует Rust-тулчейн (в окружении сборки его нет), поэтому десктоп-обёртка сделана на
Electron 45 с упаковкой через `electron-builder` 26.18.0 и обновлениями через `electron-updater`
6.8.11:

```powershell
cd samples/WebDemo
npm run desktop               # запустить уже собранный dist/ в Electron (нужен npm run build)
npm run desktop:smoke         # скрытый smoke-тест: app://, загрузка WASM/данных, проверка HUD
npm run desktop:pack          # electron-builder: папка Compacty-win32-x64 + NSIS-установщик + latest.yml
npm run desktop:pack:linux    # electron-builder (только Linux/CI): Compacty-<version>-x86_64.AppImage + latest-linux.yml
npm run desktop:update-smoke  # проверка авто-обновления на локальном update-фиде
npm run desktop:build         # полный цикл: npm run build + desktop:pack
npm run desktop:build:linux   # полный цикл: npm run build + desktop:pack:linux (Linux/CI)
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

**Linux AppImage (ADR-085).** В `electron-builder.config.cjs` добавлен блок `linux`:
`icon: 'desktop/icon.png'` (копия `public/icons/icon-512.png`, 512×512), `category: 'Game'`,
`executableName: 'compacty'`, `syncDesktopName: true`, `artifactName:
'Compacty-${version}-${arch}.${ext}'` (`${arch}` для AppImage = `x86_64`, итог
`Compacty-0.1.0-x86_64.AppImage`), `target: AppImage (x64)`; в `package.json` добавлено
`desktopName: 'compacty.desktop'` (совпадение `.desktop`/`StartupWMClass` с app_id/WM_CLASS окна
Electron).
`scripts/package-desktop-linux.mjs` (`desktop:pack:linux`/`desktop:build:linux`) проверяет, что
запуск идёт на Linux (на Windows завершается с понятным сообщением), наличие `dist/index.html` и
`electron-builder`, запускает `electron-builder --linux AppImage --x64 --publish never --config
electron-builder.config.cjs`, проверяет наличие `Compacty-<version>-x86_64.AppImage` и
`latest-linux.yml` (версия и имя файла) и выставляет `chmod 755`. Внутрь AppImage попадают
`resources/app-update.yml` (generic-фид), `.desktop`-запись, иконка и встроенная blockmap;
`electron-updater` поддерживает автообновление AppImage по `latest-linux.yml` из того же
`releases/latest/download/`, а AppRun из electron-builder 26 сам добавляет `--no-sandbox`, если
`unshare -Ur` недоступен. Собирать AppImage можно только на Linux (CI `ubuntu-latest`): локально на
Windows собирается лишь `linux-unpacked` (`electron-builder --linux --x64 --dir`), сам AppImage и
его smoke (`xvfb-run -a ./release/Compacty-*-x86_64.AppImage --appimage-extract-and-run
--smoke-test --smoke-out=...`) выполняются в workflow. Автоматический `desktop:update-smoke` для
Linux пока не добавлен (скрипт завязан на `Compacty.exe`/`latest.yml`).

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

## CI и публикация (GitHub Actions)

В корне репозитория добавлены workflows (ADR-075, ADR-085):

- **`.github/workflows/ci.yml`** — на push в `master`/`main`, PR и ручной запуск:
  `core` (ubuntu: `dotnet test` Debug/Release), `web` (ubuntu: `wasm-tools`, `npm ci`,
  `npm run verify:auto-layout`, `npm run build` с `VITE_DESKTOP_WINDOWS_DOWNLOAD_URL`,
  `VITE_DESKTOP_DOWNLOAD_URL` и `VITE_DESKTOP_LINUX_DOWNLOAD_URL` из repository variables и
  artifact `web-demo-dist`), `desktop` (windows-latest: скачивает `dist`, запускает
  `npm run desktop:smoke`) и `desktop-linux` (ubuntu-latest: скачивает `dist`, собирает AppImage
  `npm run desktop:pack:linux`, прогоняет smoke под `xvfb-run -a` с `--appimage-extract-and-run
  --smoke-test`, выгружает artifact `compacty-linux`).
- **`.github/workflows/pages.yml`** — собирает Web/PWA и публикует `samples/WebDemo/dist` на
  GitHub Pages (`configure-pages` + `upload-pages-artifact` + `deploy-pages`), создавая
  `.nojekyll`, чтобы Jekyll не удалял `wasm/_framework`. Включите Settings → Pages → Source:
  **GitHub Actions**.
- **`.github/workflows/release.yml`** — по тегу `v*` или вручную с указанием тега: job `release`
  (windows-latest) собирает `npm run build` и `npm run desktop:pack` с
  `COMPACTY_UPDATE_URL=https://github.com/<owner>/<repo>/releases/latest/download/`, выгружает
  `Compacty-Setup-*.exe`, `.blockmap`, `latest.yml` в artifact `compacty-windows` и GitHub Releases
  через `gh`; подпись включается secrets `CSC_LINK`/`CSC_KEY_PASSWORD`, при необходимости
  `COMPACTY_REQUIRE_SIGNING=1` и `COMPACTY_PUBLISHER_NAME` в repository variables. Job `linux`
  (ubuntu-latest, `needs: release`) собирает Web/PWA и AppImage (`npm run desktop:pack:linux` с тем
  же `COMPACTY_UPDATE_URL`), прогоняет smoke под `xvfb-run` с `--appimage-extract-and-run
  --smoke-test`, выгружает artifact `compacty-linux` и добавляет `Compacty-*-x86_64.AppImage` и
  `latest-linux.yml` в тот же GitHub Release.

После первого релиза задайте repository variables
`VITE_DESKTOP_WINDOWS_DOWNLOAD_URL=https://github.com/<owner>/<repo>/releases/latest/download/Compacty-Setup-0.1.0.exe`
(или прежнюю `VITE_DESKTOP_DOWNLOAD_URL`) и
`VITE_DESKTOP_LINUX_DOWNLOAD_URL=https://github.com/<owner>/<repo>/releases/latest/download/Compacty-0.1.0-x86_64.AppImage`
(обновляя версию вместе с `package.json`) и перезапустите Pages workflow — кнопки «Скачать для
Windows» и «Скачать для Linux» станут видимыми (независимо друг от друга). Локально workflows
проверены синтаксически (`js-yaml`), YAML и команды упаковки; реальный запуск AppImage/smoke
требует Linux-раннера GitHub Actions (локально на Windows AppImage не собирается).

## Архитектура

```text
samples/WebDemo/
├── wasm/
│   ├── Compacty.Wasm.csproj   # Microsoft.NET.Sdk.WebAssembly: full trim, source-gen JSON
│   └── CompactyWasm.cs        # [JSExport]: Ping, SolveDefault, EvaluateLayout
├── src/
│   ├── main.ts                # меню уровней, сессия игры, ходы/финиш/UI, diff и режим плана
│   ├── levels.ts              # 9 уровней-отделов (products: typeId × count), сборка запроса, статистика
│   ├── progress.ts            # прогресс/рекорды уровней в localStorage (completed, records)
│   ├── placement.ts           # локальная геометрия, магнит 25 мм, автопоиск позиции/уровня
│   ├── diff.ts                # сопоставление раскладок (допуск 20 мм) и наборы отличий
│   ├── pwa.ts                 # регистрация service worker (production)
│   ├── wasm.ts                # загрузка dotnet.js и получение JSExport-методов
│   ├── scene.ts               # Three.js: палеты, коробки, призрак, raycast, подсветка, камера, свет/тени
│   ├── textures.ts            # процедурные CanvasTexture: коробки, паллета, пол, стены, доки, разметка
│   ├── warehouse.ts           # low-poly склад: стеллажи, конвейер, погрузчик, доки, пыль, reduced motion
│   ├── audio.ts               # процедурные WebAudio-звуки (ленивый AudioContext, мастер-гейн)
│   ├── onboarding.ts          # онбординг из 4 шагов, фокус, «Больше не показывать»
│   ├── types.ts               # DTO хоста (включая PickingPlan), ориентации, цвета, утилиты
│   ├── styles.css
│   └── vite-env.d.ts
├── desktop/
│   ├── main.cjs               # Electron main: app://bundle, окно, безопасность, авто-обновление, smoke
│   ├── icon.ico               # иконка Windows-приложения (из PNG-иконки)
│   └── icon.png               # иконка Linux 512×512 (копия public/icons/icon-512.png)
├── scripts/
│   ├── build-wasm.mjs         # чистая публикация WASM + копирование _framework в public/wasm
│   ├── pwa-postbuild.mjs      # dist/sw.js (precache), .br/.gz-предсжатие, статистика
│   ├── serve-dist.mjs         # preview-сервер dist с Accept-Encoding и MIME
│   ├── smoke-desktop.mjs      # скрытая проверка Electron-приложения (dev)
│   ├── smoke-update.mjs       # локальный update-фид и проверка поиска обновлений
│   ├── package-desktop.mjs    # electron-builder: папка + NSIS-установщик + latest.yml
│   └── package-desktop-linux.mjs  # electron-builder: AppImage + latest-linux.yml (Linux/CI)
├── electron-builder.config.cjs # appId, files, NSIS, AppImage, подпись, generic publish
├── public/
│   ├── data/sample_request.json   # единственная база продуктов
│   ├── icons/icon-192.png, icon-512.png
│   ├── favicon.svg
│   └── manifest.webmanifest
├── index.html
├── .env.example               # примеры VITE_DESKTOP_WINDOWS_DOWNLOAD_URL / VITE_DESKTOP_LINUX_DOWNLOAD_URL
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
  ~4,1 МБ.
- `[JSExport]`-методы `CompactyWasm`: `Ping()`, `SolveDefault(requestJson)` (авторасчёт по умолчанию —
  `SurfaceAwareOptimizer` + EMS, ADR-067/ADR-068), `EvaluateLayout(requestJson, layoutJson)`. Варианты
  стратегий/генераторов в web-сборку не входят.
- `npm run build:wasm` запускает `scripts/build-wasm.mjs`: очищает `.wasm-publish` и Release-выходы
  `wasm/bin`, `wasm/obj`, выполняет `dotnet publish -c Release -o .wasm-publish`, затем переносит
  `wwwroot/_framework/*` в `public/wasm/_framework/` (без `.br`/`.gz` — их создаёт postbuild для
  `dist/`). Очистка обязательна, чтобы старые хешированные ассеты не расходились с манифестом
  `dotnet.js`.
- `src/wasm.ts` динамически импортирует `./wasm/_framework/dotnet.js`, вызывает `dotnet.create()`,
  получает `getAssemblyExports('Compacty.Wasm')` и возвращает `CompactyWasm`.

### Ограничения прототипа

- Основную часть оставшихся ~4,1 МБ занимают нативный runtime (~1,48 МБ) и `System.Private.CoreLib`
  (~1,28 МБ); по сети с Brotli передаётся ~1,31 МБ (плюс `index.html` и `sw.js`). WASM остаётся
  interpreted-сборкой (`RunAOTCompilation=false`) и укладывается в бюджет 0,4–5,3 с на уровень.
- Electron-сборка значительно больше web-версии (~364 МБ папка, ~117 МБ установщик, ~153 МБ zip)
  из-за Chromium; Windows x64 собирается локально (`desktop:pack`), Linux x64 AppImage
  (`desktop:pack:linux`, размер определяется в основном Chromium) — только на Linux/в CI
  `ubuntu-latest`. Доверенный сертификат подписи кода и хостинг update-фида в репозиторий не входят
  (текущий установщик подписан временным самоподписанным сертификатом); для другой архитектуры нужна
  отдельная настройка `electron-builder`.
- Визуальные и UX-дефолты зафиксированы в ADR-061, визуал реализован в ADR-072, онбординг/звуки/
  мобильный layout/доступность — в ADR-073, кнопка скачивания — в ADR-074, CI/Pages/Release —
  в ADR-075, Linux AppImage и раздельные ссылки скачивания — в ADR-085; для публикации нужно
  включить GitHub Pages, задать `VITE_DESKTOP_WINDOWS_DOWNLOAD_URL`/`VITE_DESKTOP_DOWNLOAD_URL` и
  `VITE_DESKTOP_LINUX_DOWNLOAD_URL` после первого релиза и при необходимости production-сертификат.
- Это отдельный прототип; `docs/ALGORITHMS.md` не изменялся.

## Проверка

```powershell
npm run build
npm run verify:auto-layout
npm run preview
```

Ожидаемо: `dotnet publish` собирает `Compacty.Wasm` (15 файлов `_framework`, ~4,1 МБ), `tsc --noEmit`
проходит, `vite build` пишет `dist/`, postbuild печатает `sw.js precaches 23 files` и
`Precompressed 21 files: raw 4.58 MB -> br 1.31 MB, gz 1.62 MB`. Проверено в Node-смоуке (`Ping →
pong`, `SolveDefault(sample_request) → Solved 70/70` (3 палеты, 6 чанков), все 9 уровней решаются
`SolveDefault` (10/10…150/150), `EvaluateLayout` и ошибки протокола) и в
браузере (preview): service worker активен, кэш `compacty-web-*` содержит 23 URL, повторное открытие
страницы при остановленном сервере работает офлайн; HTTP-ответы отдаются с `Content-Encoding: br`
(Brotli) и `gzip`; проверены меню из 9 уровней (1 открыт, 8 закрыты, прогресс/рекорды после
перезагрузки, склонения, кнопка «Песочница» активна), «Хлебный отдел» 10/10, «Центральный склад»
150/150 → 19 250 очков, подтверждение «Выйти к уровням?»; дашборд: «Хлебный отдел» — 5×`x1`
(«5 позиций · 5 товаров»), «Молочный отдел» — `x2/x2/x2/x2/x1` («5 позиций · 9 товаров»), после
укладки/отмены первой коробки счётчики меняются (`x2 → x1 → x2`, 9↔8 товаров); финиш «Молочного
отдела» с автораскладкой и `elapsedMs = 60000` даёт качество 83%, промежутки 0% и 3460 очков
(`round(16 × (20 + 200·0.825)) + 500`) при отображаемом «Время: 60.0 с» — время на очки не влияет;
синтетическая раскладка «Молочного отдела» из 4 стопок с 40% промежутков даёт качество 38% и
2038 очков (расчёт `scoring.ts` по метрикам хоста); автораскладки 9 уровней после портфеля
эвристик: `Q ≈ 65–87%`, maxDrop «Бытовой химии» 850→300 мм, «Кондитерского отдела» 530→220 мм,
«Пива и снеков» 630→490 мм, «Бакалеи» 360→280 мм, «Молочного отдела» 180→240 мм при
topDeviation 0.86→0.25 и промежутках 6%→0%; примагничивание и автопоиск,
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
контролов; карточка финиша содержит только счёт, статус, «Размещено», «Качество укладки», «Промежутки между товарами», «Время» и кнопки; панель
плана — без выбора чанка и строки-подсказки, сведения шага в формате
`Тип · pallet (x; y; z) мм · Ш×Г×В мм`; нижняя панель сравнения не менялась; ошибок консоли нет;
плавающий контейнер подсказки отсутствует; `dotnet test` — 207/207 (Debug/Release); финальные замеры
`verify:auto-layout` и WASM/browser-проверки итерации 85 — см. раздел «Качество автораскладки V1».
Подсказка причины запрета и прицельная позиция проверены в Electron production-preview (1280×900 и
390×844): `beer-bottle-pack` в `WHD` — красный призрак и сокращённая причина «только вертикально,
нельзя на бок или торец», клик не ставит (0/1), возврат в `WDH` скрывает подсказку и ставит (1/1);
`water-pack` ×2 на компактной паллете — после 1 размещения наведение на верх воды сразу даёт
красный призрак и «Воду (water) нельзя ставить на воду (water).» при свободном месте рядом (клик не
меняет 1/2); `tomcio-bagietka` ×2 — после 1 размещения наведение на верх еды сразу даёт красный
призрак и «На еду (food) ничего нельзя ставить сверху.» (клик не меняет 1/2), уход на свободное
место скрывает подсказку и ставит 2/2; мобильный HUD не перекрывает панели; ошибок консоли нет.
Спиннер лоадера проверен в Electron production-preview при `body.reduce-motion`: `animationName:
spin`, `0.9s`, `infinite`, `playState: running`, transform меняется за 200/400 мс (вращение), как и
в обычном режиме; при синхронной блокировке main thread на 1,5 с кадры спиннера продолжают меняться.
Мобильные touch-жесты проверены CDP-эмуляцией реальных touch-событий в Electron production-preview
(390×844, `reduce-motion`): зелёный призрак виден на старте без касаний; drag самого призрака с
позиции `(0.5, 0.57)` двигает его (progress `0/2`, diff 3,9%, камера не вращается); тап по призраку
ставит `1/2`; drag второго предмета с коробки на свободное место (diff 8,9%, причина скрыта, `1/2`);
тап по призраку ставит `2/2`; drag вне коробки вращает камеру (diff 81,8%); щипок двумя пальцами
меняет масштаб (diff 84,9%); ошибок консоли нет. Музыка: после первого жеста 8 осцилляторов такта,
выключение пишет `compacty-web-music-v1=0` и за 6,5 с новых осцилляторов нет, включение пишет `1` и
запускает следующий такт. WASD: удержание `D` меняет кадр (diff 93,3%), на границе области diff 0,
`W` — diff 87,4%, ПКМ-перетаскивание — diff 0. Крыша видна на наклонном ракурсе (фермы, прогоны,
светильники), камера над крышей ограничивается высотой 5,35 м; ошибок консоли нет.
Песочница проверена в Electron production-preview: меню → «Песочница», 70 строк каталога, 1–2
палеты (1200×800 + 600×800 → 2,45 м³), поиск и выбор товара, запуск с 1 товаром, ручная укладка
кликом, финиш «Песочница» без очков/рекордов и с доступными автораскладкой/планом, возврат в меню;
случайный набор 6 типов/60% на двух палетах дал 57 товаров (≤200); нагрузочный прогон 200 товаров
`chocolate-small` на двух палетах — 166 размещений подряд, медиана ~5,9 мс/клик (p90 ~6,1 мс),
ошибок консоли нет. Полный UX песочницы (ADR-071) проверен там же на ручном наборе
`Chocolate Small ×2` + `Milk Small ×1`: выбор типа в панели «Товары» (HUD и выделение меняются),
два размещения → `2 / 3`, режим удаления (`aria-pressed=true`, красная подсветка, `crosshair`), клик
по коробке возвращает её в список (`1 / 3`, остались оба типа), режим остаётся активным, `Esc`
выключает; свободный выбор и завершение `3 / 3`, карточка финиша без очков («Размещено: 3 / 3»,
«Использовано палет: 1 из 1»), кнопка нового набора для ручного режима скрыта; «Новый набор» для
случайного набора 4 типа/70% на 600×800×1500 перегенерировал 26 → 16 товаров без выхода в меню,
подтверждение выхода — «Выйти в меню?» / «Текущая сборка песочницы будет потеряна.». Визуал (ADR-072)
проверен в Electron production-preview (offscreen, без ошибок консоли): кадры меню, пустого уровня и
уровня с коробками показывают текстурированные коробки с цветами типов/скотчем/этикетками, деревянную
паллету, бетонный пол с разметкой, стеллажи, конвейер, погрузчик, доки и вывеску; кнопка «Меньше
движения» переключает `aria-pressed`/`compacty-web-motion-v1`; разница кадров меню за 900 мс — 1,49%
изменившихся байт при движении и 0% в уменьшенном режиме; нагрузочный прогон 200 `chocolate-small` на
двух палетах — 152 размещения, медиана ~6 мс/клик (p90 ~7 мс). Полировка (ADR-073) проверена в Electron
production-preview: на 390×844 — онбординг (4 шага, фокус на «Далее», «Пропустить» запоминает
`compacty-web-onboarding-v1=1`), компактный HUD 153 px, тулбар 108 px, лента «Следующие» 79 px над
тулбаром (top 641 / bottom 720 против top 728), кнопка «Повернуть» отображается и меняет
`500×350×180 → 350×500×180`, установка касанием даёт `1 / 10` и `aria-valuenow=1`/`aria-valuemax=10`;
на 1280×900 — focus trap меню/онбординга/подтверждения/финиша, возврат фокуса после отмены и закрытия
песочницы, roving tabindex/стрелки вкладок песочницы, кнопка «Звук» (`aria-pressed`, иконка,
`compacty-web-sound-v1`: `1`/`0`), `body.reduce-motion` от «Меньше движения», фокус на «В меню» в
карточке финиша и на карточке уровня после выхода. Две кнопки скачивания проверены в Electron
production-preview (1280×900 и 390×844): с тестовыми URL обе видимы с корректными
`href`/`target`/`rel`/title (`Скачать для Windows` и `Скачать для Linux`), на мобильном
`scrollWidth = 390`; без переменных окружения обе скрыты и без `href`; legacy
`VITE_DESKTOP_DOWNLOAD_URL` показывает Windows-ссылку, а `javascript:`-URL для Linux отбрасывается;
ошибок консоли нет.
Ориентация проверена в Electron production-preview: призраки `Bread Classic` в `WDH`, `DWH`, `WHD`
со стрелками на гранях, 3 размещённые коробки в разных ориентациях (`3 / 3`) с повёрнутыми
текстурами/этикетками/стрелками, ошибок консоли нет; расчёт всех 6 ориентаций на `500×350×180`
совпадает с `applyOrientation`. Плашка ограничений проверена в Electron production-preview: на
временной копии с тегами `bread-classic: food`, `water-pack: water`, `milk-pack: fragile`,
`butter-pack: food+fragile` для каждого типа показывается нужная плашка, у `Butter Pack` — две,
мобильный HUD 390×844 не перекрывает сцену и панели; с итерации 79 теги `food`/`water`/`fragile`
проставлены в основной базе (ADR-078), и автораскладка проходит `verify:auto-layout` со всеми
тегами без изменения порогов и исключений. Для десктопа
проверено: `npm run desktop:smoke` (dev-Electron: `menuVisible:true`, 9 уровней, 1 открыт / 8
закрыты, `sandboxDisabled:false`), `npm run desktop:pack` (electron-builder 26.18.0: папка `release/Compacty-win32-x64`,
NSIS-установщик `release/Compacty-Setup-0.1.0.exe` ~117 МБ, `.blockmap` и `latest.yml`), smoke
упакованного `release/Compacty-win32-x64/Compacty.exe --smoke-test` (код 0, `app://`, WASM и данные
из ASAR), подпись временным самоподписанным сертификатом (Authenticode-подписи и timestamp у
`Compacty.exe` и установщика, `publisherName: [Compacty Test]` в `app-update.yml`), тихая установка
NSIS `/S /D=<temp>` и smoke установленного `Compacty.exe --smoke-test` (код 0), тихое удаление
`Uninstall Compacty.exe /S` (каталог удалён), `npm run desktop:update-smoke` (текущий фид → нет
обновлений; `version: 0.1.1` → `updateAvailable: true`), а также `COMPACTY_REQUIRE_SIGNING=1` без
сертификата (ранняя ошибка, код 1). Для Linux локально на Windows проверено:
`electron-builder --linux --x64 --dir` (временный output) собрал `linux-unpacked` с исполняемым
`compacty`, `resources/app.asar` (7 073 424 байт) и `resources/app-update.yml`, а
`npm run desktop:pack:linux` завершается кодом 1 с подсказкой про Linux/CI; сам AppImage и его
smoke (`xvfb-run -a ... --appimage-extract-and-run --smoke-test`) выполняются в CI `ubuntu-latest`
(jobs `desktop-linux` и `linux`).
