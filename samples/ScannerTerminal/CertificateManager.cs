using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Compacty.Palletization.Scanner;

namespace Compacty.Palletization.ScannerTerminal;

internal sealed record TlsCertificateInfo(
    X509Certificate2 Certificate,
    string PfxPath,
    string? PublicCertificatePath,
    bool SelfSigned);

internal static class CertificateManager
{
    public static TlsCertificateInfo LoadOrCreate(string? explicitCertPath, string? password, IEnumerable<string> listenHosts)
    {
        var pfxPassword = password ?? Environment.GetEnvironmentVariable("COMPACTY_CERT_PASSWORD") ?? "";
        if (!string.IsNullOrWhiteSpace(explicitCertPath))
        {
            var fullPath = PathLookup.ResolveExistingFile(explicitCertPath);
            if (fullPath is null)
            {
                throw new PrototypeException(1, $"HTTPS certificate not found: {explicitCertPath}");
            }

            X509Certificate2 cert;
            try
            {
                cert = X509CertificateLoader.LoadPkcs12FromFile(fullPath, pfxPassword, X509KeyStorageFlags.Exportable);
            }
            catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
            {
                throw new PrototypeException(2, $"Cannot load HTTPS certificate '{fullPath}': {ex.Message}");
            }

            if (!cert.HasPrivateKey)
            {
                cert.Dispose();
                throw new PrototypeException(2, $"HTTPS certificate '{fullPath}' has no private key.");
            }

            var notAfter = cert.NotAfter.ToUniversalTime();
            if (notAfter < DateTime.UtcNow.AddDays(1))
            {
                cert.Dispose();
                throw new PrototypeException(2, $"HTTPS certificate '{fullPath}' is expired or expires within 24 hours ({notAfter:u}).");
            }

            return new TlsCertificateInfo(cert, fullPath, null, false);
        }

        var baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            baseDirectory = Path.Combine(AppContext.BaseDirectory, "data");
        }

        var directory = Path.Combine(baseDirectory, "Compacty", "ScannerTerminal");
        var pfxPath = Path.Combine(directory, "dev-cert.pfx");
        var crtPath = Path.Combine(directory, "dev-cert.crt");
        try
        {
            Directory.CreateDirectory(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new PrototypeException(1, $"Cannot create certificate directory '{directory}': {ex.Message}");
        }

        if (File.Exists(pfxPath))
        {
            try
            {
                var existing = X509CertificateLoader.LoadPkcs12FromFile(pfxPath, "", X509KeyStorageFlags.Exportable);
                if (existing.HasPrivateKey && existing.NotAfter.ToUniversalTime() > DateTime.UtcNow.AddDays(7))
                {
                    if (!File.Exists(crtPath))
                    {
                        try
                        {
                            File.WriteAllText(crtPath, existing.ExportCertificatePem() + Environment.NewLine, new UTF8Encoding(false));
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                        {
                            // Public cert export is optional for the server; the PFX is what Kestrel needs.
                        }
                    }

                    return new TlsCertificateInfo(existing, pfxPath, crtPath, true);
                }

                existing.Dispose();
            }
            catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
            {
                // Regenerate a broken/expired development certificate below.
            }
        }

        var certificate = CreateSelfSigned(listenHosts);
        try
        {
            var pfxBytes = certificate.Export(X509ContentType.Pfx, "");
            File.WriteAllBytes(pfxPath, pfxBytes);
            File.WriteAllText(crtPath, certificate.ExportCertificatePem() + Environment.NewLine, new UTF8Encoding(false));
            return new TlsCertificateInfo(certificate, pfxPath, crtPath, true);
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
        {
            certificate.Dispose();
            throw new PrototypeException(1, $"Cannot save development HTTPS certificate: {ex.Message}");
        }
    }

    private static X509Certificate2 CreateSelfSigned(IEnumerable<string> listenHosts)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=Compacty Scanner Terminal (dev)",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment |
            X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign,
            true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            new OidCollection { new("1.3.6.1.5.5.7.3.1") },
            false));

        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        var machineName = Environment.MachineName;
        if (!string.IsNullOrWhiteSpace(machineName) && !machineName.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            san.AddDnsName(machineName);
        }

        san.AddIpAddress(IPAddress.Loopback);
        san.AddIpAddress(IPAddress.IPv6Loopback);
        foreach (var address in GetLocalIPv4Addresses())
        {
            san.AddIpAddress(address);
        }

        foreach (var host in listenHosts)
        {
            if (string.IsNullOrWhiteSpace(host) || host is "0.0.0.0" or "*" or "+" or "::" or "localhost")
            {
                continue;
            }

            if (IPAddress.TryParse(host, out var ip))
            {
                if (!ip.Equals(IPAddress.Any) && !ip.Equals(IPAddress.IPv6Any) &&
                    !ip.Equals(IPAddress.Loopback) && !ip.Equals(IPAddress.IPv6Loopback))
                {
                    san.AddIpAddress(ip);
                }
            }
            else if (!host.StartsWith("127.", StringComparison.Ordinal))
            {
                san.AddDnsName(host);
            }
        }

        request.CertificateExtensions.Add(san.Build());
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
    }

    public static List<IPAddress> GetLocalIPv4Addresses()
    {
        var addresses = new List<IPAddress>();
        try
        {
            foreach (var networkInterface in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (networkInterface.OperationalStatus != OperationalStatus.Up ||
                    networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                foreach (var unicast in networkInterface.GetIPProperties().UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily == AddressFamily.InterNetwork)
                    {
                        addresses.Add(unicast.Address);
                    }
                }
            }
        }
        catch (NetworkInformationException)
        {
            // Best effort; localhost SANs are still present.
        }

        return addresses;
    }
}
