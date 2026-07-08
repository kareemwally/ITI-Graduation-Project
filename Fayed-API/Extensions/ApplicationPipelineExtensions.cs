using DAL.Data;
using DAL.Helpers;
using DAL.Models;
using Fayed_API.Middlewares;
using Fayed_API.Hubs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading.Tasks;

namespace Fayed_API.Extensions
{
    public static class ApplicationPipelineExtensions
    {
        // دالتك الأصلية زي ما هي بالمللي مفيش فيها حرف اتغير
        public static WebApplication ConfigurePipeline(this WebApplication app)
        {
            app.UseMiddleware<ExceptionMiddleware>();

            // Swagger is exposed in all environments (including production) so the deployed API is
            // browsable and testable at /swagger.
            app.UseSwagger();
            app.UseSwaggerUI(c =>
            {
                c.SwaggerEndpoint("/swagger/v1/swagger.json", "منصة فايد API v1");
                c.RoutePrefix = "swagger";
                c.DocumentTitle = "منصة فايد - API Documentation";
            });

            app.UseHttpsRedirection();

            // 🌟 الحل السحري هنا: تحديد المسارات أولاً قبل تفعيل سياسة الـ CORS والـ Rate Limiter
            app.UseRouting();

            app.UseCors("FrontendCorsPolicy");
            app.UseRateLimiter();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllers();
            app.MapHub<ChatHub>("/hubs/chat");
            app.MapHub<NotificationHub>("/hubs/notifications");

            // Deployment smoke-test endpoints: `/` identifies the running service, `/health` also
            // verifies database connectivity (503 when the DB is unreachable).
            app.MapGet("/", () => Results.Ok(new
            {
                service = "Fayed API",
                status = "Running",
                environment = app.Environment.EnvironmentName,
                docs = "/swagger",
                timestampUtc = DateTime.UtcNow
            }));

            app.MapGet("/health", async (FayedDbContext db) =>
            {
                var dbOk = await db.Database.CanConnectAsync();
                return dbOk
                    ? Results.Ok(new { status = "Healthy", database = "connected", timestampUtc = DateTime.UtcNow })
                    : Results.Json(
                        new { status = "Unhealthy", database = "unreachable", timestampUtc = DateTime.UtcNow },
                        statusCode: StatusCodes.Status503ServiceUnavailable);
            });

            return app;
        }

        // 🚀 الدالة الجديدة اللي ضفناها عشان تعمل المايجريشن والـ Seed على السيرفر
        public static async Task SeedDataAsync(this WebApplication app)
        {
            using var scope = app.Services.CreateScope();
            var services = scope.ServiceProvider;

            try
            {
                var context = services.GetRequiredService<FayedDbContext>();
                var userManager = services.GetRequiredService<UserManager<User>>();
                var roleManager = services.GetRequiredService<RoleManager<IdentityRole<int>>>();

                // يجبر السيرفر (Monster) إنه يبني الجداول والمايجريشنز الجديدة أوتوماتيك أول ما الكود يترفع
                await context.Database.MigrateAsync();

                // تشغيل السلاسل الثلاثة للسييد بالترتيب الصح من الـ DAL
                await ContextSeed.SeedRolesAndAdminAsync(userManager, roleManager);
                await ContextSeed.SeedDevFactoryAsync(userManager, context);
                await ContextSeed.SeedFayedScenarioAsync(userManager, context);

                Console.WriteLine("======= FAYED LIVE SERVER SEED APPLIED SUCCESSFULLY =======");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"======= CRITICAL SEEDING ERROR ON SERVER: {ex.Message} =======");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"Inner Exception: {ex.InnerException.Message}");
                }
                throw;
            }
        }
    }
}