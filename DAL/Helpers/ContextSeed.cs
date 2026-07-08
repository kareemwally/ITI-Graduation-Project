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
                    SecurityStamp = Guid.NewGuid().ToString()
                };

                var createAdminResult = await userManager.CreateAsync(admin, "FayedAdmin@2026");

                if (createAdminResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(admin, "Admin");
                }
            }
        }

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
                SecurityStamp = Guid.NewGuid().ToString()
            };

            var result = await userManager.CreateAsync(user, "Factory@2026");
            if (!result.Succeeded)
                return;

            await userManager.AddToRoleAsync(user, "Factory");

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
        /// يضيف مستخدمين، مصانع، إعلانات (بالصور)، طلبات بيع، ونزاعات
        /// </summary>
        public static async Task SeedFayedScenarioAsync(UserManager<User> userManager, FayedDbContext context)
        {
            // التحقق عشان ميكررش الداتا لو عملت رن مرتين
            if (await userManager.FindByEmailAsync("alnoor@fayed.com") != null) return;

            // ==========================================
            // 1. إضافة أقسام جديدة لاختبار شجرة الأقسام (Parent / Child)
            // ==========================================
            var newParentCategory = new Category { Name = "مخلفات زراعية وعضوية" };
            await context.Categories.AddAsync(newParentCategory);
            await context.SaveChangesAsync(); // بنحفظ عشان ياخد الـ ID

            var newChildCategory1 = new Category { Name = "سعف النخيل", ParentId = newParentCategory.Id };
            var newChildCategory2 = new Category { Name = "مخلفات معاصر الزيوت", ParentId = newParentCategory.Id };
            await context.Categories.AddRangeAsync(newChildCategory1, newChildCategory2);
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
            // 3. إضافة الإعلانات بالصور (Listings with Media)
            // ==========================================
            var listing1 = new Listing
            {
                FactoryId = factory1.Id,
                CategoryId = 14, // PET (من الشغل اللي في الـ Configuration)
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
                CreatedAt = DateTime.UtcNow,
                Media = new List<ListingMedia>
                {
                    new ListingMedia { MediaUrl = "https://res.cloudinary.com/demo/image/upload/v1312461204/sample.jpg", MediaType = MediaType.Image }
                }
            };

            var listing2 = new Listing
            {
                FactoryId = factory1.Id,
                CategoryId = 6, // Paper / Cardboard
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
                CreatedAt = DateTime.UtcNow,
                Media = new List<ListingMedia>
                {
                    new ListingMedia { MediaUrl = "https://res.cloudinary.com/demo/image/upload/w_400,h_400,c_crop/sample.jpg", MediaType = MediaType.Image },
                    new ListingMedia { MediaUrl = "https://res.cloudinary.com/demo/image/upload/v1612461204/sample.jpg", MediaType = MediaType.Image }
                }
            };

            var listing3 = new Listing
            {
                FactoryId = factory3.Id,
                CategoryId = 12, // Steel Scrap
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
                CreatedAt = DateTime.UtcNow,
                Media = new List<ListingMedia>
                {
                    new ListingMedia { MediaUrl = "https://res.cloudinary.com/demo/image/upload/c_scale,w_500/sample.jpg", MediaType = MediaType.Image }
                }
            };

            await context.Listings.AddRangeAsync(listing1, listing2, listing3);
            await context.SaveChangesAsync();

            // ==========================================
            // 4. إضافة الطلبات والعمليات (Orders)
            // ==========================================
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