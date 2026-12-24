using System.Text.Json;
using System.Text.Json.Serialization;
using Asp.Versioning;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.OpenApi.Models;
using Serilog;
using Serilog.Events;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Infrastructure;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Cross-cutting API setup shared by every module: errors, JSON, versioning, logging and health checks.
/// </summary>
public static class ApiFoundationExtensions
{
    /// <summary>Development only: lets the mobile app's browser view (Expo web on port 8081) call the API.</summary>
    internal const string DevAppCorsPolicy = "DevMobileAppWeb";

    public static IServiceCollection AddApiFoundation(this IServiceCollection services, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);

        // Errors: every error response is RFC 7807 Problem Details with "code" and "traceId".
        services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDetailsDefaults.Apply);
        services.AddExceptionHandler<ApiExceptionHandler>();

        // JSON: camelCase, enums as strings, unknown properties rejected.
        services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));
        services.AddControllers(options => options.Conventions.Add(new RequireSignInByDefault()))
            .AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions))
            .ConfigureApiBehaviorOptions(options =>
                options.InvalidModelStateResponseFactory = ProblemDetailsDefaults.InvalidModelState);

        AddVersioning(services);

        // Swagger UI is only switched on in Development.
        if (environment.IsDevelopment())
        {
            // The mobile app's browser view (Expo web, D-086) runs on another port during development. No CORS at all
            // outside Development: the web apps call the API through their own host, and phones don't need it.
            services.AddCors(options => options.AddPolicy(DevAppCorsPolicy, policy => policy
                .WithOrigins("http://localhost:8081", "http://127.0.0.1:8081")
                .AllowAnyHeader()
                .AllowAnyMethod()
                .WithExposedHeaders("ETag", "Retry-After", "X-Correlation-Id")));
            services.AddEndpointsApiExplorer();
            services.AddSwaggerGen(options => options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Worker Marketplace API",
                Version = "v1",
                Description = "Contract: Documentation/05_API (approved v1.0).",
            }));
        }

        services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(365));
        services.AddProxyHeaders();
        services.AddApiRateLimits();

        return services;
    }

    public static WebApplication UseApiFoundation(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseForwardedHeaders(); // first: everything after sees the real caller (trusted proxies only)
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseMiddleware<IdempotencyBuffering>();
        // One line per request: method, path, status, time. No query string or body; secret path parts are hidden.
        app.UseSerilogRequestLogging(options =>
            options.GetMessageTemplateProperties = (context, path, elapsed, status) =>
            [
                new LogEventProperty("RequestMethod", new ScalarValue(context.Request.Method)),
                new LogEventProperty("RequestPath", new ScalarValue(LogRedaction.Path(path))),
                new LogEventProperty("StatusCode", new ScalarValue(status)),
                new LogEventProperty("Elapsed", new ScalarValue(elapsed)),
            ]);
        if (app.Environment.IsDevelopment())
        {
            app.UseCors(DevAppCorsPolicy);
        }

        app.UseExceptionHandler();
        app.UseStatusCodePages(); // empty 404/405/415 responses become Problem Details too

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI(options =>
                options.SwaggerEndpoint("/swagger/v1/swagger.json", "Worker Marketplace API v1"));
        }
        else
        {
            app.UseHsts();
            app.UseHttpsRedirection();
        }

        MapHealthChecks(app);

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.MapControllers();

        return app;
    }

    /// <summary>Version in the URL path (/api/v1/...).</summary>
    private static void AddVersioning(IServiceCollection services) =>
        services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = false;
                options.ReportApiVersions = true;
                options.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });

    /// <summary>Health checks live outside /api.</summary>
    private static void MapHealthChecks(WebApplication app)
    {
        app.MapHealthChecks(ApiRoutes.HealthLive, new HealthCheckOptions
        {
            Predicate = _ => false, // "the process is up" - no dependencies checked
            ResponseWriter = HealthResponseWriter.WriteAsync,
        }).AllowAnonymous();
        app.MapHealthChecks(ApiRoutes.HealthReady, new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(HealthTags.Ready),
            ResponseWriter = HealthResponseWriter.WriteAsync,
        }).AllowAnonymous();
    }

    private static void ConfigureJson(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        options.Converters.Add(new JsonStringEnumConverter());
    }
}
