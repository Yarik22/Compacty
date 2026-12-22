namespace Compacty.Palletization.Domain;

public sealed record SupportSettings
{
    /// <summary>Required support share (0..1).</summary>
    public Ratio MinSupportRatio { get; }

    /// <summary>Allowed shortfall below <see cref="MinSupportRatio"/> (0..1).</summary>
    public Ratio SupportTolerance { get; }

    public SupportSettings(Ratio minSupportRatio, Ratio supportTolerance)
    {
        if (minSupportRatio > Ratio.One)
        {
            throw new ArgumentOutOfRangeException(nameof(minSupportRatio), "Support ratio must be within [0, 1].");
        }

        if (supportTolerance > Ratio.One)
        {
            throw new ArgumentOutOfRangeException(nameof(supportTolerance), "Support tolerance must be within [0, 1].");
        }

        MinSupportRatio = minSupportRatio;
        SupportTolerance = supportTolerance;
    }

    /// <summary>Effective threshold max(0, MinSupportRatio - SupportTolerance).</summary>
    public Ratio EffectiveThreshold =>
        MinSupportRatio >= SupportTolerance ? MinSupportRatio - SupportTolerance : Ratio.Zero;
}

/// <summary>Geometric tolerances in millimetres. Zero means no tolerance.</summary>
public sealed record BoundarySettings
{
    /// <summary>Allowed overhang for each of the four horizontal sides (the same for X and Y).</summary>
    public int OverhangToleranceMm { get; }

    /// <summary>Allowed excess above pallet MaxHeight.</summary>
    public int HeightToleranceMm { get; }

    public BoundarySettings(int overhangToleranceMm, int heightToleranceMm)
    {
        if (overhangToleranceMm < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(overhangToleranceMm), "Overhang tolerance must not be negative.");
        }

        if (heightToleranceMm < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(heightToleranceMm), "Height tolerance must not be negative.");
        }

        OverhangToleranceMm = overhangToleranceMm;
        HeightToleranceMm = heightToleranceMm;
    }
}

/// <summary>Metric tolerance gates. A null gate is not applied.</summary>
public sealed record ToleranceGates
{
    /// <summary>One common limit for Perimeter Deviation (worst side) on all pallets.</summary>
    public Ratio? PerimeterMax { get; }

    /// <summary>Limit for Top Surface Deviation.</summary>
    public Ratio? TopDeviationMax { get; }

    /// <summary>Depth in millimetres beyond which a height drop counts as a defect.</summary>
    public int TopEpsilonMm { get; }

    public ToleranceGates(Ratio? perimeterMax, Ratio? topDeviationMax, int topEpsilonMm)
    {
        if (perimeterMax is { } p && p > Ratio.One)
        {
            throw new ArgumentOutOfRangeException(nameof(perimeterMax), "Perimeter gate must be within [0, 1].");
        }

        if (topDeviationMax is { } t && t > Ratio.One)
        {
            throw new ArgumentOutOfRangeException(nameof(topDeviationMax), "Top deviation gate must be within [0, 1].");
        }

        if (topEpsilonMm < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(topEpsilonMm), "Top epsilon must not be negative.");
        }

        PerimeterMax = perimeterMax;
        TopDeviationMax = topDeviationMax;
        TopEpsilonMm = topEpsilonMm;
    }
}

public sealed record ChunkSettings
{
    public long MaxChunkVolumeMm3 { get; }

    public ChunkSettings(long maxChunkVolumeMm3)
    {
        if (maxChunkVolumeMm3 <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxChunkVolumeMm3), "Chunk volume must be positive.");
        }

        MaxChunkVolumeMm3 = maxChunkVolumeMm3;
    }
}

public sealed record PalletizationSettings(
    SupportSettings Support,
    BoundarySettings Boundaries,
    ToleranceGates Gates,
    ChunkSettings Chunk)
{
    public SupportSettings Support { get; } = Support ?? throw new ArgumentNullException(nameof(Support));
    public BoundarySettings Boundaries { get; } = Boundaries ?? throw new ArgumentNullException(nameof(Boundaries));
    public ToleranceGates Gates { get; } = Gates ?? throw new ArgumentNullException(nameof(Gates));
    public ChunkSettings Chunk { get; } = Chunk ?? throw new ArgumentNullException(nameof(Chunk));
}

public enum PalletizationStatus
{
    Solved = 0,
    SolvedBelowTolerance = 1,
    PartiallyPlaced = 2,
    PartiallyPlacedBelowTolerance = 3,
    InvalidInput = 4,
    Cancelled = 5,
}
