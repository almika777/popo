using Popo.Portfolio.Services;
using Microsoft.AspNetCore.Mvc;
using Popo.Api.Services;
using Popo.Portfolio;

namespace Popo.Api.Controllers;

public sealed record CreatePortfolioRequest(string Name);

[ApiController]
[Route("api/portfolios")]
public sealed class PortfoliosController(PortfoliosService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PortfolioRecord>>> Get(CancellationToken cancellationToken)
        => Ok(await service.GetAsync(cancellationToken));

    [HttpPost]
    public async Task<ActionResult<PortfolioRecord>> Create(CreatePortfolioRequest request, CancellationToken cancellationToken)
        => Ok(await service.CreateAsync(request.Name, cancellationToken));
}
