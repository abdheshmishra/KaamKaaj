using System.Text.Json;
using System.Text.Json.Serialization;
using Asp.Versioning;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using Serilog;
using Serilog.Events;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Infrastructure;

namespace WorkerMarketplace.API.Foundation;

/// <summary>Cross-cutting API setup shared by every module (API_CONTRACT §1, §4, §5).</summary>
public static class ApiFoundationExtensions
{
    public static IServiceCollection AddApiFoundation(this IServiceCollection services, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);

        // Errors: every error response is RFC 7807 Problem Details with "code" and "traceId".
        services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDetailsDefaults.Apply);
        services.AddExceptionHandler<ApiExceptionHandler>();

        // JSON: camelCase, enums as strings, unknown properties rejected (API_CONTRACT §1, §5).
        services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));
        services.AddControllers(options => options.Conventions.Add(new WorkerMarketplace.API.Identity.RequireSignInByDefault()))
            .AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions))
            .ConfigureApiBehaviorOptions(options =>
                options.InvalidModelStateResponseFactory = ProblemDetailsDefaults.InvalidModelState);

        // Versioning: version in the URL path (/api/v1/...).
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

        // Swagger UI is only switched on in Development (API_CONTRACT §1).
        if (environment.IsDevelopment())
        {
            services.AddEndpointsApiExplorer();
            services.AddSwaggerGen(options => options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Worker Marketplace API",
                Version = "v1",
                Description = "Contract: Documentation/05_API (approved v1.0, D-037).",
            }));
        }

        services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(365));

        return services;
    }

    public static WebApplication UseApiFoundation(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseMiddleware<IdempotencyBuffering>();
        // One line per request: method, path, status, time. No query string or body; secret path parts are hidden.
        app.UseSerilogRequestLogging(options => options.GetMessageTemplateProperties = (context, path, elapsed, status) =>
        [
            new LogEventProperty("RequestMethod", new ScalarValue(context.Request.Method)),
            new LogEventProperty("RequestPath", new ScalarValue(LogRedaction.Path(path))),
            new LogEventProperty("StatusCode", new ScalarValue(status)),
            new LogEventProperty("Elapsed", new ScalarValue(elapsed)),
        ]);
        app.UseExceptionHandler();
        app.UseStatusCodePages(); // empty 404/405/415 responses become Problem Details too

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Worker Marketplace API v1"));
        }
        else
        {
            app.UseHsts();
            app.UseHttpsRedirection();
        }

        // Health checks live outside /api (API_CONTRACT §1).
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

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();

        return app;
    }

    private static void ConfigureJson(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        options.Converters.Add(new JsonStringEnumConverter());
    }
}

/// <summary>Problem Details rules used by both the exception handler and MVC.</summary>
internal static class ProblemDetailsDefaults
{
    public const string TypeBaseUri = "https://errors.workermarketplace.example/";

    public static void Apply(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        var status = problem.Status ?? context.HttpContext.Response.StatusCode;

        if (!problem.Extensions.TryGetValue("code", out var code) || code is not string)
        {
            code = CodeForStatus(status);
            problem.Extensions["code"] = code;
        }

        problem.Type = TypeBaseUri + code;
        problem.Extensions["traceId"] = CorrelationIdMiddleware.GetTraceId(context.HttpContext);
        problem.Extensions.Remove("requestId"); // keep one reference value only
    }

    public static IActionResult InvalidModelState(ActionContext context)
    {
        // Malformed JSON, wrong types or unknown properties: 400 BAD_REQUEST (API_CONTRACT §4, §5).
        var problem = new ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "The request could not be read.",
        };
        problem.Extensions["code"] = ErrorCodes.BadRequest;
        return new BadRequestObjectResult(problem)
        {
            ContentTypes = { "application/problem+json" },
        };
    }

    public static string CodeForStatus(int status) => status switch
    {
        StatusCodes.Status400BadRequest => ErrorCodes.BadRequest,
        StatusCodes.Status401Unauthorized => ErrorCodes.Unauthenticated,
        StatusCodes.Status403Forbidden => ErrorCodes.Forbidden,
        StatusCodes.Status404NotFound => ErrorCodes.NotFound,
        StatusCodes.Status405MethodNotAllowed => ErrorCodes.MethodNotAllowed,
        StatusCodes.Status409Conflict => ErrorCodes.ConcurrencyConflict,
        StatusCodes.Status412PreconditionFailed => ErrorCodes.PreconditionFailed,
        StatusCodes.Status413PayloadTooLarge => ErrorCodes.FileTooLarge,
        StatusCodes.Status415UnsupportedMediaType => ErrorCodes.UnsupportedFileType,
        StatusCodes.Status422UnprocessableEntity => ErrorCodes.ValidationFailed,
        StatusCodes.Status428PreconditionRequired => ErrorCodes.PreconditionRequired,
        StatusCodes.Status429TooManyRequests => ErrorCodes.RateLimited,
        StatusCodes.Status503ServiceUnavailable => ErrorCodes.ServiceUnavailable,
        _ => ErrorCodes.InternalError,
    };
}
