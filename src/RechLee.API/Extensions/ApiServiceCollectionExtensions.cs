using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using RechLee.API.Middleware;
using RechLee.API.Options;
using RechLee.API.Services;
using RechLee.Application.Abstractions.Realtime;
using RechLee.Infrastructure.Options;

namespace RechLee.API.Extensions;

internal static class ApiServiceCollectionExtensions
{
    private const int MinimumJwtKeyByteLength = 32;

    public static IServiceCollection AddApiServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddHttpContextAccessor();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();

        services.AddControllers()
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    var allErrors = context.ModelState.Values.SelectMany(v => v.Errors).ToArray();

                    var isPayloadTooLarge = allErrors.Any(e =>
                        e.ErrorMessage.Contains("length limit", StringComparison.OrdinalIgnoreCase) ||
                        (e.Exception is InvalidDataException ide &&
                         ide.Message.Contains("length limit", StringComparison.OrdinalIgnoreCase)));

                    if (isPayloadTooLarge)
                    {
                        var payloadProblem = ProblemDetailsHelper.CreatePayloadTooLarge(context.HttpContext);
                        return new ObjectResult(payloadProblem)
                        {
                            StatusCode = StatusCodes.Status413PayloadTooLarge,
                            ContentTypes = { "application/problem+json" }
                        };
                    }

                    var isInvalidMultipart = allErrors.Any(e =>
                        e.Exception is InvalidDataException ||
                        e.ErrorMessage.Contains("Failed to read the request form", StringComparison.OrdinalIgnoreCase));

                    if (isInvalidMultipart)
                    {
                        var multipartProblem = ProblemDetailsHelper.CreateInvalidMultipart(context.HttpContext);
                        return new BadRequestObjectResult(multipartProblem)
                        {
                            ContentTypes = { "application/problem+json" }
                        };
                    }

                    var problemDetails = ProblemDetailsHelper.CreateValidation(
                        context.HttpContext,
                        context.ModelState);

                    return new BadRequestObjectResult(problemDetails)
                    {
                        ContentTypes = { "application/problem+json" }
                    };
                };
            });

        services.AddJwtAuthentication();
        services.AddAuthorization();
        services.AddSignalR(options =>
        {
            options.KeepAliveInterval = TimeSpan.FromSeconds(15);
            options.ClientTimeoutInterval = TimeSpan.FromSeconds(30);
            options.MaximumReceiveMessageSize = 96 * 1024;
        });
        services.AddSingleton<IUserIdProvider, SubUserIdProvider>();
        services.AddSingleton<ICallSessionManager, CallSessionManager>();
        services.Replace(ServiceDescriptor.Scoped<IRealtimeNotifier, SignalRRealtimeNotifier>());
        services.AddConfiguredCors(configuration);
        services.AddConfiguredRateLimiting(configuration);
        services.AddSwaggerDocumentation();

        return services;
    }

    private static void AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((options, jwtOptionsAccessor) =>
            {
                var jwtOptions = jwtOptionsAccessor.Value;

                SymmetricSecurityKey? signingKey = null;
                if (!string.IsNullOrWhiteSpace(jwtOptions.Key))
                {
                    if (Encoding.UTF8.GetByteCount(jwtOptions.Key) < MinimumJwtKeyByteLength)
                    {
                        throw new InvalidOperationException(
                            $"JWT imzalama anahtarı (Jwt:Key) en az {MinimumJwtKeyByteLength} byte uzunluğunda olmalıdır.");
                    }

                    signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key));
                }

                options.RequireHttpsMetadata = false;
                options.SaveToken = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey,
                    IssuerSigningKeyResolver = signingKey is null
                        ? (_, _, _, _) => Array.Empty<SecurityKey>()
                        : null,
                    RoleClaimType = ClaimTypes.Role
                };

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        if (!string.IsNullOrWhiteSpace(accessToken) &&
                            context.HttpContext.Request.Path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    },
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;

                        var problem = ProblemDetailsHelper.Create(
                            context.HttpContext,
                            StatusCodes.Status401Unauthorized,
                            "Yetkisiz erişim.",
                            "Bu işlem için geçerli bir kimlik doğrulama anahtarı gereklidir.",
                            "UNAUTHORIZED");

                        await context.Response.WriteAsJsonAsync(
                            problem,
                            options: null,
                            contentType: "application/problem+json",
                            cancellationToken: context.HttpContext.RequestAborted);
                    },
                    OnForbidden = async context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;

                        var problem = ProblemDetailsHelper.Create(
                            context.HttpContext,
                            StatusCodes.Status403Forbidden,
                            "Erişim engellendi.",
                            "Bu kaynağa erişim yetkiniz bulunmamaktadır.",
                            "FORBIDDEN_ACTION");

                        await context.Response.WriteAsJsonAsync(
                            problem,
                            options: null,
                            contentType: "application/problem+json",
                            cancellationToken: context.HttpContext.RequestAborted);
                    }
                };
            });
    }

    private static void AddConfiguredCors(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var corsOptions = configuration.GetSection(CorsOptions.SectionName).Get<CorsOptions>() ?? new CorsOptions();
        var rawOrigins = corsOptions.AllowedOrigins
            .Where(origin => !string.IsNullOrWhiteSpace(origin))
            .Select(origin => origin.Trim())
            .ToArray();

        if (rawOrigins.Any(origin => string.Equals(origin, "*", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                "CORS yapılandırmasında AllowCredentials() ile birlikte wildcard ('*') kökenine izin verilmez.");
        }

        var allowedOrigins = rawOrigins
            .Select(origin => origin.TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (allowedOrigins.Length == 0)
        {
            allowedOrigins = ["http://localhost:3000"];
        }

        services.AddCors(options =>
        {
            options.AddPolicy(CorsOptions.PolicyName, policy =>
            {
                policy.WithOrigins(allowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials();
            });
        });
    }

    private static void AddConfiguredRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var rateOptions = configuration
            .GetSection(RateLimitingOptions.SectionName)
            .Get<RateLimitingOptions>() ?? new RateLimitingOptions();

        var authPermitLimit = Math.Max(1, rateOptions.AuthPermitLimit);
        var authWindow = TimeSpan.FromSeconds(Math.Max(1, rateOptions.AuthWindowSeconds));
        var writePermitLimit = Math.Max(1, rateOptions.WritePermitLimit);
        var writeWindow = TimeSpan.FromSeconds(Math.Max(1, rateOptions.WriteWindowSeconds));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                var problem = ProblemDetailsHelper.Create(
                    context.HttpContext,
                    StatusCodes.Status429TooManyRequests,
                    "Çok fazla istek.",
                    "İstek sınırı aşıldı. Lütfen kısa bir süre sonra tekrar deneyiniz.",
                    "RATE_LIMIT_EXCEEDED");

                await context.HttpContext.Response.WriteAsJsonAsync(
                    problem,
                    options: null,
                    contentType: "application/problem+json",
                    cancellationToken: cancellationToken);
            };

            options.AddPolicy(RateLimitingOptions.AuthPolicyName, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = authPermitLimit,
                        Window = authWindow,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });

            options.AddPolicy(RateLimitingOptions.WritePolicyName, httpContext =>
            {
                var partitionKey = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? httpContext.User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "unknown";

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = writePermitLimit,
                        Window = writeWindow,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });
        });
    }

    private static void AddSwaggerDocumentation(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "RechLee API",
                Version = "v1",
                Description = "RechLee dikey Reels videoları ve fotoğraf paylaşım platformu RESTful API dokümantasyonu."
            });

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "JWT Access Token değerini giriniz."
            });

            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = []
            });

            var xmlFiles = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "RechLee.API.xml"),
                Path.Combine(AppContext.BaseDirectory, "RechLee.Application.xml")
            };

            foreach (var xmlFile in xmlFiles)
            {
                if (File.Exists(xmlFile))
                {
                    options.IncludeXmlComments(xmlFile);
                }
            }
        });
    }
}
