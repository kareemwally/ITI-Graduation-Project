using BLL.AI;
using BLL.DTOs.Authentication;
using BLL.DTOs.Common;
using BLL.DTOs.Verification;
using Microsoft.AspNetCore.Http;
using BLL.Managers.Authentication;
using BLL.Managers.CloudinaryManager;
using BLL.Managers.EmailService;
using BLL.Managers.Verification;
using BLL.Settings;
using DAL.Models;
using DAL.Models.Enums;
using DAL.Models.ExceptionModels;
using DAL.UnitOfWork;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace BLL.Managers.Authentication
{
    public class AuthService : IAuthService
    {
        private readonly UserManager<User> _userManager;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICloudinaryService _cloudinaryService;
        private readonly IEmailService _emailService;
        private readonly IVerificationManager _verificationManager;
        private readonly JwtSettings _jwtSettings;
        private readonly GeneralSettings _generalSettings;

        public AuthService(
            UserManager<User> userManager,
            IUnitOfWork unitOfWork,
            ICloudinaryService cloudinaryService,
            IEmailService emailService,
            IVerificationManager verificationManager,
            IOptions<JwtSettings> jwtSettings,
            IOptions<GeneralSettings> generalSettings)
        {
            _userManager = userManager;
            _unitOfWork = unitOfWork;
            _cloudinaryService = cloudinaryService;
            _emailService = emailService;
            _verificationManager = verificationManager;
            _jwtSettings = jwtSettings.Value;
            _generalSettings = generalSettings.Value;
        }

        public async Task<BaseResponse> RegisterFactoryAsync(FayedRegisterFactoryRequest request)
        {
            var userExists = await _userManager.FindByEmailAsync(request.Email);
            if (userExists != null)
                throw new EmailAlreadyExistsException();

            // Validate the KYB files (<=5MB, .PNG/.JPG/.PDF) before creating anything.
            var kybFiles = new (IFormFile file, string type)[]
            {
                (request.CommercialRegistryFile, "CommercialRegistry"),
                (request.TaxCardFile, "TaxCard"),
                (request.NationalIdFile, "NationalId"),
                (request.SelfieWithIdFile, "SelfieWithId")
            };
            foreach (var (file, _) in kybFiles)
            {
                var error = KybUpload.Validate(file);
                if (error is not null)
                    return BaseResponse.Failure(error, statusCode: 400);
            }

            // The applicant normally reviews an AI extraction first (/api/Verification/extract) and
            // the frontend passes the result back with this request. When it didn't, run the same
            // analysis server-side so the admin's verification case never opens empty. Kept outside
            // the transaction below — an AI hiccup must not fail or slow down the DB work.
            if (string.IsNullOrWhiteSpace(request.ExtractedFields))
            {
                try
                {
                    var extraction = await _verificationManager.ExtractFromUploadAsync(new KybExtractRequest
                    {
                        Files = kybFiles.Select(k => k.file).ToList(),
                        LegalName = request.FactoryName,
                        CommercialRegistryNo = request.CommercialRegistryNo,
                        TaxCardNo = request.TaxCardNo,
                        Address = request.Address,
                        Sector = request.Sector,
                        OwnerName = request.Name,
                        NationalId = request.NationalId
                    });

                    if (extraction.IsSuccess && extraction.Data is not null)
                    {
                        request.ExtractedFields = extraction.Data.ExtractedFields;
                        request.ConfidenceScore = extraction.Data.ConfidenceScore;
                        request.Mismatches = extraction.Data.Mismatches;
                        request.Recommendation = extraction.Data.Recommendation;
                        request.ModelVersion = extraction.Data.ModelVersion;
                    }
                }
                catch
                {
                    // Registration proceeds with the safe defaults (Review / 0 confidence);
                    // the admin can re-run the AI from the panel later.
                }
            }

            using var transaction = await _unitOfWork.BeginTransactionAsync();

            try
            {
                var user = new User
                {
                    UserName = request.Email.Contains('@') ? request.Email.Split('@')[0] : request.Email,
                    Email = request.Email,
                    Name = request.Name,
                    NationalId = request.NationalId,
                    VerificationStatus = VerificationStatus.Pending,
                    CreatedAt = DateTime.UtcNow,
                };

                var result = await _userManager.CreateAsync(user, request.Password);
                if (!result.Succeeded)
                {
                    var errorMsg = result.Errors.Select(e => e.Description).ToList();
                    throw new IdentityCreationFailedException(errorMsg);
                }

                var roleResult = await _userManager.AddToRoleAsync(user, "Factory");
                if (!roleResult.Succeeded)
                {
                    var errorMsg = roleResult.Errors.Select(e => e.Description).ToList();
                    throw new IdentityCreationFailedException(errorMsg);
                }

                var factory = new Factory
                {
                    UserId = user.Id,
                    LegalName = request.FactoryName,
                    Address = request.Address,
                    Sector = request.Sector,
                    CommercialRegistryNo = request.CommercialRegistryNo,
                    TaxCardNo = request.TaxCardNo,
                    VerificationStatus = VerificationStatus.Pending
                };

                await _unitOfWork.Repository<Factory>().AddAsync(factory);
                await _unitOfWork.SaveChangesAsync();

                // Step 7: registration completes by storing the KYB documents in Cloudinary and
                // recording them in the database. The factory stays Pending until admin approval.
                var documents = new List<Document>();
                foreach (var (file, type) in kybFiles)
                {
                    var url = await _cloudinaryService.UploadFileAsync(file, $"factories/{factory.Id}/kyb");
                    if (string.IsNullOrWhiteSpace(url))
                        throw new Exception("فشل رفع المستندات، يرجى المحاولة مرة أخرى.");

                    documents.Add(new Document
                    {
                        FactoryId = factory.Id,
                        DocumentType = type,
                        FileUrl = url,
                        UploadedAt = DateTime.UtcNow
                    });
                }
                await _unitOfWork.Repository<Document>().AddRangeAsync(documents);

                // Open the verification case for the admin, attaching the AI extraction the
                // applicant reviewed during the extract step (when the frontend passed it back).
                var recommendation = AIRecommendation.Review;
                if (!string.IsNullOrWhiteSpace(request.Recommendation))
                    Enum.TryParse(request.Recommendation, ignoreCase: true, out recommendation);

                var verificationCase = new VerificationCase
                {
                    FactoryId = factory.Id,
                    Status = VerificationCaseStatus.UnderReview,
                    CreatedAt = DateTime.UtcNow,
                    AIVerificationResult = new AIVerificationResult
                    {
                        ExtractedFields = string.IsNullOrWhiteSpace(request.ExtractedFields) ? "{}" : request.ExtractedFields,
                        ConfidenceScore = Math.Clamp(request.ConfidenceScore ?? 0m, 0m, 1m),
                        Mismatches = string.IsNullOrWhiteSpace(request.Mismatches) ? null : request.Mismatches,
                        AIRecommendation = recommendation,
                        ModelVersion = string.IsNullOrWhiteSpace(request.ModelVersion) ? "unspecified" : request.ModelVersion,
                        CreatedAt = DateTime.UtcNow
                    }
                };
                await _unitOfWork.Repository<VerificationCase>().AddAsync(verificationCase);

                await _unitOfWork.SaveChangesAsync();

                await transaction.CommitAsync();

                await SendConfirmationEmailAsync(request, user);

                return BaseResponse.Success("تم تسجيل طلب المصنع بنجاح، يرجى مراجعة بريدك الإلكتروني لتفعيل الحساب. سيتم مراجعة مستنداتك من قبل الإدارة.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();

                if (ex is BaseBusinessException)
                    throw;

                throw new Exception("حدث خطأ غير متوقع أثناء التسجيل", ex);
            }
        }

        public async Task<BaseResponse> ConfirmEmailAsync(string userId, string token)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) throw new UserNotFoundException();

            var result = await _userManager.ConfirmEmailAsync(user, token);
            if (!result.Succeeded)
                throw new InvalidTokenException();

            return BaseResponse.Success("تم تأكيد بريدك الإلكتروني بنجاح! يمكنك الآن تسجيل الدخول.");
        }

        public async Task<BaseResponse<LoginResponseDto>> LoginAsync(FayedLoginRequest request)
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            // Return the same error for "unknown email" and "wrong password" to avoid
            // leaking which emails are registered (user enumeration).
            if (user == null)
                throw new InvalidLoginException();

            var isPasswordValid = await _userManager.CheckPasswordAsync(user, request.Password);
            if (!isPasswordValid)
                throw new InvalidLoginException();

            if (!user.EmailConfirmed)
                throw new EmailIsNotConfirmedException();
            var userRoles = await _userManager.GetRolesAsync(user);

            var factory = await _unitOfWork.Repository<Factory>().Query()
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.UserId == user.Id);

            var token = GenerateJwtToken(user, userRoles, factory);
            var tokenString = new JwtSecurityTokenHandler().WriteToken(token);
            var response = new LoginResponseDto
            {
                Token = tokenString,
                ExpiresOn = token.ValidTo,
                UserName = user.Name,
                Email = user.Email!
            };

            return BaseResponse<LoginResponseDto>.Success(response, "تم تسجيل الدخول بنجاح.");
        }

        public async Task<BaseResponse> ForgotPasswordAsync(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
                throw new UserNotFoundException();

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetPasswordLink = $"{_generalSettings.FrontendUrl}/reset-password?userEmail={user.Email}&token={Uri.EscapeDataString(token)}";

            string subject = "تعيين كلمة مرور جديدة - منصة فايد";
            await SendResetPasswordEmailAsync(user, resetPasswordLink, subject);

            return BaseResponse.Success("تم إرسال رابط إعادة تعيين كلمة المرور إلى بريدك الإلكتروني بنجاح.");
        }

        public async Task<BaseResponse> ResetPasswordAsync(FayedResetPasswordRequest request)
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null)
                throw new UserNotFoundException();

            var result = await _userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
            if (!result.Succeeded)
            {
                var firstError = result.Errors.Select(e => e.Description).FirstOrDefault();
                return BaseResponse.Failure($"فشل إعادة تعيين كلمة المرور", new List<string> { firstError! });
            }

            return BaseResponse.Success("تمت إعادة تعيين كلمة المرور بنجاح. يمكنك تسجيل الدخول الآن.");
        }

        #region Helper Methods (Private)

        private JwtSecurityToken GenerateJwtToken(User user, IList<string> roles, Factory? factory = null)
        {
            var authClaims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Email, user.Email!),
                new Claim("FullName", user.Name),
                new Claim("FactoryId", factory?.Id.ToString() ?? string.Empty),
                new Claim("LogoUrl", factory?.LogoUrl ?? string.Empty),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            foreach (var role in roles)
            {
                authClaims.Add(new Claim(ClaimTypes.Role, role));
            }

            var authSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.SecretKey));

            var token = new JwtSecurityToken(
                issuer: _jwtSettings.Issuer,
                audience: _jwtSettings.Audience,
                expires: DateTime.UtcNow.AddDays(_jwtSettings.DurationInDays),
                claims: authClaims,
                signingCredentials: new SigningCredentials(authSigningKey, SecurityAlgorithms.HmacSha256)
            );

            return token;
        }

        private async Task SendConfirmationEmailAsync(FayedRegisterFactoryRequest request, User user)
        {
            var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            var confirmationLink = $"{_generalSettings.FrontendUrl}/confirm-email?userId={user.Id}&token={Uri.EscapeDataString(token)}";

            var emailBody = $@"
                <div style='direction: rtl; font-family: Arial, sans-serif; text-align: right; padding: 20px;'>
                    <h2 style='color: #2b6cb0;'>مرحباً بك في منصة فايد، {user.Name}!</h2>
                    <p>يسعدنا انضمام مصنعك <strong>({request.FactoryName})</strong> إلينا.</p>
                    <p>يرجى الضغط على الزر أدناه لتأكيد بريدك الإلكتروني وتفعيل الحساب وسيقوم الإدمن بمراجعة أوراقك في أقرب وقت:</p>
                    <div style='text-align: center; margin: 30px 0;'>
                        <a href='{confirmationLink}' style='background-color: #3182ce; color: white; padding: 12px 24px; text-decoration: none; border-radius: 5px; font-weight: bold;'>تأكيد الحساب</a>
                    </div>
                    <p>إذا لم تكن أنت من قام بهذا الطلب، يرجى إهمال هذا الإيميل.</p>
                    <hr style='border: 0; border-top: 1px solid #e2e8f0; margin-top: 40px;'>
                    <p style='font-size: 12px; color: #718096;'>منصة فايد - خطوتك نحو الاستقلالية والنمو.</p>
                </div>";

            await _emailService.SendEmailAsync(user.Email!, "تأكيد الحساب - منصة فايد", emailBody);
        }

        private async Task SendResetPasswordEmailAsync(User user, string resetPasswordLink, string subject)
        {
            var htmlMessage = $@"
            <div style='direction: rtl; font-family: tahoma; padding: 20px; border: 1px solid #eee;'>
                <h2>أهلاً بك في منصة فايد،</h2>
                <p>لقد تلقينا طلباً لإعادة تعيين كلمة المرور الخاصة بحسابك.</p>
                <p>يرجى الضغط على الرابط التالي لإتمام العملية (هذا الرابط صالحة لفترة محدودة):</p>
                <div style='margin: 30px 0;'>
                    <a href='{resetPasswordLink}' style='background-color: #28a745; color: white; padding: 12px 25px; text-decoration: none; border-radius: 5px; font-weight: bold;'>إعادة تعيين كلمة المرور</a>
                </div>
                <p>إذا لم تكن أنت من طلب هذا، يمكنك تجاهل هذا الإيميل بأمان.</p>
            </div>";

            await _emailService.SendEmailAsync(user.Email!, subject, htmlMessage);
        }

        #endregion
    }
}
