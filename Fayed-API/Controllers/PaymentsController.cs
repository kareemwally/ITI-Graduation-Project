using BLL.DTOs.Common;
using BLL.DTOs.Contracts;
using BLL.Managers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Fayed_API.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/payments")]
    public class PaymentsController : ControllerBase
    {
        private readonly IContractManager _contractManager;

        public PaymentsController(IContractManager contractManager)
        {
            _contractManager = contractManager;
        }

        /// <summary>
        /// Processes a simulated card payment for the contract down payment.
        /// The buyer submits card details directly; the backend validates and
        /// transitions the order from PaymentPending to InProgress.
        /// </summary>
        /// <param name="orderId">The order ID to pay for.</param>
        /// <param name="dto">Card holder name, card number, expiry date, CVV, and amount.</param>
        /// <returns>PaymentChargeResponseDto with transaction ID and contract PDF URL.</returns>
        /// <remarks>
        /// Sample request:
        ///
        ///     POST /api/payments/charge/5
        ///     {
        ///         "cardHolderName": "Ahmed Mohamed",
        ///         "cardNumber": "4111111111111111",
        ///         "expiryDate": "12/28",
        ///         "cvv": "123",
        ///         "amount": 1500.00
        ///     }
        /// </remarks>
        [HttpPost("charge/{orderId:int}")]
        public async Task<ActionResult<BaseResponse<PaymentChargeResponseDto>>> Charge(
            int orderId,
            [FromBody] PaymentRequestDto dto)
        {
            var userId = GetCurrentUserId();
            var response = await _contractManager.ProcessDirectPaymentAsync(orderId, userId, dto);
            return StatusCode(response.StatusCode, response);
        }

        private int GetCurrentUserId()
        {
            var claimValue = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            int.TryParse(claimValue, out int userId);
            return userId;
        }
    }
}
