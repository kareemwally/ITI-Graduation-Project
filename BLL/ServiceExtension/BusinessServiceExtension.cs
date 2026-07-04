using BLL.AI;
using BLL.AI.Abstractions;
using BLL.AI.Providers;
using BLL.Managers;
using BLL.Managers.Authentication;
using BLL.Managers.AiManager;
using BLL.Managers.CloudinaryManager;
using BLL.Managers.Documents;
using BLL.Managers.EmailService;
using BLL.Managers.UsersDashboard;
using BLL.Managers.Verification;
using BLL.Government;
using BLL.Validators;
using BLL.Validators.Listings;
using DAL.ServiceExtension;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BLL.ServiceExtension
{
    public static class BusinessServiceExtension
    {
        public static IServiceCollection AddBusinessLogicLayer(
            this IServiceCollection services, IConfiguration configuration)
        {
            // ضيف السطر ده عشان الـ Controller يعرف ينده على الـ PurchaseOfferManager
            services.AddScoped<IPurchaseOfferManager, PurchaseOfferManager>();
            //----------
            services.AddDataAccessLayer(configuration);

            services.AddScoped<ICategoryManager, CategoryManager>();
            services.AddScoped<IListingManager, ListingManager>();

            // Order management
            services.AddScoped<IOfferManager, OfferManager>();
            services.AddScoped<IOrderManager, OrderManager>();

            // Chat
            services.AddScoped<IChatManager, ChatManager>();

            // Notifications
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<INotificationManager, NotificationManager>();

            // Contracts & Payments
            services.AddScoped<IContractManager, ContractManager>();

            // Disputes
            services.AddScoped<IDisputeManager, DisputeManager>();

            // Profile
            services.AddScoped<IProfileManager, ProfileManager>();

            // AI provider abstraction — swap Gemini/Claude/... purely via the "Ai:Provider" config key.
            services.AddHttpClient();
            services.AddScoped<IAiProvider, ItiGatewayAiProvider>();
            services.AddScoped<IAiProvider, GeminiAiProvider>();
            services.AddScoped<IAiProvider, ClaudeAiProvider>();
            services.AddScoped<IAiProviderResolver, AiProviderResolver>();
            services.AddScoped<IDocumentContentFetcher, HttpDocumentContentFetcher>();

            // AI features
            services.AddScoped<IAiSearchService, AiSearchService>();
            services.AddScoped<ISmartSearchManager, SmartSearchManager>();
            services.AddScoped<IVerificationManager, VerificationManager>();
            services.AddScoped<IDocumentManager, DocumentManager>();

            // Government registry check — implementation picked via "Gov:Verifier":
            //   Stub (default) · Playwright (browser on a dev/Egyptian machine) · N8n (webhook to
            //   an external n8n workflow that runs the browser where it can reach the portal).
            services.AddScoped<PlaywrightGovernmentVerifier>(); // always resolvable for session capture
            services.AddScoped<IGovernmentRegistryVerifier>(sp =>
                (configuration["Gov:Verifier"] ?? "Stub").ToLowerInvariant() switch
                {
                    "playwright" => sp.GetRequiredService<PlaywrightGovernmentVerifier>(),
                    "n8n" => new N8nGovernmentVerifier(
                        sp.GetRequiredService<IHttpClientFactory>(), configuration),
                    _ => new StubGovernmentVerifier(configuration)
                });

            // Payment service — switch between Simulated and Paymob here
            var usePaymob = configuration.GetValue<bool>("PaymobSettings:UsePaymob");
            if (usePaymob)
                services.AddScoped<IPaymentService, PaymobPaymentService>();
            else
                services.AddScoped<IPaymentService, SimulatedPaymentService>();

            services.AddValidatorsFromAssemblyContaining<CreateListingDtoValidator>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IEmailService, EmailService>();
            services.AddScoped<ICloudinaryService, CloudinaryService>();
            services.AddScoped<IDashboardService, DashboardService>();

            return services;
        }
    }
}