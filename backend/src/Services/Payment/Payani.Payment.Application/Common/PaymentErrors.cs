using Payani.BuildingBlocks.Application.Results;

namespace Payani.Payment.Application.Common;

public static class PaymentErrors
{
    public static readonly Error BookingNotFound = Error.NotFound("payment.booking_not_found", "Booking was not found. If you just booked, try again in a moment.");
    public static readonly Error NotPayable = Error.BusinessRule("payment.not_payable", "This booking does not need a card payment.");
    public static readonly Error AlreadyPaid = Error.Conflict("payment.already_paid", "This booking is already paid.");
    public static readonly Error HoldExpired = Error.BusinessRule("payment.hold_expired", "Your seat hold has run out. Please book again.");
    public static readonly Error PayHereOff = Error.BusinessRule("payment.payhere_off", "Card and online payments are switched off right now.");
    public static readonly Error PaymentNotFound = Error.NotFound("payment.not_found", "Payment was not found.");
    public static readonly Error RefundNotFound = Error.NotFound("refund.not_found", "Refund was not found.");
    public static readonly Error RefundNotRetryable = Error.BusinessRule("refund.not_retryable", "Only failed refunds can be retried.");
    public static readonly Error CommissionNotFound = Error.NotFound("commission.not_found", "Commission rate was not found.");
    public static readonly Error NoPaymentMethod = Error.BusinessRule("settings.no_method", "At least one payment method must stay on.");
    public static readonly Error PayoutNotFound = Error.NotFound("payout.not_found", "Payout was not found.");
    public static readonly Error PayoutWeekStart = Error.BusinessRule("payout.week_start", "A payout week starts on a Monday.");
    public static readonly Error PayoutWeekNotOver = Error.BusinessRule("payout.week_not_over", "This week has not ended yet.");
    public static readonly Error PayeeBankMissing = Error.BusinessRule("payout.no_bank", "The owner has not added a bank account yet.");
    public static readonly Error EarningsRange = Error.BusinessRule("earnings.range", "Choose a period of at most one year.");
    public static readonly Error NotOwner = Error.Forbidden("owner.required", "Only fleet owners have earnings.");
}
