using System.Globalization;
using Popo.Storage;

namespace Popo.Api;

public sealed class PortfolioSelectionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, PortfolioSelection selection)
    {
        if (context.Request.Headers.TryGetValue("X-Portfolio-Id", out var header))
        {
            if (header.Count != 1 || !int.TryParse(header[0], NumberStyles.None, CultureInfo.InvariantCulture, out var portfolioId) || portfolioId <= 0)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            selection.Id = portfolioId;
        }

        await next(context);
    }
}
