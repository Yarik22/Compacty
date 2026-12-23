using Compacty.Palletization.Scanner;
using Compacty.Palletization.ScannerTerminal;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Compacty.Palletization.ScannerTerminal;

internal sealed class TerminalOptions
{
    public string? CatalogPath { get; set; }
    public string? HostPath { get; set; }
    public string Optimizer { get; set; } = "beam:4";
    public string Listen { get; set; } = "http://0.0.0.0:5080";
    public bool Help { get; set; }

    public static TerminalOptions Parse(string[] args)
    {
        var options = new TerminalOptions();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg is "--help" or "-h")
            {
                options.Help = true;
                return options;
            }

            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                throw new PrototypeException(2, $"Unexpected argument '{arg}'.");
            }

            var equalsIndex = arg.IndexOf('=');
            var name = equalsIndex >= 0 ? arg[..equalsIndex] : arg;
            var inlineValue = equalsIndex >= 0 ? arg[(equalsIndex + 1)..] : null;

            string RequireValue()
            {
                if (inlineValue is not null)
                {
                    return inlineValue;
                }

                if (i + 1 >= args.Length)
                {
                    throw new PrototypeException(2, $"Option {name} requires a value.");
                }

                return args[++i];
            }

            switch (name)
            {
                case "--catalog":
                    options.CatalogPath = RequireValue();
                    break;
                case "--host":
                    options.HostPath = RequireValue();
                    break;
                case "--optimizer":
                    options.Optimizer = RequireValue();
                    break;
                case "--listen":
                    options.Listen = RequireValue();
                    break;
                default:
                    throw new PrototypeException(2, $"Unknown option '{name}'.");
            }
        }

        return options;
    }
}

internal static class Program
{
    private const int ExitOk = 0;
    private const int ExitRuntimeError = 1;
    private const int ExitUsage = 2;

    public static async Task<int> Main(string[] args)
    {
        try
        {
            var options = TerminalOptions.Parse(args);
            if (options.Help)
            {
                PrintUsage(Console.Out);
                return ExitOk;
            }

            var catalogPath = ResolveCatalogPath(options.CatalogPath);
            var catalog = ScanCatalog.Load(catalogPath);
            var host = HostRunner.ResolveHost(options.HostPath);
            var webRoot = ResolveWebRoot();
            var service = new SessionService(catalog, host, options.Optimizer, catalogPath);

            var builder = WebApplication.CreateBuilder();
            builder.Environment.WebRootPath = webRoot;
            builder.Environment.WebRootFileProvider = new PhysicalFileProvider(webRoot);
            builder.WebHost.UseUrls(options.Listen);
            builder.Logging.ClearProviders();
            builder.Logging.AddSimpleConsole(options => options.SingleLine = true);
            builder.Logging.SetMinimumLevel(LogLevel.Warning);
            builder.Services.AddSingleton(service);

            var app = builder.Build();
            app.UseDefaultFiles();
            var contentTypes = new FileExtensionContentTypeProvider();
            contentTypes.Mappings[".webmanifest"] = "application/manifest+json";
            app.UseStaticFiles(new StaticFileOptions
            {
                ContentTypeProvider = contentTypes,
                OnPrepareResponse = context =>
                {
                    if (context.File.Name is "index.html" or "app.js" or "styles.css" or "sw.js" or "manifest.webmanifest")
                    {
                        context.Context.Response.Headers.CacheControl = "no-cache";
                    }
                },
            });

            app.MapGet("/api/health", (SessionService svc) => Results.Ok(new
            {
                ok = true,
                catalog = svc.CatalogPath,
                products = svc.ProductCount,
                optimizer = svc.Optimizer,
                host = svc.HostDescription,
            }));

            app.MapPost("/api/sessions", (SessionService svc) =>
            {
                var state = svc.CreateSession();
                return Results.Created($"/api/sessions/{state.Id}", state);
            });

            app.MapGet("/api/sessions/{id}", (string id, SessionService svc) =>
                Handle(() => svc.GetSession(id)));

            app.MapPost("/api/sessions/{id}/scan", (string id, ScanInput? input, SessionService svc) =>
                input is null ? Error(400, "Некорректное тело запроса.") : Handle(() => svc.Scan(id, input.Code)));

            app.MapPost("/api/sessions/{id}/undo", (string id, SessionService svc) =>
                Handle(() => svc.UndoLastScan(id)));

            app.MapPost("/api/sessions/{id}/confirm", (string id, ConfirmInput? input, SessionService svc) =>
                input is null
                    ? Error(400, "Некорректное тело запроса.")
                    : Handle(() => svc.Confirm(id, input.ItemId, input.Confirmed)));

            app.MapPost("/api/sessions/{id}/finish", (string id, SessionService svc) =>
                Handle(() => svc.Finish(id)));

            app.MapPost("/api/sessions/{id}/reset", (string id, SessionService svc) =>
                Handle(() => svc.Reset(id)));

            await app.StartAsync();
            Console.WriteLine("Compacty scanner terminal (PWA + session API)");
            Console.WriteLine($"Catalog: {catalogPath} ({catalog.Products.Count} products)");
            Console.WriteLine($"Host: {host.Description}");
            Console.WriteLine($"Optimizer: {options.Optimizer}");
            Console.WriteLine($"Listening: {options.Listen}");
            Console.WriteLine("Open this URL on the Android terminal in the same network.");
            Console.WriteLine("DataWedge: Keystroke output -> Enter; or call POST /api/sessions/{id}/scan with {\"code\":\"...\"}");
            await app.WaitForShutdownAsync();
            return ExitOk;
        }
        catch (PrototypeException ex)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return ex.ExitCode;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return ExitRuntimeError;
        }
    }

    private static IResult Handle(Func<SessionStateDto> action)
    {
        try
        {
            return Results.Ok(action());
        }
        catch (SessionApiException ex)
        {
            return Error(ex.StatusCode, ex.Message);
        }
        catch (PrototypeException ex)
        {
            return Error(502, ex.Message);
        }
        catch (Exception ex)
        {
            return Error(500, ex.Message);
        }
    }

    private static IResult Error(int statusCode, string message)
    {
        return Results.Json(new { error = message }, statusCode: statusCode);
    }

    private static string ResolveCatalogPath(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            var fullPath = Path.GetFullPath(explicitPath);
            if (!File.Exists(fullPath))
            {
                throw new PrototypeException(1, $"Catalog not found: {fullPath}");
            }

            return fullPath;
        }

        foreach (var root in CandidateRoots())
        {
            foreach (var relative in new[]
                     {
                         Path.Combine("samples", "ScannerPrototype", "wms_export.csv"),
                         Path.Combine("samples", "ScannerPrototype", "catalog.json"),
                         "wms_export.csv",
                         "catalog.json",
                     })
            {
                var candidate = Path.Combine(root, relative);
                if (File.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }
        }

        throw new PrototypeException(
            2,
            "Catalog not found. Pass --catalog <json|csv> (for example --catalog samples/ScannerPrototype/wms_export.csv).");
    }

    private static string ResolveWebRoot()
    {
        foreach (var root in CandidateRoots())
        {
            foreach (var relative in new[] { "wwwroot", Path.Combine("samples", "ScannerTerminal", "wwwroot") })
            {
                var candidate = Path.Combine(root, relative);
                if (File.Exists(Path.Combine(candidate, "index.html")))
                {
                    return Path.GetFullPath(candidate);
                }
            }
        }

        throw new PrototypeException(1, "wwwroot with index.html was not found next to the terminal binary or in samples/ScannerTerminal/wwwroot.");
    }

    private static IEnumerable<string> CandidateRoots()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var directory = new DirectoryInfo(Path.GetFullPath(start));
            for (var depth = 0; depth < 8 && directory is not null; depth++, directory = directory.Parent)
            {
                if (seen.Add(directory.FullName))
                {
                    yield return directory.FullName;
                }
            }
        }
    }

    private static void PrintUsage(TextWriter writer)
    {
        writer.WriteLine("Compacty.Palletization.ScannerTerminal — PWA terminal client + collection session service");
        writer.WriteLine();
        writer.WriteLine("Usage:");
        writer.WriteLine("  Compacty.Palletization.ScannerTerminal [options]");
        writer.WriteLine();
        writer.WriteLine("Options:");
        writer.WriteLine("  --catalog <file>     Catalog JSON or CSV (default: samples/ScannerPrototype/wms_export.csv or catalog.json)");
        writer.WriteLine("  --host <path>        Path to Compacty.Palletization.Host (.exe or .dll)");
        writer.WriteLine("  --optimizer <spec>   Optimizer spec (default: beam:4; greedy, layer)");
        writer.WriteLine("  --listen <url>       Listen URL (default: http://0.0.0.0:5080)");
        writer.WriteLine("  --help               Show this help");
    }
}
