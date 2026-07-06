using BLL.DTOs.Contracts;
using FluentValidation;

namespace BLL.Validators.Contracts
{
    public class PaymentRequestDtoValidator : AbstractValidator<PaymentRequestDto>
    {
        public PaymentRequestDtoValidator()
        {
            RuleFor(x => x.CardHolderName)
                .NotEmpty().WithMessage("اسم حامل البطاقة مطلوب.")
                .MaximumLength(100).WithMessage("اسم حامل البطاقة لا يتجاوز 100 حرف.");

            RuleFor(x => x.CardNumber)
                .NotEmpty().WithMessage("رقم البطاقة مطلوب.")
                .Matches(@"^\d{16}$").WithMessage("رقم البطاقة يجب أن يكون 16 رقمًا.");

            RuleFor(x => x.ExpiryDate)
                .NotEmpty().WithMessage("تاريخ انتهاء الصلاحية مطلوب.")
                .Matches(@"^\d{2}/\d{2}$").WithMessage("صيغة التاريخ يجب أن تكون MM/yy (مثال: 12/28).");

            RuleFor(x => x.CVV)
                .NotEmpty().WithMessage("رمز CVV مطلوب.")
                .Matches(@"^\d{3,4}$").WithMessage("CVV يجب أن يكون 3 أو 4 أرقام.");

            RuleFor(x => x.Amount)
                .GreaterThan(0).WithMessage("المبلغ يجب أن يكون أكبر من صفر.");
        }
    }
}
