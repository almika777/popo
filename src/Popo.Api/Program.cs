using Popo.Api;
using Popo.Api.Jobs;
using Hangfire;
using Scalar.AspNetCore;

if (args is ["--healthcheck"])
{
    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        using var response = await client.GetAsync("http://127.0.0.1:8080/health");
        Environment.ExitCode = response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (HttpRequestException)
    {
        Environment.ExitCode = 1;
    }
    catch (OperationCanceledException)
    {
        Environment.ExitCode = 1;
    }
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

builder.Services.AddPopoApiServices(builder.Configuration);
builder.Services.AddPopoBackgroundJobs(builder.Configuration);


var app = builder.Build();

PopoDatabaseInitializer.Initialize(app);
app.Services.GetRequiredService<RecurringJobsScheduler>().RemoveAll();

app.UseExceptionHandler();
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = [new DockerLocalRequestsOnlyAuthorizationFilter()]
});

app.UseCors("LocalFrontend");
app.UseMiddleware<PortfolioSelectionMiddleware>();
app.MapControllers();
app.MapOpenApi();
app.MapScalarApiReference();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.Run();
