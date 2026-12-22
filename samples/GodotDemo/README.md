# Compacty Godot Demo

Демо-интеграция движка палетизации `Compacty` со стандартным Godot (4.7.x, GDScript) через sidecar-хост.

## Как это работает

1. Godot-проект читает JSON-запрос из `res://data/sample_request.json`.
2. GDScript-клиент (`scripts/palletization_client.gd`) запускает `Compacty.Palletization.Host` как отдельный процесс.
3. Хост считает раскладку через `Compacty.Palletization` и пишет JSON-ответ.
4. `scripts/main.gd` рисует палеты/коробки в 3D и показывает отчёт (статус, метрики, чанки, пометки, неразмещённые).

Ядро палетизации при этом не зависит от Godot.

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
dotnet run --project src/Compacty.Palletization.Host -- samples/GodotDemo/data/sample_request.json artifacts/response.json --pretty
```
