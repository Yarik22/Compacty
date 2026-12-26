# Реальные паки продуктов Żabka и складской ассортимент — основа для боксов

Базовая база продуктов `samples/WebDemo/public/data/sample_request.json` состоит из **70 уникальных
товаров (70 типов, по одному экземпляру в базовом запросе)**: 12 SKU Żabka, 13 складских SKU первого
расширения и 45 новых товаров (25 обычных и **20 малых**), сгруппированных по отделам — хлеб, молочка,
напитки, пиво и снеки, бакалея, кондитерка, бытовая химия, готовая еда/зоотовары. В базовом
(каталожном) запросе — 3 палеты 1200×800×1800 мм, `SolveDefault` решает его 70/70; игровые уровни
используют 1–2 палеты из этой базы.

На уровне один товар может повторяться: экземпляры одного типа идут **подряд** (дубликаты), так как
погрузчик забирает сразу все дубли одного товара. `PickingPlanner` не разрывает такую группу между
чанками, если её суммарный объём помещается в `V_chunk`. Уровни (`src/levels.ts`) задают
последовательность отделов и количество копий каждого товара; в базовом `sample_request.json`
каждый из 70 товаров представлен одним экземпляром.

> **О точности.** Żabka не публикует полные габариты внешних транспортных коробов и число штук в
> коробе для каждого SKU. В таблице ниже разделены:
> - **подтверждённые данные** — размеры/формы розничных упаковок из каталогов производителей упаковки,
>   официальные форматы/вес/объём SKU Żabka;
> - **расчёт короба** — стандартный транспортный короб из каталога производителя упаковки, в который
>   укладывается указанное число розничных упаковок; часть размеров округлена до 10 мм и является
>   оценкой, а не измерением партии Żabka.
>
> **Веса — только справочная информация.** В `sample_request.json` они лежат в поле `weightGrams`
> (вес нетто пака) и показываются в карточке товара рядом с габаритами. Ни ядро, ни хост, ни правила
> не проверяют и не ограничивают вес — критериев по весу нет.

## Конкретные SKU и упаковки

| `typeId` | SKU Żabka | Розничная упаковка (подтверждение) | Содержимое транспортного пака | Вес нетто (инфо) | Внешний размер (Ш×Г×В, мм) | Основа внешнего короба |
|---|---|---|---|---|---|---|
| `zabka-tray` | **Banany 1 kg** (весовые бананы, в т.ч. акции «Banany 1 kg») | Лоток-витрина 400×300×90; в каталоге Galpak прямо указано «Żabka Wymiary: 300x400x90» | Лоток-витрина под фрукты/овощи, ~6 × 1 кг бананов (оценка) | 6 000 г | **400×300×90** | [Galpak](https://galpak.biz.pl/oferta/) — «Żabka 300x400x90» |
| `szamamm` | **Szamamm Kotlet schabowy z kapustą i puree 400 g** (или другой обед Szamamm 400 г) | Лоток cPET 187×137×45 мм ([Cima Pak](https://www.cima-pak.com/assets/media/CiMa-Pak%20CPET%20Trays%20English%202023.pdf), [Foodpack](https://www.foodpack.pl/katalog/Ulotka%20Tacki%20i%20pojemniki%20C-PET.pdf)); блюда Szamamm в cPET-лотках ([Horeca Trends](https://www.horecatrends.pl/trendy/119/zabka_dopieszcza_swoje_dania_obiadowe_chce_dotrzec_do_nowych_klientow,64331.html)) | 48 лотков: 3×2×8 слоёв = 561×274×360 мм | 19 200 г | **600×400×400** | Стандартный короб [Kapak 600×400×400](https://kapak.pl/pl/p/Karton-klapowy-600x400x400-mm-5w-eb-660-g-m2-30-sztuk/1612) |
| `tomcio-cezar` | **Tomcio Paluch Kanapka trójkąt Cezar 205 g** | Коробка для сэндвича 125×125×52/75 мм ([Pakowanko](https://pakowanko.com/opakowania-na-kanapki)); вес 205 г ([Delio](https://delio.com.pl/products/A0005642-kanapka-trojkat-cezar-tomcio-paluch)) | 12 сэндвичей: 3×2×2 = 375×250×110 мм | 2 460 г | **400×300×140** | [Galpak 400×300×140](https://galpak.biz.pl/oferta/) |
| `tomcio-bagietka` | **Tomcio Paluch Bagietka Hot Strips 240 g** | Багет 240 г ([Żabka](https://www.zabka.pl/marki-wlasne/tomcio-paluch)); упаковка ~300×90×70 мм (оценка) | 16 багетов: 2×4×2 = 600×360×140 мм | 3 840 г | **600×400×180** | [Galpak 600×400×180](https://galpak.biz.pl/oferta/) |
| `foodini` | **Foodini Smoothie Energia 250 ml** (EAN 8437027051364; [Żabka](https://www.zabka.pl/marki-wlasne/foodini), [GoodsFrame](https://goodsframe.com/marka/foodini)) | ПЭТ-бутылка 250 мл: дно Ø55 мм, высота с крышкой 163 мм ([Dis-Pack](https://opakowaniakrakow.pl/pl/p/Butelka-plastikowa-250-ml-okragla-200-szt.kart./5075)) | 48 бутылок: 8×6 = 440×330×163 мм, 12 л | 12 600 г | **600×400×175** | [Galpak 600×400×175](https://galpak.biz.pl/oferta/) (короб «14 кг») |
| `foodini-750` | **Foodini 750 ml** (линейка Foodini; формат 750 мл указан на [Żabka Group](https://zabkagroup.com/pl/convenience/foodini) и [Żabka](https://www.zabka.pl/marki-wlasne/foodini)) | Типовая ПЭТ-бутылка 750 мл: Ø75,7×229–231 мм ([Eproplast](https://eproplast.com/en/product-2/eprojuice-750-ml/)) | 12 бутылок: 4×3 = 303×227×230 мм, 9 л | 9 600 г | **400×300×250** | Короб 400×300×250 под европаллету (модуль 400×300) |
| `wycisk` | **Wycisk Lemoniada cytrynowa 400 ml** ([Żabka](https://www.zabka.pl/marki-wlasne/wycisk); 450 г по [Wolt](https://wolt.com/pl/pol/warsaw/venue/zabka-jush-wola/wycisk-lemoniada-cytrynowa-400-ml-itemid-906597183a24ed357fe2c113)) | Круглая ПЭТ-бутылка 400 мл: дно Ø60 мм, высота 196 мм ([Dis-Pack](https://opakowaniakrakow.pl/pl/p/Butelka-PET-okragla-400-ml-100-szt.kart./2297)) | 24 бутылки: 4×3×2 = 240×180×392 мм | 10 800 г | **400×300×400** | Стандартный короб 400×300×400 |
| `dobra-karma` | **Dobra Karma Sałatka z kurczakiem i makaronem orzo 247 g** ([Żabka](https://www.zabka.pl/marki-wlasne/dobra-karma)) | Контейнер 500 мл: 163×125×50 мм ([Tedmark](https://tedmark.pl/products/details/4476/pojemnik_na_salatki_z_nakrywka_pp_500_ml)) | 18 контейнеров: 3×2×3 = 489×250×150 мм | 4 446 г | **600×400×180** | [Galpak 600×400×180](https://galpak.biz.pl/oferta/) |
| `good-mood` | **Good Mood Czekolada mleczna 80 g** (EAN 5903228103162; [GoodsFrame](https://goodsframe.com/produkt/good-mood-czekolada-mleczna-80g/), [Żabka](https://www.zabka.pl/zabka-wprowadza-nowa-marke-wlasna-good-mood)) | Плитка 80 г; типовая упаковка ~160×80×12 мм (оценка формата) | 48 плиток: 2×3×8 = 320×240×96 мм | 3 840 г | **400×300×140** | [Galpak 400×300×140](https://galpak.biz.pl/oferta/) («Kartony zwykłe 6 Kg») |
| `good-mood-bubbly` | **Good Mood Bubbly Maaaxi Czekolada mleczna napowietrzona 150 g** (EAN 5903228103247; [GoodsFrame](https://goodsframe.com/marka/good-mood)) | Плитка 150 г; упаковка ~200×90×20 мм (оценка) | 24 плитки: 2×3×4 = 400×270×80 мм | 3 600 г | **400×300×140** | [Galpak 400×300×140](https://galpak.biz.pl/oferta/) |
| `good-mood-wafel` | **Good Mood Wafel Double Cacao 48 g** (EAN 5201008425757; [GoodsFrame](https://goodsframe.com/produkt/good-mood-wafel-double-cacao-48g)) | Вафля 48 г; упаковка ~140×70×22 мм (оценка) | 48 вафель: 2×4×6 = 280×280×132 мм | 2 304 г | **400×300×140** | [Galpak 400×300×140](https://galpak.biz.pl/oferta/) |
| `szamamm-pierogi` | **Szamamm Pierogi z mięsem 320 g** ([Delio](https://delio.com.pl/products/A0000714-pierogi-z-miesem-szamamm); «w wygodnym kubku») | Стаканчик ~Ø95×70 мм (оценка по формату «kubek» 320 г) | 24 стаканчика: 4×3×2 = 380×285×140 мм | 7 680 г | **400×300×180** | [Galpak 400×300×180](https://galpak.biz.pl/oferta/) |

## 13 складских SKU первого расширения (приближённые реальные размеры)

Габариты и вес этих транспортных коробов — типовые оценки для реальных форматов розничных товаров
(округлены до 10 мм); они не привязаны к конкретной спецификации поставщика.

| `typeId` | Товар | Габариты короба, мм | Вес, г | Объём, л |
|---|---|---|---:|---:|
| `water-pack` | Питьевая вода 1,5 л × 6 | 300×200×330 | 9 200 | 19,8 |
| `milk-pack` | Молоко 1 л × 12 | 400×300×240 | 12 600 | 28,8 |
| `juice-pack` | Сок 1 л × 10 | 360×240×250 | 11 000 | 21,6 |
| `beer-pack` | Пиво 0,5 л × 24 (банки) | 400×300×170 | 13 000 | 20,4 |
| `chips-box` | Чипсы 140 г × 20 | 500×400×300 | 3 200 | 60,0 |
| `coffee-pack` | Кофе 500 г × 12 | 400×300×200 | 6 600 | 24,0 |
| `tea-pack` | Чай × 24 | 400×300×200 | 4 800 | 24,0 |
| `sugar-pack` | Сахар 1 кг × 10 | 400×300×120 | 10 200 | 14,4 |
| `flour-pack` | Мука 1 кг × 10 | 400×300×110 | 10 200 | 13,2 |
| `canned-pack` | Консервы 400 г × 12 | 400×300×150 | 5 600 | 18,0 |
| `detergent-pack` | Стиральный порошок 3 кг × 4 | 400×300×300 | 12 400 | 36,0 |
| `paper-towels` | Бумажные полотенца × 12 | 600×400×350 | 4 800 | 84,0 |
| `pet-food-pack` | Сухой корм 2 кг × 6 | 400×300×350 | 12 400 | 42,0 |

## Новые 45 товаров (25 обычных + 20 малых, звёздочка — малый размер)

| `typeId` | Отдел | Габариты короба, мм | Вес, г | Объём, л |
|---|---|---|---:|---:|
| `bread-classic` | хлеб | 500×350×180 | 6 600 | 31,5 |
| `bread-toast` | хлеб | 500×300×200 | 5 400 | 30,0 |
| `bread-rye` | хлеб | 500×300×200 | 5 500 | 30,0 |
| `bread-rolls` | хлеб | 400×300×200 | 3 200 | 24,0 |
| `baguette-wheat` | хлеб | 600×400×180 | 4 400 | 43,2 |
| `croissant-box` | хлеб | 400×300×180 | 2 000 | 21,6 |
| `pita-pack` | хлеб | 400×300×150 | 2 500 | 18,0 |
| `kefir-pack` | молочка | 400×300×240 | 12 600 | 28,8 |
| `yogurt-pack` | молочка | 400×300×180 | 4 200 | 21,6 |
| `cheese-pack` | молочка | 400×300×120 | 4 400 | 14,4 |
| `butter-pack` | молочка | 400×300×100 | 4 200 | 12,0 |
| `cottage-cheese` | молочка | 400×300×120 | 5 500 | 14,4 |
| `sour-cream` | молочка | 400×300×120 | 4 400 | 14,4 |
| `milk-small` * | молочка | 300×200×180 | 6 400 | 10,8 |
| `butter-small` * | молочка | 300×200×120 | 3 200 | 7,2 |
| `sparkling-water` | напитки | 300×200×330 | 9 300 | 19,8 |
| `cola-pack` | напитки | 300×200×330 | 9 400 | 19,8 |
| `energy-small` * | напитки | 300×200×150 | 6 800 | 9,0 |
| `mineral-water-small` * | напитки | 300×200×220 | 12 800 | 13,2 |
| `juice-small` * | напитки | 300×200×150 | 5 200 | 9,0 |
| `beer-bottle-pack` | пиво/снеки | 400×300×280 | 8 400 | 33,6 |
| `beer-light-pack` | пиво/снеки | 400×300×170 | 12 600 | 20,4 |
| `beer-small` * | пиво/снеки | 300×200×150 | 6 500 | 9,0 |
| `chips-small` * | пиво/снеки | 300×200×200 | 1 600 | 12,0 |
| `nuts-small` * | пиво/снеки | 300×200×150 | 2 200 | 9,0 |
| `crackers-small` * | пиво/снеки | 300×200×160 | 1 800 | 9,6 |
| `pasta-pack` | бакалея | 400×300×180 | 10 200 | 21,6 |
| `rice-pack` | бакалея | 400×300×140 | 10 200 | 16,8 |
| `oil-pack` | бакалея | 300×200×300 | 5 800 | 18,0 |
| `oats-pack` | бакалея | 400×300×180 | 6 400 | 21,6 |
| `spice-small` * | бакалея | 300×200×150 | 2 400 | 9,0 |
| `tea-small` * | бакалея | 300×200×180 | 1 800 | 10,8 |
| `bouillon-small` * | бакалея | 300×200×150 | 2 000 | 9,0 |
| `cookies-small` * | кондитерка | 300×200×150 | 1 900 | 9,0 |
| `wafer-small` * | кондитерка | 300×200×150 | 2 100 | 9,0 |
| `marshmallow-pack` | кондитерка | 400×300×200 | 4 200 | 24,0 |
| `halva-pack` | кондитерка | 400×300×180 | 6 200 | 21,6 |
| `candy-small` * | кондитерка | 300×200×150 | 3 000 | 9,0 |
| `lollipop-small` * | кондитерка | 300×200×200 | 1 800 | 12,0 |
| `chocolate-small` * | кондитерка | 300×200×120 | 2 400 | 7,2 |
| `toilet-paper` | бытовая химия | 600×400×300 | 4 800 | 72,0 |
| `dish-soap` | бытовая химия | 400×300×250 | 12 600 | 30,0 |
| `sponges-small` * | бытовая химия | 300×200×180 | 1 500 | 10,8 |
| `soap-small` * | бытовая химия | 300×200×160 | 4 200 | 9,6 |
| `toothpaste-small` * | бытовая химия | 300×200×180 | 4 400 | 10,8 |

## Дополнительные найденные данные (для будущих SKU/наборов)

| SKU/бренд | Подтверждённые данные | Источник |
|---|---|---|
| Żabka — фрукты/овощи | Картон с маркировкой заказчика «Żabka»: 300×400×90 мм | [Galpak](https://galpak.biz.pl/oferta/) |
| Banany 1 kg | SKU продаётся в Żabka (акции «Banany 1 kg»); вес 1 кг | [Gazetki.pl](https://www.gazetki.pl/oferty/banany/zabka), [Gazetka Żabka](https://gazetka.zabka.pl/gazetka-spozywcza-49-50-2026/page/6-7) |
| Tomcio Paluch | Сэндвичи/багеты 110–250 г; стандартные коробки для сэндвичей 125×125×52/75 мм | [Żabka](https://www.zabka.pl/marki-wlasne/tomcio-paluch), [Pakowanko](https://pakowanko.com/opakowania-na-kanapki) |
| Tomcio Paluch — Kanapka trójkąt Cezar | 205 г | [Delio](https://delio.com.pl/products/A0005642-kanapka-trojkat-cezar-tomcio-paluch) |
| Szamamm — ассортимент | Готовые блюда 320–500 г (пюре/паста/котлеты 400 г, пельмени 320 г, супы 380–500 г); лотки cPET, стаканчики | [Żabka](https://www.zabka.pl/marki-wlasne/szamamm), [Delio](https://delio.com.pl/products/A0000714-pierogi-z-miesem-szamamm) |
| Szamamm — Grilowany filet z kurczaka z warzywami High Protein | 400 г | [Delio](https://delio.com.pl/products/A0024676-grilowany-filet-z-kurczaka-z-warzywami-high-protein-szamamm) |
| Foodini | 250 мл (5 вкусов, EAN 8437027051364 и др.) и 750 мл; ПЭТ-бутылки из rPET | [GoodsFrame](https://goodsframe.com/marka/foodini), [Żabka](https://www.zabka.pl/marki-wlasne/foodini) |
| Foodini 750 мл (типовая бутылка) | 750 мл ПЭТ: Ø75,7×229–231 мм | [Eproplast](https://eproplast.com/en/product-2/eprojuice-750-ml/) |
| Wycisk | Соки 250/750 мл, лимонады 400 мл; 400 мл — 450 г | [Żabka](https://www.zabka.pl/marki-wlasne/wycisk), [Wolt](https://wolt.com/pl/pol/warsaw/venue/zabka-jush-wola/wycisk-lemoniada-cytrynowa-400-ml-itemid-906597183a24ed357fe2c113) |
| Dobra Karma | Салаты/ланчбоксы 190–300 г (орзо с курицей 247 г, High Protein 300 г, мак-н-чиз 237 г) | [Żabka](https://www.zabka.pl/marki-wlasne/dobra-karma), [GoodsFrame](https://goodsframe.com/produkt/salatka-high-protein-z-kurczakiem-w-stylu-azjatyckim-dobra-karma-300g) |
| Good Mood | Шоколад 75–80 г (молочный/белый 80 г), Bubbly 75/150 г, вафли 48 г, десерты/муссы 100 г, снеки 100–120 г | [Zabka — пресс-релиз Good Mood](https://www.zabka.pl/zabka-wprowadza-nowa-marke-wlasna-good-mood), [GoodsFrame](https://goodsframe.com/marka/good-mood) |
| Стандартные короба | 400×300×300 и 600×400×400 (5-слойный EB) | [Kapak 400×300×300](https://kapak.pl/pl/p/Karton-klapowy-400x300x300-mm-5W-EB-600-gm2-60-szt./1553), [Kapak 600×400×400](https://kapak.pl/pl/p/Karton-klapowy-600x400x400-mm-5w-eb-660-g-m2-30-sztuk/1612) |

Все 70 типов базового набора допускают все 6 ориентаций (`allowedOrientations` не ограничены).
У `szamamm` (600×400×400) совпадают стороны 400×400 — на нём проверяется циклический перебор
ориентаций клавишей `R`.

## Теги каталога (ADR-078)

В `samples/WebDemo/public/data/sample_request.json` проставлены теги, соответствующие правилам
`RuleSet.Default` (и плашке ограничений в HUD, ADR-077):

| Тег | Правило ядра | Типы товаров |
|---|---|---|
| `food` | `NoStackOnTaggedRule("food")` — сверху ничего нельзя ставить | `tomcio-cezar`, `tomcio-bagietka`, `croissant-box`, `butter-pack`, `cottage-cheese`, `sour-cream` |
| `water` | `NoStackOnSameTagRule("water")` — нельзя ставить `water` на `water` | `water-pack`, `sparkling-water`, `mineral-water-small` |
| `fragile` | `UprightTaggedOrientationRule("fragile")` — только `WDH`/`DWH` | `beer-bottle-pack`, `chips-box`, `chips-small` |

Остальные 58 типов без тегов. Разметка `food` ограничена мягкими/готовыми продуктами: тег `food`
на крупных товарах ранних чанков (например, `zabka-tray`, `dobra-karma`, `szamamm`,
`szamamm-pierogi`, `bread-rolls`) делает соответствующие уровни невыполнимыми по площади/объёму
или ломает пороги V1 (подробнее — ADR-078 в `docs/DECISIONS.md`). Теги влияют только на правила
размещения и отображение ограничений; метрики, JSON-контракт и веса не меняются.

## Проверка

- База продуктов: 70 уникальных товаров (70 типов), 1 626,3 л; каталожный запрос с 3 палетами
  1200×800×1800 — `Beam Search (4)` / `SolveDefault`: `Solved`, **70/70** (pallet-a 21, pallet-b 29,
  pallet-c 20), 6 чанков.
- Уровни `WebDemo` (9 шт., 1–2 палеты, отделы от хлеба до центрального склада):
  «Хлебный отдел» 10/10 (1 палета), «Молочный отдел» 16/16 (1), «Отдел напитков» 24/24 (1),
  «Пиво и снеки» 32/32 (1), «Бакалея» 44/44 (2), «Кондитерский отдел» 60/60 (2), «Бытовая химия»
  80/80 (2), «Вечерний заказ» 108/108 (2), «Центральный склад» 150/150 (2); все решаются
  `SolveDefault`; дубликаты внутри уровня идут подряд и не разрываются между чанками, если
  помещаются в `V_chunk`.
- Проверки: `dotnet test` — 170/170 (включая 2 теста группировки дубликатов в `PickingTests`);
  `npm run build` и Node-смоук (`SolveDefault → Solved` для базы/уровней, `EvaluateLayout`) в
  `samples/WebDemo`.
- В HUD web-версии у текущего товара показывается справочный вес (например, `· 19 кг`); на решения
  движка вес не влияет.

## Что можно уточнить дальше

Точные внешние габариты и количество штук в транспортном коробе для конкретных SKU Żabka можно
подтвердить только внутренней спецификацией поставщика/логистики Żabka (в открытом доступе её нет);
для 58 складских SKU (13 из первого расширения и 45 новых) размеры также являются типовыми оценками.
Если появятся реальные данные (накладная/спецификация короба), достаточно заменить размеры/вес в
`samples/WebDemo/public/data/sample_request.json` и таблице выше — структура данных и код не изменятся.
