using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Api.Mcp;
using Asp.Versioning;
using Asp.Versioning.ApiExplorer;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using ModelContextProtocol.AspNetCore;
using Serilog;
using Services;

namespace Api.Setup;

public static class ServiceConfigurationExtensions
{
    public static void AddServices(this IServiceCollection services, IWebHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddValidation();
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();

        if (environment.IsProduction())
        {
            services.AddApplicationInsightsTelemetry();
        }

        services.AddSerilog();

        services.AddApiVersioning(static opt =>
        {
            opt.DefaultApiVersion = new ApiVersion(1);
            opt.AssumeDefaultVersionWhenUnspecified = true;
            opt.ApiVersionReader = new UrlSegmentApiVersionReader();
        }).AddApiExplorer(static opt =>
        {
            opt.GroupNameFormat = "'v'VVV";
            opt.SubstituteApiVersionInUrl = true;
        });

        services.AddOpenApiCore();

        services.AddSingleton<IAdditionalOpenApiDocumentNameResolver, ApiVersionDocumentNameResolver>();
        services.AddOpenApi("v1", static opt =>
        {
            opt.AddDocumentTransformer(static (document, _, _) =>
            {
                document.Servers = [];
                return Task.CompletedTask;
            });

            opt.AddOperationTransformer<DateOnlyExampleTransformer>();
            opt.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_1;
        });

        services.Configure<JsonOptions>(static opt =>
        {
            var serializerOptions = opt.SerializerOptions;
            serializerOptions.WriteIndented = true;
            serializerOptions.IncludeFields = true;
            serializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            serializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
            serializerOptions.PropertyNameCaseInsensitive = true;
            serializerOptions.Converters.Add(new JsonStringEnumConverter());
        });
        services.Configure<KestrelServerOptions>(static opt =>
        {
            opt.AddServerHeader = false;
        });

        services.AddOutputCache(static opt =>
        {
            opt.DefaultExpirationTimeSpan = TimeSpan.FromSeconds(10);
            opt.AddBasePolicy(static builder => builder.Cache());
        });

        services.AddHsts(static opt =>
        {
            opt.MaxAge = TimeSpan.FromDays(365);
            opt.IncludeSubDomains = true;
            opt.Preload = true;
        });

        services.AddHealthChecks();

        services.AddMcpServer()
            .WithHttpTransport(static options => options.SessionMode = HttpServerSessionMode.Stateless)
            .WithTools<BitcoinMarketTools>();

        services.AddHttpClient();

        services.ConfigureApplicationCookie(static options =>
        {
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });

        services.AddRateLimiter(static opt =>
        {
            opt.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(static httpContext =>
            {
                var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                var path = httpContext.Request.Path.ToString();

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: $"{ip}-{path}",
                    factory: static _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 5,
                        Window = TimeSpan.FromSeconds(30),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    });
            });

            opt.OnRejected = static async (context, cancellationToken) =>
            {
                context.HttpContext.Response.StatusCode = (int)HttpStatusCode.TooManyRequests;
                await context.HttpContext.Response
                    .WriteAsync("Too many requests. Please try again later.", cancellationToken)
                    .ConfigureAwait(false);
            };
        });

        services.AddScoped<IMarketClient, MarketClient>();
        services.AddScoped<IMarketService, MarketService>();
    }

    internal sealed class ApiVersionDocumentNameResolver(IApiVersionDescriptionProvider provider)
        : IAdditionalOpenApiDocumentNameResolver
    {
        public IEnumerable<string> ResolveDocumentNames() =>
            provider.ApiVersionDescriptions.Select(description => description.GroupName);
    }
}
