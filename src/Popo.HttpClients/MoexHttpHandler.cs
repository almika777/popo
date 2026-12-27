using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Popo.HttpClients;

internal static class MoexHttpHandler
{
    public static SocketsHttpHandler Create()
    {
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck
        };

        policy.CustomTrustStore.Add(LoadCertificate("russian_trusted_root_ca.crt"));
        policy.ExtraStore.Add(LoadCertificate("russian_trusted_sub_ca.crt"));
        policy.ApplicationPolicy.Add(new Oid("1.3.6.1.5.5.7.3.1"));

        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            MaxConnectionsPerServer = 4
        };
        handler.SslOptions.CertificateChainPolicy = policy;
        return handler;
    }

    private static X509Certificate2 LoadCertificate(string name)
    {
        var resourceName = $"certs.moex.{name}";
        using var stream = typeof(MoexHttpHandler).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing MOEX certificate resource: {resourceName}.");
        using var reader = new StreamReader(stream);
        return X509Certificate2.CreateFromPem(reader.ReadToEnd());
    }
}

internal sealed class MoexHostHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri;
        if (uri is null || !uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(uri.Host, "iss.moex.com", StringComparison.OrdinalIgnoreCase))
        {
            throw new HttpRequestException("MOEX requests require an HTTPS connection to iss.moex.com.");
        }

        return base.SendAsync(request, cancellationToken);
    }
}
