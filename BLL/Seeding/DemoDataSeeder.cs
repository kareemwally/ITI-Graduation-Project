using System.Text.Json;
using BLL.Mapping.Contracts;
using BLL.Settings;
using DAL.Data;
using DAL.Models;
using DAL.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BLL.Seeding
{
    public interface IDemoDataSeeder
    {
        /// <summary>Wipes all business data (keeping the admin and the seeded categories) and reseeds a full demo story.</summary>
        Task<string> ResetAsync();
    }

    /// <summary>
    /// Rebuilds the database into a realistic demo marketplace: verified factories, listings in
    /// every stage, orders across the whole lifecycle (offer → contract → escrow → completion),
    /// chats, disputes, reviews, wallets and AI logs — so the frontend can integrate against
    /// data that looks like a live product. Triggered from POST /api/Admin/seed-demo.
    /// </summary>
    public class DemoDataSeeder : IDemoDataSeeder
    {
        private const string DemoPassword = "Demo@2026";
        private const string AdminEmail = "admin@fayed.com";
        private const string Img = "https://res.cloudinary.com/demo/image/upload";

        private readonly FayedDbContext _db;
        private readonly UserManager<User> _userManager;
        private readonly ContractSettings _contractSettings;

        public DemoDataSeeder(FayedDbContext db, UserManager<User> userManager, IOptions<ContractSettings> contractSettings)
        {
            _db = db;
            _userManager = userManager;
            _contractSettings = contractSettings.Value;
        }

        public async Task<string> ResetAsync()
        {
            await WipeAsync();

            var admin = await _userManager.FindByEmailAsync(AdminEmail)
                ?? throw new InvalidOperationException("Seeded admin account not found.");

            var categories = await _db.Categories.AsNoTracking().ToListAsync();
            int? Cat(string name) => categories.FirstOrDefault(c => c.Name == name)?.Id;

            var now = DateTime.UtcNow;

            // ── 1. Factories (owner user + factory + wallet + KYB docs + decided verification) ──
            var steel = await CreateFactoryAsync("steel@fayed.com", "steel_misr", "محمد عبد الرحمن السيد",
                "29005121301234", "المصرية لتدوير المعادن", "745210", "512-374-896",
                "المنطقة الصناعية الأولى، العاشر من رمضان، الشرقية", "تدوير خردة المعادن", 250_000m, now.AddDays(-45));

            var plastics = await CreateFactoryAsync("plastics@fayed.com", "nile_plastics", "أحمد سامي فرغلي",
                "28711302104567", "النيل لإعادة تدوير البلاستيك", "612384", "417-582-390",
                "مجمع الصناعات البلاستيكية، برج العرب، الإسكندرية", "تدوير البلاستيك ومعالجة البوليمرات", 180_000m, now.AddDays(-40));

            var paper = await CreateFactoryAsync("paper@fayed.com", "delta_paper", "خالد مصطفى النجار",
                "29102251505678", "الدلتا للورق والكرتون", "530912", "623-908-441",
                "المنطقة الصناعية الثانية، قويسنا، المنوفية", "تصنيع وتدوير الورق والكرتون", 95_000m, now.AddDays(-35));

            var textiles = await CreateFactoryAsync("textiles@fayed.com", "cairo_textiles", "هالة يوسف الشريف",
                "28809141202345", "القاهرة للغزل والمنسوجات", "498265", "391-475-620",
                "شارع الترعة البولاقية، شبرا الخيمة، القليوبية", "صناعة المنسوجات والألياف", 320_000m, now.AddDays(-38));

            var chemicals = await CreateFactoryAsync("chemicals@fayed.com", "alex_chem", "عمرو حسن الدسوقي",
                "27912081607890", "الإسكندرية للصناعات الكيماوية", "687431", "554-291-783",
                "طريق أبو قير الصحراوي، الإسكندرية", "الصناعات الكيماوية والراتنجات", 410_000m, now.AddDays(-42));

            // A factory still in the KYB queue — gives the admin demo a live pending case.
            var alamal = await CreateFactoryAsync("alamal@fayed.com", "alamal_recycle", "ياسر إبراهيم عاشور",
                "29404171801122", "الأمل لتدوير المخلفات", "702154", "618-347-905",
                "المنطقة الصناعية، السادات، المنوفية", "تدوير المخلفات الصناعية", 15_000m, now.AddDays(-2),
                verified: false);

            foreach (var f in new[] { steel, plastics, paper, textiles, chemicals })
                await AddDecidedVerificationAsync(f, admin);
            await AddPendingVerificationAsync(alamal);

            // ── 2. Listings ─────────────────────────────────────────────────────────────────────
            var lSteelScrap = AddListing(steel.factory, Cat("Steel Scrap") ?? Cat("Metals"), "برادة حديد نقية خالية من الشوائب",
                   "برادة حديد ناتجة عن عمليات الخراطة والتشغيل، نسبة نقاء عالية تصل إلى 98%، مناسبة لإعادة الصهر مباشرة. متوفرة بشكل دوري شهرياً.",
                   "حديد", MaterialCondition.ByProduct, 20, "طن", 3400, 3800, now.AddDays(-28), "https://images.unsplash.com/photo-1530982011887-362244ea9d67?auto=format&fit=crop&w=800&q=80");

            var lAluminum = AddListing(steel.factory, Cat("Aluminium Scrap") ?? Cat("Metals"), "خردة ألومنيوم مصنفة (كانز مكبوس)",
                "بالات كانز ألومنيوم مكبوسة ومنظفة، وزن البالة 25 كجم تقريباً، جاهزة للصهر. شهادة تحليل متاحة عند الطلب.",
                "ألومنيوم", MaterialCondition.Scrap, 8, "طن", 52000, 56000, now.AddDays(-21), "https://images.unsplash.com/photo-1558694440-03ade9215d7b?auto=format&fit=crop&w=800&q=80");

            var lPet = AddListing(plastics.factory, Cat("PET") ?? Cat("Plastics"), "هالك بلاستيك PET مجروش ومغسول",
                "PET مجروش ناتج عن زجاجات مياه شفافة، مغسول غسيل ساخن ومجفف، نسبة الشوائب أقل من 1%. تعبئة في أجولة جامبو 1 طن.",
                "PET", MaterialCondition.Scrap, 15, "طن", 14000, 15500, now.AddDays(-25), "https://images.unsplash.com/photo-1595278453483-db669b9f71c4?auto=format&fit=crop&w=800&q=80");

            var lHdpe = AddListing(plastics.factory, Cat("HDPE") ?? Cat("Plastics"), "HDPE ملون مجروش من عبوات",
                "بولي إيثيلين عالي الكثافة مجروش من عبوات منظفات ملونة، مفروز حسب اللون، مناسب لإنتاج المواسير والمنتجات المحقونة.",
                "HDPE", MaterialCondition.Scrap, 12, "طن", 11000, 12500, now.AddDays(-18), "https://images.unsplash.com/photo-1605600659873-d808a13e4d2a?auto=format&fit=crop&w=800&q=80");

            var lPvc = AddListing(plastics.factory, Cat("Plastics"), "راتنج PVC معاد التدوير حبيبات",
                "حبيبات PVC معاد تدويرها من مخلفات المواسير والكابلات، درجة صلابة متوسطة، مناسبة للبثق. متوفر عينات للاختبار.",
                "PVC", MaterialCondition.ByProduct, 10, "طن", 18000, 21000, now.AddDays(-14), "https://images.unsplash.com/photo-1518640467705-965ba40b1062?auto=format&fit=crop&w=800&q=80");

            var lCarton = AddListing(paper.factory, Cat("Paper / Cardboard"), "بالات كرتون مستعمل درجة أولى OCC",
                "كرتون مضلع مستعمل مفروز درجة أولى، مكبوس بالات 400-450 كجم، نسبة رطوبة أقل من 10%. تحميل فوري من المخزن.",
                "كرتون", MaterialCondition.Used, 30, "طن", 3800, 4200, now.AddDays(-20), "https://images.unsplash.com/photo-1603912699214-927ce90bbd11?auto=format&fit=crop&w=800&q=80");

            var lPaperWhite = AddListing(paper.factory, Cat("Paper / Cardboard"), "روائع ورق أبيض من المطابع",
                "قصاصات ورق أبيض خالٍ من الأحبار الثقيلة ناتجة عن خطوط القص بالمطابع، مناسبة لإنتاج ورق التيشو.",
                "ورق أبيض", MaterialCondition.ByProduct, 6, "طن", 8500, 9500, now.AddDays(-12), "https://images.unsplash.com/photo-1586075010923-2dd4570fb338?auto=format&fit=crop&w=800&q=80");

            var lFabric = AddListing(textiles.factory, Cat("Textiles"), "بقايا أقمشة قطنية من خطوط الإنتاج",
                "روائع قماش قطني 100% متعددة الألوان من قصّات خطوط الإنتاج، مناسبة لإنتاج الخيوط المعاد تدويرها أو الحشوات.",
                "قطن", MaterialCondition.ByProduct, 5, "طن", 6000, 7500, now.AddDays(-10), "https://images.unsplash.com/photo-1528301721190-bf66e54619a9?auto=format&fit=crop&w=800&q=80");

            var lYarn = AddListing(textiles.factory, Cat("Textiles"), "خيوط بوليستر هالك مصانع",
                "بكرات خيوط بوليستر غير مطابقة للمواصفات، صالحة لإعادة التدوير أو الاستخدامات الصناعية الثانوية.",
                "بوليستر", MaterialCondition.Scrap, 3, "طن", 9000, 11000, now.AddDays(-8), "https://images.unsplash.com/photo-1606722590583-6951b5ea92ad?auto=format&fit=crop&w=800&q=80");

            var lSolvent = AddListing(chemicals.factory, Cat("Chemicals"), "مذيبات عضوية مستعملة قابلة للتقطير",
                "مذيبات عضوية مستعملة من خطوط الدهانات، قابلة لإعادة التقطير والاستخدام، تسليم في براميل 200 لتر محكمة الغلق.",
                "مذيبات", MaterialCondition.Used, 4, "طن", 12000, 15000, now.AddDays(-6), "https://images.unsplash.com/photo-1584820927498-cafea6eb43e9?auto=format&fit=crop&w=800&q=80");

            var lGlass = AddListing(chemicals.factory, Cat("Glass"), "كسر زجاج أبيض مفروز",
                "كسر زجاج أبيض شفاف مفروز وخالٍ من الأغطية المعدنية، مناسب لمصانع الزجاج والعوازل.",
                "زجاج", MaterialCondition.Scrap, 18, "طن", 1500, 1900, now.AddDays(-16), "https://images.unsplash.com/photo-1517420879524-86d64ac2f339?auto=format&fit=crop&w=800&q=80");

            // Listings still waiting for admin approval
            var lPendingWood = AddListing(paper.factory, Cat("Wood"), "طبالي خشب مستعملة 120×100",
                "طبالي خشب أوروبية مستعملة بحالة جيدة، حمولة حتى 1500 كجم، مناسبة لإعادة الاستخدام المباشر.",
                "خشب", MaterialCondition.Used, 200, "قطعة", 90, 120, publishedAt: null, "https://images.unsplash.com/photo-1533090481720-856c6e3c1fdc?auto=format&fit=crop&w=800&q=80",
                status: ListingStatus.PendingApproval);

            var lPendingRubber = AddListing(steel.factory, Cat("Rubber"), "مخلفات مطاط صناعي EPDM",
                "قصاصات مطاط EPDM ناتجة عن خطوط إنتاج العوازل، مناسبة للطحن وإنتاج الأرضيات المطاطية.",
                "مطاط", MaterialCondition.ByProduct, 7, "طن", 4500, 6000, publishedAt: null, "https://images.unsplash.com/photo-1610662657731-dc2de2b56e9c?auto=format&fit=crop&w=800&q=80",
                status: ListingStatus.PendingApproval);

            await _db.SaveChangesAsync();

            // ── 3. Orders across the whole lifecycle ────────────────────────────────────────────
            var contractTerms = JsonSerializer.Serialize(ContractMappings.BuildPenaltyClauses(_contractSettings));

            // A) عرض شراء جديد معلق — البائع يقدر يقبله لايف في الديمو.
            var offerPending = NewOrder(lSteelScrap, buyer: textiles.user, qty: 10, pricePerUnit: 3500,
                status: OrderStatus.Pending, createdAt: now.AddHours(-3));
            offerPending.ProposedModification = "هل يمكن التوريد على دفعتين خلال أسبوعين؟ مع شهادة تحليل لكل دفعة.";
            offerPending.ProposedByRole = PartyRole.Buyer;

            // B) عقد قيد مراجعة المورد — المشتري وقّع ومستني البائع.
            var contractReview = NewOrder(lPvc, buyer: chemicals.user, qty: 5, pricePerUnit: 19000,
                status: OrderStatus.ContractReview, createdAt: now.AddDays(-4), contractTerms: contractTerms,
                signedByBuyer: true, deliveryAddress: "مخازن الشركة — طريق أبو قير الصحراوي، الإسكندرية",
                deliveryDate: now.AddDays(12));

            // C) في انتظار دفع العربون — الطرفان وقّعا، المشتري يقدر يدفع لايف في الديمو.
            var paymentPending = NewOrder(lCarton, buyer: textiles.user, qty: 15, pricePerUnit: 4000,
                status: OrderStatus.PaymentPending, createdAt: now.AddDays(-6), contractTerms: contractTerms,
                signedByBuyer: true, signedBySeller: true,
                deliveryAddress: "مصنع القاهرة للغزل — شبرا الخيمة، القليوبية", deliveryDate: now.AddDays(10));

            // D) العربون مدفوع والمبلغ في الضمان — الأدمن يقدر يحرره لايف في الديمو.
            var escrowHeld = NewOrder(lPet, buyer: textiles.user, qty: 10, pricePerUnit: 15000,
                status: OrderStatus.BuyerPaid, createdAt: now.AddDays(-9), contractTerms: contractTerms,
                signedByBuyer: true, signedBySeller: true, downPaymentPaid: true,
                deliveryAddress: "مصنع القاهرة للغزل — شبرا الخيمة، القليوبية", deliveryDate: now.AddDays(7));
            escrowHeld.EscrowReleaseAt = now.AddDays(_contractSettings.EscrowDurationDays);
            escrowHeld.IsDetailsRevealed = true;

            // E) صفقة مكتملة بالكامل — عليها تقييمات متبادلة.
            var completed = NewOrder(lAluminum, buyer: chemicals.user, qty: 4, pricePerUnit: 54000,
                status: OrderStatus.Completed, createdAt: now.AddDays(-19), contractTerms: contractTerms,
                signedByBuyer: true, signedBySeller: true, downPaymentPaid: true,
                deliveryAddress: "مخازن الشركة — طريق أبو قير الصحراوي، الإسكندرية", deliveryDate: now.AddDays(-8));
            completed.IsDetailsRevealed = true;
            completed.EscrowReleaseAt = now.AddDays(-7);

            // F) طلب ملغي بغرامة إلغاء على المشتري.
            var cancelled = NewOrder(lHdpe, buyer: textiles.user, qty: 6, pricePerUnit: 11500,
                status: OrderStatus.Cancelled, createdAt: now.AddDays(-15), contractTerms: contractTerms,
                signedByBuyer: true, signedBySeller: true, downPaymentPaid: true,
                deliveryAddress: "مصنع القاهرة للغزل — شبرا الخيمة، القليوبية", deliveryDate: now.AddDays(-2));
            cancelled.BuyerPenaltyAmount = cancelled.DownPaymentAmount * _contractSettings.BuyerCancellationPenaltyRate;

            // G) طلب قيد التشغيل وعليه نزاع مفتوح — الأدمن يقدر يحله لايف في الديمو.
            var disputed = NewOrder(lFabric, buyer: plastics.user, qty: 3, pricePerUnit: 7000,
                status: OrderStatus.InProgress, createdAt: now.AddDays(-11), contractTerms: contractTerms,
                signedByBuyer: true, signedBySeller: true, downPaymentPaid: true,
                deliveryAddress: "مجمع الصناعات البلاستيكية — برج العرب، الإسكندرية", deliveryDate: now.AddDays(-1));
            disputed.IsDisputed = true;
            disputed.IsDetailsRevealed = true;

            _db.Orders.AddRange(offerPending, contractReview, paymentPending, escrowHeld, completed, cancelled, disputed);
            await _db.SaveChangesAsync();

            // ── 4. Wallet transactions (escrow ledger) ──────────────────────────────────────────
            _db.Transactions.AddRange(
                Tx(textiles.wallet, escrowHeld, escrowHeld.DownPaymentAmount, TransactionType.Deposit, now.AddDays(-8)),
                Tx(textiles.wallet, escrowHeld, escrowHeld.DownPaymentAmount, TransactionType.Freeze, now.AddDays(-8)),
                Tx(chemicals.wallet, completed, completed.DownPaymentAmount, TransactionType.Deposit, now.AddDays(-18)),
                Tx(chemicals.wallet, completed, completed.DownPaymentAmount, TransactionType.Freeze, now.AddDays(-18)),
                Tx(chemicals.wallet, completed, completed.DownPaymentAmount, TransactionType.Unfreeze, now.AddDays(-7)),
                Tx(steel.wallet, completed, completed.SellerTotalPayout, TransactionType.Deposit, now.AddDays(-7)),
                Tx(steel.wallet, completed, completed.PlatformCommission, TransactionType.Commission, now.AddDays(-7)),
                Tx(textiles.wallet, cancelled, cancelled.DownPaymentAmount, TransactionType.Deposit, now.AddDays(-14)),
                Tx(textiles.wallet, cancelled, cancelled.DownPaymentAmount, TransactionType.Freeze, now.AddDays(-14)),
                Tx(plastics.wallet, cancelled, cancelled.BuyerPenaltyAmount!.Value, TransactionType.Deposit, now.AddDays(-3)));

            // ── 5. Reviews on the completed deal ────────────────────────────────────────────────
            _db.Reviews.AddRange(
                new Review { Order = completed, ReviewerId = chemicals.user.Id, Rating = 5, Comment = "خامة مطابقة للمواصفات تماماً والتسليم في الموعد. تعامل احترافي.", CreatedAt = now.AddDays(-7) },
                new Review { Order = completed, ReviewerId = steel.user.Id, Rating = 4, Comment = "مشترٍ جاد والدفع تم عبر المنصة بدون تأخير.", CreatedAt = now.AddDays(-6) });

            // ── 6. Disputes ─────────────────────────────────────────────────────────────────────
            _db.Disputes.AddRange(
                new Dispute
                {
                    Order = disputed, RaisedById = plastics.user.Id, Reason = DisputeReason.QualityIssue,
                    Title = "نسبة رطوبة أعلى من المتفق عليه",
                    Description = "عند استلام الشحنة الأولى من بقايا الأقمشة وُجدت نسبة رطوبة مرتفعة تؤثر على وزن الخامة الفعلي. مطلوب معاينة وتعويض عن فرق الوزن.",
                    Status = DisputeStatus.Opened, CreatedAt = now.AddDays(-1)
                },
                new Dispute
                {
                    Order = completed, RaisedById = chemicals.user.Id, MediatorId = admin.Id, Reason = DisputeReason.Delay,
                    Title = "تأخر التحميل يومين عن الموعد",
                    Description = "تأخر تجهيز الشحنة يومين عن تاريخ التسليم المتفق عليه في العقد.",
                    ResolutionNotes = "تم التواصل مع الطرفين؛ ثبت أن التأخير بسبب ظروف نقل خارجة عن إرادة المورد، وتم الاتفاق ودياً على خصم رمزي من مصاريف الشحن. أُغلق النزاع بموافقة الطرفين.",
                    Status = DisputeStatus.Resolved, CreatedAt = now.AddDays(-10)
                });

            // ── 7. Chats & negotiation messages ─────────────────────────────────────────────────
            var chatPet = new Chat { Listing = lPet, BuyerId = textiles.user.Id, SellerId = plastics.user.Id, StartedAt = now.AddDays(-10) };
            var chatSteel = new Chat { Listing = lSteelScrap, BuyerId = chemicals.user.Id, SellerId = steel.user.Id, StartedAt = now.AddDays(-2) };
            _db.Chats.AddRange(chatPet, chatSteel);

            _db.Messages.AddRange(
                Msg(chatPet, textiles.user.Id, "السلام عليكم، مهتمون بكمية 10 طن من الـ PET المجروش. هل متوفر شهادة غسيل ساخن؟", now.AddDays(-10).AddMinutes(5), read: true),
                Msg(chatPet, plastics.user.Id, "وعليكم السلام، أهلاً بحضرتك. نعم متوفرة شهادة الغسيل وتقرير نسبة الشوائب لكل تشغيلة.", now.AddDays(-10).AddMinutes(22), read: true),
                Msg(chatPet, textiles.user.Id, "ممتاز. هل السعر 15000 نهائي للكميات الكبيرة؟", now.AddDays(-10).AddMinutes(30), read: true),
                Msg(chatPet, plastics.user.Id, "على كمية 10 طن نقدر نثبت السعر عند 15000 شامل التحميل من المصنع.", now.AddDays(-10).AddMinutes(41), read: true),
                Msg(chatPet, textiles.user.Id, "تمام، سأرسل عرض شراء رسمي عبر المنصة الآن.", now.AddDays(-10).AddMinutes(50), read: true, type: MessageType.System),
                Msg(chatPet, plastics.user.Id, "تم قبول العرض وإرسال العقد. في انتظار التوقيع والدفع عبر المنصة.", now.AddDays(-9), read: false),
                Msg(chatSteel, chemicals.user.Id, "مساء الخير، متاح معاينة برادة الحديد قبل إرسال عرض؟", now.AddDays(-2).AddHours(1), read: true),
                Msg(chatSteel, steel.user.Id, "مساء النور، المعاينة متاحة أيام السبت والثلاثاء من 10 صباحاً. مرحباً بحضرتك.", now.AddDays(-2).AddHours(2), read: false));

            // ── 8. Notifications ────────────────────────────────────────────────────────────────
            _db.Notifications.AddRange(
                Notif(steel.user.Id, "عرض شراء جديد", $"تم استلام عرض شراء جديد على {lSteelScrap.Title}.", "offer_received", now.AddHours(-3), read: false),
                Notif(plastics.user.Id, "عقد بانتظار مراجعتك", "قام المشتري بالتوقيع على عقد راتنج PVC — في انتظار اعتمادك.", "contract_review", now.AddDays(-4), read: false),
                Notif(textiles.user.Id, "العقد جاهز للدفع", "تم توقيع عقد الكرتون من الطرفين. يمكنك دفع العربون الآن.", "payment_pending", now.AddDays(-5), read: false),
                Notif(plastics.user.Id, "تم استلام العربون", "عربون طلب الـ PET محجوز في حساب الضمان. يمكنك بدء التجهيز.", "escrow_funded", now.AddDays(-8), read: true),
                Notif(chemicals.user.Id, "تم اكتمال الطلب", "تم اكتمال طلب خردة الألومنيوم وتحرير المستحقات.", "order_completed", now.AddDays(-7), read: true),
                Notif(textiles.user.Id, "نزاع جديد على طلبك", "قام المشتري بفتح نزاع بخصوص طلب بقايا الأقمشة.", "dispute_opened", now.AddDays(-1), read: false),
                Notif(alamal.user.Id, "طلب التحقق قيد المراجعة", "تم استلام مستنداتك وجاري مراجعتها من فريق المنصة.", "kyb_pending", now.AddDays(-2), read: false),
                Notif(admin.Id, "حالة KYB جديدة", "مصنع الأمل لتدوير المخلفات في انتظار مراجعة مستندات التحقق.", "kyb_case", now.AddDays(-2), read: false));

            // ── 9. AI search analytics ──────────────────────────────────────────────────────────
            _db.AISearchLogs.AddRange(
                SearchLog(textiles.user.Id, "عايز PET مجروش نظيف بسعر معقول", Cat("PET"), 1, new[] { lPet.Id }, now.AddDays(-10)),
                SearchLog(chemicals.user.Id, "برادة حديد او خردة معادن في الشرقية", Cat("Metals"), 2, new[] { lSteelScrap.Id, lAluminum.Id }, now.AddDays(-3)),
                SearchLog(plastics.user.Id, "بقايا اقمشة قطن للتدوير", Cat("Textiles"), 2, new[] { lFabric.Id, lYarn.Id }, now.AddDays(-12)),
                SearchLog(null, "كرتون مستعمل بكميات كبيرة", Cat("Paper / Cardboard"), 2, new[] { lCarton.Id, lPaperWhite.Id }, now.AddDays(-1)));

            // ── 10. Saved listings + audit trail ────────────────────────────────────────────────
            _db.SavedListings.AddRange(
                new SavedListing { UserId = textiles.user.Id, Listing = lPet },
                new SavedListing { UserId = textiles.user.Id, Listing = lCarton },
                new SavedListing { UserId = chemicals.user.Id, Listing = lSteelScrap });

            foreach (var (f, i) in new[] { steel, plastics, paper, textiles, chemicals }.Select((f, i) => (f, i)))
                _db.AuditLogs.Add(new AuditLog
                {
                    AdminId = admin.Id, Action = "approve_kyb", TargetEntity = "Factory", TargetId = f.factory.Id,
                    Payload = JsonSerializer.Serialize(new { decision = "Approved", factory = f.factory.LegalName }),
                    CreatedAt = now.AddDays(-34 + i)
                });

            await _db.SaveChangesAsync();

            var summary = $"Demo data seeded: 6 factories (5 verified + 1 pending KYB), {await _db.Listings.CountAsync()} listings, " +
                          $"{await _db.Orders.CountAsync()} orders (offer→contract→escrow→completed→cancelled→disputed), " +
                          $"{await _db.Messages.CountAsync()} chat messages, {await _db.Transactions.CountAsync()} wallet transactions. " +
                          $"All demo accounts use password: {DemoPassword}";
            return summary;
        }

        // ── Wipe (children before parents; ExecuteDelete bypasses the soft-delete interceptor) ──
        private async Task WipeAsync()
        {
            await _db.Notifications.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.Messages.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.Chats.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.Disputes.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.Transactions.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.Reviews.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.Documents.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.PurchaseOffers.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.Orders.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.SavedListings.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.ListingMedia.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.Listings.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.AIVerificationResults.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.VerificationCases.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.AISearchLogs.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.AuditLogs.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.Wallets.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.Factories.IgnoreQueryFilters().ExecuteDeleteAsync();
            await _db.Users.IgnoreQueryFilters().Where(u => u.Email != AdminEmail).ExecuteDeleteAsync();
        }

        // ── Builders ─────────────────────────────────────────────────────────────────────────────
        private async Task<(User user, Factory factory, Wallet wallet)> CreateFactoryAsync(
            string email, string username, string ownerName, string nationalId, string legalName,
            string registryNo, string taxNo, string address, string sector, decimal walletBalance,
            DateTime createdAt, bool verified = true)
        {
            var user = new User
            {
                UserName = username,
                Email = email,
                Name = ownerName,
                NationalId = nationalId,
                EmailConfirmed = true,
                VerificationStatus = verified ? VerificationStatus.Verified : VerificationStatus.Pending,
                CreatedAt = createdAt,
                SecurityStamp = Guid.NewGuid().ToString()
            };

            var result = await _userManager.CreateAsync(user, DemoPassword);
            if (!result.Succeeded)
                throw new InvalidOperationException(
                    $"Demo user {email} could not be created: {string.Join("; ", result.Errors.Select(e => e.Description))}");
            await _userManager.AddToRoleAsync(user, "Factory");

            var factory = new Factory
            {
                UserId = user.Id,
                LegalName = legalName,
                CommercialRegistryNo = registryNo,
                TaxCardNo = taxNo,
                Address = address,
                Sector = sector,
                LogoUrl = $"{Img}/w_200,h_200,c_thumb/sample.jpg",
                VerificationStatus = verified ? VerificationStatus.Verified : VerificationStatus.Pending
            };
            _db.Factories.Add(factory);

            var wallet = new Wallet { User = user, AvailableBalance = walletBalance, FrozenBalance = 0 };
            _db.Wallets.Add(wallet);
            await _db.SaveChangesAsync();

            foreach (var docType in new[] { "CommercialRegistry", "TaxCard", "NationalId", "SelfieWithId" })
                _db.Documents.Add(new Document
                {
                    FactoryId = factory.Id,
                    DocumentType = docType,
                    FileUrl = $"{Img}/w_1000/sample.jpg",
                    UploadedAt = createdAt
                });

            return (user, factory, wallet);
        }

        private async Task AddDecidedVerificationAsync((User user, Factory factory, Wallet wallet) f, User admin)
        {
            _db.VerificationCases.Add(new VerificationCase
            {
                FactoryId = f.factory.Id,
                ReviewerId = admin.Id,
                Status = VerificationCaseStatus.Decided,
                Decision = VerificationDecision.Approved,
                Notes = "المستندات سليمة ومطابقة للبيانات المعلنة.",
                CreatedAt = f.user.CreatedAt,
                DecidedAt = f.user.CreatedAt.AddDays(1),
                AIVerificationResult = new AIVerificationResult
                {
                    ExtractedFields = ExtractedFieldsJson(f),
                    ConfidenceScore = 0.93m,
                    Mismatches = null,
                    AIRecommendation = AIRecommendation.Approve,
                    ModelVersion = "anthropic.claude-opus-4-7",
                    CreatedAt = f.user.CreatedAt
                }
            });
            await _db.SaveChangesAsync();
        }

        private async Task AddPendingVerificationAsync((User user, Factory factory, Wallet wallet) f)
        {
            _db.VerificationCases.Add(new VerificationCase
            {
                FactoryId = f.factory.Id,
                Status = VerificationCaseStatus.UnderReview,
                CreatedAt = f.user.CreatedAt,
                AIVerificationResult = new AIVerificationResult
                {
                    ExtractedFields = ExtractedFieldsJson(f),
                    ConfidenceScore = 0.58m,
                    Mismatches = JsonSerializer.Serialize(new[]
                    {
                        new { field = "address", declared = f.factory.Address, found = "المنطقة الصناعية الثالثة، السادات، المنوفية" }
                    }),
                    AIRecommendation = AIRecommendation.Review,
                    ModelVersion = "anthropic.claude-opus-4-7",
                    CreatedAt = f.user.CreatedAt
                }
            });
            await _db.SaveChangesAsync();
        }

        private static string ExtractedFieldsJson((User user, Factory factory, Wallet wallet) f) =>
            JsonSerializer.Serialize(new
            {
                legalName = f.factory.LegalName,
                commercialRegistryNo = f.factory.CommercialRegistryNo,
                taxCardNo = f.factory.TaxCardNo,
                address = f.factory.Address,
                governorate = f.factory.Address.Split('،').Last().Trim(),
                sector = f.factory.Sector,
                ownerName = f.user.Name,
                nationalId = f.user.NationalId,
                establishmentDate = "2018-03-12",
                capital = "5,000,000 EGP",
                registryRenewalDate = "2025-11-20",
                registryExpiryDate = "2030-11-20",
                taxCardExpiryDate = "2028-06-30"
            });

        private Listing AddListing(Factory factory, int? categoryId, string title, string description,
            string materialType, MaterialCondition condition, decimal quantity, string unit,
            decimal minPrice, decimal maxPrice, DateTime? publishedAt, string imageUrl,
            ListingStatus status = ListingStatus.Published)
        {
            var listing = new Listing
            {
                Factory = factory,
                CategoryId = categoryId,
                Title = title,
                Description = description,
                MaterialType = materialType,
                MaterialCondition = condition,
                Quantity = quantity,
                MeasureUnit = unit,
                MinPrice = minPrice,
                MaxPrice = maxPrice,
                MinOrderQuantity = 1,
                IsNegotiable = true,
                IsDivisible = true,
                DeliveryType = DeliveryType.Both,
                PreferPayMethod = PaymentMethod.BankTransfer,
                Status = status,
                CreatedAt = publishedAt ?? DateTime.UtcNow.AddDays(-1),
                PublishedAt = status == ListingStatus.Published ? publishedAt : null,
                ExpiryDate = (publishedAt ?? DateTime.UtcNow).AddDays(60),
                Media =
                {
                    new ListingMedia { MediaUrl = imageUrl, MediaType = MediaType.Image, IsMain = true },
                    new ListingMedia { MediaUrl = $"{Img}/w_600,h_400,c_fill/sample.jpg", MediaType = MediaType.Image, IsMain = false }
                }
            };
            _db.Listings.Add(listing);
            return listing;
        }

        private Order NewOrder(Listing listing, User buyer, decimal qty, decimal pricePerUnit,
            OrderStatus status, DateTime createdAt, string? contractTerms = null,
            bool signedByBuyer = false, bool signedBySeller = false, bool downPaymentPaid = false,
            string? deliveryAddress = null, DateTime? deliveryDate = null)
        {
            var total = qty * pricePerUnit;
            var downPayment = total * _contractSettings.DownPaymentPercentage;
            var commission = total * _contractSettings.CommissionRate;

            return new Order
            {
                Listing = listing,
                BuyerId = buyer.Id,
                SellerId = listing.Factory.UserId,
                AgreedQuantity = qty,
                AgreedPricePerUnit = pricePerUnit,
                AgreedTotalPrice = total,
                CommissionRate = _contractSettings.CommissionRate,
                PlatformCommission = commission,
                SellerTotalPayout = downPayment - commission,
                DownPaymentPercentage = _contractSettings.DownPaymentPercentage,
                DownPaymentAmount = downPayment,
                DeliveryType = DAL.Models.Enums.DeliveryType.SellerDelivery,
                Status = status,
                CreatedAt = createdAt,
                ContractTerms = contractTerms,
                ContractGeneratedAt = contractTerms is null ? null : createdAt.AddHours(4),
                IsSignedByBuyer = signedByBuyer,
                BuyerSignedAt = signedByBuyer ? createdAt.AddHours(4) : null,
                IsSignedBySeller = signedBySeller,
                SellerSignedAt = signedBySeller ? createdAt.AddHours(20) : null,
                IsDownPaymentPaid = downPaymentPaid,
                DeliveryAddress = deliveryAddress,
                DeliveryDate = deliveryDate
            };
        }

        private static Transaction Tx(Wallet wallet, Order order, decimal amount, TransactionType type, DateTime at) => new()
        {
            Wallet = wallet,
            Order = order,
            Amount = amount,
            TransactionType = type,
            Status = TransactionStatus.Completed,
            CreatedAt = at
        };

        private static Message Msg(Chat chat, int senderId, string content, DateTime at,
            bool read, MessageType type = MessageType.Text) => new()
        {
            Chat = chat,
            SenderId = senderId,
            Content = content,
            MessageType = type,
            IsRead = read,
            SentAt = at
        };

        private static Notification Notif(int userId, string title, string message, string type, DateTime at, bool read) => new()
        {
            UserId = userId,
            Title = title,
            Message = message,
            Type = type,
            IsRead = read,
            CreatedAt = at
        };

        private static AISearchLog SearchLog(int? userId, string prompt, int? categoryId, int count, int[] topIds, DateTime at) => new()
        {
            UserId = userId,
            PromptText = prompt,
            ExtractedFilters = JsonSerializer.Serialize(new
            {
                SearchTerm = prompt,
                CategoryId = categoryId,
                Location = (string?)null,
                MinQuantity = (decimal?)null,
                MaxQuantity = (decimal?)null,
                MinPrice = (decimal?)null,
                MaxPrice = (decimal?)null
            }),
            ResultsCount = count,
            TopListingIds = JsonSerializer.Serialize(topIds),
            ModelVersion = "qwen.qwen3-vl-235b-a22b",
            CreatedAt = at
        };
    }
}
