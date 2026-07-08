using DAL.Data;
using DAL.Models;
using DAL.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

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

        public static async Task SeedAllDemoDataAsync(UserManager<User> userManager, RoleManager<IdentityRole<int>> roleManager, FayedDbContext context)
        {
            await SeedRolesAndAdminAsync(userManager, roleManager);

            await SeedCitiesAsync(context);
            await TranslateCategoriesAsync(context);
            await AddExtraCategoriesAsync(context);

            var (sherif, ali, nour, hossam, ahmedBuyer, mohamedBuyer) = await SeedUsersAsync(userManager, context);

            var (factoryNasr, factoryAlex, factoryDelta, factoryCairo) =
                await SeedFactoriesAsync(context, sherif, ali, nour, hossam);

            await SeedVerificationCasesAsync(context, factoryNasr, factoryAlex, factoryDelta, factoryCairo);

            var (listing1, listing2, listing3, listing4, listing5, listing6, listing7, listing8, listing9, listing10) =
                await SeedListingsAsync(context, factoryNasr, factoryAlex, factoryDelta, factoryCairo);

            await SeedPurchaseOffersAsync(context, listing1, listing3, listing7, listing5, ahmedBuyer, mohamedBuyer);

            var (order1, order2, order3) =
                await SeedOrdersAsync(context, listing1, listing4, listing7, ahmedBuyer, mohamedBuyer, sherif, ali);

            await SeedTransactionsAsync(context, order1, order2, order3);

            await SeedChatsAndMessagesAsync(context, listing1, listing4, listing7, ahmedBuyer, mohamedBuyer, sherif, ali);

            await SeedReviewsAsync(context, order1, ahmedBuyer, sherif);

            await SeedDisputeAsync(context, order2, mohamedBuyer);

            await SeedSavedListingsAsync(context, ahmedBuyer, mohamedBuyer, listing4, listing6, listing8, listing2, listing9);

            await SeedNotificationsAsync(context, sherif, ali, nour, hossam, ahmedBuyer, mohamedBuyer, order1, order2, order3);
        }

        private static async Task SeedCitiesAsync(FayedDbContext context)
        {
            if (await context.Set<City>().AnyAsync()) return;

            var cities = new List<City>
            {
                new() { GovernorateId = 1, Name = "مدينة نصر" },
                new() { GovernorateId = 1, Name = "العباسية" },
                new() { GovernorateId = 1, Name = "مصر الجديدة" },
                new() { GovernorateId = 1, Name = "المعادي" },
                new() { GovernorateId = 2, Name = "الدقي" },
                new() { GovernorateId = 2, Name = "الهرم" },
                new() { GovernorateId = 2, Name = "٦ أكتوبر" },
                new() { GovernorateId = 3, Name = "المنتزه" },
                new() { GovernorateId = 3, Name = "برج العرب" },
                new() { GovernorateId = 4, Name = "المنصورة" },
                new() { GovernorateId = 18, Name = "بورسعيد" },
                new() { GovernorateId = 14, Name = "السويس" },
            };
            context.Set<City>().AddRange(cities);
            await context.SaveChangesAsync();
        }

        private static async Task TranslateCategoriesAsync(FayedDbContext context)
        {
            var cats = await context.Set<Category>().ToListAsync();
            if (cats.Count == 0) return;
            if (cats[0].Name == "معادن") return;

            var map = new Dictionary<int, string>
            {
                { 1, "معادن" }, { 2, "بلاستيك" }, { 3, "منسوجات" }, { 4, "كيماويات" },
                { 5, "زجاج" }, { 6, "ورق وكرتون" }, { 7, "خشب" }, { 8, "مطاط" },
                { 9, "جلود" }, { 10, "إلكترونيات" }, { 11, "مخلفات بناء" },
                { 12, "خردة حديد" }, { 13, "خردة ألومنيوم" }, { 14, "PET" }, { 15, "HDPE" }
            };
            foreach (var c in cats)
            {
                if (map.TryGetValue(c.Id, out var ar)) c.Name = ar;
            }
            await context.SaveChangesAsync();
        }

        private static async Task AddExtraCategoriesAsync(FayedDbContext context)
        {
            if (await context.Set<Category>().AnyAsync(c => c.Id == 16)) return;

            var extra = new List<Category>
            {
                new() { Id = 16, ParentId = 1, Name = "خردة نحاس" },
                new() { Id = 17, ParentId = 2, Name = "PP" },
                new() { Id = 18, ParentId = 2, Name = "PVC" },
                new() { Id = 19, ParentId = 3, Name = "أقمشة" },
                new() { Id = 20, ParentId = 3, Name = "ألياف" },
                new() { Id = 21, ParentId = 5, Name = "زجاج مسطح" },
                new() { Id = 22, ParentId = 5, Name = "زجاج مكسور" },
                new() { Id = 23, ParentId = 6, Name = "كرتون" },
            };
            context.Set<Category>().AddRange(extra);
            await context.SaveChangesAsync();
        }

        private static async Task<(User, User, User, User, User, User)> SeedUsersAsync(
            UserManager<User> userManager, FayedDbContext context)
        {
            var demoUsers = new[]
            {
                ( "sherif_steel",  "sherif@example.com",  "شريف عبدالله",       "29001011200341", "Factory@2026" ),
                ( "ali_plastic",   "ali@example.com",     "علي حسن",            "29001011200342", "Factory@2026" ),
                ( "nour_textile",  "nour@example.com",    "نور الدين أحمد",     "29001011200343", "Factory@2026" ),
                ( "hossam_chem",   "hossam@example.com",  "حسام سعيد",          "29001011200344", "Factory@2026" ),
                ( "ahmed_buyer",   "ahmed@example.com",   "أحمد علي",           "29001011200346", "Buyer@2026" ),
                ( "mohamed_buyer", "mohamed@example.com", "محمد محمود",         "29001011200347", "Buyer@2026" ),
            };

            var created = new List<User>();
            foreach (var (uname, email, name, nid, pass) in demoUsers)
            {
                if (await userManager.FindByEmailAsync(email) != null)
                {
                    var existing = await userManager.FindByEmailAsync(email);
                    created.Add(existing!);
                    continue;
                }

                var user = new User
                {
                    UserName = uname,
                    Email = email,
                    Name = name,
                    NationalId = nid,
                    EmailConfirmed = true,
                    VerificationStatus = VerificationStatus.Pending,
                    CreatedAt = DateTime.UtcNow,
                    SecurityStamp = Guid.NewGuid().ToString()
                };

                var result = await userManager.CreateAsync(user, pass);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(user, "Factory");
                }
                created.Add(user);
            }

            var wallets = new List<Wallet>
            {
                new() { UserId = created[0].Id, AvailableBalance = 500000m, FrozenBalance = 0, Currency = "EGP" },
                new() { UserId = created[1].Id, AvailableBalance = 300000m, FrozenBalance = 0, Currency = "EGP" },
                new() { UserId = created[2].Id, AvailableBalance = 100000m, FrozenBalance = 0, Currency = "EGP" },
                new() { UserId = created[3].Id, AvailableBalance = 50000m,  FrozenBalance = 0, Currency = "EGP" },
                new() { UserId = created[4].Id, AvailableBalance = 2000000m, FrozenBalance = 0, Currency = "EGP" },
                new() { UserId = created[5].Id, AvailableBalance = 800000m,  FrozenBalance = 0, Currency = "EGP" },
            };

            foreach (var w in wallets)
            {
                if (!await context.Set<Wallet>().AnyAsync(x => x.UserId == w.UserId))
                    context.Set<Wallet>().Add(w);
            }
            await context.SaveChangesAsync();

            return (created[0], created[1], created[2], created[3], created[4], created[5]);
        }

        private static async Task<(Factory, Factory, Factory, Factory)> SeedFactoriesAsync(
            FayedDbContext context, User sherif, User ali, User nour, User hossam)
        {
            var factoryData = new[]
            {
                ( sherif.Id, "مصنع النصر للصلب",          "128945", "492-357-168", "المنطقة الصناعية - مدينة نصر - القاهرة",              "تجارة وتدوير خردة المعادن",        VerificationStatus.Verified, "https://picsum.photos/seed/al-nasr-steel/200/200" ),
                ( ali.Id,    "مصنع الإسكندرية للبلاستيك",  "287634", "571-923-456", "المنطقة الصناعية - برج العرب - الإسكندرية",         "تدوير المخلفات البلاستيكية",       VerificationStatus.Verified, "https://picsum.photos/seed/alex-plastic/200/200" ),
                ( nour.Id,   "شركة الدلتا للمنسوجات",     "345612", "638-214-790", "المنطقة الصناعية - المنصورة - الدقهلية",            "تدوير مخلفات المنسوجات",           VerificationStatus.Pending, "https://picsum.photos/seed/delta-textile/200/200" ),
                ( hossam.Id, "شركة الوادي للكيماويات",    "459823", "814-529-367", "المنطقة الصناعية - السادس من أكتوبر - الجيزة",      "إنتاج وتداول المواد الكيماوية",    VerificationStatus.Rejected, "https://picsum.photos/seed/wadi-chem/200/200" ),
            };

            // Map city: CityId 1 = مدينة نصر (Cairo), CityId 9 = برج العرب (Alex), CityId 10 = المنصورة (Dakahlia), CityId 6 = الهرم (Giza → 6 Oct)
            var cityIds = new[] { 1, 9, 10, 7 };
            var factories = new List<Factory>();

            for (int i = 0; i < factoryData.Length; i++)
            {
                var (uid, legal, cr, tax, addr, sector, vs, logo) = factoryData[i];
                var exists = await context.Set<Factory>().FirstOrDefaultAsync(f => f.UserId == uid);
                if (exists != null)
                {
                    factories.Add(exists);
                    continue;
                }

                var f = new Factory
                {
                    UserId = uid,
                    CityId = cityIds[i],
                    LegalName = legal,
                    CommercialRegistryNo = cr,
                    TaxCardNo = tax,
                    Address = addr,
                    Sector = sector,
                    VerificationStatus = vs,
                    LogoUrl = logo
                };
                context.Set<Factory>().Add(f);
                factories.Add(f);
            }
            await context.SaveChangesAsync();

            return (factories[0], factories[1], factories[2], factories[3]);
        }

        private static async Task SeedVerificationCasesAsync(FayedDbContext context,
            Factory nasr, Factory alex, Factory delta, Factory wadi)
        {
            if (await context.Set<VerificationCase>().AnyAsync()) return;

            var cases = new List<VerificationCase>
            {
                new() { FactoryId = nasr.Id,  Status = VerificationCaseStatus.Decided,  Decision = VerificationDecision.Approved, Notes = "تم التحقق من المستندات بنجاح",  CreatedAt = DateTime.UtcNow.AddDays(-30), DecidedAt = DateTime.UtcNow.AddDays(-28) },
                new() { FactoryId = alex.Id,  Status = VerificationCaseStatus.Decided,  Decision = VerificationDecision.Approved, Notes = "مستندات مطابقة للائحة",             CreatedAt = DateTime.UtcNow.AddDays(-25), DecidedAt = DateTime.UtcNow.AddDays(-23) },
                new() { FactoryId = delta.Id, Status = VerificationCaseStatus.UnderReview, Decision = null,                          Notes = "في انتظار مراجعة السجل التجاري",  CreatedAt = DateTime.UtcNow.AddDays(-5) },
                new() { FactoryId = wadi.Id,  Status = VerificationCaseStatus.Decided,  Decision = VerificationDecision.Rejected,  Notes = "السجل التجاري غير مطابق للنشاط", CreatedAt = DateTime.UtcNow.AddDays(-20), DecidedAt = DateTime.UtcNow.AddDays(-18) },
            };
            context.Set<VerificationCase>().AddRange(cases);
            await context.SaveChangesAsync();

            var aiResults = new List<AIVerificationResult>
            {
                new() { VerificationCaseId = cases[0].Id, ExtractedFields = "{\"legalName\":\"مصنع النصر للصلب\",\"cr\":\"128945\",\"taxCard\":\"492-357-168\"}", ConfidenceScore = 0.94m, Mismatches = null,     AIRecommendation = AIRecommendation.Approve, ModelVersion = "Fayed-AI-v1.0" },
                new() { VerificationCaseId = cases[1].Id, ExtractedFields = "{\"legalName\":\"مصنع الإسكندرية للبلاستيك\",\"cr\":\"287634\",\"taxCard\":\"571-923-456\"}", ConfidenceScore = 0.89m, Mismatches = null,            AIRecommendation = AIRecommendation.Approve, ModelVersion = "Fayed-AI-v1.0" },
                new() { VerificationCaseId = cases[2].Id, ExtractedFields = "{\"legalName\":\"شركة الدلتا للمنسوجات\",\"cr\":\"345612\",\"taxCard\":\"638-214-790\"}", ConfidenceScore = 0.72m, Mismatches = "{\"address\":\"partial mismatch\"}", AIRecommendation = AIRecommendation.Review,  ModelVersion = "Fayed-AI-v1.0" },
                new() { VerificationCaseId = cases[3].Id, ExtractedFields = "{\"legalName\":\"شركة الوادي للكيماويات\",\"cr\":\"459823\",\"taxCard\":\"814-529-367\"}", ConfidenceScore = 0.65m, Mismatches = "{\"cr\":\"registry name mismatch\"}", AIRecommendation = AIRecommendation.Reject,  ModelVersion = "Fayed-AI-v1.0" },
            };
            context.Set<AIVerificationResult>().AddRange(aiResults);
            await context.SaveChangesAsync();
        }

        private static async Task<(Listing, Listing, Listing, Listing, Listing, Listing, Listing, Listing, Listing, Listing)>
            SeedListingsAsync(FayedDbContext context, Factory nasr, Factory alex, Factory delta, Factory cairo)
        {
            if (await context.Set<Listing>().AnyAsync()) return (null!, null!, null!, null!, null!, null!, null!, null!, null!, null!);

            var now = DateTime.UtcNow;
            var listings = new List<Listing>
            {
                new() { FactoryId = nasr.Id,  CategoryId = 12, Title = "حديد سكراب ثقيل للبيع",       Description = "كمية كبيرة من حديد السكراب الثقيل بمختلف المقاسات، فرز أول، خالي من الشوائب، جاهز للتحميل فوراً. مناسب لشركات الصهر والصناعات المعدنية.", MaterialType = "حديد", MaterialCondition = MaterialCondition.Scrap, Quantity = 500, MeasureUnit = "طن", MinPrice = 12000, MaxPrice = 14000, MinOrderQuantity = 20, IsNegotiable = true, DeliveryType = DeliveryType.SellerDelivery, PreferPayMethod = PaymentMethod.BankTransfer, Status = ListingStatus.Published, CreatedAt = now.AddDays(-25), PublishedAt = now.AddDays(-24), ExpiryDate = now.AddDays(35) },
                new() { FactoryId = nasr.Id,  CategoryId = 13, Title = "ألومنيوم خردة مجمع فرز أول",  Description = "ألومنيوم خردة مجمع ومصنف، فرز أول، نقاوة عالية، مناسب لصناعة السبائك والقطاعات. الكمية ٥٠ طن متوفرة فوراً.", MaterialType = "ألومنيوم", MaterialCondition = MaterialCondition.Scrap, Quantity = 50, MeasureUnit = "طن", MinPrice = 45000, MaxPrice = 50000, MinOrderQuantity = 5, IsNegotiable = true, DeliveryType = DeliveryType.Both, PreferPayMethod = PaymentMethod.Both, Status = ListingStatus.Published, CreatedAt = now.AddDays(-20), PublishedAt = now.AddDays(-19), ExpiryDate = now.AddDays(40) },
                new() { FactoryId = nasr.Id,  CategoryId = 16, Title = "نحاس أحمر خردة نقاوة عالية",   Description = "نحاس أحمر خردة بجودة ممتازة، مناسب لصناعة الأسلاك والمواسير. نسبة النقاوة ٩٩٪. الكمية محدودة ٢٠ طن.", MaterialType = "نحاس", MaterialCondition = MaterialCondition.Scrap, Quantity = 20, MeasureUnit = "طن", MinPrice = 85000, MaxPrice = 95000, MinOrderQuantity = 2, IsNegotiable = true, DeliveryType = DeliveryType.SellerDelivery, PreferPayMethod = PaymentMethod.BankTransfer, Status = ListingStatus.Published, CreatedAt = now.AddDays(-15), PublishedAt = now.AddDays(-14), ExpiryDate = now.AddDays(45) },
                new() { FactoryId = alex.Id,  CategoryId = 14, Title = "زجاجات PET مجروشة مغسولة",    Description = "زجاجات PET مجروشة ومغسولة، خالية من الملصقات والشوائب، اللون شفاف. مناسبة لصناعة الألياف والفيبر. السعر للطن.", MaterialType = "PET", MaterialCondition = MaterialCondition.Used, Quantity = 100, MeasureUnit = "طن", MinPrice = 8000, MaxPrice = 10000, MinOrderQuantity = 10, IsNegotiable = true, DeliveryType = DeliveryType.SellerDelivery, PreferPayMethod = PaymentMethod.Both, Status = ListingStatus.Published, CreatedAt = now.AddDays(-22), PublishedAt = now.AddDays(-21), ExpiryDate = now.AddDays(38) },
                new() { FactoryId = alex.Id,  CategoryId = 15, Title = "HDPE أسود مجروش",             Description = "HDPE أسود مجروش بجودة عالية، مناسب لصناعة المواسير والبراميل. الكمية ٧٥ طن متوفرة.", MaterialType = "HDPE", MaterialCondition = MaterialCondition.Used, Quantity = 75, MeasureUnit = "طن", MinPrice = 12000, MaxPrice = 14000, MinOrderQuantity = 10, IsNegotiable = true, DeliveryType = DeliveryType.Both, PreferPayMethod = PaymentMethod.BankTransfer, Status = ListingStatus.Published, CreatedAt = now.AddDays(-18), PublishedAt = now.AddDays(-17), ExpiryDate = now.AddDays(42) },
                new() { FactoryId = alex.Id,  CategoryId = 17, Title = "PP بولي بروبيلين مجروش",       Description = "PP بولي بروبيلين مجروش، اللون أسود، مناسب لصناعة قطع البلاستيك المختلفة. الكمية ٤٠ طن.", MaterialType = "PP", MaterialCondition = MaterialCondition.Scrap, Quantity = 40, MeasureUnit = "طن", MinPrice = 10000, MaxPrice = 12000, MinOrderQuantity = 5, IsNegotiable = true, DeliveryType = DeliveryType.SellerDelivery, PreferPayMethod = PaymentMethod.Cash, Status = ListingStatus.Published, CreatedAt = now.AddDays(-12), PublishedAt = now.AddDays(-11), ExpiryDate = now.AddDays(48) },
                new() { FactoryId = delta.Id, CategoryId = 19, Title = "قصاصات أقمشة قطنية بيضاء",    Description = "قصاصات أقمشة قطنية بيضاء اللون من مصانع الملابس الجاهزة، نظيفة وخالية من الأزرار والسحابات. مناسبة لصناعة الورق واللباد.", MaterialType = "قطن", MaterialCondition = MaterialCondition.ByProduct, Quantity = 30, MeasureUnit = "طن", MinPrice = 5000, MaxPrice = 7000, MinOrderQuantity = 3, IsNegotiable = true, DeliveryType = DeliveryType.BuyerPickup, PreferPayMethod = PaymentMethod.Cash, Status = ListingStatus.Published, CreatedAt = now.AddDays(-10), PublishedAt = now.AddDays(-9), ExpiryDate = now.AddDays(50) },
                new() { FactoryId = cairo.Id, CategoryId = 22, Title = "كسارة زجاج شفاف",             Description = "كسارة زجاج شفاف (كوليت) بكميات كبيرة، مناسبة لصناعة الزجاج الجديد والفيبر جلاس. كمية ٢٠٠ طن متوفرة.", MaterialType = "زجاج", MaterialCondition = MaterialCondition.Scrap, Quantity = 200, MeasureUnit = "طن", MinPrice = 1500, MaxPrice = 2500, MinOrderQuantity = 20, IsNegotiable = false, DeliveryType = DeliveryType.SellerDelivery, PreferPayMethod = PaymentMethod.BankTransfer, Status = ListingStatus.Published, CreatedAt = now.AddDays(-8), PublishedAt = now.AddDays(-7), ExpiryDate = now.AddDays(52) },
                new() { FactoryId = cairo.Id, CategoryId = 21, Title = "زجاج سيكوريت مستعمل",         Description = "زجاج سيكوريت مستعمل من واجهات المباني، مقاسات مختلفة، بحالة جيدة. مناسب للاستخدام في الديكور والأثاث والأعمال الفنية.", MaterialType = "زجاج", MaterialCondition = MaterialCondition.Used, Quantity = 15, MeasureUnit = "طن", MinPrice = 3000, MaxPrice = 4000, MinOrderQuantity = 2, IsNegotiable = true, DeliveryType = DeliveryType.BuyerPickup, PreferPayMethod = PaymentMethod.Both, Status = ListingStatus.Published, CreatedAt = now.AddDays(-5), PublishedAt = now.AddDays(-4), ExpiryDate = now.AddDays(55) },
                new() { FactoryId = delta.Id, CategoryId = 23, Title = "كرتون مضلع مجمع",             Description = "كرتون مضلع مجمع من المحلات والمصانع، مكبوس بالبالات، جاف ونظيف. مناسب لصناعة الكرتون الجديد.", MaterialType = "كرتون", MaterialCondition = MaterialCondition.Used, Quantity = 60, MeasureUnit = "طن", MinPrice = 2500, MaxPrice = 3500, MinOrderQuantity = 5, IsNegotiable = true, DeliveryType = DeliveryType.SellerDelivery, PreferPayMethod = PaymentMethod.Cash, Status = ListingStatus.Published, CreatedAt = now.AddDays(-3), PublishedAt = now.AddDays(-2), ExpiryDate = now.AddDays(58) },
            };
            context.Set<Listing>().AddRange(listings);
            await context.SaveChangesAsync();

            var media = new List<ListingMedia>
            {
                // Listing 1
                new() { ListingId = listings[0].Id, MediaUrl = "https://picsum.photos/seed/steel-heavy-1/800/600", MediaType = MediaType.Image, IsMain = true },
                new() { ListingId = listings[0].Id, MediaUrl = "https://picsum.photos/seed/steel-heavy-2/800/600", MediaType = MediaType.Image, IsMain = false },
                new() { ListingId = listings[0].Id, MediaUrl = "https://picsum.photos/seed/steel-heavy-3/800/600", MediaType = MediaType.Image, IsMain = false },
                // Listing 2
                new() { ListingId = listings[1].Id, MediaUrl = "https://picsum.photos/seed/aluminium-1/800/600", MediaType = MediaType.Image, IsMain = true },
                new() { ListingId = listings[1].Id, MediaUrl = "https://picsum.photos/seed/aluminium-2/800/600", MediaType = MediaType.Image, IsMain = false },
                // Listing 3
                new() { ListingId = listings[2].Id, MediaUrl = "https://picsum.photos/seed/copper-1/800/600", MediaType = MediaType.Image, IsMain = true },
                new() { ListingId = listings[2].Id, MediaUrl = "https://picsum.photos/seed/copper-2/800/600", MediaType = MediaType.Image, IsMain = false },
                // Listing 4
                new() { ListingId = listings[3].Id, MediaUrl = "https://picsum.photos/seed/pet-bottles-1/800/600", MediaType = MediaType.Image, IsMain = true },
                new() { ListingId = listings[3].Id, MediaUrl = "https://picsum.photos/seed/pet-bottles-2/800/600", MediaType = MediaType.Image, IsMain = false },
                new() { ListingId = listings[3].Id, MediaUrl = "https://picsum.photos/seed/pet-bottles-3/800/600", MediaType = MediaType.Image, IsMain = false },
                // Listing 5
                new() { ListingId = listings[4].Id, MediaUrl = "https://picsum.photos/seed/hdpe-black-1/800/600", MediaType = MediaType.Image, IsMain = true },
                new() { ListingId = listings[4].Id, MediaUrl = "https://picsum.photos/seed/hdpe-black-2/800/600", MediaType = MediaType.Image, IsMain = false },
                // Listing 6
                new() { ListingId = listings[5].Id, MediaUrl = "https://picsum.photos/seed/pp-granules-1/800/600", MediaType = MediaType.Image, IsMain = true },
                // Listing 7
                new() { ListingId = listings[6].Id, MediaUrl = "https://picsum.photos/seed/cotton-fabric-1/800/600", MediaType = MediaType.Image, IsMain = true },
                new() { ListingId = listings[6].Id, MediaUrl = "https://picsum.photos/seed/cotton-fabric-2/800/600", MediaType = MediaType.Image, IsMain = false },
                // Listing 8
                new() { ListingId = listings[7].Id, MediaUrl = "https://picsum.photos/seed/glass-crushed-1/800/600", MediaType = MediaType.Image, IsMain = true },
                new() { ListingId = listings[7].Id, MediaUrl = "https://picsum.photos/seed/glass-crushed-2/800/600", MediaType = MediaType.Image, IsMain = false },
                // Listing 9
                new() { ListingId = listings[8].Id, MediaUrl = "https://picsum.photos/seed/glass-tempered-1/800/600", MediaType = MediaType.Image, IsMain = true },
                // Listing 10
                new() { ListingId = listings[9].Id, MediaUrl = "https://picsum.photos/seed/cardboard-1/800/600", MediaType = MediaType.Image, IsMain = true },
                new() { ListingId = listings[9].Id, MediaUrl = "https://picsum.photos/seed/cardboard-2/800/600", MediaType = MediaType.Image, IsMain = false },
            };
            context.Set<ListingMedia>().AddRange(media);
            await context.SaveChangesAsync();

            return (listings[0], listings[1], listings[2], listings[3], listings[4],
                    listings[5], listings[6], listings[7], listings[8], listings[9]);
        }

        private static async Task SeedPurchaseOffersAsync(FayedDbContext context,
            Listing listing1, Listing listing3, Listing listing7, Listing listing5,
            User ahmedBuyer, User mohamedBuyer)
        {
            if (await context.Set<PurchaseOffer>().AnyAsync()) return;

            var offers = new List<PurchaseOffer>
            {
                new() { ListingId = listing1.Id, BuyerId = ahmedBuyer.Id, RequestedQuantity = 300,  OfferedPricePerTon = 12500, TotalValue = 3750000,  BuyerMessage = "السلام عليكم، عايز أعرض عليكم شراء ٣٠٠ طن حديد سكراب بسعر ١٢٥٠٠ للطن. محتاجين الكمية خلال شهر.", Status = OfferStatus.Accepted },
                new() { ListingId = listing3.Id, BuyerId = ahmedBuyer.Id, RequestedQuantity = 10,   OfferedPricePerTon = 90000, TotalValue = 900000,   BuyerMessage = "عايز ١٠ طن نحاس أحمر بسعر ٩٠٠٠٠ للطن. متاح الشحن للقاهرة؟", Status = OfferStatus.Accepted },
                new() { ListingId = listing7.Id, BuyerId = mohamedBuyer.Id, RequestedQuantity = 15, OfferedPricePerTon = 5500,  TotalValue = 82500,   BuyerMessage = "عندي مصنع لباد عايز ١٥ طن قصاصات قطن. السعر يناسب؟", Status = OfferStatus.Pending },
                new() { ListingId = listing5.Id, BuyerId = mohamedBuyer.Id, RequestedQuantity = 40, OfferedPricePerTon = 12500, TotalValue = 500000,  BuyerMessage = "عايز ٤٠ طن HDPE أسود بسعر ١٢٥٠٠ للطن. ممكن تشوفوا الفيديو المرفق؟", Status = OfferStatus.Pending },
            };
            context.Set<PurchaseOffer>().AddRange(offers);
            await context.SaveChangesAsync();
        }

        private static async Task<(Order, Order, Order)> SeedOrdersAsync(FayedDbContext context,
            Listing listing1, Listing listing4, Listing listing3,
            User ahmedBuyer, User mohamedBuyer, User sherif, User ali)
        {
            if (await context.Set<Order>().AnyAsync()) return (null!, null!, null!);

            var now = DateTime.UtcNow;

            var order1 = new Order
            {
                ListingId = listing1.Id, BuyerId = ahmedBuyer.Id, SellerId = sherif.Id,
                AgreedQuantity = 300, AgreedTotalPrice = 3750000,
                AgreedPricePerUnit = 12500,
                CommissionRate = 0.03m, PlatformCommission = 112500, SellerTotalPayout = 3637500,
                DownPaymentPercentage = 0.10m, DownPaymentAmount = 375000,
                IsDownPaymentPaid = true, IsSignedByBuyer = true, IsSignedBySeller = true,
                DeliveryType = DeliveryType.SellerDelivery,
                DeliveryAddress = "المنطقة الصناعية - مدينة نصر - القاهرة",
                DeliveryDate = now.AddDays(10),
                ContractTerms = "{\"penalty\":\"2% per day delay\",\"quality\":\"must be grade A scrap\"}",
                ContractGeneratedAt = now.AddDays(-20), SellerSignedAt = now.AddDays(-19), BuyerSignedAt = now.AddDays(-18),
                ContractUrl = "https://picsum.photos/seed/contract-1/400/600",
                EscrowReleaseAt = now.AddDays(7),
                Status = OrderStatus.Completed, IsDetailsRevealed = true,
                CreatedAt = now.AddDays(-20)
            };

            var order2 = new Order
            {
                ListingId = listing4.Id, BuyerId = mohamedBuyer.Id, SellerId = ali.Id,
                AgreedQuantity = 50, AgreedTotalPrice = 450000,
                AgreedPricePerUnit = 9000,
                CommissionRate = 0.03m, PlatformCommission = 13500, SellerTotalPayout = 436500,
                DownPaymentPercentage = 0.10m, DownPaymentAmount = 45000,
                IsDownPaymentPaid = true, IsSignedByBuyer = true, IsSignedBySeller = true,
                DeliveryType = DeliveryType.SellerDelivery,
                DeliveryAddress = "ميناء الإسكندرية - المنطقة اللوجستية",
                ContractTerms = "{\"penalty\":\"1% per day\",\"quality\":\"PET clean, labels removed\"}",
                ContractGeneratedAt = now.AddDays(-15), SellerSignedAt = now.AddDays(-14), BuyerSignedAt = now.AddDays(-13),
                ContractUrl = "https://picsum.photos/seed/contract-2/400/600",
                EscrowReleaseAt = now.AddDays(15),
                Status = OrderStatus.InProgress, IsDetailsRevealed = true,
                IsDisputed = true,
                CreatedAt = now.AddDays(-15)
            };

            var order3 = new Order
            {
                ListingId = listing3.Id, BuyerId = ahmedBuyer.Id, SellerId = sherif.Id,
                AgreedQuantity = 10, AgreedTotalPrice = 900000,
                AgreedPricePerUnit = 90000,
                CommissionRate = 0.03m, PlatformCommission = 27000, SellerTotalPayout = 873000,
                DownPaymentPercentage = 0.10m, DownPaymentAmount = 90000,
                IsDownPaymentPaid = false, IsSignedByBuyer = false, IsSignedBySeller = true,
                DeliveryType = DeliveryType.SellerDelivery,
                DeliveryAddress = "المنطقة الصناعية - مدينة نصر - القاهرة",
                ContractTerms = "{\"penalty\":\"2% per day\",\"quality\":\"99% copper purity\"}",
                ContractGeneratedAt = now.AddDays(-2), SellerSignedAt = now.AddDays(-2),
                Status = OrderStatus.PaymentPending, IsDetailsRevealed = false,
                CreatedAt = now.AddDays(-2)
            };

            context.Set<Order>().AddRange(order1, order2, order3);
            await context.SaveChangesAsync();

            return (order1, order2, order3);
        }

        private static async Task SeedTransactionsAsync(FayedDbContext context, Order order1, Order order2, Order order3)
        {
            if (await context.Set<Transaction>().AnyAsync()) return;

            var buyer1Wallet = await context.Set<Wallet>().FirstAsync(w => w.UserId == order1.BuyerId);
            var seller1Wallet = await context.Set<Wallet>().FirstAsync(w => w.UserId == order1.SellerId);
            var buyer2Wallet = await context.Set<Wallet>().FirstAsync(w => w.UserId == order2.BuyerId);
            var seller2Wallet = await context.Set<Wallet>().FirstAsync(w => w.UserId == order2.SellerId);
            var buyer3Wallet = await context.Set<Wallet>().FirstAsync(w => w.UserId == order3.BuyerId);

            var transactions = new List<Transaction>
            {
                // Order 1 completed flow
                new() { OrderId = order1.Id, WalletId = buyer1Wallet.Id, Amount = 375000, TransactionType = TransactionType.Freeze,     Status = TransactionStatus.Completed, CreatedAt = order1.CreatedAt },
                new() { OrderId = order1.Id, WalletId = seller1Wallet.Id, Amount = 112500, TransactionType = TransactionType.Commission, Status = TransactionStatus.Completed, CreatedAt = order1.CreatedAt.AddDays(5) },
                new() { OrderId = order1.Id, WalletId = seller1Wallet.Id, Amount = 3637500, TransactionType = TransactionType.Deposit,   Status = TransactionStatus.Completed, CreatedAt = order1.CreatedAt.AddDays(5) },
                new() { OrderId = order1.Id, WalletId = buyer1Wallet.Id, Amount = 375000, TransactionType = TransactionType.Unfreeze,   Status = TransactionStatus.Completed, CreatedAt = order1.CreatedAt.AddDays(5) },
                // Order 2 in-progress
                new() { OrderId = order2.Id, WalletId = buyer2Wallet.Id, Amount = 45000, TransactionType = TransactionType.Freeze,      Status = TransactionStatus.Completed, CreatedAt = order2.CreatedAt },
                // Order 3 pending
                new() { OrderId = order3.Id, WalletId = buyer3Wallet.Id, Amount = 90000, TransactionType = TransactionType.Freeze,      Status = TransactionStatus.Pending,   CreatedAt = order3.CreatedAt },
            };
            context.Set<Transaction>().AddRange(transactions);
            await context.SaveChangesAsync();
        }

        private static async Task SeedChatsAndMessagesAsync(FayedDbContext context,
            Listing listing1, Listing listing4, Listing listing7,
            User ahmedBuyer, User mohamedBuyer, User sherif, User ali)
        {
            if (await context.Set<Chat>().AnyAsync()) return;

            var listing7Factory = await context.Set<Factory>().FirstAsync(f => f.Id == listing7.FactoryId);
            var listing7Seller = await context.Set<User>().FirstAsync(u => u.Id == listing7Factory.UserId);

            var chats = new List<Chat>
            {
                new() { ListingId = listing1.Id, BuyerId = ahmedBuyer.Id, SellerId = sherif.Id, Status = ChatStatus.Open,     StartedAt = listing1.CreatedAt.AddHours(2) },
                new() { ListingId = listing4.Id, BuyerId = mohamedBuyer.Id, SellerId = ali.Id, Status = ChatStatus.Open,     StartedAt = listing4.CreatedAt.AddHours(5) },
                new() { ListingId = listing7.Id, BuyerId = mohamedBuyer.Id, SellerId = listing7Seller.Id, Status = ChatStatus.Closed, StartedAt = listing7.CreatedAt.AddHours(1) },
            };

            context.Set<Chat>().AddRange(chats);
            await context.SaveChangesAsync();

            var messages = new List<Message>
            {
                // Chat 1: Ahmed <> sherif about steel
                new() { ChatId = chats[0].Id, SenderId = ahmedBuyer.Id, Content = "السلام عليكم، حابب أستفسر عن الحديد السكراب اللي في الإعلان.",          MessageType = MessageType.Text, SentAt = listing1.CreatedAt.AddHours(2) },
                new() { ChatId = chats[0].Id, SenderId = sherif.Id,     Content = "وعليكم السلام، تحت أمرك. عايز تعرف إيه بالضبط؟",                         MessageType = MessageType.Text, SentAt = listing1.CreatedAt.AddHours(3) },
                new() { ChatId = chats[0].Id, SenderId = ahmedBuyer.Id, Content = "السكراب ده فرز كام؟ وفيه حديد تسليح ولا بس حديد ثقيل؟",                    MessageType = MessageType.Text, SentAt = listing1.CreatedAt.AddHours(3) },
                new() { ChatId = chats[0].Id, SenderId = sherif.Id,     Content = "فرز أول يا باشا، خالي من الشوائب. فيه حديد تسليح وثقيل وزوايا وجسور.",        MessageType = MessageType.Text, SentAt = listing1.CreatedAt.AddHours(3) },
                new() { ChatId = chats[0].Id, SenderId = ahmedBuyer.Id, Content = "طيب أنا عايز ٣٠٠ طن. ممكن نتفق على ١٢٥٠٠ للطن؟",                          MessageType = MessageType.Text, SentAt = listing1.CreatedAt.AddHours(4) },
                new() { ChatId = chats[0].Id, SenderId = sherif.Id,     Content = "ممكن ١٢٥٠٠ لو أخذت الكمية كلها خلال شهر. والتوصيل على حسابك.",              MessageType = MessageType.Text, SentAt = listing1.CreatedAt.AddHours(4) },
                new() { ChatId = chats[0].Id, SenderId = ahmedBuyer.Id, Content = "اتفقنا. هبعثلك عرض شراء رسمي على المنصة.",                                  MessageType = MessageType.Offer, SentAt = listing1.CreatedAt.AddHours(5) },
                new() { ChatId = chats[0].Id, SenderId = sherif.Id,     Content = "تم قبول العرض. هنبدأ إجراءات العقد.",                                      MessageType = MessageType.System, SentAt = listing1.CreatedAt.AddHours(6) },

                // Chat 2: Mohamed <> ali about PET
                new() { ChatId = chats[1].Id, SenderId = mohamedBuyer.Id, Content = "السلام عليكم، الفيديو المرفق مش واضح كفاية. ممكن صور أقرب للزجاجات المجروشة؟", MessageType = MessageType.Text, SentAt = listing4.CreatedAt.AddHours(5) },
                new() { ChatId = chats[1].Id, SenderId = ali.Id,         Content = "وعليكم السلام. أكيد، هبعتلك صور قريب إن شاء الله.",                         MessageType = MessageType.Text, SentAt = listing4.CreatedAt.AddHours(6) },
                new() { ChatId = chats[1].Id, SenderId = ali.Id,         Content = "https://picsum.photos/seed/pet-closeup/800/600",                          MessageType = MessageType.Text, SentAt = listing4.CreatedAt.AddHours(7) },
                new() { ChatId = chats[1].Id, SenderId = mohamedBuyer.Id, Content = "شكراً، شكلها نظيفة. أنا عايز ٥٠ طن بسعر ٩٠٠٠ للطن. ينفع؟",              MessageType = MessageType.Text, SentAt = listing4.CreatedAt.AddHours(8) },
                new() { ChatId = chats[1].Id, SenderId = ali.Id,         Content = "تمام، ٩٠٠٠ سعر مناسب. ابعت عرض شراء.",                                     MessageType = MessageType.Text, SentAt = listing4.CreatedAt.AddHours(8) },

                // Chat 3: Mohamed <> delta about fabric
                new() { ChatId = chats[2].Id, SenderId = mohamedBuyer.Id, Content = "القصاصات القطنية دي نضيفة ولا فيها أزرار وسحابات؟",                    MessageType = MessageType.Text, SentAt = listing7.CreatedAt.AddHours(1) },
                new() { ChatId = chats[2].Id, SenderId = listing7Seller.Id, Content = "كلها نضيفة يا فندم، احنا بنشتغل مع مصانع ملابس وتيجي عندنا مفروزة.", MessageType = MessageType.Text, SentAt = listing7.CreatedAt.AddHours(2) },
                new() { ChatId = chats[2].Id, SenderId = mohamedBuyer.Id, Content = "ممتاز، هبعتلك عرض وأكلمك.",                                           MessageType = MessageType.Text, SentAt = listing7.CreatedAt.AddHours(2) },
            };
            context.Set<Message>().AddRange(messages);
            await context.SaveChangesAsync();
        }

        private static async Task SeedReviewsAsync(FayedDbContext context, Order order1, User ahmedBuyer, User sherif)
        {
            if (await context.Set<Review>().AnyAsync()) return;

            var reviews = new List<Review>
            {
                new() { OrderId = order1.Id, ReviewerId = ahmedBuyer.Id, Rating = 4, Comment = "تجربة ممتازة، الخامة كانت مطابقة للمواصفات والتوصيل في الوقت المحدد.", CreatedAt = DateTime.UtcNow.AddDays(-1) },
                new() { OrderId = order1.Id, ReviewerId = sherif.Id, Rating = 5, Comment = "تعامل محترف وسداد في المواعيد. نتمنى التعامل مرة تانية.", CreatedAt = DateTime.UtcNow.AddDays(-1) },
            };
            context.Set<Review>().AddRange(reviews);
            await context.SaveChangesAsync();
        }

        private static async Task SeedDisputeAsync(FayedDbContext context, Order order2, User mohamedBuyer)
        {
            if (await context.Set<Dispute>().AnyAsync()) return;

            var dispute = new Dispute
            {
                OrderId = order2.Id,
                RaisedById = mohamedBuyer.Id,
                MediatorId = null,
                Title = "الخامة غير مطابقة للمواصفات",
                Description = "السلام عليكم، بعد استلام شحنة PET المجروشة وجدت أن نسبة الشوائب عالية جداً (أكثر من ١٥٪) رغم أن الاتفاق كان على نسبة شوائب أقل من ٥٪. أطلب فتح نزاع لحل المشكلة.",
                Reason = DisputeReason.QualityIssue,
                Status = DisputeStatus.Resolved,
                ResolutionNotes = "تم التواصل مع الطرفين ومعاينة الخامة بواسطة فريق المنصة. تبين وجود نسبة شوائب ١٥٪ بالفعل. تم الاتفاق على خصم ١٠٪ من قيمة الشحنة كتعويض للمشتري مع إنذار للبائع بتحسين الجودة.",
                CreatedAt = DateTime.UtcNow.AddDays(-10),
            };
            context.Set<Dispute>().Add(dispute);
            await context.SaveChangesAsync();
        }

        private static async Task SeedSavedListingsAsync(FayedDbContext context, User ahmedBuyer, User mohamedBuyer,
            Listing listing4, Listing listing6, Listing listing8, Listing listing2, Listing listing9)
        {
            if (await context.Set<SavedListing>().AnyAsync()) return;

            var saved = new List<SavedListing>
            {
                new() { UserId = ahmedBuyer.Id,  ListingId = listing4.Id, SavedAt = DateTime.UtcNow.AddDays(-10) },
                new() { UserId = ahmedBuyer.Id,  ListingId = listing6.Id, SavedAt = DateTime.UtcNow.AddDays(-8) },
                new() { UserId = ahmedBuyer.Id,  ListingId = listing8.Id, SavedAt = DateTime.UtcNow.AddDays(-5) },
                new() { UserId = mohamedBuyer.Id, ListingId = listing2.Id, SavedAt = DateTime.UtcNow.AddDays(-7) },
                new() { UserId = mohamedBuyer.Id, ListingId = listing9.Id, SavedAt = DateTime.UtcNow.AddDays(-3) },
            };
            context.Set<SavedListing>().AddRange(saved);
            await context.SaveChangesAsync();
        }

        private static async Task SeedNotificationsAsync(FayedDbContext context,
            User sherif, User ali, User nour, User hossam, User ahmedBuyer, User mohamedBuyer,
            Order order1, Order order2, Order order3)
        {
            if (await context.Set<Notification>().AnyAsync()) return;

            var notifications = new List<Notification>
            {
                // sherif notifications
                new() { UserId = sherif.Id, Title = "عرض شراء جديد",      Message = "أحمد علي أرسل لك عرض شراء على إعلان حديد سكراب ثقيل بـ ١٢٥٠٠ ج.م للطن", Type = "offer", RelatedLink = $"/offers", IsRead = true, CreatedAt = order1.CreatedAt },
                new() { UserId = sherif.Id, Title = "تم قبول العقد",      Message = "أحمد علي قام بتوقيع العقد رقم #۱. تم تجميد العربون في المحفظة.", Type = "order", RelatedLink = $"/orders/{order1.Id}", IsRead = true, CreatedAt = order1.CreatedAt.AddDays(2) },
                new() { UserId = sherif.Id, Title = "تم إتمام الطلب",    Message = "الطلب رقم #۱ (حديد سكراب) تم إكماله بنجاح. تم تحرير المبلغ المستحق.", Type = "order", RelatedLink = $"/orders/{order1.Id}", IsRead = false, CreatedAt = DateTime.UtcNow.AddDays(-1) },
                // ali notifications
                new() { UserId = ali.Id, Title = "عروض شراء جديد",       Message = "محمد محمود أرسل لك عرض شراء على إعلان PET بـ ٩٠٠٠ ج.م للطن + عرض آخر على HDPE", Type = "offer", RelatedLink = $"/offers", IsRead = true, CreatedAt = order2.CreatedAt },
                new() { UserId = ali.Id, Title = "تم فتح نزاع",           Message = "تم فتح نزاع على الطلب رقم #۲ (PET) بسبب جودة الخامة. برجاء متابعة التواصل مع فريق المنصة.", Type = "dispute", RelatedLink = $"/orders/{order2.Id}", IsRead = false, CreatedAt = DateTime.UtcNow.AddDays(-10) },
                new() { UserId = ali.Id, Title = "تم حل النزاع",          Message = "النزاع على الطلب رقم #۲ تم حله. تم خصم ١٠٪ من قيمة الشحنة. برجاء مراجعة جودة المنتج مستقبلاً.", Type = "dispute", RelatedLink = $"/orders/{order2.Id}", IsRead = false, CreatedAt = DateTime.UtcNow.AddDays(-8) },
                // nour notifications
                new() { UserId = nour.Id, Title = "طلب توثيق المصنع",    Message = "مستندات مصنعك قيد المراجعة من قبل فريق المنصة. سنخطرك عند الانتهاء.", Type = "verification", RelatedLink = "/profile", IsRead = false, CreatedAt = DateTime.UtcNow.AddDays(-5) },
                new() { UserId = nour.Id, Title = "عرض شراء جديد",       Message = "محمد محمود أرسل لك عرض شراء على إعلان قصاصات أقمشة قطنية.", Type = "offer", RelatedLink = $"/offers", IsRead = false, CreatedAt = DateTime.UtcNow.AddDays(-3) },
                // hossam notifications
                new() { UserId = hossam.Id, Title = "تم رفض التوثيق",     Message = "نأسف، تم رفض توثيق مصنعك. السجل التجاري غير مطابق للنشاط المدخل. برجاء التواصل مع الدعم.", Type = "verification", RelatedLink = "/profile", IsRead = false, CreatedAt = DateTime.UtcNow.AddDays(-18) },
                // ahmedBuyer notifications
                new() { UserId = ahmedBuyer.Id, Title = "تم قبول العرض", Message = "مصنع النصر للصلب قام بقبول عرضك على حديد سكراب (٣٠٠ طن × ١٢٥٠٠ ج.م).", Type = "offer", RelatedLink = $"/orders/{order1.Id}", IsRead = true, CreatedAt = order1.CreatedAt.AddDays(1) },
                new() { UserId = ahmedBuyer.Id, Title = "العقد جاهز",    Message = "العقد الخاص بالطلب رقم #۱ (حديد سكراب) جاهز. برجاء مراجعته وتوقيعه.", Type = "contract", RelatedLink = $"/orders/{order1.Id}", IsRead = true, CreatedAt = order1.CreatedAt.AddDays(1) },
                new() { UserId = ahmedBuyer.Id, Title = "تم إتمام الطلب",Message = "الطلب رقم #۱ (حديد سكراب) تم إكماله بنجاح. شكراً لتعاملك مع فايد!", Type = "order", RelatedLink = $"/orders/{order1.Id}", IsRead = false, CreatedAt = DateTime.UtcNow.AddDays(-1) },
                new() { UserId = ahmedBuyer.Id, Title = "العقد في انتظار التوقيع", Message = "مصنع النصر للصلب وقع العقد على الطلب رقم #۳ (نحاس أحمر). برجاء توقيع العقد وإتمام الدفعة المقدمة.", Type = "contract", RelatedLink = $"/orders/{order3.Id}", IsRead = false, CreatedAt = DateTime.UtcNow.AddDays(-2) },
                // mohamedBuyer notifications
                new() { UserId = mohamedBuyer.Id, Title = "تم قبول العرض", Message = "مصنع الإسكندرية للبلاستيك قبل عرضك على PET (٥٠ طن × ٩٠٠٠ ج.م).", Type = "offer", RelatedLink = $"/orders/{order2.Id}", IsRead = true, CreatedAt = order2.CreatedAt.AddDays(1) },
                new() { UserId = mohamedBuyer.Id, Title = "تم فتح النزاع", Message = "نزاعك على الطلب رقم #۲ (PET) تم فتحه وفريق المنصة بيدرسه.", Type = "dispute", RelatedLink = $"/orders/{order2.Id}", IsRead = false, CreatedAt = DateTime.UtcNow.AddDays(-10) },
                new() { UserId = mohamedBuyer.Id, Title = "تم حل النزاع", Message = "تم حل النزاع لصالحك. تم خصم ١٠٪ من قيمة الشحنة. المبلغ المسترد في محفظتك.", Type = "dispute", RelatedLink = $"/orders/{order2.Id}", IsRead = false, CreatedAt = DateTime.UtcNow.AddDays(-8) },
            };
            context.Set<Notification>().AddRange(notifications);
            await context.SaveChangesAsync();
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
