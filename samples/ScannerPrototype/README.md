# Compacty Scanner Prototype — «скан → запрос → раскладка»

Тонкий консольный прототип отдельного клиента для склада: принимает отсканированные коды
(штрихкод / код с терминала или ввод вручную), ищет товар в статическом справочнике `catalog.json`,
собирает JSON-запрос к `Compacty.Palletization.Host`, запускает расчёт через `--stdio` и показывает
раскладку и пошаговый `pickingPlan`.

Прототип **не меняет ядро, хост и Godot-демо**: это внешний адаптер поверх существующего JSON-контракта.
Веса (`weightGrams`) передаются как справка; правил/ограничений по весу нет.

**Цепочка:**

```
код сканера → catalog.json (barcode → typeId, габариты, weightGrams, опционально правила)
            → scan_request.json (pallets, itemTypes, items, settings)
            → Compacty.Palletization.Host --stdio --optimizer beam:4
            → finalLayout + evaluation + pickingPlan (чанки, шаги, паллета, позиция, ориентация)
```

## Запуск

Из корня репозитория:

```powershell
dotnet build Compacty.slnx -c Debug

# пример: два реальных EAN + DEMO-код + повторный скан (создаётся второй экземпляр товара)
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

| Параметр | Описание |
|---|---|
| `--scan <code>` | Код для сканирования (можно повторять); EAN или `DEMO:<typeId>` |
| `--input <file>` | Файл со списком кодов (по одному в строке) |
| `--stdin` | Читать коды из stdin |
| `--catalog <file>` | Справочник товаров (по умолчанию `catalog.json` рядом с бинарником) |
| `--host <path>` | Путь к `Compacty.Palletization.Host.exe` или `.dll` (иначе ищется в `src/.../bin/{Debug,Release}/net11.0`) |
| `--optimizer <spec>` | Стратегия: `beam:4` (по умолчанию), `beam:N`, `greedy`, `layer` |
| `--out-dir <dir>` | Сохранить `scan_request.json` и `host_response.json` |
| `--pretty` | Форматировать JSON запроса/ответа с отступами |
| `--help` | Справка |

Коды возврата: `0` — раскладка получена, `1` — ошибка хоста/ввода-вывода, `2` — ошибка аргументов,
справочника, неизвестный код или нет сканов.

## Справочник `catalog.json`

Справочник статический и лежит в `samples/ScannerPrototype/catalog.json`; его можно заменить своим
через `--catalog`. Структура:

- `pallets` — палеты (по умолчанию две `1200×800×1200`, как в демо);
- `settings` — настройки проверки/склейки чанков (те же, что в демо-запросах);
- `products` — товары: `typeId`, `name`, `barcodes`, `size { width, depth, height }`, `weightGrams`,
  опционально `allowedOrientations` и `tags` (`food`, `water`, `fragile` и т.п. — передаются в запрос
  как есть).

Один товар может иметь несколько кодов; повторный скан создаёт новый экземпляр (`good-mood-01`,
`good-mood-02`, …). Одинаковые `typeId` попадают в `itemTypes` один раз.

### Коды в демо-справочнике

В каталог включены 16 SKU из демо-наборов (12 базовых + 4 сезонных). Для товаров, у которых в
`docs/PACK_SIZES.md` подтверждён EAN, используются реальные EAN; для остальных — явные внутренние
коды `DEMO:<typeId>` (это не настоящие штрихкоды, а удобный способ проверить прототип без сканера).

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

Для всех 16 товаров также работает `DEMO:<typeId>`, например `DEMO:zabka-tray`, `DEMO:szamamm`,
`DEMO:tomcio-cezar`, `DEMO:tomcio-bagietka`, `DEMO:foodini-750`, `DEMO:wycisk`, `DEMO:dobra-karma`,
`DEMO:szamamm-pierogi`, `DEMO:good-mood-winter-cookie` и т.д. Полный список — в `catalog.json`.

## Ограничения прототипа

- Нет интеграции с WMS/ERP, ТСД (DataWedge/Intent), SSCC/GTIN-иерархией паков, печатью этикеток,
  авторизацией, аудитом и офлайн-очередью — это следующие шаги для полноценного складского клиента.
- Справочник статический; размеры/веса взяты из демо-документации (`docs/PACK_SIZES.md`) и являются
  демонстрационными, а не выгрузкой склада.
- Прототип не добавляет весовых или иных складских правил: используются только `tags` из справочника
  и стандартный `RuleSet.Default` движка.
- Godot-демо не меняется; прототип запускается отдельно. При необходимости можно передать
  `--host <path>` или собрать Release-версию хоста.
