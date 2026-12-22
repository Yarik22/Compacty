# Compacty Godot Demo

Демо-интеграция движка палетизации `Compacty` со стандартным Godot (4.7.x, GDScript) через sidecar-хост.

## Как это работает

1. Godot-проект читает JSON-запрос выбранного пресета из `res://data/` (`sample_request.json`, `homogeneous.json` или `restricted.json`).
2. GDScript-клиент (`scripts/palletization_client.gd`) запускает `Compacty.Palletization.Host` как отдельный процесс.
3. Хост считает раскладку через `Compacty.Palletization` и пишет JSON-ответ.
4. `scripts/main.gd` рисует палеты/коробки в 3D, показывает отчёт (набор, стратегия, статус, метрики, чанки, пометки, неразмещённые) и визуализирует шаги плана комплектации.

Ядро палетизации при этом не зависит от Godot.

## Выбор набора и стратегии

В панели демо два выпадающих списка:

- **«Набор»**: `Смешанный (18)`, `Однородные (48)`, `Ограниченные ориентации (90)`;
- **«Стратегия»**: `Beam Search (4)` (по умолчанию), `Beam Search (8)`, `Greedy + EP`, `Layer-Based`.

Смена любого значения сразу пересчитывает раскладку: клиент передаёт хосту `--optimizer beam:4|beam:8|greedy|layer`,
а строки **«Набор: …»** и **«Стратегия: …»** в отчёте показывают текущий выбор (стратегия — из поля
`optimizer` ответа хоста).

Ожидаемые результаты на пресетах:

| Набор | Beam Search (4) | Beam Search (8) | Greedy + EP | Layer-Based |
|---|---|---|---|---|
| Смешанный (18) | Solved 18/18 | Solved 18/18 | Solved 18/18 | PartiallyPlaced 13/18 |
| Однородные (48) | SolvedBelowTolerance 48/48 | SolvedBelowTolerance 48/48 | SolvedBelowTolerance 48/48 | **Solved 48/48** (ровные слои) |
| Ограниченные ориентации (90) | PartiallyPlacedBelowTolerance 81/90 | **PartiallyPlacedBelowTolerance 82/90** | PartiallyPlacedBelowTolerance 77/90 | PartiallyPlacedBelowTolerance 43/90 |

Пресеты — урезанные копии бенчмарк-профилей `homogeneous-200` (48 товаров) и `restricted-100`
(90 товаров), с теми же палетами и настройками.

## План комплектации в 3D

Строка **«Комплектация:»** управляет шагами `PickingPlan`:

- выпадающий список `Чанк N (K)` выбирает чанк и показывает его первый шаг;
- кнопки `◀` / `▶` переходят к предыдущему/следующему шагу; на границе чанка переход
  автоматически переносит в соседний чанк;
- в отчёте появляются строки **«Текущий шаг: чанк N, шаг K/M — товар …»** и
  **«палета …, позиция (x, y, z), ориентация …»**;
- в 3D текущий товар подсвечивается золотистым с излучением, остальные товары текущего чанка
  остаются обычными, товары других чанков приглушаются.

Переключение набора или стратегии пересчитывает раскладку и заново строит список чанков.

## Адаптивная панель

Панель отчёта подстраивается под размер окна приложения: ширина — 42% окна в пределах 360–720 px
(с отступами 16 px, но не больше доступной ширины), высота — доступная высота окна. Текст отчёта
переносится по словам и прокручивается внутри своей области; строки выбора набора, стратегии,
комплектации и кнопок переносятся на новую строку при нехватке ширины. При изменении размера окна
разметка пересчитывается автоматически.

## Запуск

Из корня репозитория:

```powershell
dotnet build Compacty.slnx -c Debug
```

Затем откройте папку `samples/GodotDemo/` в Steam Godot 4.7.2 и нажмите **Play** (F5).

Можно задать явный путь к хосту:

```powershell
$env:COMPACTY_HOST = "D:\Projects\Compacty\src\Compacty.Palletization.Host\bin\Debug\net11.0\Compacty.Palletization.Host.exe"
```

## Headless-проверка

```powershell
$env:COMPACTY_AUTOTEST = "1"
dotnet build Compacty.slnx -c Debug
& "D:\Steam\steamapps\common\Godot Engine\godot.exe" --headless --path samples/GodotDemo
```

В режиме `COMPACTY_AUTOTEST=1` демо печатает статус и завершает процесс с кодом 0/1.

## Ручной запуск хоста

```powershell
dotnet run --project src/Compacty.Palletization.Host -- samples/GodotDemo/data/sample_request.json artifacts/response.json --pretty --optimizer beam:4
# доступны: beam[:N], greedy, layer
```
