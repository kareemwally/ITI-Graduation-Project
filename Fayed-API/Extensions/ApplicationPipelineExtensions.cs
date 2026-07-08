using DAL.Data;
using Fayed_API.Middlewares;
using Fayed_API.Hubs;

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

        // Startup seeding (migrations + roles/admin) lives in AppExtensions.SeedDataAsync.
        // Demo data is seeded on demand via POST /api/Admin/seed-demo — never at startup.
    }
}