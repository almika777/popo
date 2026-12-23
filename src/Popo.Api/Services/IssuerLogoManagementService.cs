using Popo.Api.Models;
using Popo.Core.Common;
using Popo.MarketData.Issuers;

namespace Popo.Api.Services;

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

    public async Task UploadAsync(IssuerLogoUploadRequest request, CancellationToken cancellationToken)
    {
        if (!await issuerProvider.ExistsAsync(request.EmitterId, cancellationToken))
            throw new ApplicationResourceNotFoundException("Эмитент не найден.");

        await using var content = request.File!.OpenReadStream();
        await fileStore.SaveAsync(request.EmitterId, Path.GetExtension(request.File.FileName), content, cancellationToken);
    }

    public async Task<IssuerLogoImage> GetLogoAsync(int emitterId, CancellationToken cancellationToken) =>
        await fileStore.GetAsync(emitterId, cancellationToken)
        ?? throw new ApplicationResourceNotFoundException("Логотип эмитента не найден.");
}
