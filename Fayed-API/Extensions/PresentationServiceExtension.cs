using BLL.DTOs.Common;
using BLL.Settings;
using DAL.Data;
using DAL.Models;
using Fayed_API.Middlewares;
using Fayed_API.Services;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Reflection;
using System.Text;
using System.Threading.RateLimiting;

namespace Fayed_API.Extensions
{
    public static class PresentationServiceExtension
    {
        public static IServiceCollection AddPresentationLayer(
            this IServiceCollection services, IConfiguration configuration)
        {
            services.AddFluentValidationAutoValidation();

            services.AddControllers()
                .AddJsonOptions(options =>
                    // Enums bind from / serialize to their names ("Approved", "Published", "Scrap")
                    // rather than numbers — clearer and safer for the frontend contract.
                    options.JsonSerializerOptions.Converters.Add(
                        new System.Text.Json.Serialization.JsonStringEnumConverter()))
                .ConfigureApiBehaviorOptions(options =>
                {
                    options.InvalidModelStateResponseFactory = context =>
                    {
                        var errors = context.ModelState.Values
                            .SelectMany(v => v.Errors)
                            .Select(e => e.ErrorMessage)
                            .Where(e => !string.IsNullOrWhiteSpace(e))
                            .ToList();

                        var response = BaseResponse.Failure("فشل التحقق من صحة البيانات.", errors, 400);
                        return new BadRequestObjectResult(response);
                    };
                });

            services.AddSignalR();

            // CORS
            // ===== CORS Configuration (Fixed for Preflight & Production) =====
            var allowedOrigins = new[]
                        {
                "https://fayed-frontend.vercel.app",
                "http://localhost:4200",
                "https://localhost:3000"
            };

            services.AddCors(options =>
            {
                options.AddPolicy("FrontendCorsPolicy", policy =>
                    policy.WithOrigins(allowedOrigins) // بيسمح بكل الروابط دي صراحة
                          .AllowAnyHeader()
                          .AllowAnyMethod()
                          .AllowCredentials()); // متوافقة تماماً لأننا محددين الـ Origins صراحة مش حاطين *
            });

            // Rate limiting
            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddPolicy("ai-extract", httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 5,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        }));

                // Smart search also calls the (paid) AI provider — keep anonymous abuse in check.
                options.AddPolicy("ai-search", httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 10,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        }));
            });

            services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new OpenApiInfo
                {
                    Title = "منصة فايد B2B - API Documentation",
                    Version = "v1",
                    Description = "دليل المطورين لربط الفرونت إند بنظام العقود والدفع والنزاعات"
                });

                c.IncludeXmlComments(Assembly.GetExecutingAssembly());

                c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    In = ParameterLocation.Header,
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "أدخل التوكن الخاص بك بالصيغة: Bearer {token}"
                });

                c.AddSecurityRequirement(new OpenApiSecurityRequirement
                {
                    { new OpenApiSecurityScheme
                      {
                          Reference = new OpenApiReference
                          {
                              Type = ReferenceType.SecurityScheme,
                              Id = "Bearer"
                          }
                      }, Array.Empty<string>() }
                });
            });

            services.AddHostedService<OrderCompletionBackgroundService>();

            // Real-time notifications via SignalR
            services.AddScoped<BLL.Notifications.IRealTimeNotifier, RealTimeNotifier>();

            // ===== Strongly-typed Options with startup validation =====
            services.AddOptions<GeneralSettings>()
                .Bind(configuration.GetSection("GeneralSettings"))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.AddOptions<JwtSettings>()
                .Bind(configuration.GetSection("JwtSettings"))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.AddOptions<EmailSettings>()
                .Bind(configuration.GetSection("EmailSettings"))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.AddOptions<CloudinarySettings>()
                .Bind(configuration.GetSection("Cloudinary"))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.AddOptions<ContractSettings>()
                .Bind(configuration.GetSection("ContractSettings"))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.AddOptions<PaymobSettings>()
                .Bind(configuration.GetSection("PaymobSettings"))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            // ===== Data Protection (persist keys across restarts) =====
            services.AddDataProtection()
                .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "fayed-keys")))
                .SetApplicationName("Fayed");

            // ===== Identity =====
            services.AddIdentity<User, IdentityRole<int>>(options =>
            {
                options.SignIn.RequireConfirmedEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
            })
            .AddEntityFrameworkStores<FayedDbContext>()
            .AddDefaultTokenProviders();

            services.AddScoped<IAuthorizationHandler, VerifiedFactoryHandler>();
            services.AddScoped<IAuthorizationHandler, AdminOnlyHandler>();

            services.AddAuthorization(options =>
            {
                options.AddPolicy("VerifiedFactoryOnly", policy =>
                    policy.Requirements.Add(new VerifiedFactoryRequirement()));
                options.AddPolicy("AdminOnly", policy =>
                    policy.Requirements.Add(new AdminOnlyRequirement()));
            });

            var jwtSettings = configuration.GetSection("JwtSettings");

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,

                    ValidIssuer = jwtSettings["Issuer"],
                    ValidAudience = jwtSettings["Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["SecretKey"]!))
                };

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;

                        if (!string.IsNullOrEmpty(accessToken) &&
                            (path.StartsWithSegments("/hubs/chat") || path.StartsWithSegments("/hubs/notifications")))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    }
                };
            });

            return services;
        }
    }
}
