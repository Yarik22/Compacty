namespace Compacty.Palletization.Domain;

/// <summary>Final or candidate placement of one item instance.</summary>
public sealed record Placement(ItemId ItemId, PalletId PalletId, Orientation Orientation, Vec3 Origin);

public enum NoteKind
{
    General = 0,
    Pad = 1,
}

/// <summary>
/// Information-only note (for example, a pad). It has no geometry, volume or thickness
/// and never affects admissibility or metrics.
/// </summary>
public sealed record InformationalNote(
    NoteKind Kind,
    string Text,
    ItemId? RelatedItemId,
    PalletId? PalletId,
    string SourceRuleId);
