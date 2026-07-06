using DAL.Data;
using DAL.Helpers;
using DAL.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Fayed_API.Extensions
{
    public static class AppExtensions
    {
        public static async Task SeedDataAsync(this WebApplication app)
        {
            using var scope = app.Services.CreateScope();
            var services = scope.ServiceProvider;
            var loggerFactory = services.GetRequiredService<ILoggerFactory>();

            // Apply any pending migrations so a fresh deploy (e.g. a new production database) builds
            // its schema automatically. Idempotent — a no-op when the database is already up to date.
            // Runs outside the try/catch below so a real schema failure stops startup loudly instead
            // of leaving the app running against a broken/missing schema.
            var dbContext = services.GetRequiredService<FayedDbContext>();
            await dbContext.Database.MigrateAsync();

            try
            {
                var userManager = services.GetRequiredService<UserManager<User>>();
                var roleManager = services.GetRequiredService<RoleManager<IdentityRole<int>>>();

                // نداء ميثود السيرفر اللي عملناها في الـ DAL
                await ContextSeed.SeedRolesAndAdminAsync(userManager, roleManager);

                // تجهيز مصنع للتجارب في بيئة التطوير فقط
                if (app.Environment.IsDevelopment())
                {
                    var context = services.GetRequiredService<FayedDbContext>();
                    await ContextSeed.SeedDevFactoryAsync(userManager, context);
                }
            }
            catch (Exception ex)
            {
                var logger = loggerFactory.CreateLogger("AppExtensions");
                logger.LogError(ex, "حدث خطأ أثناء عمل Seeding للبيانات الأساسية.");
            }
        }
    }
}