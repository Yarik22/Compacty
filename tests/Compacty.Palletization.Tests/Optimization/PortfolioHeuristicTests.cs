using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Optimization;

namespace Compacty.Palletization.Tests.Optimization;

public sealed class PortfolioHeuristicTests
{
    [Fact]
    public void MinHeight_PrefersFlatterOrientationAtSameLevel()
    {
        var flat = Candidate(new Vec3(0, 0, 0), new Size3(400, 300, 150), Orientation.WDH);
        var tall = Candidate(new Vec3(0, 0, 0), new Size3(300, 200, 300), Orientation.WHD);
        var ordering = new CandidateOrdering(HeightPreference.MinHeight, false, false, false);

        Assert.True(SearchHeuristics.IsBetterGreedy(
            flat,
            tall,
            HeuristicProfile.ContactFirst,
            ResidualSpacePreference.Smallest,
            ordering));
        Assert.False(SearchHeuristics.IsBetterGreedy(
            tall,
            flat,
            HeuristicProfile.ContactFirst,
            ResidualSpacePreference.Smallest,
            ordering));
    }

    [Fact]
    public void HeightSquareDelta_PrefersLowerResultingTop()
    {
        // Same item volume: 0*2 + 200 = 200 beats 100*2 + 100 = 300.
        var low = Candidate(new Vec3(0, 0, 0), new Size3(400, 300, 200), Orientation.WDH);
        var stacked = Candidate(new Vec3(0, 0, 100), new Size3(400, 300, 100), Orientation.WDH);
        var ordering = new CandidateOrdering(HeightPreference.HeightSquareDelta, false, false, false);

        Assert.True(SearchHeuristics.IsBetterGreedy(
            low,
            stacked,
            HeuristicProfile.ContactFirst,
            ResidualSpacePreference.Smallest,
            ordering));
    }

    [Fact]
    public void ReverseX_ReversesOnlyTheDeterministicHorizontalTieBreak()
    {
        var left = Candidate(new Vec3(0, 0, 0), new Size3(100, 100, 100), Orientation.WDH);
        var right = Candidate(new Vec3(400, 0, 0), new Size3(100, 100, 100), Orientation.WDH);
        var defaultOrdering = CandidateOrdering.Default;
        var reverseX = new CandidateOrdering(HeightPreference.None, true, false, false);

        Assert.True(SearchHeuristics.IsBetterGreedy(
            left,
            right,
            HeuristicProfile.ContactFirst,
            ResidualSpacePreference.Smallest,
            defaultOrdering));
        Assert.True(SearchHeuristics.IsBetterGreedy(
            right,
            left,
            HeuristicProfile.ContactFirst,
            ResidualSpacePreference.Smallest,
            reverseX));
    }

    private static PlacementCandidate Candidate(Vec3 origin, Size3 size, Orientation orientation)
    {
        var box = Box3.FromOriginSize(origin, size);
        return new PlacementCandidate
        {
            PalletIndex = 0,
            Orientation = orientation,
            Origin = origin,
            Box = box,
            SupportArea = (long)size.Width * size.Depth,
            BaseArea = (long)size.Width * size.Depth,
            ContactArea = 0,
            ResidualSpaceVolume = 0,
            Imbalance = new ImbalanceKey(0, 1),
        };
    }
}
