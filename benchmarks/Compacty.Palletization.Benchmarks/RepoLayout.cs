namespace Compacty.Palletization.Benchmarks;

public static class RepoLayout
{
    /// <summary>Walks up from the benchmark output directory to the directory containing Compacty.slnx.</summary>
    public static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Compacty.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Cannot locate repository root (Compacty.slnx not found up the tree).");
    }

    public static string ArtifactsDirectory =>
        Path.Combine(FindRepoRoot(), "artifacts", "benchmarks");

    public static string DatasetsSourceDirectory =>
        Path.Combine(FindRepoRoot(), "benchmarks", "Compacty.Palletization.Benchmarks", "Datasets");
}
