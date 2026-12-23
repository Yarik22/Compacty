using Compacty.Palletization.Scanner;

namespace Compacty.Palletization.ScannerTerminal;

public sealed class SessionItemDto
{
    public string ItemId { get; set; } = "";
    public string TypeId { get; set; } = "";
    public string Name { get; set; } = "";
    public SizeDefinition Size { get; set; } = new();
    public int WeightGrams { get; set; }
    public bool Placed { get; set; }
    public bool Confirmed { get; set; }
}

public sealed class SessionPalletDto
{
    public string Id { get; set; } = "";
    public int Width { get; set; }
    public int Depth { get; set; }
    public int MaxHeight { get; set; }
    public string? Label { get; set; }
}

public sealed class SessionPalletLabelDto
{
    public string Display { get; set; } = "";
    public string TypeId { get; set; } = "";
    public string? PalletId { get; set; }
}

public sealed class OriginDto
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
}

public sealed class SessionStepDto
{
    public int StepNumber { get; set; }
    public string ItemId { get; set; } = "";
    public string TypeId { get; set; } = "";
    public string Name { get; set; } = "";
    public string PalletId { get; set; } = "";
    public string Orientation { get; set; } = "";
    public OriginDto Origin { get; set; } = new();
    public SizeDefinition Size { get; set; } = new();
    public List<string> Notes { get; set; } = [];
    public bool Confirmed { get; set; }
}

public sealed class SessionChunkDto
{
    public int Number { get; set; }
    public long TotalVolumeMm3 { get; set; }
    public List<SessionStepDto> Steps { get; set; } = [];
}

public sealed class SessionViolationDto
{
    public string? Code { get; set; }
    public string? Message { get; set; }
    public string? ItemId { get; set; }
    public string? PalletId { get; set; }
}

public sealed class SessionValidationDto
{
    public string Status { get; set; } = "";
    public bool HardConstraintsValid { get; set; }
    public int PlacedCount { get; set; }
    public int TotalItemCount { get; set; }
    public List<SessionViolationDto> Violations { get; set; } = [];
}

public sealed class SessionStateDto
{
    public string Id { get; set; } = "";
    public bool Finished { get; set; }
    public string? Status { get; set; }
    public int PlacedCount { get; set; }
    public int TotalItemCount { get; set; }
    public int UnplacedCount { get; set; }
    public int ConfirmedCount { get; set; }
    public int StepCount { get; set; }
    public List<SessionItemDto> Items { get; set; } = [];
    public List<SessionPalletDto> Pallets { get; set; } = [];
    public List<SessionPalletLabelDto> PalletLabels { get; set; } = [];
    public List<SessionChunkDto> Chunks { get; set; } = [];
    public SessionValidationDto? Validation { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed record ScanInput(string? Code);

public sealed record ConfirmInput(string? ItemId, bool Confirmed);

public sealed class PersistedCase
{
    public string Code { get; set; } = "";
    public string TypeId { get; set; } = "";
    public string ItemId { get; set; } = "";
}

public sealed class PersistedPalletLabel
{
    public string Display { get; set; } = "";
    public string TypeId { get; set; } = "";
    public string? PalletId { get; set; }
}

public sealed class PersistedPlan
{
    public string? Status { get; set; }
    public int PlacedCount { get; set; }
    public int TotalItemCount { get; set; }
    public int UnplacedCount { get; set; }
    public List<SessionChunkDto> Chunks { get; set; } = [];
}

public sealed class PersistedSession
{
    public string Id { get; set; } = "";
    public List<PersistedCase> Cases { get; set; } = [];
    public Dictionary<string, int> CaseCounts { get; set; } = [];
    public List<PersistedPalletLabel> PalletLabels { get; set; } = [];
    public List<string> Confirmed { get; set; } = [];
    public string? RequestJson { get; set; }
    public PersistedPlan? Plan { get; set; }
    public bool Finished { get; set; }
    public SessionValidationDto? Validation { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

internal sealed class SessionApiException : Exception
{
    public SessionApiException(int statusCode, string message) : base(message)
    {
        StatusCode = statusCode;
    }

    public int StatusCode { get; }
}
