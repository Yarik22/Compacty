using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Compacty.Palletization.Scanner;

namespace Compacty.Palletization.ScannerTerminal;

public sealed class SessionService
{
    private static readonly JsonSerializerOptions PersistJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    private readonly ScanCatalog _catalog;
    private readonly HostCommand _host;
    private readonly string _optimizerSpec;
    private readonly string _catalogPath;
    private readonly string _dataDir;
    private readonly List<string> _loadWarnings = [];
    private readonly ConcurrentDictionary<string, CollectionSession> _sessions = new(StringComparer.Ordinal);

    public SessionService(ScanCatalog catalog, HostCommand host, string optimizerSpec, string catalogPath, string dataDir)
    {
        _catalog = catalog;
        _host = host;
        _optimizerSpec = optimizerSpec;
        _catalogPath = catalogPath;
        _dataDir = Path.GetFullPath(dataDir);
        try
        {
            Directory.CreateDirectory(_dataDir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new PrototypeException(1, $"Cannot create data directory '{_dataDir}': {ex.Message}");
        }

        LoadPersistedSessions();
    }

    public string CatalogPath => _catalogPath;
    public int ProductCount => _catalog.Products.Count;
    public string Optimizer => _optimizerSpec;
    public string HostDescription => _host.Description;
    public string DataDir => _dataDir;
    public IReadOnlyList<string> LoadWarnings => _loadWarnings;

    public SessionStateDto CreateSession()
    {
        while (true)
        {
            var id = Guid.NewGuid().ToString("N")[..8];
            var session = new CollectionSession { Id = id };
            if (!_sessions.TryAdd(id, session))
            {
                continue;
            }

            lock (session.SyncRoot)
            {
                var state = BuildState(session);
                PersistSession(session);
                return state;
            }
        }
    }

    public SessionStateDto GetSession(string id)
    {
        var session = Find(id);
        lock (session.SyncRoot)
        {
            return BuildState(session);
        }
    }

    public SessionStateDto Scan(string id, string? rawCode)
    {
        var session = Find(id);
        lock (session.SyncRoot)
        {
            EnsureActive(session);

            var code = (rawCode ?? "").Trim();
            if (code.Length == 0)
            {
                throw new SessionApiException(400, "Пустой код сканирования.");
            }

            var resolution = ScanRequestBuilder.ResolveScan(_catalog, code);
            if (resolution.Error is not null)
            {
                throw new SessionApiException(400, resolution.Error);
            }

            if (resolution.PalletLabel is not null)
            {
                var label = resolution.PalletLabel;
                if (!session.PalletLabels.Any(existing =>
                        string.Equals(existing.Display, label.Display, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(existing.TypeId, label.TypeId, StringComparison.OrdinalIgnoreCase)))
                {
                    session.PalletLabels.Add(label);
                }

                session.UpdatedAt = DateTimeOffset.UtcNow;
                var labelState = BuildState(session);
                PersistSession(session);
                return labelState;
            }

            var product = resolution.Product!;
            var currentCount = session.CaseCounts.TryGetValue(product.TypeId, out var count) ? count : 0;
            var itemId = $"{product.TypeId}-{currentCount + 1:D2}";
            var candidateCases = new List<ScannedCase>(session.Cases)
            {
                new(code, product.TypeId, itemId),
            };

            var solved = Solve(candidateCases);
            session.Cases = candidateCases;
            session.CaseCounts[product.TypeId] = currentCount + 1;
            session.RequestJson = solved.RequestJson;
            session.Plan = solved.Plan;
            session.Finished = false;
            session.Validation = null;
            session.UpdatedAt = DateTimeOffset.UtcNow;
            var scanState = BuildState(session);
            PersistSession(session);
            return scanState;
        }
    }

    public SessionStateDto UndoLastScan(string id)
    {
        var session = Find(id);
        lock (session.SyncRoot)
        {
            if (session.Cases.Count == 0)
            {
                throw new SessionApiException(409, "Нет сканов для отмены.");
            }

            var last = session.Cases[^1];
            if (session.Confirmed.Contains(last.ItemId))
            {
                throw new SessionApiException(409, "Последний шаг подтверждён — сначала снимите подтверждение.");
            }

            var candidateCases = session.Cases.Take(session.Cases.Count - 1).ToList();
            if (candidateCases.Count == 0)
            {
                session.Cases = candidateCases;
                session.CaseCounts.Clear();
                session.Confirmed.Clear();
                session.RequestJson = null;
                session.Plan = null;
                session.Finished = false;
                session.Validation = null;
                session.UpdatedAt = DateTimeOffset.UtcNow;
                var clearedState = BuildState(session);
                PersistSession(session);
                return clearedState;
            }

            var solved = Solve(candidateCases);
            session.Cases = candidateCases;
            if (session.CaseCounts.TryGetValue(last.TypeId, out var count))
            {
                if (count <= 1)
                {
                    session.CaseCounts.Remove(last.TypeId);
                }
                else
                {
                    session.CaseCounts[last.TypeId] = count - 1;
                }
            }

            session.RequestJson = solved.RequestJson;
            session.Plan = solved.Plan;
            session.Finished = false;
            session.Validation = null;
            session.UpdatedAt = DateTimeOffset.UtcNow;
            var undoState = BuildState(session);
            PersistSession(session);
            return undoState;
        }
    }

    public SessionStateDto Confirm(string id, string? itemId, bool confirmed)
    {
        var session = Find(id);
        lock (session.SyncRoot)
        {
            var normalizedItemId = (itemId ?? "").Trim();
            if (normalizedItemId.Length == 0)
            {
                throw new SessionApiException(400, "Не указан itemId.");
            }

            if (!session.Cases.Any(scanned => string.Equals(scanned.ItemId, normalizedItemId, StringComparison.Ordinal)))
            {
                throw new SessionApiException(404, $"Товар '{normalizedItemId}' не найден в сессии.");
            }

            var step = session.Plan?.Chunks
                .SelectMany(chunk => chunk.Steps)
                .FirstOrDefault(candidate => string.Equals(candidate.ItemId, normalizedItemId, StringComparison.Ordinal));
            if (step is null)
            {
                throw new SessionApiException(400, $"Товар '{normalizedItemId}' не размещён в плане.");
            }

            if (confirmed)
            {
                session.Confirmed.Add(normalizedItemId);
            }
            else
            {
                session.Confirmed.Remove(normalizedItemId);
            }

            session.Finished = false;
            session.Validation = null;
            session.UpdatedAt = DateTimeOffset.UtcNow;
            var confirmState = BuildState(session);
            PersistSession(session);
            return confirmState;
        }
    }

    public SessionStateDto Finish(string id)
    {
        var session = Find(id);
        lock (session.SyncRoot)
        {
            if (session.Finished && session.Validation is not null)
            {
                return BuildState(session);
            }

            if (session.Cases.Count == 0 || session.Plan is null || session.RequestJson is null)
            {
                throw new SessionApiException(409, "Сначала отсканируйте короба и дождитесь расчёта плана.");
            }

            if (session.Plan.UnplacedCount > 0)
            {
                throw new SessionApiException(409, $"Есть неразмещённые товары: {session.Plan.UnplacedCount}. Сборка невозможна.");
            }

            var steps = session.Plan.Chunks.SelectMany(chunk => chunk.Steps).ToList();
            if (steps.Count != session.Cases.Count)
            {
                throw new SessionApiException(409, "Не все товары размещены в плане.");
            }

            var confirmedCount = steps.Count(step => session.Confirmed.Contains(step.ItemId));
            if (confirmedCount != steps.Count)
            {
                throw new SessionApiException(409, $"Не все шаги подтверждены: {confirmedCount} из {steps.Count}.");
            }

            var layoutJson = BuildLayoutJson(steps);
            string responseJson;
            try
            {
                responseJson = HostRunner.RunLayout(_host, session.RequestJson, layoutJson);
            }
            catch (PrototypeException ex)
            {
                throw new SessionApiException(502, $"Ошибка проверки раскладки: {ex.Message}");
            }

            session.Validation = ParseLayoutResponse(responseJson);
            session.Finished = true;
            session.UpdatedAt = DateTimeOffset.UtcNow;
            var finishState = BuildState(session);
            PersistSession(session);
            return finishState;
        }
    }

    public SessionStateDto Reset(string id)
    {
        var session = Find(id);
        lock (session.SyncRoot)
        {
            session.Cases.Clear();
            session.CaseCounts.Clear();
            session.PalletLabels.Clear();
            session.Confirmed.Clear();
            session.RequestJson = null;
            session.Plan = null;
            session.Finished = false;
            session.Validation = null;
            session.UpdatedAt = DateTimeOffset.UtcNow;
            var resetState = BuildState(session);
            PersistSession(session);
            return resetState;
        }
    }

    private void PersistSession(CollectionSession session)
    {
        var dto = ToPersisted(session);
        try
        {
            Directory.CreateDirectory(_dataDir);
            var path = Path.Combine(_dataDir, session.Id + ".json");
            var tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var json = JsonSerializer.Serialize(dto, PersistJsonOptions);
            File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tempPath, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or JsonException)
        {
            throw new SessionApiException(500, $"Не удалось сохранить сессию: {ex.Message}");
        }
    }

    private void LoadPersistedSessions()
    {
        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(_dataDir, "*.json");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new PrototypeException(1, $"Cannot read data directory '{_dataDir}': {ex.Message}");
        }

        foreach (var file in files)
        {
            try
            {
                var json = File.ReadAllText(file, Encoding.UTF8);
                var dto = JsonSerializer.Deserialize<PersistedSession>(json, PersistJsonOptions);
                if (dto is null || !IsValidSessionId(dto.Id))
                {
                    _loadWarnings.Add($"Skipped session file '{Path.GetFileName(file)}': invalid id.");
                    continue;
                }

                var session = FromPersisted(dto);
                if (!_sessions.TryAdd(session.Id, session))
                {
                    _loadWarnings.Add($"Skipped session file '{Path.GetFileName(file)}': duplicate id '{dto.Id}'.");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException)
            {
                _loadWarnings.Add($"Skipped session file '{Path.GetFileName(file)}': {ex.Message}");
            }
        }
    }

    private static bool IsValidSessionId(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 64)
        {
            return false;
        }

        foreach (var ch in id)
        {
            if (!char.IsLetterOrDigit(ch) && ch is not ('-' or '_'))
            {
                return false;
            }
        }

        return true;
    }

    private static PersistedSession ToPersisted(CollectionSession session)
    {
        return new PersistedSession
        {
            Id = session.Id,
            Cases = session.Cases.Select(item => new PersistedCase
            {
                Code = item.Code,
                TypeId = item.TypeId,
                ItemId = item.ItemId,
            }).ToList(),
            CaseCounts = new Dictionary<string, int>(session.CaseCounts, StringComparer.Ordinal),
            PalletLabels = session.PalletLabels.Select(label => new PersistedPalletLabel
            {
                Display = label.Display,
                TypeId = label.TypeId,
                PalletId = label.PalletId,
            }).ToList(),
            Confirmed = session.Confirmed.OrderBy(id => id, StringComparer.Ordinal).ToList(),
            RequestJson = session.RequestJson,
            Plan = session.Plan is null
                ? null
                : new PersistedPlan
                {
                    Status = session.Plan.Status,
                    PlacedCount = session.Plan.PlacedCount,
                    TotalItemCount = session.Plan.TotalItemCount,
                    UnplacedCount = session.Plan.UnplacedCount,
                    Chunks = session.Plan.Chunks,
                },
            Finished = session.Finished,
            Validation = session.Validation,
            UpdatedAt = session.UpdatedAt,
        };
    }

    private static CollectionSession FromPersisted(PersistedSession dto)
    {
        var session = new CollectionSession
        {
            Id = dto.Id,
            RequestJson = dto.RequestJson,
            Finished = dto.Finished,
            Validation = dto.Validation,
            UpdatedAt = dto.UpdatedAt,
        };

        foreach (var item in dto.Cases ?? [])
        {
            if (string.IsNullOrWhiteSpace(item.Code) || string.IsNullOrWhiteSpace(item.TypeId) || string.IsNullOrWhiteSpace(item.ItemId))
            {
                continue;
            }

            session.Cases.Add(new ScannedCase(item.Code, item.TypeId, item.ItemId));
        }

        foreach (var group in session.Cases.GroupBy(item => item.TypeId, StringComparer.Ordinal))
        {
            session.CaseCounts[group.Key] = group.Count();
        }

        foreach (var label in dto.PalletLabels ?? [])
        {
            if (string.IsNullOrWhiteSpace(label.Display) || string.IsNullOrWhiteSpace(label.TypeId))
            {
                continue;
            }

            session.PalletLabels.Add(new ScannedPalletLabel(label.Display, label.TypeId, label.PalletId));
        }

        foreach (var itemId in dto.Confirmed ?? [])
        {
            if (!string.IsNullOrWhiteSpace(itemId))
            {
                session.Confirmed.Add(itemId);
            }
        }

        if (dto.Plan is not null)
        {
            var plan = new PlanData
            {
                Status = dto.Plan.Status,
                PlacedCount = dto.Plan.PlacedCount,
                TotalItemCount = dto.Plan.TotalItemCount,
                UnplacedCount = dto.Plan.UnplacedCount,
            };
            foreach (var chunk in dto.Plan.Chunks ?? [])
            {
                plan.Chunks.Add(chunk);
            }

            session.Plan = plan;
        }

        return session;
    }

    private CollectionSession Find(string id)
    {
        if (!_sessions.TryGetValue(id, out var session))
        {
            throw new SessionApiException(404, $"Сессия '{id}' не найдена.");
        }

        return session;
    }

    private static void EnsureActive(CollectionSession session)
    {
        if (session.Finished)
        {
            throw new SessionApiException(409, "Сессия завершена; нажмите «Начать заново» или создайте новую.");
        }
    }

    private SolvedPlan Solve(IReadOnlyList<ScannedCase> cases)
    {
        ScanRequestBuildResult built;
        try
        {
            built = ScanRequestBuilder.Build(_catalog, cases.Select(scanned => scanned.Code).ToList(), false);
        }
        catch (PrototypeException ex)
        {
            throw new SessionApiException(400, ex.Message);
        }

        string responseJson;
        try
        {
            responseJson = HostRunner.Run(_host, built.RequestJson, _optimizerSpec, false);
        }
        catch (PrototypeException ex)
        {
            throw new SessionApiException(502, $"Ошибка хоста: {ex.Message}");
        }

        return new SolvedPlan(built.RequestJson, ParseSolveResponse(responseJson));
    }

    private PlanData ParseSolveResponse(string responseJson)
    {
        try
        {
            using var document = JsonDocument.Parse(responseJson);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new SessionApiException(502, "Хост вернул неожиданный JSON.");
            }

            if (root.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.False)
            {
                throw new SessionApiException(502, $"Хост вернул ошибку: {ReadHostError(root)}");
            }

            var status = TryGetString(root, "status");
            if (string.Equals(status, "InvalidInput", StringComparison.OrdinalIgnoreCase))
            {
                throw new SessionApiException(502, $"Хост отклонил запрос: {ReadInputErrors(root)}");
            }

            var plan = new PlanData { Status = status.Length > 0 ? status : null };
            if (root.TryGetProperty("evaluation", out var evaluation) && evaluation.ValueKind == JsonValueKind.Object)
            {
                plan.PlacedCount = TryGetInt(evaluation, "placedCount", 0);
                plan.TotalItemCount = TryGetInt(evaluation, "totalItemCount", 0);
            }

            if (root.TryGetProperty("unplaced", out var unplaced) && unplaced.ValueKind == JsonValueKind.Array)
            {
                plan.UnplacedCount = unplaced.GetArrayLength();
            }

            if (root.TryGetProperty("pickingPlan", out var pickingPlan) && pickingPlan.ValueKind == JsonValueKind.Object &&
                pickingPlan.TryGetProperty("chunks", out var chunks) && chunks.ValueKind == JsonValueKind.Array)
            {
                var stepNumber = 0;
                foreach (var chunk in chunks.EnumerateArray())
                {
                    if (chunk.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var chunkDto = new SessionChunkDto
                    {
                        Number = TryGetInt(chunk, "number", 0),
                        TotalVolumeMm3 = TryGetLong(chunk, "totalVolumeMm3", 0),
                    };

                    if (chunk.TryGetProperty("steps", out var steps) && steps.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var step in steps.EnumerateArray())
                        {
                            if (step.ValueKind != JsonValueKind.Object ||
                                !step.TryGetProperty("placement", out var placement) ||
                                placement.ValueKind != JsonValueKind.Object)
                            {
                                continue;
                            }

                            stepNumber++;
                            var typeId = TryGetString(placement, "typeId");
                            var product = _catalog.TryGetProduct(typeId, out var catalogProduct) ? catalogProduct : null;
                            var name = product?.Name ?? typeId;
                            var origin = placement.TryGetProperty("origin", out var originElement) &&
                                         originElement.ValueKind == JsonValueKind.Object
                                ? originElement
                                : default;
                            var size = placement.TryGetProperty("size", out var sizeElement) && sizeElement.ValueKind == JsonValueKind.Object
                                ? new SizeDefinition
                                {
                                    Width = TryGetInt(sizeElement, "width", 0),
                                    Depth = TryGetInt(sizeElement, "depth", 0),
                                    Height = TryGetInt(sizeElement, "height", 0),
                                }
                                : new SizeDefinition
                                {
                                    Width = product?.Size?.Width ?? 0,
                                    Depth = product?.Size?.Depth ?? 0,
                                    Height = product?.Size?.Height ?? 0,
                                };

                            var notes = new List<string>();
                            if (step.TryGetProperty("notes", out var notesElement) && notesElement.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var note in notesElement.EnumerateArray())
                                {
                                    if (note.ValueKind == JsonValueKind.String && note.GetString() is { Length: > 0 } noteText)
                                    {
                                        notes.Add(noteText);
                                    }
                                }
                            }

                            chunkDto.Steps.Add(new SessionStepDto
                            {
                                StepNumber = stepNumber,
                                ItemId = TryGetString(placement, "itemId"),
                                TypeId = typeId,
                                Name = name,
                                PalletId = TryGetString(placement, "palletId"),
                                Orientation = TryGetString(placement, "orientation"),
                                Origin = new OriginDto
                                {
                                    X = origin.ValueKind == JsonValueKind.Object ? TryGetInt(origin, "x", 0) : 0,
                                    Y = origin.ValueKind == JsonValueKind.Object ? TryGetInt(origin, "y", 0) : 0,
                                    Z = origin.ValueKind == JsonValueKind.Object ? TryGetInt(origin, "z", 0) : 0,
                                },
                                Size = size,
                                Notes = notes,
                            });
                        }
                    }

                    plan.Chunks.Add(chunkDto);
                }
            }

            return plan;
        }
        catch (JsonException ex)
        {
            throw new SessionApiException(502, $"Хост вернул некорректный JSON: {ex.Message}");
        }
    }

    private SessionValidationDto ParseLayoutResponse(string responseJson)
    {
        try
        {
            using var document = JsonDocument.Parse(responseJson);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new SessionApiException(502, "Хост вернул неожиданный JSON.");
            }

            if (root.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.False)
            {
                throw new SessionApiException(502, $"Хост вернул ошибку: {ReadHostError(root)}");
            }

            var validation = new SessionValidationDto
            {
                Status = TryGetString(root, "status"),
            };

            if (root.TryGetProperty("evaluation", out var evaluation) && evaluation.ValueKind == JsonValueKind.Object)
            {
                validation.HardConstraintsValid = evaluation.TryGetProperty("hardConstraintsValid", out var valid) &&
                                                  valid.ValueKind == JsonValueKind.True;
                validation.PlacedCount = TryGetInt(evaluation, "placedCount", 0);
                validation.TotalItemCount = TryGetInt(evaluation, "totalItemCount", 0);

                if (evaluation.TryGetProperty("violations", out var violations) && violations.ValueKind == JsonValueKind.Array)
                {
                    foreach (var violation in violations.EnumerateArray())
                    {
                        if (violation.ValueKind == JsonValueKind.String)
                        {
                            validation.Violations.Add(new SessionViolationDto { Message = violation.GetString() });
                        }
                        else if (violation.ValueKind == JsonValueKind.Object)
                        {
                            validation.Violations.Add(new SessionViolationDto
                            {
                                Code = NullIfEmpty(TryGetString(violation, "code")),
                                Message = NullIfEmpty(TryGetString(violation, "message")),
                                ItemId = NullIfEmpty(TryGetString(violation, "itemId")),
                                PalletId = NullIfEmpty(TryGetString(violation, "palletId")),
                            });
                        }
                    }
                }
            }

            return validation;
        }
        catch (JsonException ex)
        {
            throw new SessionApiException(502, $"Хост вернул некорректный JSON: {ex.Message}");
        }
    }

    private static string BuildLayoutJson(IReadOnlyList<SessionStepDto> steps)
    {
        var placements = new List<Dictionary<string, object?>>(steps.Count);
        foreach (var step in steps)
        {
            placements.Add(new Dictionary<string, object?>
            {
                ["itemId"] = step.ItemId,
                ["palletId"] = step.PalletId,
                ["orientation"] = step.Orientation,
                ["origin"] = new Dictionary<string, int>
                {
                    ["x"] = step.Origin.X,
                    ["y"] = step.Origin.Y,
                    ["z"] = step.Origin.Z,
                },
            });
        }

        var layout = new Dictionary<string, object?>
        {
            ["placements"] = placements,
            ["unplaced"] = Array.Empty<string>(),
        };
        return JsonSerializer.Serialize(layout);
    }

    private SessionStateDto BuildState(CollectionSession session)
    {
        var baseSteps = session.Plan?.Chunks.SelectMany(chunk => chunk.Steps).ToList() ?? [];
        var stepsByItemId = baseSteps.ToDictionary(step => step.ItemId, StringComparer.Ordinal);

        var items = session.Cases.Select(scanned =>
        {
            var product = _catalog.TryGetProduct(scanned.TypeId, out var catalogProduct) ? catalogProduct : null;
            var step = stepsByItemId.TryGetValue(scanned.ItemId, out var planned) ? planned : null;
            var size = product?.Size ?? step?.Size ?? new SizeDefinition();
            return new SessionItemDto
            {
                ItemId = scanned.ItemId,
                TypeId = scanned.TypeId,
                Name = product?.Name ?? scanned.TypeId,
                Size = new SizeDefinition { Width = size.Width, Depth = size.Depth, Height = size.Height },
                WeightGrams = product?.WeightGrams ?? 0,
                Placed = step is not null,
                Confirmed = step is not null && session.Confirmed.Contains(scanned.ItemId),
            };
        }).ToList();

        var chunks = new List<SessionChunkDto>();
        if (session.Plan is not null)
        {
            foreach (var chunk in session.Plan.Chunks)
            {
                var chunkDto = new SessionChunkDto
                {
                    Number = chunk.Number,
                    TotalVolumeMm3 = chunk.TotalVolumeMm3,
                };
                foreach (var step in chunk.Steps)
                {
                    chunkDto.Steps.Add(new SessionStepDto
                    {
                        StepNumber = step.StepNumber,
                        ItemId = step.ItemId,
                        TypeId = step.TypeId,
                        Name = step.Name,
                        PalletId = step.PalletId,
                        Orientation = step.Orientation,
                        Origin = new OriginDto { X = step.Origin.X, Y = step.Origin.Y, Z = step.Origin.Z },
                        Size = new SizeDefinition { Width = step.Size.Width, Depth = step.Size.Depth, Height = step.Size.Height },
                        Notes = [.. step.Notes],
                        Confirmed = session.Confirmed.Contains(step.ItemId),
                    });
                }

                chunks.Add(chunkDto);
            }
        }

        var pallets = _catalog.Pallets.Select(pallet =>
        {
            var label = session.PalletLabels.LastOrDefault(candidate =>
                candidate.PalletId is not null &&
                string.Equals(candidate.PalletId, pallet.Id, StringComparison.OrdinalIgnoreCase));
            return new SessionPalletDto
            {
                Id = pallet.Id,
                Width = pallet.Width,
                Depth = pallet.Depth,
                MaxHeight = pallet.MaxHeight,
                Label = label?.Display,
            };
        }).ToList();

        var palletLabels = session.PalletLabels.Select(label => new SessionPalletLabelDto
        {
            Display = label.Display,
            TypeId = label.TypeId,
            PalletId = label.PalletId,
        }).ToList();

        var confirmedCount = baseSteps.Count(step => session.Confirmed.Contains(step.ItemId));
        return new SessionStateDto
        {
            Id = session.Id,
            Finished = session.Finished,
            Status = session.Plan?.Status,
            PlacedCount = session.Plan?.PlacedCount ?? 0,
            TotalItemCount = session.Plan?.TotalItemCount ?? session.Cases.Count,
            UnplacedCount = session.Plan?.UnplacedCount ?? 0,
            ConfirmedCount = confirmedCount,
            StepCount = baseSteps.Count,
            Items = items,
            Pallets = pallets,
            PalletLabels = palletLabels,
            Chunks = chunks,
            Validation = session.Validation,
            UpdatedAt = session.UpdatedAt,
        };
    }

    private static string ReadHostError(JsonElement root)
    {
        if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
        {
            var code = TryGetString(error, "code");
            var message = TryGetString(error, "message");
            var joined = string.Join(": ", new[] { code, message }.Where(part => part.Length > 0));
            if (joined.Length > 0)
            {
                return joined;
            }
        }

        return "unknown error";
    }

    private static string ReadInputErrors(JsonElement root)
    {
        if (root.TryGetProperty("inputErrors", out var errors) && errors.ValueKind == JsonValueKind.Array)
        {
            var parts = errors.EnumerateArray()
                .Select(error => error.ValueKind == JsonValueKind.String ? error.GetString() ?? "" : error.GetRawText())
                .Where(text => text.Length > 0);
            var joined = string.Join("; ", parts);
            if (joined.Length > 0)
            {
                return joined;
            }
        }

        return "InvalidInput";
    }

    private static string TryGetString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";
    }

    private static int TryGetInt(JsonElement element, string name, int fallback)
    {
        return element.TryGetProperty(name, out var value) && value.TryGetInt32(out var parsed)
            ? parsed
            : fallback;
    }

    private static long TryGetLong(JsonElement element, string name, long fallback)
    {
        return element.TryGetProperty(name, out var value) && value.TryGetInt64(out var parsed)
            ? parsed
            : fallback;
    }

    private static string? NullIfEmpty(string value)
    {
        return value.Length == 0 ? null : value;
    }

    private sealed class CollectionSession
    {
        public required string Id { get; init; }
        public object SyncRoot { get; } = new();
        public List<ScannedCase> Cases { get; set; } = [];
        public Dictionary<string, int> CaseCounts { get; } = new(StringComparer.Ordinal);
        public List<ScannedPalletLabel> PalletLabels { get; } = [];
        public HashSet<string> Confirmed { get; } = new(StringComparer.Ordinal);
        public string? RequestJson { get; set; }
        public PlanData? Plan { get; set; }
        public bool Finished { get; set; }
        public SessionValidationDto? Validation { get; set; }
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed record ScannedCase(string Code, string TypeId, string ItemId);

    private sealed record SolvedPlan(string RequestJson, PlanData Plan);

    private sealed class PlanData
    {
        public string? Status { get; set; }
        public int PlacedCount { get; set; }
        public int TotalItemCount { get; set; }
        public int UnplacedCount { get; set; }
        public List<SessionChunkDto> Chunks { get; } = [];
    }
}
