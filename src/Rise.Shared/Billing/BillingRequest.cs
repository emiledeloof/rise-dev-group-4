using Rise.Shared.VatRates;

namespace Rise.Shared.Billing;

public static partial class BillingRequest
{
    /// <summary>
    /// A free line on the bill for something the guest used, eg minibar or an excursion.
    /// </summary>
    public class AddLine
    {
        /// <summary>
        /// From the route, /api/bookings/{BookingId}/bill/lines
        /// </summary>
        public int BookingId { get; set; }

        public string Description { get; set; } = string.Empty;

        public int Quantity { get; set; } = 1;

        /// <summary>
        /// Price of 1 unit including VAT, like the room prices.
        /// </summary>
        public decimal UnitPrice { get; set; }

        /// <summary>
        /// One of the managed VAT rates, the server checks it against them.
        /// </summary>
        public decimal VatPercentage { get; set; }

        public class Validator : AbstractValidator<AddLine>
        {
            public Validator()
            {
                RuleFor(x => x.Description)
                    .NotEmpty()
                    .WithMessage("Please describe what the guest used.")
                    .MaximumLength(200);
                RuleFor(x => x.Quantity)
                    .InclusiveBetween(1, 999)
                    .WithMessage("The quantity must be between 1 and 999.");
                RuleFor(x => x.UnitPrice)
                    .GreaterThan(0)
                    .WithMessage("The price must be more than €0.")
                    .LessThanOrEqualTo(100_000)
                    .WithMessage("The price can be at most €100,000.")
                    .PrecisionScale(8, 2, true)
                    .WithMessage("The price can have at most 2 decimals.");
                RuleFor(x => x.VatPercentage)
                    .VatPercentage();
            }
        }
    }

    /// <summary>
    /// Changes a free line, the same fields as <see cref="AddLine"/> plus the line.
    /// </summary>
    public class EditLine : AddLine
    {
        /// <summary>
        /// From the route, /api/bookings/{BookingId}/bill/lines/{LineId}
        /// </summary>
        public int LineId { get; set; }

        public new class Validator : AbstractValidator<EditLine>
        {
            public Validator()
            {
                Include(new AddLine.Validator());
            }
        }
    }

    /// <summary>
    /// Adds an extra service of the catalogue to the bill, eg breakfast after the guest asked for it at the desk.
    /// The name, price and VAT come from the catalogue and the settings, the server checks the quantity against the stay.
    /// </summary>
    public class AddExtraService
    {
        /// <summary>
        /// From the route, /api/bookings/{BookingId}/bill/extra-services
        /// </summary>
        public int BookingId { get; set; }

        public int ExtraServiceId { get; set; }

        /// <summary>
        /// Nights for a per night extra, guests for a once per person extra, 1 otherwise,
        /// see <see cref="ExtraServices.ExtraServicePricing.MaxQuantity"/>.
        /// </summary>
        public int Quantity { get; set; } = 1;

        public class Validator : AbstractValidator<AddExtraService>
        {
            public Validator()
            {
                RuleFor(x => x.ExtraServiceId)
                    .GreaterThan(0)
                    .WithMessage("Please choose an extra service.");
                RuleFor(x => x.Quantity)
                    .GreaterThan(0)
                    .WithMessage("The quantity must be at least 1.");
            }
        }
    }

    public class DeleteLine
    {
        /// <summary>
        /// From the route, /api/bookings/{BookingId}/bill/lines/{LineId}
        /// </summary>
        public int BookingId { get; set; }

        public int LineId { get; set; }
    }

    /// <summary>
    /// A payment the guest made on site, eg cash at the desk, it counts as paid right away.
    /// The service refuses an amount above the outstanding balance.
    /// </summary>
    public class RecordPayment
    {
        public const int ReferenceMaxLength = 100;

        /// <summary>
        /// From the route, /api/bookings/{BookingId}/bill/payments
        /// </summary>
        public int BookingId { get; set; }

        public decimal Amount { get; set; }

        /// <summary>
        /// One of <see cref="PaymentMethods.OnSite"/>.
        /// </summary>
        public string Method { get; set; } = PaymentMethods.Cash;

        /// <summary>
        /// Optional, eg the receipt or terminal slip number.
        /// </summary>
        public string? Reference { get; set; }

        public class Validator : AbstractValidator<RecordPayment>
        {
            public Validator()
            {
                RuleFor(x => x.Amount)
                    .GreaterThan(0)
                    .WithMessage("The amount must be more than €0.")
                    .LessThanOrEqualTo(100_000)
                    .WithMessage("The amount can be at most €100,000.")
                    .PrecisionScale(8, 2, true)
                    .WithMessage("The amount can have at most 2 decimals.");
                RuleFor(x => x.Method)
                    .Must(PaymentMethods.IsOnSite)
                    .WithMessage("Please pick how the guest paid.");
                RuleFor(x => x.Reference)
                    .MaximumLength(ReferenceMaxLength);
            }
        }
    }

    /// <summary>
    /// Removes an on-site payment recorded by mistake, a Stripe payment can't be deleted.
    /// </summary>
    public class DeletePayment
    {
        /// <summary>
        /// From the route, /api/bookings/{BookingId}/bill/payments/{PaymentId}
        /// </summary>
        public int BookingId { get; set; }

        public int PaymentId { get; set; }
    }

    /// <summary>settles the bill, the server computes what is still owed so nothing else is sent</summary>
    public class Settle
    {
        /// <summary>from the route, /api/bookings/{BookingId}/bill/settle</summary>
        public int BookingId { get; set; }
    }

    /// <summary>reopens a settled bill, nothing else is sent</summary>
    public class UndoSettlement
    {
        /// <summary>from the route, /api/bookings/{BookingId}/bill/settle/undo</summary>
        public int BookingId { get; set; }
    }

    /// <summary>
    /// Creates a Stripe payment link for an additional amount on a booking, eg for an added service.
    /// </summary>
    public class CreatePaymentLink
    {
        /// <summary>
        /// From the route, /api/bookings/{BookingId}/bill/payment-link
        /// </summary>
        public int BookingId { get; set; }

        public decimal Amount { get; set; }

        public class Validator : AbstractValidator<CreatePaymentLink>
        {
            public Validator()
            {
                RuleFor(x => x.Amount)
                    .GreaterThan(0)
                    .WithMessage("The amount must be more than €0.")
                    .LessThanOrEqualTo(100_000)
                    .WithMessage("The amount can be at most €100,000.")
                    .PrecisionScale(8, 2, true)
                    .WithMessage("The amount can have at most 2 decimals.");
            }
        }
    }

    /// <summary>
    /// E-mails the link of an open Stripe payment to the guest, in the language of the booking.
    /// The link is then valid for 15 minutes, an unpaid booking holds its rooms that long.
    /// </summary>
    public class SendPaymentLink
    {
        /// <summary>
        /// From the route, /api/bookings/{BookingId}/bill/payments/{PaymentId}/send-link
        /// </summary>
        public int BookingId { get; set; }

        public int PaymentId { get; set; }
    }
}
