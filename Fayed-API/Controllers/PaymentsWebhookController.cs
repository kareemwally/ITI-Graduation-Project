using BLL.DTOs.Common;
using BLL.Managers;
using Microsoft.AspNetCore.Mvc;

namespace Fayed_API.Controllers
{
    [ApiController]
    [Route("api/payments")]
    public class PaymentsWebhookController : ControllerBase
    {
        private readonly IContractManager _contractManager;

        public PaymentsWebhookController(IContractManager contractManager)
        {
            _contractManager = contractManager;
        }

        /// <summary>
        /// استقبال رد الدفع من Paymob (ويب هوك حقيقي).
        /// </summary>
        [HttpPost("webhook")]
        public async Task<ActionResult<BaseResponse<bool>>> WebhookCallback(
            [FromQuery] int orderId,
            [FromQuery] string status,
            [FromBody] object? paymobPayload = null)
        {
            var response = await _contractManager.ConfirmPaymentCallbackAsync(orderId, status);
            return StatusCode(response.StatusCode, response);
        }

        /// <summary>
        /// رد الدفع المحاكي — يمكن استدعاؤه بـ GET (للتوجيه من المتصفح) أو POST.
        /// </summary>
        [HttpGet("simulated-callback")]
        [HttpPost("simulated-callback")]
        public async Task<ActionResult<BaseResponse<bool>>> SimulatedCallback(
            [FromQuery] int orderId,
            [FromQuery] string status)
        {
            var response = await _contractManager.ConfirmPaymentCallbackAsync(orderId, status);
            return StatusCode(response.StatusCode, response);
        }
    }
}
