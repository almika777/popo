using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Popo.Api.Filters;
using Popo.Api.Controllers;
using Popo.Api.Models;
using Popo.Api.Services;
using Popo.Api.Services.Position;
using Popo.Api.Services.Trades;
using Popo.Api.Services.ClosedPositions;
using Popo.Api.Services.Statistics;
using Popo.Api.Validators;
using Popo.Core;
using Popo.HttpClients;
using Popo.Storage;

namespace Popo.Api;

public static class ApiServiceCollectionExtensions
{
    public static IServiceCollection AddPopoApiServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services
            .AddControllers(options =>
            {
                options.Filters.Add<FluentValidationActionFilter>();
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            })
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = _ => new BadRequestObjectResult("Проверьте введённые данные.");
        });
        services.AddOpenApi();
        services.AddCors(options => options.AddPolicy("LocalFrontend", policy => policy
            .WithOrigins(
                "http://localhost:3000",
                "http://127.0.0.1:3000",
                "http://localhost:7955",
                "http://127.0.0.1:7955")
            .AllowAnyHeader()
            .AllowAnyMethod()));
        services.AddPopoCore();
        services.AddExceptionHandler<ApiExceptionHandler>();
        services.AddProblemDetails();
        services.AddPopoHttpClients();
        services.AddPopoStorage(configuration.GetPopoConnectionString());
        services.AddSingleton(TimeProvider.System);
        services.AddClosedPositionSessionsApi(configuration);
        services.AddScoped<IValidator<BondSearchRequest>, BondSearchRequestValidator>();
        services.AddScoped<IValidator<BondDailyStatisticsRequest>, BondDailyStatisticsRequestValidator>();
        services.AddScoped<IValidator<IssuerLogoUploadRequest>, IssuerLogoUploadRequestValidator>();
        services.AddScoped<IValidator<ClosedPositionSessionsJobStatusRequest>, ClosedPositionSessionsJobStatusRequestValidator>();
        services.AddScoped<InvestmentStrategySettingsRequestValidator>();
        services.AddScoped<IValidator<InvestmentStrategySettingsRequest>>(provider =>
            provider.GetRequiredService<InvestmentStrategySettingsRequestValidator>());
        services.AddScoped<IValidator<UpdateExcludedIssuersRequest>, UpdateExcludedIssuersRequestValidator>();
        services.AddScoped<IValidator<RecommendationMonitorRequest>, RecommendationMonitorRequestValidator>();
        services.AddScoped<IValidator<RecommendationMonitorExclusionsRequest>, RecommendationMonitorExclusionsRequestValidator>();
        services.AddScoped<IValidator<InvestmentStrategyPresetRequest>, InvestmentStrategyPresetRequestValidator>();
        services.AddScoped<IValidator<UpsertMoneyMarketFundRequest>, UpsertMoneyMarketFundRequestValidator>();
        services.AddScoped<IValidator<UpsertPortfolioValuationRequest>, UpsertPortfolioValuationRequestValidator>();
        services.AddScoped<IValidator<UpsertPortfolioCashFlowRequest>, UpsertPortfolioCashFlowRequestValidator>();
        services.AddScoped<IValidator<PortfolioReturnQuery>, PortfolioReturnQueryValidator>();
        services.AddScoped<IValidator<PortfolioCurrencyAnalyticsRequest>, PortfolioCurrencyAnalyticsRequestValidator>();
        services.AddScoped<IValidator<UpsertPortfolioTradeRequest>, UpsertPortfolioTradeRequestValidator>();
        services.AddScoped<IValidator<CreatePortfolioRequest>, CreatePortfolioRequestValidator>();
        services.AddScoped<PortfoliosService>();
        services.AddScoped<IOpenPositionsService, OpenPositionService>();
        services.AddScoped<IPositionBuilderFactory, PositionBuilderFactory>();
        services.AddScoped<OpenPositionReferenceDataLoader>();
        services.AddScoped<IPortfolioPositionsService, PortfolioPositionsService>();
        services.AddScoped<PortfolioCurrencyAnalyticsService>();
        services.AddScoped<PortfolioTradesService>();
        services.AddScoped<MoneyMarketFundsPageService>();
        services.AddScoped<MoneyMarketFundManagementService>();
        services.AddScoped<PortfolioPageService>();
        services.AddScoped<PortfolioBenchmarkService>();
        services.AddScoped<HistoricalBondDailyPriceComparisonCalculator>();
        services.AddScoped<CurrentBondDailyPriceComparisonCalculator>();
        services.AddScoped<BondsStatisticsService>();
        services.AddScoped<StatisticsIncreasesService>();
        services.AddScoped<StatisticsDeclinesService>();
        services.AddScoped<StatisticsTurnoversService>();
        services.AddSingleton<IssuerLogoFileStore>();
        services.AddScoped<IssuerLogoManagementService>();
        services.AddScoped<PortfolioDataService>();
        services.AddScoped<CashRecommendationsPageService>();
        services.AddScoped<CashRecommendationSettingsService>();
        services.AddScoped<RecommendationMonitorsService>();
        services.AddScoped<InitializationService>();

        return services;
    }
}
