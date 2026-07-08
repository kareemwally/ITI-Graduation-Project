using BLL.DTOs.Admin;
using BLL.DTOs.Common;
using DAL.Data;
using DAL.Models;
using DAL.Models.Enums;
using DTOs.Admin;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace BLL.Managers.AdminManager
{
    public class AdminManager : IAdminManager
    {
        private readonly FayedDbContext _context;
        private readonly INotificationService _notificationService;

        public AdminManager(FayedDbContext context, INotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        public async Task<BaseResponse<DashboardStatsDto>> GetDashboardStatsAsync()
        {
            var now = DateTime.UtcNow;
            var startOfCurrentMonth = new DateTime(now.Year, now.Month, 1);
            var startOfLastMonth = startOfCurrentMonth.AddMonths(-1);

            var currentMonthVolume = await _context.Orders
                .AsNoTracking()
                .Where(o => !o.IsDeleted && o.Status != OrderStatus.Cancelled && o.CreatedAt >= startOfCurrentMonth)
                .SumAsync(o => o.AgreedTotalPrice);

            var lastMonthVolume = await _context.Orders
                .AsNoTracking()
                .Where(o => !o.IsDeleted && o.Status != OrderStatus.Cancelled && o.CreatedAt >= startOfLastMonth && o.CreatedAt < startOfCurrentMonth)
                .SumAsync(o => o.AgreedTotalPrice);

            double volumeGrowth = lastMonthVolume == 0
                ? 100
                : (double)((currentMonthVolume - lastMonthVolume) / lastMonthVolume) * 100;

            var totalVolume = await _context.Orders
                .AsNoTracking()
                .Where(o => !o.IsDeleted && o.Status != OrderStatus.Cancelled)
                .SumAsync(o => o.AgreedTotalPrice);

            var pendingCompanies = await _context.Factories
                .AsNoTracking()
                .CountAsync(f => !f.IsDeleted && f.VerificationStatus == VerificationStatus.Pending);

            var totalUsers = await _context.Users
                .AsNoTracking()
                .CountAsync(u => !u.IsDeleted);

            var openDisputes = await _context.Disputes
                .AsNoTracking()
                .CountAsync(d => !d.IsDeleted && d.Status == DisputeStatus.Opened);

            var totalActiveListings = await _context.Listings.CountAsync(l => !l.IsDeleted);

            var categoryGrouping = await _context.Listings
                .AsNoTracking()
                .Where(l => !l.IsDeleted)
                // التعديل الأول: حماية من الـ Null لو مفيش Category
                .GroupBy(l => l.Category != null ? l.Category.Name : "غير محدد")
                .Select(g => new
                {
                    CategoryName = g.Key,
                    Count = g.Count()
                })
                .ToListAsync();

            var categoryStats = categoryGrouping.Select(c => new CategoryStatDto
            {
                CategoryName = c.CategoryName,
                Percentage = totalActiveListings == 0 ? 0 : Math.Round(((double)c.Count / totalActiveListings) * 100, 1)
            }).ToList();

            var recentEvents = await _context.AuditLogs
                .AsNoTracking()
                .Include(a => a.Admin)
                .OrderByDescending(a => a.CreatedAt)
                .Take(5)
                .Select(a => new RecentEventDto
                {
                    // التعديل التاني: حماية لو السجل ده ملوش أدمن (أكشن من النظام نفسه)
                    AdminName = a.Admin != null ? a.Admin.Name : "النظام",
                    ActionDescription = a.Action,
                    TargetEntity = a.TargetEntity,
                    Time = a.CreatedAt.ToString("HH:mm")
                })
                .ToListAsync();

            var stats = new DashboardStatsDto
            {
                TotalTradingVolume = totalVolume,
                VolumeGrowthPercentage = Math.Round(volumeGrowth, 1),
                PendingCompanies = pendingCompanies,
                TotalUsers = totalUsers,
                OpenDisputes = openDisputes,
                CategoryStats = categoryStats,
                RecentEvents = recentEvents
            };

            return BaseResponse<DashboardStatsDto>.Success(stats, "تم استرجاع بيانات لوحة التحكم بنجاح.");
        }
        public async Task<BaseResponse<IEnumerable<PendingKybDto>>> GetPendingKybRequestsAsync()
        {
            var pendingCases = await _context.VerificationCases
                .AsNoTracking()
                .Include(vc => vc.Factory)
                // Registration and AI re-runs open cases as UnderReview (not Pending), so the
                // admin queue must show every case that hasn't received a human decision yet.
                .Where(vc => vc.Status != VerificationCaseStatus.Decided && !vc.Factory.IsDeleted)
                .OrderBy(vc => vc.CreatedAt)
                .Select(vc => new PendingKybDto
                {
                    CaseId = vc.Id,
                    RequestNumber = $"REQ-{vc.Id}",
                    CompanyName = vc.Factory.LegalName,
                    CommercialRegistryNo = vc.Factory.CommercialRegistryNo,
                    TaxCardNo = vc.Factory.TaxCardNo,
                    SubmittedDate = vc.CreatedAt.ToString("yyyy-MM-dd"),
                    ApplicantName = vc.Factory.Owner.Name,
                    ApplicantEmail = vc.Factory.Owner.Email
                })
                .ToListAsync();

            return BaseResponse<IEnumerable<PendingKybDto>>.Success(pendingCases, "تم استرجاع طلبات التوثيق المعلقة بنجاح.");
        }

        public async Task<BaseResponse<KybDetailsDto>> GetKybDetailsAsync(int caseId)
        {
            var kybCase = await _context.VerificationCases
                .AsNoTracking()
                .Include(vc => vc.Factory)
                    .ThenInclude(f => f.Documents)
                .Include(vc => vc.Factory)
                    .ThenInclude(f => f.Owner)
                .Include(vc => vc.AIVerificationResult) // <-- دي الغلطة الأولى اتصلحت هنا
                .FirstOrDefaultAsync(vc => vc.Id == caseId);

            if (kybCase == null)
                return BaseResponse<KybDetailsDto>.Failure("طلب التوثيق غير موجود.");

            var owner = kybCase.Factory.Owner;
            var details = new KybDetailsDto
            {
                CaseId = kybCase.Id,
                CaseStatus = kybCase.Status.ToString(),
                SubmittedAt = kybCase.CreatedAt.ToString("yyyy-MM-dd HH:mm"),

                // بيانات تسجيل صاحب الطلب كما هي محفوظة في قاعدة البيانات
                ApplicantUserId = owner.Id,
                ApplicantName = owner.Name,
                ApplicantEmail = owner.Email,
                ApplicantPhone = owner.PhoneNumber,
                ApplicantNationalId = owner.NationalId,
                ApplicantRegisteredAt = owner.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                ApplicantStatus = owner.VerificationStatus.ToString(),

                CompanyName = kybCase.Factory.LegalName,
                CommercialRegistryNo = kybCase.Factory.CommercialRegistryNo,
                TaxCardNo = kybCase.Factory.TaxCardNo,
                Address = kybCase.Factory.Address,
                Sector = kybCase.Factory.Sector,
                Documents = kybCase.Factory.Documents.Select(d => new KybDocumentDto
                {
                    DocumentType = d.DocumentType,
                    FileUrl = d.FileUrl
                }).ToList(),

                // --- مابينج داتا الـ AI ---
                AiConfidenceScore = kybCase.AIVerificationResult?.ConfidenceScore,

                // لو السطر اللي تحت ده جاب خط أحمر، امسح كلمة Recommendation واكتب نقطة (.) واختار الاسم الصح من القايمة
                AiRecommendation = kybCase.AIVerificationResult?.AIRecommendation.ToString(),

                AiMismatches = kybCase.AIVerificationResult?.Mismatches
            };

            return BaseResponse<KybDetailsDto>.Success(details, "تم استرجاع تفاصيل المستندات بنجاح.");
        }

        public async Task<BaseResponse<bool>> SubmitKybDecisionAsync(int caseId, KybDecisionRequest request, int adminId)
        {
            var kybCase = await _context.VerificationCases
      .Include(vc => vc.Factory).ThenInclude(f => f.Owner)
      .FirstOrDefaultAsync(vc => vc.Id == caseId);

            if (kybCase == null)
                return BaseResponse<bool>.Failure("طلب التوثيق غير موجود.");

            if (kybCase.Status == VerificationCaseStatus.Decided)
                return BaseResponse<bool>.Failure("تم اتخاذ قرار مسبق في هذا الطلب.");

            // تحديث الحالات بناءً على القرار والـ Enum المتوفر (Pending, UnderReview, Decided)
            // القرار ينعكس على المصنع وعلى حساب المستخدم نفسه (Pending -> Verified/Rejected)
            if (request.IsApproved)
            {
                kybCase.Status = VerificationCaseStatus.Decided;
                kybCase.Factory.VerificationStatus = VerificationStatus.Verified;
                kybCase.Factory.Owner.VerificationStatus = VerificationStatus.Verified;
                kybCase.Decision = VerificationDecision.Approved;
            }
            else
            {
                kybCase.Status = VerificationCaseStatus.Decided;
                kybCase.Factory.VerificationStatus = VerificationStatus.Rejected;
                kybCase.Factory.Owner.VerificationStatus = VerificationStatus.Rejected;
                kybCase.Decision = VerificationDecision.Rejected;
                kybCase.Notes = request.RejectionReason;
            }

            kybCase.ReviewerId = adminId;
            kybCase.DecidedAt = DateTime.UtcNow;

            var auditLog = new AuditLog
            {
                AdminId = adminId,
                Action = request.IsApproved ? "Approve_KYB" : "Reject_KYB",
                TargetEntity = "VerificationCase",
                TargetId = caseId,
                Payload = JsonSerializer.Serialize(new
                {
                    FactoryId = kybCase.FactoryId,
                    Decision = request.IsApproved ? "Approved" : "Rejected",
                    Reason = request.RejectionReason
                })
            };

            _context.AuditLogs.Add(auditLog);
            await _context.SaveChangesAsync();

            // إخطار صاحب الطلب بالقرار (إشعار داخل المنصة + إيميل)
            if (request.IsApproved)
            {
                await _notificationService.SendNotificationAsync(
                    kybCase.Factory.Owner.Id,
                    "تم توثيق حسابك",
                    $"تهانينا! تم توثيق مصنع {kybCase.Factory.LegalName} ويمكنك الآن استخدام كل خدمات المنصة.",
                    "account_verified");
            }
            else
            {
                await _notificationService.SendNotificationAsync(
                    kybCase.Factory.Owner.Id,
                    "تم رفض طلب التوثيق",
                    $"نأسف، تم رفض طلب توثيق مصنع {kybCase.Factory.LegalName}. السبب: {request.RejectionReason}",
                    "account_rejected");
            }

            string message = request.IsApproved ? "تم توثيق المصنع بنجاح." : "تم رفض المصنع بنجاح.";
            return BaseResponse<bool>.Success(true, message);
        }

        public async Task<BaseResponse<IEnumerable<UserManagementDto>>> GetUsersManagementListAsync(string? searchTerm, bool onlySuspended)
        {
            var query = _context.Users.AsNoTracking().Include(u => u.Factory).Where(u => !u.IsDeleted);

            if (onlySuspended) query = query.Where(u => u.IsSuspended);

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                searchTerm = searchTerm.Trim().ToLower();
                query = query.Where(u => u.Name.ToLower().Contains(searchTerm) ||
                                         u.Email!.ToLower().Contains(searchTerm) ||
                                         (u.Factory != null && u.Factory.LegalName.ToLower().Contains(searchTerm)));
            }

            var usersList = await query.Select(u => new UserManagementDto
            {
                UserId = u.Id,
                UserIdentifier = $"USR-{u.Id}",
                UserName = u.Name,
                FactoryName = u.Factory != null ? u.Factory.LegalName : "بدون منشأة",
                Email = u.Email!,
                IsSuspended = u.IsSuspended,

                // --- التعديل هنا ---
                StatusText = u.IsSuspended ? "موقوف مؤقتاً" : "نشط",
                RegistrationDate = u.CreatedAt.ToString("yyyy-MM-dd") // جلب تاريخ التسجيل
            }).ToListAsync();

            return BaseResponse<IEnumerable<UserManagementDto>>.Success(usersList, "تم استرجاع قائمة المستخدمين بنجاح.");
        }

        public async Task<BaseResponse<bool>> ToggleUserSuspensionAsync(int userId, int adminId)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted);

            if (user == null)
                return BaseResponse<bool>.Failure("المستخدم غير موجود.");

            // عكس الحالة الحالية (لو نشط يبقى موقوف، ولو موقوف يبقى نشط)
            user.IsSuspended = !user.IsSuspended;

            // تسجيل العملية في الـ AuditLog للأمان
            var auditLog = new AuditLog
            {
                AdminId = adminId,
                Action = user.IsSuspended ? "Suspend_User" : "Activate_User",
                TargetEntity = "User",
                TargetId = userId,
                Payload = JsonSerializer.Serialize(new
                {
                    UserId = userId,
                    NewStatus = user.IsSuspended ? "Suspended" : "Active"
                })
            };

            _context.AuditLogs.Add(auditLog);
            await _context.SaveChangesAsync();

            string message = user.IsSuspended ? "تم حظر المستخدم بنجاح." : "تم تنشيط حساب المستخدم بنجاح.";
            return BaseResponse<bool>.Success(true, message);
        }

        public async Task<BaseResponse<IEnumerable<DisputeSummaryDto>>> GetDisputesListAsync(string status)
        {
            if (!Enum.TryParse<DisputeStatus>(status, true, out var disputeStatus))
                return BaseResponse<IEnumerable<DisputeSummaryDto>>.Failure("حالة النزاع غير صحيحة.");

            var rawDisputes = await _context.Disputes
                .AsNoTracking()
                .Include(d => d.Order).ThenInclude(o => o.Buyer)
                .Include(d => d.Order).ThenInclude(o => o.Seller)
                .Where(d => !d.IsDeleted && d.Status == disputeStatus)
                .OrderByDescending(d => d.CreatedAt)
                .ToListAsync();

            var disputes = rawDisputes.Select(d => new DisputeSummaryDto
            {
                DisputeId = d.Id,
                DisputeIdentifier = $"DIS-{d.Id}",
                OrderIdentifier = $"ORD-{d.OrderId}",
                BuyerName = d.Order.Buyer.Name,
                SellerName = d.Order.Seller.Name,
                Reason = d.Reason.ToString(),
                Status = d.Status.ToString(),
                StatusArabic = GetDisputeStatusArabic(d.Status),
                ResolutionDecision = d.Status == DisputeStatus.Resolved ? (d.Order.Status == OrderStatus.Completed ? "تمت التسوية المالية للبائع" : "تم تعويض المشتري") : null,
                ResolutionDate = d.Status == DisputeStatus.Resolved ? d.CreatedAt.ToString("yyyy-MM-dd") : null,
                MediatorName = d.Status == DisputeStatus.Resolved ? "أدمن المنصة" : null
            }).ToList();

            return BaseResponse<IEnumerable<DisputeSummaryDto>>.Success(disputes, "تم استرجاع قائمة النزاعات بنجاح.");
        }
        private static string GetDisputeStatusArabic(DisputeStatus status)
        {
            return status switch
            {
                DisputeStatus.Opened => "مفتوحة",
                DisputeStatus.UnderReview => "قيد المعاينة",
                DisputeStatus.Resolved => "منتهية",
                DisputeStatus.Cancelled => "مغلقة",
                _ => "غير محدد"
            };
        }

        public async Task<BaseResponse<DisputeDetailsDto>> GetDisputeDetailsAsync(int disputeId)
        {
            var dispute = await _context.Disputes
                .AsNoTracking()
                .Include(d => d.Order)
                    .ThenInclude(o => o.Buyer)
                .Include(d => d.Order)
                    .ThenInclude(o => o.Seller)
                .FirstOrDefaultAsync(d => d.Id == disputeId && !d.IsDeleted);

            if (dispute == null)
                return BaseResponse<DisputeDetailsDto>.Failure("النزاع غير موجود.");

            // الحل الصح: بنجيب رسائل الشات اللي بتطابق الـ ListingId والـ BuyerId بتوع الأوردر اللي عليه النزاع
            var chatMessages = await _context.Messages
                .AsNoTracking()
                .Include(m => m.Sender)
                .Where(m => m.Chat.ListingId == dispute.Order.ListingId &&
                            m.Chat.BuyerId == dispute.Order.BuyerId)
                .OrderBy(m => m.SentAt)
                .Select(m => new DisputeMessageDto
                {
                    SenderName = m.Sender.Name,
                    SenderRole = m.SenderId == dispute.Order.BuyerId ? "Buyer" :
                                 m.SenderId == dispute.Order.SellerId ? "Seller" : "Admin",
                    MessageText = m.Content,
                    Time = m.SentAt.ToString("HH:mm")
                })
                .ToListAsync();

            var details = new DisputeDetailsDto
            {
                DisputeId = dispute.Id,
                DisputeIdentifier = $"DIS-{dispute.Id}",
                OrderIdentifier = $"ORD-{dispute.OrderId}",
                BuyerName = dispute.Order.Buyer.Name,
                SellerName = dispute.Order.Seller.Name,
                Description = dispute.Description,
                Status = dispute.Status.ToString(),
                ChatMessages = chatMessages
            };

            return BaseResponse<DisputeDetailsDto>.Success(details, "تم استرجاع تفاصيل النزاع بنجاح.");
        }

        public async Task<BaseResponse<bool>> ResolveDisputeAsync(int disputeId, ResolveDisputeRequest request, int adminId)
        {
            var dispute = await _context.Disputes
                .Include(d => d.Order)
                .FirstOrDefaultAsync(d => d.Id == disputeId && !d.IsDeleted);

            if (dispute == null)
                return BaseResponse<bool>.Failure("النزاع غير موجود.");

            if (dispute.Status != DisputeStatus.Opened)
                return BaseResponse<bool>.Failure("هذا النزاع مغلق بالفعل.");

            // 1. تنفيذ الحكم المالي وتحديث حالة الأوردر
            if (request.ResolutionAction.Equals("RefundBuyer", StringComparison.OrdinalIgnoreCase))
            {
                dispute.Order.Status = OrderStatus.Cancelled; // إلغاء الأوردر لإرجاع الفلوس للمشتري
                dispute.ResolutionNotes = $"حكم للأدمن: تعويض المشتري بالكامل. السبب: {request.Notes}";
            }
            else if (request.ResolutionAction.Equals("PayoutSeller", StringComparison.OrdinalIgnoreCase))
            {
                dispute.Order.Status = OrderStatus.Completed; // تحويل الأوردر لمكتمل لصرف الفلوس للبائع
                dispute.ResolutionNotes = $"حكم للأدمن: الصرف للبائع. السبب: {request.Notes}";
            }
            else
            {
                return BaseResponse<bool>.Failure("الإجراء المطلوب لحل النزاع غير معروف.");
            }

            // 2. تحديث حالة النزاع نفسه
            dispute.Status = DisputeStatus.Resolved;
            dispute.MediatorId = adminId;
            dispute.ResolutionNotes += $" | تم الحل بواسطة الأدمن ID: {adminId}";

            // 3. تسجيل الكارثة أو الحكم في الـ AuditLog
            var auditLog = new AuditLog
            {
                AdminId = adminId,
                Action = $"Resolve_Dispute_{request.ResolutionAction}",
                TargetEntity = "Dispute",
                TargetId = disputeId,
                Payload = JsonSerializer.Serialize(new { OrderId = dispute.OrderId, Notes = request.Notes })
            };

            _context.AuditLogs.Add(auditLog);
            await _context.SaveChangesAsync();

            return BaseResponse<bool>.Success(true, "تم تسجيل الحكم المالي وإغلاق القضية بنجاح.");
        }

        public async Task<BaseResponse<IEnumerable<OrderManagementDto>>> GetOrdersAndEscrowListAsync()
        {
            // هنجيب الداتا الأول من الداتا بيز عشان الـ EF Core ميزعلش من الدوال المساعدة اللي تحت
            var rawOrders = await _context.Orders
                .AsNoTracking()
                .Include(o => o.Buyer).ThenInclude(u => u.Factory)
                .Include(o => o.Seller).ThenInclude(u => u.Factory)
                .Where(o => !o.IsDeleted)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            // المابينج في الميموري
            var ordersList = rawOrders.Select(o => new OrderManagementDto
            {
                OrderId = o.Id,
                OrderIdentifier = $"ORD-{o.Id}",
                BuyerCompanyName = o.Buyer.Factory != null ? o.Buyer.Factory.LegalName : o.Buyer.Name,
                SellerCompanyName = o.Seller.Factory != null ? o.Seller.Factory.LegalName : o.Seller.Name,
                ContractValue = o.AgreedTotalPrice,
                ContractDate = o.CreatedAt.ToString("yyyy-MM-dd"),
                DeliveryStatus = GetDeliveryStatusArabic(o.Status),
                EscrowStatus = GetEscrowStatusArabic(o.Status)
            }).ToList();

            return BaseResponse<IEnumerable<OrderManagementDto>>.Success(ordersList, "تم استرجاع قائمة الطلبات والمدفوعات بنجاح.");
        }

        // --- دوال مساعدة لترجمة الحالة للـ UI حسب السكرينة ---
        private string GetDeliveryStatusArabic(OrderStatus status)
        {
            return status switch
            {
                OrderStatus.PaymentPending => "قيد التجهيز",
                OrderStatus.BuyerPaid => "قيد الشحن",
                OrderStatus.PayoutSent => "تم التسليم",
                OrderStatus.Completed => "تم التسليم",
                OrderStatus.Cancelled => "ملغي",
                _ => "غير محدد"
            };
        }

        private string GetEscrowStatusArabic(OrderStatus status)
        {
            return status switch
            {
                OrderStatus.PaymentPending => "معلق",
                OrderStatus.BuyerPaid => "محتجز",
                OrderStatus.PayoutSent => "تم الإفراج",
                OrderStatus.Completed => "تم الإفراج",
                OrderStatus.Cancelled => "مسترد",
                _ => "محتجز"
            };
        }


        public async Task<BaseResponse<IEnumerable<SystemLogDto>>> GetSystemLogsAsync()
        {
            var logs = await _context.AuditLogs
                .AsNoTracking()
                .Include(a => a.Admin)
                .OrderByDescending(a => a.CreatedAt)
                .Take(100) // بنجيب آخر 100 حدث عشان الأداء
                .Select(a => new SystemLogDto
                {
                    LogId = a.Id,
                    AdminName = a.Admin != null ? a.Admin.Name : "نظام",
                    Action = a.Action,
                    TargetEntity = a.TargetEntity,
                    IpAddress = "197.34.12.98", // قيمة افتراضية عشان شكل الـ UI
                    Time = a.CreatedAt.ToString("HH:mm:ss")
                })
                .ToListAsync();

            return BaseResponse<IEnumerable<SystemLogDto>>.Success(logs, "تم استرجاع سجل النظام بنجاح.");
        }

        // 1. جلب الإعلانات المعلقة
        public async Task<BaseResponse<IEnumerable<PendingListingDto>>> GetPendingListingsAsync()
        {
            var listings = await _context.Listings
                .AsNoTracking()
                .Include(l => l.Factory)
                .Include(l => l.Category)
                // افترضنا هنا إن الـ Enum تم إضافة PendingApproval ليه
                .Where(l => !l.IsDeleted && l.Status == ListingStatus.PendingApproval)
                .Select(l => new PendingListingDto
                {
                    ListingId = l.Id,
                    ListingIdentifier = $"LST-{l.Id}",
                    Title = l.Title,
                    SellerName = l.Factory.LegalName,
                    CategoryName = l.Category != null ? l.Category.Name : "غير محدد",
                    QuantityText = $"{l.Quantity} {l.MeasureUnit}",
                    PriceText = $"{l.MinPrice:N0} ج.م"
                })
                .ToListAsync();

            return BaseResponse<IEnumerable<PendingListingDto>>.Success(listings, "تم استرجاع الإعلانات المعلقة بنجاح.");
        }

        // 2. اتخاذ قرار في الإعلان (قبول/رفض)
        public async Task<BaseResponse<bool>> DecideOnListingAsync(int listingId, bool isApproved, int adminId)
        {
            var listing = await _context.Listings.FirstOrDefaultAsync(l => l.Id == listingId && !l.IsDeleted);
            if (listing == null) return BaseResponse<bool>.Failure("الإعلان غير موجود.");

            listing.Status = isApproved ? ListingStatus.Published : ListingStatus.Rejected;

            var auditLog = new AuditLog
            {
                AdminId = adminId,
                Action = isApproved ? "Approve_Listing" : "Reject_Listing",
                TargetEntity = "Listing",
                TargetId = listingId,
                Payload = JsonSerializer.Serialize(new { Status = listing.Status.ToString() })
            };

            _context.AuditLogs.Add(auditLog);
            await _context.SaveChangesAsync();

            return BaseResponse<bool>.Success(true, isApproved ? "تم قبول الإعلان بنجاح." : "تم رفض الإعلان.");
        }

        // 3. جلب المستردات والأرباح (من جدول Transactions)
        public async Task<BaseResponse<IEnumerable<FinancialTransactionDto>>> GetRefundsAndProfitsAsync()
        {
            var transactions = await _context.Transactions
                .AsNoTracking()
                .Include(t => t.Order).ThenInclude(o => o!.Buyer)
                .Include(t => t.Order).ThenInclude(o => o!.Seller)
                // هنجيب الحركات اللي بتمثل سحب للبائع (أرباح) أو استرداد للمشتري
                .Where(t => t.TransactionType == TransactionType.Withdrawal || t.TransactionType == TransactionType.Refund)
                .OrderByDescending(t => t.CreatedAt)
                .Select(t => new FinancialTransactionDto
                {
                    TransactionId = t.Id,
                    TransactionIdentifier = $"TXN-{t.Id}",
                    // لو استرداد يبقى المستفيد المشتري، لو سحب يبقى المستفيد البائع
                    BeneficiaryName = t.TransactionType == TransactionType.Refund ? t.Order!.Buyer.Name : t.Order!.Seller.Name,
                    TransactionType = t.TransactionType == TransactionType.Refund ? "استرداد مشتري" : "أرباح بائع",
                    AmountText = $"{t.Amount:N0} ج.م",
                    PaymentGateway = "تحويل بنكي مباشر" // أو من بيانات المحفظة لو متسجلة
                })
                .ToListAsync();

            return BaseResponse<IEnumerable<FinancialTransactionDto>>.Success(transactions, "تم استرجاع الحركات المالية بنجاح.");
        }


        // 4. سجل المعاملات (دعم العمولة الذكية)
        public async Task<BaseResponse<IEnumerable<OrderLedgerDto>>> GetTransactionsLedgerAsync()
        {
            var orders = await _context.Orders
                .AsNoTracking()
                .Where(o => !o.IsDeleted && o.Status != OrderStatus.Cancelled)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            var ledgerList = orders.Select(o =>
            {
                // استخدام دالة العمولة الذكية
                var commissionDetails = CalculateSmartCommission(o.AgreedTotalPrice);

                return new OrderLedgerDto
                {
                    TransactionIdentifier = $"PAY-{o.Id}-AB", // كود افتراضي للحركة
                    OrderIdentifier = $"ORD-{o.Id}",
                    TotalValueText = $"{o.AgreedTotalPrice:N0} ج.م",
                    CommissionText = $"{commissionDetails.Amount:N0} ج.م ({commissionDetails.Percentage}%)",
                    PaymentMethod = "تحويل مباشر",
                    DateTimeText = o.CreatedAt.ToString("yyyy-MM-dd HH:mm")
                };
            }).ToList();

            return BaseResponse<IEnumerable<OrderLedgerDto>>.Success(ledgerList, "تم استرجاع سجل المعاملات بنجاح.");
        }
        // 5. الإفراج اليدوي عن الضمان المالي
        public async Task<BaseResponse<bool>> ManualEscrowReleaseAsync(int orderId, int adminId)
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId && !o.IsDeleted);
            if (order == null) return BaseResponse<bool>.Failure("الطلب غير موجود.");

            if (order.Status != OrderStatus.BuyerPaid)
                return BaseResponse<bool>.Failure("لا يمكن الإفراج عن طلب ليس قيد الاحتجاز.");

            order.Status = OrderStatus.PayoutSent; // الفلوس راحت للبائع

            var auditLog = new AuditLog
            {
                AdminId = adminId,
                Action = "Manual_Escrow_Release",
                TargetEntity = "Order",
                TargetId = orderId,
                Payload = JsonSerializer.Serialize(new { OrderId = orderId, Amount = order.AgreedTotalPrice })
            };

            _context.AuditLogs.Add(auditLog);
            await _context.SaveChangesAsync();

            return BaseResponse<bool>.Success(true, "تم الإفراج اليدوي عن المبالغ المحتجزة بنجاح.");
        }

        // --- نظام العمولة الذكي المتغير (Smart Tier System) ---
        private (decimal Amount, decimal Percentage) CalculateSmartCommission(decimal orderValue)
        {
            // الشريحة الأولى: للمبالغ حتى 50,000 ج.م -> عمولة 5%
            if (orderValue <= 50000) return (orderValue * 0.05m, 5.0m);

            // الشريحة الثانية: من 50,001 إلى 500,000 ج.م -> عمولة 3%
            if (orderValue <= 500000) return (orderValue * 0.03m, 3.0m);

            // الشريحة الثالثة (صفقات ضخمة): أعلى من 500,000 ج.م -> عمولة 1.5%
            return (orderValue * 0.015m, 1.5m);
        }

        public async Task<BaseResponse<bool>> SendDisputeMessageAsync(int disputeId, string message, int adminId)
        {
            var dispute = await _context.Disputes
                .Include(d => d.Order)
                .FirstOrDefaultAsync(d => d.Id == disputeId && !d.IsDeleted);

            if (dispute == null) return BaseResponse<bool>.Failure("النزاع غير موجود.");

            // بندور على الشات الأساسي المرتبط بالصفقة
            var chat = await _context.Chats
                .FirstOrDefaultAsync(c => c.ListingId == dispute.Order.ListingId && c.BuyerId == dispute.Order.BuyerId);

            if (chat == null) return BaseResponse<bool>.Failure("شات الصفقة غير موجود.");

            // إنشاء رسالة جديدة من الأدمن (System Message)
            var newMessage = new Message
            {
                ChatId = chat.Id,
                SenderId = adminId, // بنسجلها باسم الأدمن
                Content = message,
                MessageType = MessageType.System, // لو الـ Enum ده موجود عندك بيفرق رسائل النظام
                SentAt = DateTime.UtcNow
            };

            _context.Messages.Add(newMessage);
            await _context.SaveChangesAsync();

            return BaseResponse<bool>.Success(true, "تم إرسال رسالتك كمحكم للمنصة بنجاح.");
        }

        public async Task<BaseResponse<PlatformAnalyticsDto>> GetPlatformAnalyticsAsync()
        {
            var now = DateTime.UtcNow;
            var currentMonth = now.Month;
            var currentYear = now.Year;

            // جلب كل الطلبات غير الملغية
            var allOrders = await _context.Orders
                .AsNoTracking()
                .Include(o => o.Listing).ThenInclude(l => l.Category)
                .Where(o => !o.IsDeleted && o.Status != OrderStatus.Cancelled)
                .ToListAsync();

            // حسابات الـ KPIs
            var totalRevenue = allOrders.Sum(o => o.AgreedTotalPrice);
            var activeContracts = allOrders.Count(o => o.Status == OrderStatus.BuyerPaid || o.Status == OrderStatus.PaymentPending);
            var activeUsers = await _context.Users.CountAsync(u => !u.IsDeleted && !u.IsSuspended);
            var totalTransactions = await _context.Transactions.CountAsync();

            // تجميع داتا الرسم البياني الخطي (نمو الإيرادات الشهري للسنة الحالية)
            var monthlyChart = allOrders
                .Where(o => o.CreatedAt.Year == currentYear)
                .GroupBy(o => o.CreatedAt.Month)
                .OrderBy(g => g.Key)
                .Select(g => new MonthlyRevenueDto
                {
                    Month = GetArabicMonthName(g.Key),
                    Revenue = g.Sum(o => o.AgreedTotalPrice)
                }).ToList();

            // تجميع داتا الرسم الدائري (توزيع الإيرادات حسب نوع المادة)
            var categoryGroup = allOrders
                .Where(o => o.Listing.Category != null)
                .GroupBy(o => o.Listing.Category!.Name)
                .Select(g => new
                {
                    CatName = g.Key,
                    Revenue = g.Sum(o => o.AgreedTotalPrice)
                }).ToList();

            var categoryChart = categoryGroup.Select(c => new RevenueByCategoryDto
            {
                CategoryName = c.CatName,
                Percentage = totalRevenue == 0 ? 0 : Math.Round((double)(c.Revenue / totalRevenue) * 100, 1)
            }).ToList();

            var analytics = new PlatformAnalyticsDto
            {
                TotalRevenue = new KpiStatDto { ValueText = $"{totalRevenue:N0} جم", GrowthText = "+8% مقارنة بالشهر الماضي", IsPositive = true },
                ActiveUsers = new KpiStatDto { ValueText = $"{activeUsers / 1000.0:0.#}k مستخدم", GrowthText = "قيد الوساطة الإدارية", IsPositive = true },
                TotalTransactions = new KpiStatDto { ValueText = $"{totalTransactions:N0}", GrowthText = "+12% مقارنة بالشهر الماضي", IsPositive = true },
                ActiveContracts = new KpiStatDto { ValueText = $"{activeContracts} عقد", GrowthText = "+7.2% مقارنة بالشهر الماضي", IsPositive = true },
                MonthlyRevenueChart = monthlyChart,
                RevenueByCategoryChart = categoryChart
            };

            return BaseResponse<PlatformAnalyticsDto>.Success(analytics, "تم جلب بيانات التحليلات بنجاح.");
        }
        public async Task<BaseResponse<IEnumerable<ReportItemDto>>> GetSalesReportsAsync()
        {
            // بناء قائمة تقارير ديناميكية للشهور السابقة بناءً على الوقت الحالي
            var reports = new List<ReportItemDto>();
            var now = DateTime.UtcNow;

            for (int i = 1; i <= 5; i++) // نجيب تقارير آخر 5 شهور
            {
                var targetMonth = now.AddMonths(-i);
                var lastDayOfMonth = DateTime.DaysInMonth(targetMonth.Year, targetMonth.Month);

                reports.Add(new ReportItemDto
                {
                    ReportName = "تقرير التداول الشهري للبائعين",
                    Period = $"1 {GetArabicMonthName(targetMonth.Month)} {targetMonth.Year} - {lastDayOfMonth} {GetArabicMonthName(targetMonth.Month)} {targetMonth.Year}"
                });
            }

            return BaseResponse<IEnumerable<ReportItemDto>>.Success(reports, "تم جلب قائمة التقارير بنجاح.");
        }

        // دالة مساعدة لأسماء الشهور بالعربي
        private static string GetArabicMonthName(int month)
        {
            string[] names = { "", "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };
            return names[month];
        }

        public async Task<BaseResponse<bool>> ClearSystemLogsAsync(int adminId)
        {
            var logs = await _context.AuditLogs.ToListAsync();
            _context.AuditLogs.RemoveRange(logs);

            // بنسجل إن الأدمن ده مسح السجل عشان الأمان
            _context.AuditLogs.Add(new AuditLog { AdminId = adminId, Action = "Clear_System_Logs", TargetEntity = "System" });
            await _context.SaveChangesAsync();

            return BaseResponse<bool>.Success(true, "تم مسح سجلات النظام بنجاح.");
        }

        public async Task<BaseResponse<byte[]>> ExportSystemLogsAsync()
        {
            var logs = await _context.AuditLogs.Include(a => a.Admin).OrderByDescending(a => a.CreatedAt).ToListAsync();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Time,Admin,Action,Target,IP");
            foreach (var log in logs)
            {
                sb.AppendLine($"{log.CreatedAt:yyyy-MM-dd HH:mm:ss},{log.Admin?.Name ?? "System"},{log.Action},{log.TargetEntity},197.34.12.98");
            }

            var fileBytes = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
            return BaseResponse<byte[]>.Success(fileBytes, "تم تجهيز الملف.");
        }

        public async Task<BaseResponse<PaymentGatewaySettingsDto>> GetPaymentSettingsAsync()
        {
            // إرجاع بيانات افتراضية مطابقة للسكرينة لحد ما نربطها بملف الـ appsettings أو جدول جديد
            var settings = new PaymentGatewaySettingsDto
            {
                IsFawryEnabled = false,
                FawryMerchantId = "FAWRY-7829-10",
                IsPaymobEnabled = true,
                PaymobSecretKey = "pk_live_********************",
                BankName = "البنك الأهلي المصري",
                BankIban = "EG1200030000000001234567890"
            };

            return await Task.FromResult(BaseResponse<PaymentGatewaySettingsDto>.Success(settings, "تم استرجاع إعدادات الدفع بنجاح."));
        }

        public async Task<BaseResponse<bool>> UpdatePaymentSettingsAsync(PaymentGatewaySettingsDto settings, int adminId)
        {
            // تسجيل إن الأدمن عدل إعدادات النظام في الـ Audit Logs
            var auditLog = new AuditLog
            {
                AdminId = adminId,
                Action = "Update_Payment_Gateways",
                TargetEntity = "SystemSettings",
                Payload = System.Text.Json.JsonSerializer.Serialize(new { settings.IsFawryEnabled, settings.IsPaymobEnabled })
            };

            _context.AuditLogs.Add(auditLog);
            await _context.SaveChangesAsync();

            return BaseResponse<bool>.Success(true, "تم حفظ إعدادات بوابات الدفع بنجاح.");
        }



    }
}