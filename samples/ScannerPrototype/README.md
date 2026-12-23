# Compacty Scanner Prototype — «скан → запрос → раскладка»

Тонкий консольный прототип отдельного клиента для склада: принимает отсканированные коды
(штрихкод / код с терминала или ввод вручную), ищет товар в справочнике WMS-выгрузки (`catalog.json`
или CSV), собирает JSON-запрос к `Compacty.Palletization.Host`, запускает расчёт через `--stdio` и
показывает раскладку и пошаговый `pickingPlan`.

Прототип **не меняет ядро, хост и Godot-демо**: это внешний адаптер поверх существующего JSON-контракта.
Веса (`weightGrams`) передаются как справка; правил/ограничений по весу нет. Общая логика справочника,
GS1 и вызова хоста вынесена в `samples/ScannerCore` (ADR-049) и используется также PWA-терминалом
`samples/ScannerTerminal`.

**Цепочка:**

```
код сканера (EAN / GTIN-14 / SSCC / GS1 / DEMO:<typeId>)
  → справочник (barcode → typeId, level, габариты, weightGrams, опции)
  → scan_request.json (pallets, itemTypes, items, settings)
  → Compacty.Palletization.Host --stdio --optimizer beam:4
  → finalLayout + evaluation + pickingPlan (чанки, шаги, паллета, позиция, ориентация)
```

## Запуск

Из корня репозитория:

```powershell
dotnet build Compacty.slnx -c Debug

# пример с демо-справочником: два реальных EAN + DEMO-код + повторный скан (второй экземпляр)
dotnet run --project samples/ScannerPrototype -- `
  --scan 5903228103162 `
  --scan 8437027051364 `
  --scan DEMO:tomcio-cezar `
  --scan 5903228103162
```

Пример вывода:

```text
Scanned: 4 items, 3 types
Status: Solved (4/4 placed)
Pallets: pallet-a=3, pallet-b=1
Picking plan:
  Chunk 1 (volume 92400000 mm3):
    #1 pallet=pallet-a item=good-mood-01 type=good-mood orientation=WDH origin=(0,0,0) size=400x300x140
    #2 pallet=pallet-b item=foodini-01 type=foodini orientation=WDH origin=(0,0,0) size=600x400x175
    #3 pallet=pallet-a item=tomcio-cezar-01 type=tomcio-cezar orientation=WDH origin=(400,0,0) size=400x300x140
    #4 pallet=pallet-a item=good-mood-02 type=good-mood orientation=WDH origin=(800,0,0) size=400x300x140
```

Пример с WMS-выгрузкой (`wms_export.csv`: штука → короб → паллета, GTIN-14 и SSCC):

```powershell
dotnet run --project samples/ScannerPrototype -- `
  --catalog samples/ScannerPrototype/wms_export.csv `
  --scan 15903228103169 `
  --scan "(01)18437027051361" `
  --scan 359032281031600003 `
  --scan 15903228103169
```

```text
Scanned: 3 items, 2 types
Pallet labels: SSCC 359032281031600003 -> pallet-a [pallet-a-label]
Status: Solved (3/3 placed)
Pallets: pallet-a=2, pallet-b=1
...
```

### Режимы ввода

- **Интерактивно (как клавиатурный сканер):**

  ```powershell
  dotnet run --project samples/ScannerPrototype
  ```

  Сканируйте код и нажимайте Enter; пустая строка завершает ввод и запускает расчёт.

- **Из файла (по одному коду в строке, пустые строки и `#`-комментарии игнорируются):**

  ```powershell
  dotnet run --project samples/ScannerPrototype -- --input scans.txt --out-dir artifacts/scan
  ```

- **Из stdin (pipe):**

  ```powershell
  Get-Content scans.txt | dotnet run --project samples/ScannerPrototype -- --stdin
  ```

- **Несколько `--scan`:** можно повторять сколько угодно раз; порядок сканов сохраняется в `items`.

### Параметры

Относительные пути в `--catalog` и `--input` ищутся от текущего каталога и от корня репозитория
(удобно при `dotnet run --project samples/ScannerPrototype`).

| Параметр | Описание |
|---|---|
| `--scan <code>` | Код для сканирования (можно повторять): EAN, GTIN-14, SSCC, GS1-строка или `DEMO:<typeId>` |
| `--input <file>` | Файл со списком кодов (по одному в строке) |
| `--stdin` | Читать коды из stdin |
| `--catalog <file>` | Справочник JSON или CSV (по умолчанию `catalog.json` рядом с бинарником) |
| `--host <path>` | Путь к `Compacty.Palletization.Host.exe` или `.dll` (иначе ищется в `src/.../bin/{Debug,Release}/net11.0`) |
| `--optimizer <spec>` | Стратегия: `beam:4` (по умолчанию), `beam:N`, `greedy`, `layer` |
| `--out-dir <dir>` | Сохранить `scan_request.json` и `host_response.json` |
| `--pretty` | Форматировать JSON запроса/ответа с отступами |
| `--help` | Справка |

Коды возврата: `0` — раскладка получена, `1` — ошибка хоста/ввода-вывода, `2` — ошибка аргументов,
справочника, неизвестный или некорректный код, нет стекующихся коробов.

## Справочник из WMS/выгрузки: JSON и CSV

Формат определяется по содержимому: если файл начинается с `{` — это JSON-справочник, иначе CSV.
Оба формата описывают одни и те же сущности: палеты, настройки запроса и товары/упаковки.

### JSON

Структура прежняя (`pallets`, `settings`, `products`), у товара добавлены поля иерархии и кодов:

- `typeId`, `name`, `level` (`case` по умолчанию, `unit`, `pallet`);
- `barcodes` — список кодов (EAN-8/UPC-A/EAN-13/GTIN-14/SSCC/`DEMO:...`), либо отдельные `gtin`
  (GTIN-8/12/13/14) и `sscc` (SSCC-18);
- `size { width, depth, height }`, `weightGrams`, `allowedOrientations`, `tags`;
- `caseTypeId` и `unitsPerCase` — для `unit` (ссылка на короб и число штук в коробе);
- `palletId` — для `pallet` (привязка SSCC к паллете из `pallets`).

### CSV (выгрузка WMS)

Пример — [`wms_export.csv`](wms_export.csv): две штуки (`unit`), два короба (`case`) и два SSCC
паллет (`pallet`). Поддерживаются:

- UTF-8 (с BOM или без), разделитель определяется автоматически: `,`, `;` или табуляция;
- кавычки `"..."` и удвоенные кавычки внутри поля;
- заголовки колонок регистронезависимо, с пробелами/`_`/`-` и алиасами (английские и русские):

| Поле | Алиасы (примеры) |
|---|---|
| `typeId` | `typeId`, `type_id`, `sku`, `id`, `код`, `артикул` |
| `name` | `name`, `title`, `наименование`, `название` |
| `level` | `level`, `pack_level`, `уровень` |
| коды | `gtin`, `gtin14`, `gtin13`, `ean`, `ean13`, `sscc`, `sscc18`, `barcode`, `barcodes`, `штрихкод`, `штрихкоды` |
| габариты, мм | `width`/`ширина`, `depth`/`глубина`/`length`, `height`/`высота` |
| вес, г | `weightGrams`, `weight_g`, `weight`, `вес` |
| опции | `allowedOrientations`, `tags`, `caseTypeId`, `unitsPerCase`, `palletId` |

Несколько кодов/тегов/ориентаций в одной ячейке разделяются `|` (можно `;` внутри кавычек).
Лишние колонки игнорируются. Для CSV используются стандартные палеты и настройки (2 ×
`1200×800×1200`, как в демо); если нужны другие палеты/настройки — используйте JSON-справочник.
Ошибки в данных (неверная контрольная цифра, дубликат кода, неизвестный `caseTypeId` и т.п.)
сообщаются с указанием товара/строки; загрузка такого справочника завершается кодом `2`.

## GTIN-14, SSCC и иерархия упаковки

Поддерживаются:

- «сырые» коды: EAN-8, UPC-A (12), EAN-13, GTIN-14 (14), SSCC-18 (18 цифр);
- GS1-строки с AI в скобках: `(01)15903228103169`, `(00)359032281031600003`,
  `(01)18437027051361(17)261231(10)LOT123`;
- GS1 element strings без скобок с AI `00`/`01`/`02` и распространёнными фиксированными/переменными AI
  (`10`, `17`, `37` и т.п.), с разделителем FNC1 (`\x1D`) при необходимости;
- префиксы symbology identifier `]C1` (GS1-128), `]d2` (GS1 DataMatrix), `]Q3` (GS1 QR), `]e0`.

Контрольная цифра GS1 (mod-10) проверяется для всех GTIN/SSCC; при ошибке сканирование отклоняется
с сообщением (`Invalid GS1 barcode ...`). GTIN нормализуется к GTIN-14 (EAN-13 → ведущий `0`,
UPC-A → `00`, EAN-8 → `000000`), из него вычисляются 12-значный item reference и EAN-13.

Поведение при сканировании:

| `level` | Что происходит |
|---|---|
| `case` (по умолчанию) | Добавляется транспортный пак в запрос: `item` с id `<typeId>-01`, `-02`, …; повторный скан создаёт ещё экземпляр |
| `unit` | Не добавляется (штука не является единицей паллетизации); ошибка с подсказкой: `Use case '<caseTypeId>' GTIN-14 '<...>'`, код `2` |
| `pallet` | Если код — SSCC, принимается как метка паллеты: выводится в строке `Pallet labels: SSCC ... -> palletId`; раскладку не меняет. Если отсканированы только метки без коробов — ошибка `No stackable case items scanned` |

Если отсканирован GTIN-14/EAN, которого нет в справочнике, но его item reference совпадает с
известным коробом, прототип подсказывает нужный case GTIN-14 (например, при сканировании розничного
EAN вместо GTIN-14 короба). Неизвестный SSCC — ошибка `Unknown SSCC ...`.

### Коды в демо-справочнике `catalog.json`

В `catalog.json` включены 16 SKU из демо-наборов (12 базовых + 4 сезонных; уровень по умолчанию —
`case`). Для товаров с подтверждённым EAN используются реальные EAN; для остальных — явные внутренние
коды `DEMO:<typeId>` (не настоящие штрихкоды). Для всех 16 товаров также работает `DEMO:<typeId>`.

| Код | `typeId` | Товар |
|---|---|---|
| `8437027051364` | `foodini` | Foodini Smoothie Energia 250 ml |
| `8437010580109` | `foodini-odpornosc` | Foodini Odporność 250 ml |
| `8437027051333` | `foodini-antoksydacja` | Foodini Smoothie Antyoksydacja 250 ml |
| `5903228103162` | `good-mood` | Good Mood Czekolada mleczna 80 g |
| `5903228103247` | `good-mood-bubbly` | Good Mood Bubbly Maaaxi 150 g |
| `5201008425757` | `good-mood-wafel` | Good Mood Wafel Double Cacao 48 g |
| `5904310528009` | `good-mood-winter-cookie` | Good Mood Winter Spice Cookie 90 g |
| `5902533426546` | `good-mood-lod-bez-laktozy` | Good Mood Lód bez laktozy 100 ml |

EAN-13 в демо-справочнике нормализуются к GTIN-14 с ведущим `0`: например, `5903228103162`
эквивалентен `(01)05903228103162`.

## Ограничения прототипа

- Нет прямого коннектора к WMS/ERP API: используется выгрузка в JSON/CSV; алиасы заголовков CSV —
  распространённые, но не универсальные, незнакомые колонки игнорируются.
- Нет клиента ТСД (DataWedge/Intent), печати этикеток, авторизации/аудита и офлайн-очереди.
- Сканирование SSCC только фиксирует метку паллеты в выводе; в JSON-запрос/ответ хоста SSCC не
  передаётся, выбор паллеты по SSCC и привязка SSCC к ручной укладке не реализованы.
- CSV всегда использует две демо-палеты и демо-настройки; для других палет/настроек — JSON-справочник.
- Прототип не добавляет весовых или иных складских правил: используются только `tags` из справочника
  и стандартный `RuleSet.Default` движка.
- Godot-демо не меняется; прототип запускается отдельно. При необходимости можно передать
  `--host <path>` или собрать Release-версию хоста.
