using Compacty.Palletization.Host;

namespace Compacty.Palletization.Benchmarks;

/// <summary>Writes each dataset as a JSON fixture (the same input format the sidecar host reads).</summary>
public static class DatasetStore
{
    public static void WriteAll()
    {
        var dir = RepoLayout.DatasetsSourceDirectory;
        Directory.CreateDirectory(dir);

        foreach (var name in DatasetFactory.Names)
        {
            var request = DatasetFactory.Build(name);
            var json = HostContract.SerializeRequest(request, indented: true);
            var path = Path.Combine(dir, name + ".json");
            File.WriteAllText(path, json + Environment.NewLine);
            Console.WriteLine($"Wrote {path}");
        }
    }
}
