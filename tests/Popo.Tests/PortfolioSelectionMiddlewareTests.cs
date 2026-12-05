using Microsoft.AspNetCore.Http;
using NUnit.Framework;
using Popo.Api;
using Popo.Storage;

namespace Popo.Tests;

public sealed class PortfolioSelectionMiddlewareTests
{
    [TestCase("2", 2, StatusCodes.Status200OK)]
    [TestCase("0", 1, StatusCodes.Status400BadRequest)]
    [TestCase("invalid", 1, StatusCodes.Status400BadRequest)]
    public async Task Header_SelectsPortfolioOrRejectsInvalidInput(string header, int expectedId, int expectedStatus)
    {
        var type = typeof(ApiServiceCollectionExtensions).Assembly.GetType("Popo.Api.PortfolioSelectionMiddleware");
        Assert.That(type, Is.Not.Null);
        var selection = new PortfolioSelection();
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Portfolio-Id"] = header;
        var nextCalled = false;
        RequestDelegate next = _ => { nextCalled = true; return Task.CompletedTask; };
        var middleware = Activator.CreateInstance(type!, next)!;
        await (Task)type!.GetMethod("InvokeAsync")!.Invoke(middleware, [context, selection])!;

        Assert.That(context.Response.StatusCode, Is.EqualTo(expectedStatus));
        Assert.That(selection.Id, Is.EqualTo(expectedId));
        Assert.That(nextCalled, Is.EqualTo(expectedStatus == StatusCodes.Status200OK));
    }
}
