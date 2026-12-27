using Popo.Core.Common;

namespace Popo.MarketData.Issuers;

public sealed class IssuerLogoManagementService(
    IIssuerLogoIssuerProvider issuerProvider,
    IssuerLogoFileStore fileStore)
{
    public async Task<IReadOnlyList<IssuerLogoListItem>> GetIssuersAsync(CancellationToken cancellationToken)
    {
        var issuers = await issuerProvider.GetAllAsync(cancellationToken);
        return issuers
            .Select(issuer => new IssuerLogoListItem(issuer.EmitterId, issuer.Title, fileStore.HasLogo(issuer.EmitterId)))
            .ToArray();
    }

    public async Task UploadAsync(int emitterId, string extension, Stream content, CancellationToken cancellationToken)
    {
        if (!await issuerProvider.ExistsAsync(emitterId, cancellationToken))
            throw new ApplicationResourceNotFoundException("Эмитент не найден.");

        await fileStore.SaveAsync(emitterId, extension, content, cancellationToken);
    }

    public async Task<IssuerLogoImage> GetLogoAsync(int emitterId, CancellationToken cancellationToken) =>
        await fileStore.GetAsync(emitterId, cancellationToken)
        ?? throw new ApplicationResourceNotFoundException("Логотип эмитента не найден.");
}
