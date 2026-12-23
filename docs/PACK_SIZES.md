# Реальные паки продуктов Żabka — основа для боксов демо

Базовый демо-набор `samples/GodotDemo/data/sample_request.json` состоит из 24 транспортных паков
двенадцати типов (по 2 экземпляра), привязанных к конкретным SKU Żabka. Дополнительно есть четыре
сезонных набора (`seasonal_winter.json`, `seasonal_spring.json`, `seasonal_summer.json`,
`seasonal_autumn.json`) по 16 паков восьми уникальных сезонных типов: **8 уникальных SKU на сезон,
всего 32 уникальных сезонных SKU** (без базовых якорей и без повторов между сезонами); демо
автоматически выбирает сезонный набор по месяцу. Паллеты (2 × 1200×800×1200 мм) и настройки проверки
во всех наборах одинаковые.

> **О точности.** Żabka не публикует полные габариты внешних транспортных коробов и число штук в
> коробе для каждого SKU. В таблицах ниже разделены:
> - **подтверждённые данные** — размеры/формы розничных упаковок из каталогов производителей упаковки,
>   официальные форматы/вес/объём SKU Żabka;
> - **расчёт короба** — стандартный транспортный короб из каталога производителя упаковки, в который
>   укладывается указанное число розничных упаковок; часть размеров округлена до 10 мм и является
>   оценкой, а не измерением партии Żabka.
>
> **Веса — только справочная информация.** Во всех наборах (`sample_request.json`, `seasonal_*.json`)
> они лежат в поле `weightGrams` (вес нетто пака) и показываются в HUD рядом с габаритами. Ни ядро,
> ни хост, ни правила демо не проверяют и не ограничивают вес — критериев по весу нет.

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

## Уникальные сезонные SKU

В каждом сезонном наборе все 8 типов уникальны для сезона и не повторяются между сезонами (32
уникальных сезонных SKU). Все веса — справочные, критериев по весу нет; часть весов/упаковок —
расчётная оценка (помечено в колонке).

| `typeId` | Сезон | SKU Żabka | Подтверждённые данные | Содержимое транспортного пака (расчёт) | Вес нетто (инфо) | Внешний размер (Ш×Г×В, мм) |
|---|---|---|---|---|---|---|
| `szamamm-pierogi-swiateczne` | зима | **Szamamm Świąteczne pierogi z kapustą i grzybami 320 g** | 320 г; «kubek» ([Listapromek](https://listapromek.pl/produkty/17290-swiateczne-pierogi-z-kapusta-i-grzybami-szamamm), [Miejscownik](https://miejscownik.pl/blog/zabka-swiateczne-pierogi-zupa-grzybowa-pancakes-piernikowe-szamamm-czwartki-6-99-zl-do-kiedy)) | 24 стаканчика 4×3×2 = 380×285×140 мм (стакан ~Ø95×70, оценка) | 7 680 г | **400×300×180** |
| `szamamm-zupa-grzybowa` | зима | **Szamamm Zupa grzybowa z makaronem** (с подберёзовиками и боровиками) 380 g | 380 г ([Miejscownik](https://miejscownik.pl/blog/zabka-swiateczne-pierogi-zupa-grzybowa-pancakes-piernikowe-szamamm-czwartki-6-99-zl-do-kiedy), [gazetka 51–52/2026](https://gazetka.zabka.pl/gazetka-promocyjna-51-52-2026/page/4-5)) | 24 стаканчика 4×3×2 = 380×285×140 мм (стакан ~Ø95×70, оценка) | 9 120 г | **400×300×180** |
| `szamamm-piernikowe-pancakes` | зима | **Szamamm Świąteczne pancakes piernikowe z powidłami śliwkowymi 180 g** | 180 г ([Miejscownik](https://miejscownik.pl/blog/zabka-swiateczne-pierogi-zupa-grzybowa-pancakes-piernikowe-szamamm-czwartki-6-99-zl-do-kiedy)) | 12 упаковок 2×2×3 = 380×240×105 мм (упаковка ~190×120×35, оценка) | 2 160 г | **400×300×140** |
| `good-mood-winter-cookie` | зима | **Good Mood Winter Spice Cookie / Kruche ciastko z kremem z herbatnikami karmelizowanymi 90 g** (EAN 5904310528009) | 90 г ([GoodsFrame](https://goodsframe.com/produkt/good-mood-winter-spice-cookie-kruche-ciastko-z-kremem-z-herbatnikami-karmelizowanymi-90g/), [Fitatu](https://www.fitatu.com/catalog/pl/winter-spice-cookie--149900061)) | 36 упаковок 3×3×4 = 330×240×120 мм (~110×80×30, оценка) | 3 240 г | **400×300×140** |
| `szamamm-zupa-po-zboju` | зима | **Szamamm Zupa Po Zbóju z ziemniakami i wędzonym boczkiem 500 g** | 500 г ([gazetki.pl](https://www.gazetki.pl/oferty/zupa/zabka)); линейка «Po Zbóju» ([Żabka](https://www.zabka.pl/pyszna-i-sycaca-odpowiedz-na-zime-limitowane-produkty-po-zboju-w-zabce/)) | 24 стаканчика 4×3×2 = 400×300×160 мм (стакан ~Ø100×80, оценка) | 12 000 г | **400×300×180** |
| `szamamm-pierogi-po-zboju` | зима | **Szamamm Pierogi Po Zbóju** (wędzony twaróg, bryndza, ziemniaki, boczek) | линейка «Po Zbóju» ([Żabka](https://www.zabka.pl/pyszna-i-sycaca-odpowiedz-na-zime-limitowane-produkty-po-zboju-w-zabce/)); вес не опубликован — оценка 320 г (формат pierogi «kubek») | 24 стаканчика 4×3×2 = 380×285×140 мм (~Ø95×70, оценка) | 7 680 г | **400×300×180** |
| `tomcio-bagietka-po-zboju` | зима | **Tomcio Paluch Bagietka Po Zbóju** (kurczak, cztery sery, sos BBQ) | линейка «Po Zbóju» ([Żabka](https://www.zabka.pl/pyszna-i-sycaca-odpowiedz-na-zime-limitowane-produkty-po-zboju-w-zabce/)); формат багета 210–255 г ([gazetka](https://listapromek.pl/gazetki/zabka/6/8)), оценка 240 г | 16 багетов 2×4×2 = 600×360×140 мм (~300×90×70, оценка) | 3 840 г | **600×400×180** |
| `dobra-karma-salatka-po-zboju` | зима | **Dobra Karma Sałatka Po Zbóju** (wędzony ser, boczek, żurawina, dressing) | линейка «Po Zbóju» ([Żabka](https://www.zabka.pl/pyszna-i-sycaca-odpowiedz-na-zime-limitowane-produkty-po-zboju-w-zabce/)); вес не опубликован — оценка 190 г (формат lunchbox 190–300 г) | 18 контейнеров 3×2×3 = 489×250×150 мм (500 мл 163×125×50, [Tedmark](https://tedmark.pl/products/details/4476/pojemnik_na_salatki_z_nakrywka_pp_500_ml)) | 3 420 г | **600×400×180** |
| `tomcio-wielkanocna` | весна | **Tomcio Paluch Kanapka Trójkąt Wielkanocna** (ветчина, яйцо, хреновый соус) | 180–210 г ([gazetki.pl](https://www.gazetki.pl/oferty/kanapka/zabka), [Listapromek](https://listapromek.pl/produkty/745-kanapki-trojkat-rozne-rodzaje-tomcio-paluch)); [акция Żabka 2026](https://www.facebook.com/zabkapolska/posts/pfbid02mn1RxDZdfzR6ujgDs6UhNPRZxbqHCwQRpYTZXus3Y6F3b7wYYxjjPkRfU3kWuDEVtL); коробка сэндвича 125×125×52/75 ([Pakowanko](https://pakowanko.com/opakowania-na-kanapki)) | 12 сэндвичей 3×2×2 = 375×250×110 мм; вес 12×190 г (оценка 190 г) | 2 280 г | **400×300×140** |
| `szamamm-zurek` | весна | **Szamamm Żurek** (z boczkiem i białą kiełbasą) 380 g | 380 г ([Newseria](https://biznes.newseria.pl/biuro-prasowe/smaki-wielkanocy-w-zabce,b549298546), [Facebook Żabka 2026](https://www.facebook.com/zabkapolska/posts/pfbid02mn1RxDZdfzR6ujgDs6UhNPRZxbqHCwQRpYTZXus3Y6F3b7wYYxjjPkRfU3kWuDEVtL)) | 24 стаканчика 4×3×2 = 380×285×140 мм (стакан ~Ø95×70, оценка) | 9 120 г | **400×300×180** |
| `szamamm-mini-pancakes-cytrynowe` | весна | **Szamamm Mini pancakes a'la babka cytrynowa** | продукт сезонной пасхальной линейки ([Facebook Żabka 2026](https://www.facebook.com/zabkapolska/posts/pfbid02mn1RxDZdfzR6ujgDs6UhNPRZxbqHCwQRpYTZXus3Y6F3b7wYYxjjPkRfU3kWuDEVtL), [Dine4Fit](https://www.dine4fit.pl/produkty/mini-pancakes-ala-babka-cytrynowa-z-cukrem-pudrem-szam-amm)); вес не опубликован — оценка 180 г (формат pancakes 180–200 г) | 12 упаковок 2×2×3 = 380×240×105 мм (упаковка ~190×120×35, оценка) | 2 160 г | **400×300×140** |
| `szamamm-high-protein` | весна | **Szamamm Grilowany filet z kurczaka z warzywami High Protein 400 g** | 400 г ([Delio](https://delio.com.pl/products/A0024676-grilowany-filet-z-kurczaka-z-warzywami-high-protein-szamamm), [Wolt](https://wolt.com/pl/pol/warsaw/venue/zabka-jush-zoliborz/grilowany-filet-z-kurczaka-z-warzywami-high-protein-szamamm-400-g-itemid-fd17348430558aa1d3099526)) | 24 контейнера 3×2×4 = 489×250×200 мм (контейнер 500 мл 163×125×50, [Tedmark](https://tedmark.pl/products/details/4476/pojemnik_na_salatki_z_nakrywka_pp_500_ml)) | 9 600 г | **600×400×250** |
| `tomcio-kajzerka` | весна | **Tomcio Paluch Kajzerka pszenno-orkiszowa z twarożkiem** (ogórek, rzodkiewka, sałata, szczypiorek) | 142 г ([Fitatu](https://www.fitatu.com/catalog/pl/kajzerka-pszenno-orkiszowa-z-twarozkiem-tomcio-paluch--149216298)); новинка 30.09.2026 ([Żabka](https://www.zabka.pl/prawie-48-mln-kanapek-sprzedanych-w-zabce-siec-rozszerza-oferte-o-kolejne-nowosci)) | 12 кайзерок 3×2×2 = 390×260×140 мм (~130×130×70, оценка) | 1 704 г | **400×300×180** |
| `foodini-antoksydacja` | весна | **Foodini Smoothie Antyoksydacja 250 ml** (EAN 8437027051333) | 250 мл ([GoodsFrame](https://goodsframe.com/produkt/foodini-smoothie-antyoksydacja-250ml/)) | 48 бутылок 8×6 = 440×330×163 мм (Ø55×163, [Dis-Pack](https://opakowaniakrakow.pl/pl/p/Butelka-plastikowa-250-ml-okragla-200-szt.kart./5075)); вес ~12 600 г (оценка) | 12 600 г | **600×400×175** |
| `wycisk-sok-grejpfrutowy` | весна | **Wycisk Sok grejpfrutowy 250 ml** | 250 мл ([Żabka Wycisk](https://www.zabka.pl/marki-wlasne/wycisk)) | 48 бутылок 8×6 = 440×330×163 мм (Ø55×163, оценка по ПЭТ 250 мл); вес ~12 600 г (оценка) | 12 600 г | **600×400×175** |
| `dobra-karma-high-protein` | весна | **Dobra Karma Sałatka High Protein z kurczakiem w stylu azjatyckim 300 g** | 300 г ([GoodsFrame](https://goodsframe.com/produkt/salatka-high-protein-z-kurczakiem-w-stylu-azjatyckim-dobra-karma-300g)) | 18 контейнеров 3×2×3 = 489×250×150 мм (500 мл 163×125×50, [Tedmark](https://tedmark.pl/products/details/4476/pojemnik_na_salatki_z_nakrywka_pp_500_ml)) | 5 400 г | **600×400×180** |
| `good-mood-smoothie` | лето | **Good Mood Smoothie mango-marakuja / ananas-kokos 250 ml** | 250 мл ([Żabka 01.07.2026](https://www.zabka.pl/dobry-nastroj-na-wakacje-good-mood-od-zabki-z-nowosciami-na-lato), [Good Mood](https://www.zabka.pl/marki-wlasne/good-mood)) | 48 бутылок 8×6 = 440×330×163 мм (бутылка Ø55×163, [Dis-Pack](https://opakowaniakrakow.pl/pl/p/Butelka-plastikowa-250-ml-okragla-200-szt.kart./5075)); вес ~48×250 мл ≈ 12 600 г (оценка) | 12 600 г | **600×400×175** |
| `good-mood-lody-plombir` | лето | **Good Mood Lody Plombir** (z galaretkami owocowymi / piankami marshmallow) 150 ml | 150 мл ([gazetki.pl](https://www.gazetki.pl/sklepy/zabka/oferty/lody-plombir-good-mood-z-galaretkami-promocja-65541813), [Żabka 01.07.2026](https://www.zabka.pl/dobry-nastroj-na-wakacje-good-mood-od-zabki-z-nowosciami-na-lato)) | 24 стаканчика 4×3×2 = 300×225×120 мм (стакан ~Ø75×60, оценка); вес ~80 г × 24 (оценка по аналогам 150 мл 70–80 г: [Khladoprom](https://www.khladoprom.com/pl/khladik), [Fitatu](https://www.fitatu.com/catalog/pl/lody-plombir--67623463)) | 1 920 г | **400×300×180** |
| `good-mood-kulki-ryzowe` | лето | **Good Mood Kulki Ryżowe Mango / Malina 100 g** | 100 г ([GoodsFrame Mango](https://goodsframe.com/produkt/good-mood-kulki-ryzowe-mango-100g/), [Malina](https://goodsframe.com/produkt/good-mood-kulki-ryzowe-malina-100g/), [Fitatu](https://www.fitatu.com/catalog/pl/kulki-ryzowe-mango-good-mood--145990800)) | 24 пакета 2×3×4 = 280×255×120 мм (~140×85×30, оценка) | 2 400 г | **400×300×140** |
| `good-mood-deser` | лето | **Good Mood Deser o smaku orzecha laskowego i czekolady mlecznej 100 g** | 100 г, саше с носиком ([GoodsFrame](https://goodsframe.com/produkt/good-mood-deser-orzech-laskowy-czekolada-mleczna-100g), [Listapromek](https://listapromek.pl/produkty/6850-deser-good-mood-o-smaku-orzecha-laskowego-i-czekolady-mlecznej-good-mood)) | 48 саше 2×3×8 = 220×240×240 мм (~110×80×30, оценка) | 4 800 г | **400×300×250** |
| `good-mood-lod-bez-laktozy` | лето | **Good Mood Lód o smaku śmietankowym bez laktozy 100 ml / 56 g** (EAN 5902533426546) | 56 г / 100 мл ([GoodsFrame](https://goodsframe.com/produkt/good-mood-lod-o-smaku-smietankowym-bez-laktozy-56g-100ml/)) | 24 упаковки 4×3×2 = 300×225×120 мм (~75×60, оценка) | 1 344 г | **400×300×180** |
| `wycisk-lemoniada-black-tea` | лето | **Wycisk Lemoniada black tea 400 ml** | 400 мл ([Żabka Wycisk](https://www.zabka.pl/marki-wlasne/wycisk)) | 24 бутылки 4×3×2 = 240×180×392 мм (Ø60×196, [Dis-Pack](https://opakowaniakrakow.pl/pl/p/Butelka-PET-okragla-400-ml-100-szt.kart./2297)); вес 24×450 г (оценка) | 10 800 г | **400×300×400** |
| `dobra-karma-salatka-tunczyk` | лето | **Dobra Karma Sałatka z tuńczykiem i makaronem orzo** | продукт «Porcja dobrego!» ([Żabka](https://www.zabka.pl/trwa-akcja-sprobuj-dobrego-w-zabce/)); вес не опубликован — оценка 250 г | 18 контейнеров 3×2×3 = 489×250×150 мм (500 мл 163×125×50, [Tedmark](https://tedmark.pl/products/details/4476/pojemnik_na_salatki_z_nakrywka_pp_500_ml)) | 4 500 г | **600×400×180** |
| `wycisk-sok-pomaranczowy-750` | лето | **Wycisk Sok pomarańczowy 750 ml** | 750 мл ([Żabka Wycisk](https://www.zabka.pl/marki-wlasne/wycisk)) | 12 бутылок 4×3 = 360×270×240 мм (~Ø80×240, оценка); вес 12×780 г ≈ 9 360 г (оценка) | 9 360 г | **400×300×250** |
| `szamamm-korean-chicken` | осень | **Szamamm Makaron Korean Chicken ze stripsami z kurczaka i sosem** 410 g | 410 г ([Miejscownik 18.11.2026](https://miejscownik.pl/blog/zabka-korean-chicken-swiateczne-pierogi-szamamm-obiady-czwartkowe-7-99)) | 24 лотка 3×2×4 = 561×274×180 мм (лоток cPET 187×137×45, [Cima Pak](https://www.cima-pak.com/assets/media/CiMa-Pak%20CPET%20Trays%20English%202023.pdf), оценка формата) | 9 840 г | **600×400×250** |
| `szamamm-zupa-hiszpanska` | осень | **Szamamm Zupa w stylu hiszpańskim z chorizo** 450 g | 450 г ([gazetki.pl](https://www.gazetki.pl/oferty/szamamm), [Listapromek](https://listapromek.pl/produkty/6822-zupa-w-stylu-hiszpanskim-z-chorizo-szamamm), [Fitatu](https://www.fitatu.com/catalog/pl/hiszpanska-zupa-z-chorizo-i-soczewica--101385347)) | 24 стаканчика 4×3×2 = 400×300×160 мм (стакан ~Ø100×80, оценка) | 10 800 г | **400×300×180** |
| `szamamm-pancakes-marcinskie` | осень | **Szamamm Pancakes Marcińskie z białym makiem, orzechami włoskimi i sosem z białą czekoladą 180 g** | 180 г ([gazetki.pl](https://www.gazetki.pl/sklepy/zabka/oferty/pancakes-marcinskie-szamamm-z-bialym-makiem-orzechami-wloskimi-i-sosem-z-biala-czekolada-promocja-70272020), [Miejscownik](https://miejscownik.pl/blog/zabka-korean-chicken-swiateczne-pierogi-szamamm-obiady-czwartkowe-7-99)) | 12 упаковок 2×2×3 = 380×240×105 мм (упаковка ~190×120×35, оценка) | 2 160 г | **400×300×140** |
| `foodini-odpornosc` | осень | **Foodini Odporność 250 ml** (EAN 8437010580109) | 250 мл, EAN ([GoodsFrame](https://goodsframe.com/produkt/foodini-odpornosc-250ml/), [Żabka Foodini](https://www.zabka.pl/marki-wlasne/foodini)); «jesienny Foodini Odporność» ([Żabka](https://www.zabka.pl/pysznie-i-zdrowo-jak-w-domu-zabka-stawia-na-jakosc-dan-gotowych)) | 48 бутылок 8×6 = 440×330×163 мм (Ø55×163, [Dis-Pack](https://opakowaniakrakow.pl/pl/p/Butelka-plastikowa-250-ml-okragla-200-szt.kart./5075)); вес ~12 600 г (оценка) | 12 600 г | **600×400×175** |
| `szamamm-zupa-pumpkin-spice` | осень | **Szamamm Zupa Pumpkin Spice z pestkami dyni 450 g** | 450 г ([GoodsFrame](https://goodsframe.com/marka/szamamm/), [Listapromek](https://listapromek.pl/gazetki/zabka/6/48), [Nowalijka](https://nowalijka.pl/author/agnieszka.zielinska/)) | 24 стаканчика 4×3×2 = 400×300×160 мм (Ø100×80, оценка) | 10 800 г | **400×300×180** |
| `dobra-karma-salatka-dynia` | осень | **Dobra Karma Sałatka z kurczakiem i dynią 190 g** | 190 г ([Żabka](https://www.zabka.pl/)) | 18 контейнеров 3×2×3 = 489×250×150 мм (500 мл 163×125×50, [Tedmark](https://tedmark.pl/products/details/4476/pojemnik_na_salatki_z_nakrywka_pp_500_ml)) | 3 420 г | **600×400×180** |
| `tomcio-wrap-cezar` | осень | **Tomcio Paluch Wrap Cezar 185 g** (kurczak, bekon, sałata, sos Cezar) | 185 г ([gazetki.pl](https://www.gazetki.pl/oferty/paluch/zabka)); новинка 30.09.2026 ([Żabka](https://www.zabka.pl/prawie-48-mln-kanapek-sprzedanych-w-zabce-siec-rozszerza-oferte-o-kolejne-nowosci)) | 24 ролла (wrap) 2×3×4 = 380×285×220 мм (~190×95×55, оценка) | 4 440 г | **400×300×250** |
| `tomcio-bulka-klos` | осень | **Tomcio Paluch Bułka Kłos z kurczakiem** | новинка 30.09.2026 ([Żabka](https://www.zabka.pl/prawie-48-mln-kanapek-sprzedanych-w-zabce-siec-rozszerza-oferte-o-kolejne-nowosci)); вес не опубликован — оценка 180 г | 12 булок 3×2×2 = 390×260×140 мм (~130×130×70, оценка) | 2 160 г | **400×300×180** |

Все типы во всех наборах допускают все 6 ориентаций (`allowedOrientations` не ограничены), чтобы
`Q/E` и `Shift+Q/E` работали на каждом предмете. У `szamamm` (600×400×400) и в базовом наборе
совпадают стороны 400×400 — это проверяет fallback поворотов (ADR-031): `Q/E` переводят его в
`400×400×600` и т.п.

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

## Сезонные наборы (автовыбор по месяцу)

Демо при запуске выбирает сезонный набор по текущему месяцу (`_demo_request_for_current_date`); если
файл сезона недоступен, используется базовый `sample_request.json` с ключом рекорда `demo`. У каждого
сезона свой ключ рекорда, поэтому рекорды по сезонам хранятся отдельно.

В каждом сезоне 8 типов × 2 = 16 паков, и **все 8 типов уникальны для сезона** (не повторяются между
сезонами; всего 32 уникальных сезонных SKU, базовых якорей в сезонных наборах нет).

| Файл | Месяцы | Ключ рекорда | 8 уникальных сезонных SKU | Объём | `Beam Search (4)` |
|---|---|---|---|---|---|
| `seasonal_winter.json` | дек, янв, фев | `seasonal-winter` | `szamamm-pierogi-swiateczne`, `szamamm-zupa-grzybowa`, `szamamm-piernikowe-pancakes`, `good-mood-winter-cookie`, `szamamm-zupa-po-zboju`, `szamamm-pierogi-po-zboju`, `tomcio-bagietka-po-zboju`, `dobra-karma-salatka-po-zboju` | 412,8 л | `Solved`, 16/16 (8 + 8) |
| `seasonal_spring.json` | мар, апр, май | `seasonal-spring` | `tomcio-wielkanocna`, `szamamm-zurek`, `szamamm-mini-pancakes-cytrynowe`, `szamamm-high-protein`, `tomcio-kajzerka`, `foodini-antoksydacja`, `wycisk-sok-grejpfrutowy`, `dobra-karma-high-protein` | 528,0 л | `Solved`, 16/16 (8 + 8) |
| `seasonal_summer.json` | июн, июл, авг | `seasonal-summer` | `good-mood-smoothie`, `good-mood-lody-plombir`, `good-mood-kulki-ryzowe`, `good-mood-deser`, `good-mood-lod-bez-laktozy`, `wycisk-lemoniada-black-tea`, `dobra-karma-salatka-tunczyk`, `wycisk-sok-pomaranczowy-750` | 506,4 л | `Solved`, 16/16 (8 + 8) |
| `seasonal_autumn.json` | сен, окт, ноя | `seasonal-autumn` | `szamamm-korean-chicken`, `szamamm-zupa-hiszpanska`, `szamamm-pancakes-marcinskie`, `foodini-odpornosc`, `szamamm-zupa-pumpkin-spice`, `dobra-karma-salatka-dynia`, `tomcio-wrap-cezar`, `tomcio-bulka-klos` | 513,6 л | `Solved`, 16/16 (9 + 7) |

## Проверка

- Базовый набор: 24 пака, 804 л (35% двух паллет); `Beam Search (4)`: `Solved`, **24/24**
  (`pallet-a` — 11, `pallet-b` — 13).
- Сезонные наборы: по 16 паков, все решены `Beam Search (4)` — 16/16 (см. таблицу выше); 32 уникальных
  сезонных SKU (по 8 на сезон, без базовых якорей и без повторов между сезонами).
- `COMPACTY_AUTOTEST=1` проходит (`MANUAL_OK`/`OK`); в декабре автозагружается зимний набор.
- Временный headless-тест проверил загрузку всех наборов через хост, 8 уникальных типов в каждом
  сезоне, отсутствие базовых якорей и повторов уникальных SKU между сезонами, веса в HUD и то, что
  первый товар каждого набора помещается в начало координат.
- В HUD у текущего товара показывается справочный вес (например, `· 19.2 кг`); на решения движка вес
  не влияет.

## Что можно уточнить дальше

Точные внешние габариты и количество штук в транспортном коробе для конкретных SKU Żabka можно
подтвердить только внутренней спецификацией поставщика/логистики Żabka (в открытом доступе её нет).
Если появятся реальные данные (накладная/спецификация короба), достаточно заменить размеры/вес в
`sample_request.json`/`seasonal_*.json` и таблице выше — структура наборов и код демо не изменятся.
