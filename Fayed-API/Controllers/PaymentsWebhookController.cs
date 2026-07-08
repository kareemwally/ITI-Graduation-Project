using BLL.DTOs.Common;
using BLL.Managers;
using BLL.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Fayed_API.Controllers
{
    [ApiController]
    [Route("api/payments")]
    public class PaymentsWebhookController : ControllerBase
    {
        private readonly IContractManager _contractManager;
        private readonly PaymobSettings _paymobSettings;

        public PaymentsWebhookController(
            IContractManager contractManager,
            IOptions<PaymobSettings> paymobSettings)
        {
            _contractManager = contractManager;
            _paymobSettings = paymobSettings.Value;
        }

        /// <summary>
        /// استقبال رد الدفع من Paymob (ويب هوك حقيقي).
        /// لا يعمل إلا عند تفعيل UsePaymob، ويتحقق من توقيع HMAC قبل تنفيذ أي شيء.
        /// </summary>
        [HttpPost("webhook")]
        public async Task<ActionResult<BaseResponse<bool>>> WebhookCallback(
            [FromQuery] int orderId,
            [FromQuery] string status,
            [FromQuery] string? hmac = null)
        {
            // Payments run in simulated mode — the gateway webhook must not be callable at all.
            if (!_paymobSettings.UsePaymob)
                return StatusCode(StatusCodes.Status403Forbidden,
                    BaseResponse.Failure("بوابة الدفع غير مفعلة.", null, 403));

            if (!await IsHmacValidAsync(hmac))
                return StatusCode(StatusCodes.Status403Forbidden,
                    BaseResponse.Failure("توقيع الويب هوك غير صحيح.", null, 403));

            var response = await _contractManager.ConfirmPaymentCallbackAsync(orderId, status);
            return StatusCode(response.StatusCode, response);
        }

        /// <summary>
        /// رد الدفع المحاكي — متاح فقط للمشتري صاحب الطلب وهو مسجل دخول.
        /// </summary>
        [Authorize]
        [HttpGet("simulated-callback")]
        [HttpPost("simulated-callback")]
        public async Task<ActionResult<BaseResponse<bool>>> SimulatedCallback(
            [FromQuery] int orderId,
            [FromQuery] string status)
        {
            // The simulated callback belongs to the simulated gateway only.
            if (_paymobSettings.UsePaymob)
                return StatusCode(StatusCodes.Status403Forbidden,
                    BaseResponse.Failure("الدفع المحاكي غير متاح أثناء تفعيل بوابة الدفع الحقيقية.", null, 403));

            var claimValue = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(claimValue, out int userId))
                return Unauthorized();

            var response = await _contractManager.ConfirmPaymentCallbackAsync(orderId, status, actingUserId: userId);
            return StatusCode(response.StatusCode, response);
        }

        /// <summary>
        /// Simplified integrity check for the proof-of-concept: HMAC-SHA512 of the raw request body
        /// keyed with <see cref="PaymobSettings.HmacSecret"/>, compared in constant time.
        /// Before going live with Paymob, replace this with Paymob's official HMAC scheme
        /// (SHA-512 over the lexicographically ordered transaction fields).
        /// </summary>
        private async Task<bool> IsHmacValidAsync(string? receivedHmac)
        {
            if (string.IsNullOrWhiteSpace(receivedHmac) ||
                string.IsNullOrWhiteSpace(_paymobSettings.HmacSecret))
                return false;

            Request.EnableBuffering();
            Request.Body.Position = 0;
            using var reader = new StreamReader(Request.Body, Encoding.UTF8, leaveOpen: true);
            var rawBody = await reader.ReadToEndAsync();
            Request.Body.Position = 0;

            using var hmacAlgo = new HMACSHA512(Encoding.UTF8.GetBytes(_paymobSettings.HmacSecret));
            var computed = Convert.ToHexString(
                hmacAlgo.ComputeHash(Encoding.UTF8.GetBytes(rawBody)));

            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(computed.ToLowerInvariant()),
                Encoding.UTF8.GetBytes(receivedHmac.Trim().ToLowerInvariant()));
        }
    }
}
