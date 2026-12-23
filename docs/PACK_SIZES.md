# Реальные паки продуктов Żabka — основа для боксов

Базовая база продуктов `samples/WebDemo/public/data/sample_request.json` состоит из 24 транспортных паков
двенадцати типов (по 2 экземпляра), привязанных к конкретным SKU Żabka. Паллеты — 2 × 1200×800×1200 мм.
Оставлена одна база продуктов; web-версия использует только её.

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

Все типы базового набора допускают все 6 ориентаций (`allowedOrientations` не ограничены).
У `szamamm` (600×400×400) совпадают стороны 400×400 — на нём проверяется циклический перебор
ориентаций клавишей `R`.

## Проверка

- База продуктов: 24 пака, 804 л (35% двух паллет); `Beam Search (4)` / `SolveDefault`: `Solved`, **24/24**
  (`pallet-a` — 11, `pallet-b` — 13).
- Проверки: `dotnet test` — 168/168; `npm run build` и Node-смоук (`SolveDefault → Solved 24/24`,
  `EvaluateLayout`, `Solve`) в `samples/WebDemo`.
- В HUD web-версии у текущего товара показывается справочный вес (например, `· 19 кг`); на решения
  движка вес не влияет.

## Что можно уточнить дальше

Точные внешние габариты и количество штук в транспортном коробе для конкретных SKU Żabka можно
подтвердить только внутренней спецификацией поставщика/логистики Żabka (в открытом доступе её нет).
Если появятся реальные данные (накладная/спецификация короба), достаточно заменить размеры/вес в
`samples/WebDemo/public/data/sample_request.json` и таблице выше — структура данных и код не изменятся.
