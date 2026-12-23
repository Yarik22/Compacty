using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Optimization;

/// <summary>Tracks why candidates for one item were rejected during a search pass.</summary>
internal struct CandidateRejectionCounter
{
    private int _bounds;
    private int _height;
    private int _overlap;
    private int _support;
    private int _rule;

    /// <summary>
    /// Records the rejection reason (if any) and returns true when the candidate is admissible.
    /// </summary>
    public bool Record(CandidateRejection rejection)
    {
        switch (rejection)
        {
            case CandidateRejection.None:
                return true;
            case CandidateRejection.Bounds:
                _bounds++;
                return false;
            case CandidateRejection.Height:
                _height++;
                return false;
            case CandidateRejection.Overlap:
                _overlap++;
                return false;
            case CandidateRejection.Support:
                _support++;
                return false;
            case CandidateRejection.Rule:
                _rule++;
                return false;
            default:
                throw new InvalidOperationException($"Unknown rejection '{rejection}'.");
        }
    }

    public readonly UnplacedItem ToUnplacedItem(Item item, Size3 size) =>
        UnplacedItemFactory.NoAdmissiblePosition(item, size, _bounds, _height, _overlap, _support, _rule);
}
