using DAL.Data;
using DAL.Models;
using DAL.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace DAL.Helpers
{
    public static class ContextSeed
    {
        public static async Task SeedRolesAndAdminAsync(UserManager<User> userManager, RoleManager<IdentityRole<int>> roleManager)
        {
            string[] roleNames = { "Admin", "Factory" };

            foreach (var roleName in roleNames)
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                {
                    await roleManager.CreateAsync(new IdentityRole<int> { Name = roleName });
                }
            }

            var defaultAdminEmail = "admin@fayed.com";

            var adminUser = await userManager.FindByEmailAsync(defaultAdminEmail);
            if (adminUser == null)
            {
                var admin = new User
                {
                    UserName = "fayed_admin",
                    Email = defaultAdminEmail,
                    Name = "Fayed Admin",
                    NationalId = "30157261502525",
                    EmailConfirmed = true,
                    CreatedAt = DateTime.UtcNow,
                    SecurityStamp = Guid.NewGuid().ToString() // <-- تم الإضافة هنا لضمان استقرار الـ Identity
                };

                var createAdminResult = await userManager.CreateAsync(admin, "FayedAdmin@2026");

                if (createAdminResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(admin, "Admin");
                }
            }
        }

        /// <summary>
        /// Development-only convenience: a ready-to-use Factory owner (email confirmed) with a factory
        /// row, so the AI verification endpoints can be tested via login -> extract without going
        /// through registration (Cloudinary uploads) and email confirmation. Idempotent.
        /// Credentials: factory@test.com / Factory@2026.
        /// </summary>
        public static async Task SeedDevFactoryAsync(UserManager<User> userManager, FayedDbContext context)
        {
            const string email = "factory@test.com";
            if (await userManager.FindByEmailAsync(email) != null)
                return;

            var user = new User
            {
                UserName = "test_factory",
                Email = email,
                Name = "Ahmed Mohamed Hassan",
                NationalId = "29001011200345",
                EmailConfirmed = true,
                VerificationStatus = VerificationStatus.Pending,
                CreatedAt = DateTime.UtcNow,
                SecurityStamp = Guid.NewGuid().ToString() // <-- تم الإضافة هنا أيضاً
            };

            var result = await userManager.CreateAsync(user, "Factory@2026");
            if (!result.Succeeded)
                return;

            await userManager.AddToRoleAsync(user, "Factory");

            // Only add the factory if this user doesn't already own one.
            var alreadyHasFactory = await context.Set<Factory>().AnyAsync(f => f.UserId == user.Id);
            if (!alreadyHasFactory)
            {
                context.Set<Factory>().Add(new Factory
                {
                    UserId = user.Id,
                    LegalName = "Nile Steel Recycling Co.",
                    CommercialRegistryNo = "123456",
                    TaxCardNo = "789-456-123",
                    Address = "14 El-Sawah St, El-Marg, Cairo",
                    Sector = "Metal scrap trading",
                    VerificationStatus = VerificationStatus.Pending
                });
                await context.SaveChangesAsync();
            }
        }

        /// <summary>
        /// السيناريو الكامل لمنصة فايد (الاقتصاد الدائري - السوق السعودي)
        /// يضيف أقسام، مستخدمين، مصانع، إعلانات، طلبات بيع، ونزاعات
        /// </summary>
        public static async Task SeedFayedScenarioAsync(UserManager<User> userManager, FayedDbContext context)
        {
            // نتأكد إن مفيش داتا في الأقسام عشان منكررش الشغل لو عملت رن مرتين
            if (await context.Categories.AnyAsync()) return;

            // ==========================================
            // 1. إضافة الأقسام (Categories)
            // التعديل: إزالة IsDeleted بناءً على كلاس الـ Category الخاص بك
            // ==========================================
            var catPlastic = new Category { Name = "هالك البلاستيك والمطاط" };
            var catMetals = new Category { Name = "خردة المعادن" };
            var catPaper = new Category { Name = "المخلفات الورقية والكرتون" };

            await context.Categories.AddRangeAsync(catPlastic, catMetals, catPaper);
            // لازم نحفظ هنا عشان الـ ID بتاع الأقسام يتولد في الداتا بيز ونستخدمه تحت
            await context.SaveChangesAsync();

            // ==========================================
            // 2. إضافة المستخدمين والمصانع (Users & Factories)
            // ==========================================

            // --- مصنع النور (الرياض) ---
            var user1 = new User { UserName = "alnoor_factory", Email = "alnoor@fayed.com", Name = "مصنع النور للتعبئة", EmailConfirmed = true, CreatedAt = DateTime.UtcNow, SecurityStamp = Guid.NewGuid().ToString() };
            await userManager.CreateAsync(user1, "Factory@2026");
            await userManager.AddToRoleAsync(user1, "Factory");

            var factory1 = new Factory { UserId = user1.Id, LegalName = "مصنع النور للتعبئة والتغليف", Sector = "بلاستيك وكرتون", VerificationStatus = VerificationStatus.Verified, IsDeleted = false, Address = "المدينة الصناعية الثانية, الرياض", CommercialRegistryNo = "1010112233", TaxCardNo = "30011223344" };

            // --- الشركة الهندسية (جدة) ---
            var user2 = new User { UserName = "engineering_co", Email = "eng@fayed.com", Name = "الشركة الهندسية", EmailConfirmed = true, CreatedAt = DateTime.UtcNow, SecurityStamp = Guid.NewGuid().ToString() };
            await userManager.CreateAsync(user2, "Factory@2026");
            await userManager.AddToRoleAsync(user2, "Factory");

            var factory2 = new Factory { UserId = user2.Id, LegalName = "الشركة الهندسية لإعادة التدوير", Sector = "إعادة تدوير", VerificationStatus = VerificationStatus.Verified, IsDeleted = false, Address = "المنطقة الصناعية, جدة", CommercialRegistryNo = "4030112233", TaxCardNo = "30022334455" };

            // --- مسبك الحديد (الدمام) ---
            var user3 = new User { UserName = "steel_foundry", Email = "steel@fayed.com", Name = "مسبك الحديد المتقدم", EmailConfirmed = true, CreatedAt = DateTime.UtcNow, SecurityStamp = Guid.NewGuid().ToString() };
            await userManager.CreateAsync(user3, "Factory@2026");
            await userManager.AddToRoleAsync(user3, "Factory");

            var factory3 = new Factory { UserId = user3.Id, LegalName = "مسبك الحديد والصلب المتقدم", Sector = "معادن", VerificationStatus = VerificationStatus.Verified, IsDeleted = false, Address = "المدينة الصناعية الأولى, الدمام", CommercialRegistryNo = "2050112233", TaxCardNo = "30033445566" };

            await context.Factories.AddRangeAsync(factory1, factory2, factory3);
            await context.SaveChangesAsync();

            // ==========================================
            // 3. إضافة الإعلانات (Listings)
            // ==========================================
            var listing1 = new Listing
            {
                FactoryId = factory1.Id,
                CategoryId = catPlastic.Id,
                Title = "10 طن هالك بلاستيك PET مجروش",
                Description = "بلاستيك مجروش نقي جاهز لإعادة التدوير بأعلى جودة",
                MaterialType = "PET",
                MaterialCondition = MaterialCondition.Scrap,
                Quantity = 10,
                MeasureUnit = "طن",
                MinPrice = 140000,
                MaxPrice = 150000,
                MinOrderQuantity = 5,
                DeliveryType = DeliveryType.BuyerPickup,
                PreferPayMethod = PaymentMethod.BankTransfer,
                Status = ListingStatus.Published,
                ExpiryDate = DateTime.UtcNow.AddMonths(1),
                IsDeleted = false,
                CreatedAt = DateTime.UtcNow
            };

            var listing2 = new Listing
            {
                FactoryId = factory1.Id,
                CategoryId = catPaper.Id,
                Title = "5 طن بالات كرتون مستعمل درجة أولى",
                Description = "كرتون مضغوط خالي من الشوائب والمواد الكيميائية",
                MaterialType = "كرتون",
                MaterialCondition = MaterialCondition.Used,
                Quantity = 5,
                MeasureUnit = "طن",
                MinPrice = 18000,
                MaxPrice = 20000,
                MinOrderQuantity = 1,
                DeliveryType = DeliveryType.SellerDelivery,
                PreferPayMethod = PaymentMethod.Cash,
                Status = ListingStatus.Published,
                ExpiryDate = DateTime.UtcNow.AddMonths(1),
                IsDeleted = false,
                CreatedAt = DateTime.UtcNow
            };

            var listing3 = new Listing
            {
                FactoryId = factory3.Id,
                CategoryId = catMetals.Id,
                Title = "برادة حديد نقي خالية من الشوائب",
                Description = "مخلفات برادة حديد ناتجة عن الخراطة الدقيقة",
                MaterialType = "حديد",
                MaterialCondition = MaterialCondition.ByProduct,
                Quantity = 20,
                MeasureUnit = "طن",
                MinPrice = 75000,
                MaxPrice = 80000,
                MinOrderQuantity = 10,
                DeliveryType = DeliveryType.Both,
                PreferPayMethod = PaymentMethod.Both,
                Status = ListingStatus.Published,
                ExpiryDate = DateTime.UtcNow.AddMonths(1),
                IsDeleted = false,
                CreatedAt = DateTime.UtcNow
            };

            await context.Listings.AddRangeAsync(listing1, listing2, listing3);
            await context.SaveChangesAsync();

            // ==========================================
            // 4. إضافة الطلبات والعمليات (Orders)
            // ==========================================
            // الطلب الأول: الشركة الهندسية (مشتري) اشترت بلاستيك من مصنع النور (بائع) - طلب مكتمل
            var order1 = new Order
            {
                ListingId = listing1.Id,
                BuyerId = user2.Id,
                SellerId = user1.Id,
                AgreedQuantity = 10,
                AgreedTotalPrice = 150000,
                CommissionRate = 0.03m,
                PlatformCommission = 4500,
                SellerTotalPayout = 145500,
                DownPaymentAmount = 15000,
                IsDownPaymentPaid = true,
                Status = OrderStatus.Completed,
                CreatedAt = DateTime.UtcNow.AddDays(-5),
                IsDeleted = false
            };

            // الطلب التاني: الشركة الهندسية اشترت حديد من المسبك - طلب شغال وهنعمل عليه نزاع
            var order2 = new Order
            {
                ListingId = listing3.Id,
                BuyerId = user2.Id,
                SellerId = user3.Id,
                AgreedQuantity = 20,
                AgreedTotalPrice = 80000,
                CommissionRate = 0.03m,
                PlatformCommission = 2400,
                SellerTotalPayout = 77600,
                DownPaymentAmount = 8000,
                IsDownPaymentPaid = true,
                Status = OrderStatus.InProgress,
                CreatedAt = DateTime.UtcNow.AddDays(-2),
                IsDeleted = false
            };

            await context.Orders.AddRangeAsync(order1, order2);
            await context.SaveChangesAsync();

            // ==========================================
            // 5. إضافة النزاعات (Disputes)
            // ==========================================
            var dispute = new Dispute
            {
                OrderId = order2.Id,
                RaisedById = user2.Id,
                Title = "خردة غير مطابقة للمواصفات",
                Description = "الحديد به نسبة صدأ عالية جداً وغير صالح للاستخدام المتفق عليه في العقد",
                Reason = DisputeReason.QualityIssue,
                Status = DisputeStatus.Opened,
                CreatedAt = DateTime.UtcNow,
                IsDeleted = false
            };

            await context.Disputes.AddAsync(dispute);
            await context.SaveChangesAsync();
        }
    }
}