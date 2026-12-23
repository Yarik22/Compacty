using System.Net;
using Compacty.Palletization.Scanner;
using Compacty.Palletization.ScannerTerminal;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Compacty.Palletization.ScannerTerminal;

internal sealed record ListenEndpoint(Uri Uri, string Scheme, string Host, int Port, bool IsHttps);

internal sealed class TerminalOptions
{
    public string? CatalogPath { get; set; }
    public string? HostPath { get; set; }
    public string Optimizer { get; set; } = "beam:4";
    public List<string> ListenUrls { get; } = [];
    public string? CertPath { get; set; }
    public string? CertPassword { get; set; }
    public string? DataDir { get; set; }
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
                    options.ListenUrls.Add(RequireValue());
                    break;
                case "--cert":
                    options.CertPath = RequireValue();
                    break;
                case "--cert-password":
                    options.CertPassword = RequireValue();
                    break;
                case "--data-dir":
                    options.DataDir = RequireValue();
                    break;
                default:
                    throw new PrototypeException(2, $"Unknown option '{name}'.");
            }
        }

        if (options.ListenUrls.Count == 0)
        {
            options.ListenUrls.Add("http://0.0.0.0:5080");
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

            var endpoints = ParseEndpoints(options.ListenUrls);
            TlsCertificateInfo? tlsCertificate = null;
            if (endpoints.Any(endpoint => endpoint.IsHttps))
            {
                tlsCertificate = CertificateManager.LoadOrCreate(
                    options.CertPath,
                    options.CertPassword,
                    endpoints.Select(endpoint => endpoint.Host));
            }

            var catalogPath = ResolveCatalogPath(options.CatalogPath);
            var catalog = ScanCatalog.Load(catalogPath);
            var host = HostRunner.ResolveHost(options.HostPath);
            var webRoot = ResolveWebRoot();
            var dataDir = ResolveDataDir(options.DataDir);
            var service = new SessionService(catalog, host, options.Optimizer, catalogPath, dataDir);
            foreach (var warning in service.LoadWarnings)
            {
                Console.Error.WriteLine($"warning: {warning}");
            }

            var builder = WebApplication.CreateBuilder();
            builder.Environment.WebRootPath = webRoot;
            builder.Environment.WebRootFileProvider = new PhysicalFileProvider(webRoot);
            builder.WebHost.ConfigureKestrel(kestrel =>
            {
                foreach (var endpoint in endpoints)
                {
                    void Configure(ListenOptions listenOptions)
                    {
                        if (endpoint.IsHttps)
                        {
                            listenOptions.UseHttps(tlsCertificate!.Certificate);
                        }
                    }

                    var endpointHost = endpoint.Host;
                    if (endpointHost is "0.0.0.0" or "*" or "+" or "::")
                    {
                        kestrel.ListenAnyIP(endpoint.Port, Configure);
                    }
                    else if (endpointHost.Equals("localhost", StringComparison.OrdinalIgnoreCase))
                    {
                        kestrel.ListenLocalhost(endpoint.Port, Configure);
                    }
                    else if (IPAddress.TryParse(endpointHost, out var address))
                    {
                        kestrel.Listen(address, endpoint.Port, Configure);
                    }
                    else
                    {
                        kestrel.ListenAnyIP(endpoint.Port, Configure);
                    }
                }
            });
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

            if (tlsCertificate?.PublicCertificatePath is { Length: > 0 } publicCertPath)
            {
                app.MapGet("/dev-cert.crt", () =>
                {
                    if (!File.Exists(publicCertPath))
                    {
                        return Results.NotFound();
                    }

                    return Results.File(
                        File.ReadAllBytes(publicCertPath),
                        "application/x-x509-ca-cert",
                        "compacty-dev-cert.crt");
                });
            }

            app.MapGet("/setup", () => Results.Content(BuildSetupHtml(endpoints, tlsCertificate), "text/html; charset=utf-8"));

            await app.StartAsync();
            Console.WriteLine("Compacty scanner terminal (PWA + session API)");
            Console.WriteLine($"Catalog: {catalogPath} ({catalog.Products.Count} products)");
            Console.WriteLine($"Host: {host.Description}");
            Console.WriteLine($"Optimizer: {options.Optimizer}");
            foreach (var endpoint in endpoints)
            {
                Console.WriteLine($"Listening: {endpoint.Uri.GetLeftPart(UriPartial.Authority)}");
            }
            if (tlsCertificate is not null)
            {
                Console.WriteLine($"HTTPS certificate: {tlsCertificate.PfxPath} ({(tlsCertificate.SelfSigned ? "self-signed dev" : "custom")})");
                if (tlsCertificate.PublicCertificatePath is not null)
                {
                    Console.WriteLine($"Public certificate for Android trust: {tlsCertificate.PublicCertificatePath}");
                }
                if (tlsCertificate.SelfSigned)
                {
                    Console.WriteLine("Self-signed certificate: trust it on the Android terminal for PWA/service worker, or pass --cert with a trusted certificate.");
                }
            }
            Console.WriteLine($"Data dir: {service.DataDir}");
            var localAddresses = CertificateManager.GetLocalIPv4Addresses()
                .Select(address => address.ToString())
                .Distinct(StringComparer.Ordinal)
                .ToList();
            foreach (var endpoint in endpoints)
            {
                if (endpoint.Host is "0.0.0.0" or "*" or "+" or "::")
                {
                    foreach (var address in localAddresses)
                    {
                        Console.WriteLine($"On this network: {endpoint.Uri.Scheme}://{address}:{endpoint.Port}/");
                    }
                }
            }
            if (localAddresses.Count > 0)
            {
                var setupEndpoint = endpoints.FirstOrDefault(endpoint => !endpoint.IsHttps) ?? endpoints[0];
                var setupHost = setupEndpoint.Host is "0.0.0.0" or "*" or "+" or "::"
                    ? localAddresses[0]
                    : setupEndpoint.Host;
                Console.WriteLine($"Setup page: {setupEndpoint.Uri.Scheme}://{setupHost}:{setupEndpoint.Port}/setup");
            }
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

    private static string BuildSetupHtml(IReadOnlyList<ListenEndpoint> endpoints, TlsCertificateInfo? tlsCertificate)
    {
        var localAddresses = CertificateManager.GetLocalIPv4Addresses()
            .Select(address => address.ToString())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var urls = new List<string>();
        foreach (var endpoint in endpoints)
        {
            var hosts = endpoint.Host is "0.0.0.0" or "*" or "+" or "::"
                ? localAddresses
                : [endpoint.Host];
            foreach (var host in hosts)
            {
                urls.Add($"{endpoint.Uri.Scheme}://{host}:{endpoint.Port}/");
            }
        }

        var urlItems = string.Join("", urls.Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(url => $"<li><a href=\"{WebUtility.HtmlEncode(url)}\">{WebUtility.HtmlEncode(url)}</a></li>"));
        var certBlock = tlsCertificate?.SelfSigned == true && tlsCertificate.PublicCertificatePath is not null
            ? """
              <section>
                <h2>2. Доверие сертификату на Android</h2>
                <p><a href="/dev-cert.crt">Скачать dev-cert.crt</a></p>
                <ol>
                  <li>Откройте эту страницу на Android по HTTP-адресу из списка выше и скачайте <code>dev-cert.crt</code>.</li>
                  <li>Настройки → Безопасность → Шифрование и учётные данные → Установить сертификат → Сертификат CA.</li>
                  <li>Выберите скачанный <code>compacty-dev-cert.crt</code> и подтвердите установку.</li>
                  <li>Откройте HTTPS-адрес из списка выше в Chrome.</li>
                </ol>
                <p class="muted">Если IP компьютера изменился, удалите dev-cert.pfx/dev-cert.crt на компьютере и перезапустите сервер. Для доверенного сертификата используйте <code>--cert</code> (mkcert/корпоративный CA).</p>
              </section>
              """
            : tlsCertificate is not null
                ? """
                  <section>
                    <h2>2. HTTPS</h2>
                    <p>HTTPS включён с сертификатом <code>--cert</code>. Убедитесь, что Android доверяет этому сертификату, затем откройте HTTPS-адрес из списка выше в Chrome.</p>
                  </section>
                  """
                : """
                  <section>
                    <h2>2. HTTPS</h2>
                    <p>HTTPS не включён. Запустите сервер с <code>--listen https://0.0.0.0:5443</code>, чтобы установить PWA на Android (подробности в README).</p>
                  </section>
                  """;

        return $$"""
                 <!doctype html>
                 <html lang="ru">
                 <head>
                   <meta charset="utf-8">
                   <meta name="viewport" content="width=device-width, initial-scale=1">
                   <title>Compacty — подключение Android</title>
                   <style>
                     :root { color-scheme: light; }
                     body { margin: 0; padding: 20px; background: #f1f5f9; color: #0f172a; font-family: system-ui, -apple-system, "Segoe UI", Roboto, Arial, sans-serif; line-height: 1.45; }
                     main { max-width: 720px; margin: 0 auto; }
                     h1 { font-size: 22px; }
                     h2 { font-size: 17px; margin-top: 0; }
                     section { background: #fff; border: 1px solid #dbe3ee; border-radius: 14px; padding: 16px; margin: 14px 0; }
                     code { background: #eef2f7; padding: 1px 5px; border-radius: 5px; }
                     li { margin: 4px 0; }
                     a { color: #1d4ed8; font-weight: 600; }
                     .muted { color: #64748b; font-size: 13px; }
                   </style>
                 </head>
                 <body>
                 <main>
                   <h1>Compacty Scanner Terminal — подключение Android</h1>
                   <section>
                     <h2>1. Открыть терминал</h2>
                     <ul>{{urlItems}}</ul>
                     <p class="muted">Телефон и компьютер должны быть в одной Wi-Fi-сети; разрешите порты в брандмауэре Windows.</p>
                   </section>
                   {{certBlock}}
                   <section>
                     <h2>3. Установка PWA и офлайн</h2>
                     <ol>
                       <li>Откройте HTTPS-адрес в Chrome на Android.</li>
                       <li>Меню Chrome → «Установить приложение» / «Добавить на главный экран».</li>
                       <li>Проверка без сканера: введите коды <code>359032281031600003</code> (SSCC), <code>15903228103169</code>, <code>(01)18437027051361</code> и подтвердите шаги.</li>
                       <li>Офлайн: отсканируйте/введите короб, выключите Wi-Fi, введите ещё код — он попадёт в «В очереди»; после возврата сети очередь отправится автоматически.</li>
                     </ol>
                   </section>
                 </main>
                 </body>
                 </html>
                 """;
    }

    private static List<ListenEndpoint> ParseEndpoints(IEnumerable<string> urls)
    {
        var result = new List<ListenEndpoint>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in urls)
        {
            if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new PrototypeException(2, $"Invalid listen URL '{raw}'. Use http://0.0.0.0:5080 or https://0.0.0.0:5443.");
            }

            if ((!string.IsNullOrEmpty(uri.AbsolutePath) && uri.AbsolutePath != "/") ||
                !string.IsNullOrEmpty(uri.Query) ||
                !string.IsNullOrEmpty(uri.Fragment))
            {
                throw new PrototypeException(2, $"Listen URL '{raw}' must contain only scheme, host and port.");
            }

            var host = string.IsNullOrWhiteSpace(uri.Host) ? "0.0.0.0" : uri.Host;
            if (uri.Port is <= 0 or > 65535)
            {
                throw new PrototypeException(2, $"Invalid port in listen URL '{raw}'.");
            }

            var key = $"{uri.Scheme}://{host}:{uri.Port}";
            if (!seen.Add(key))
            {
                continue;
            }

            result.Add(new ListenEndpoint(uri, uri.Scheme, host, uri.Port, uri.Scheme == Uri.UriSchemeHttps));
        }

        if (result.Count == 0)
        {
            throw new PrototypeException(2, "At least one --listen URL is required.");
        }

        return result;
    }

    private static string ResolveDataDir(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            return Path.GetFullPath(explicitPath);
        }

        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(baseDir))
        {
            baseDir = Path.Combine(AppContext.BaseDirectory, "data");
        }

        return Path.Combine(baseDir, "Compacty", "ScannerTerminal", "sessions");
    }

    private static string ResolveCatalogPath(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            var resolved = PathLookup.ResolveExistingFile(explicitPath);
            if (resolved is null)
            {
                throw new PrototypeException(1, $"Catalog not found: {explicitPath} (relative paths are also resolved from the repository root).");
            }

            return resolved;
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
        writer.WriteLine("  --listen <url>       Listen URL, repeatable (default: http://0.0.0.0:5080)");
        writer.WriteLine("  --cert <pfx>         PFX certificate for HTTPS (default: auto self-signed dev cert)");
        writer.WriteLine("  --cert-password <p>  PFX password (or env COMPACTY_CERT_PASSWORD)");
        writer.WriteLine("  --data-dir <dir>     Directory for persisted sessions");
        writer.WriteLine("  --help               Show this help");
    }
}
