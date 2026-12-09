namespace Rise.Shared.Email;

public static class EmailTemplateKeys
{
    public const string BookingConfirmation = "BookingConfirmation";
    public const string BookingConfirmationPayOnSite = "BookingConfirmationPayOnSite";
    public const string RefundDecision = "RefundDecision";
    public const string BookingCancellation = "BookingCancellation";
    public const string PaymentLink = "PaymentLink";
    public const string ReviewRequest = "ReviewRequest";
}

public static class BookingConfirmationPlaceholders
{
    public const string GuestName = "{GuestName}";
    public const string GuestEmail = "{GuestEmail}";
    public const string BookingNumber = "{BookingNumber}";
    public const string CheckIn = "{CheckIn}";
    public const string CheckOut = "{CheckOut}";
    public const string Nights = "{Nights}";
    public const string Adults = "{Adults}";
    public const string TotalAmount = "{TotalAmount}";
    public const string RoomsTable = "{RoomsTable}";
    public const string BookingLink = "{BookingLink}";

    public static readonly IReadOnlyList<EmailPlaceholderDto> All =
    [
        new EmailPlaceholderDto { Tag = GuestName, Description = "Full name of the primary guest", Example = "John Doe" },
        new EmailPlaceholderDto { Tag = GuestEmail, Description = "Email address of the guest", Example = "john.doe@example.com" },
        new EmailPlaceholderDto { Tag = BookingNumber, Description = "Unique booking reference number", Example = "BK-2026-1001" },
        new EmailPlaceholderDto { Tag = CheckIn, Description = "Check-in date", Example = "July 15, 2026" },
        new EmailPlaceholderDto { Tag = CheckOut, Description = "Check-out date", Example = "July 20, 2026" },
        new EmailPlaceholderDto { Tag = Nights, Description = "Total number of nights", Example = "5" },
        new EmailPlaceholderDto { Tag = Adults, Description = "Total number of adult guests", Example = "2" },
        new EmailPlaceholderDto { Tag = TotalAmount, Description = "Total booking price with currency symbol", Example = "€450.00" },
        new EmailPlaceholderDto { Tag = RoomsTable, Description = "HTML table showing room breakdown, rates, and costs", Example = "[Table of Rooms]" },
        new EmailPlaceholderDto { Tag = BookingLink, Description = "Button to the guest's booking page, empty when there is no link", Example = "[View your booking]" }
    ];
}

public static class RefundDecisionPlaceholders
{
    public const string GuestName = "{GuestName}";
    public const string BookingNumber = "{BookingNumber}";
    public const string CheckIn = "{CheckIn}";
    public const string CheckOut = "{CheckOut}";
    public const string CancelledOn = "{CancelledOn}";
    public const string CancellationReason = "{CancellationReason}";
    public const string CancellationScope = "{CancellationScope}";
    public const string TotalRefund = "{TotalRefund}";
    public const string RefundMessage = "{RefundMessage}";
    public const string RoomsTable = "{RoomsTable}";

    public static readonly IReadOnlyList<EmailPlaceholderDto> All =
    [
        new EmailPlaceholderDto { Tag = GuestName, Description = "Full name of the primary guest", Example = "John Doe" },
        new EmailPlaceholderDto { Tag = BookingNumber, Description = "Unique booking reference number", Example = "BK-2026-1001" },
        new EmailPlaceholderDto { Tag = CheckIn, Description = "Check-in date", Example = "July 15, 2026" },
        new EmailPlaceholderDto { Tag = CheckOut, Description = "Check-out date", Example = "July 20, 2026" },
        new EmailPlaceholderDto { Tag = CancelledOn, Description = "Date the rooms were cancelled", Example = "June 1, 2026" },
        new EmailPlaceholderDto { Tag = CancellationReason, Description = "Reason entered when cancelling", Example = "Change of travel plans" },
        new EmailPlaceholderDto { Tag = CancellationScope, Description = "Whether the whole booking or only some rooms were cancelled", Example = "Your booking has been cancelled." },
        new EmailPlaceholderDto { Tag = TotalRefund, Description = "Total refund with currency symbol", Example = "€225.00" },
        new EmailPlaceholderDto { Tag = RefundMessage, Description = "Sentence explaining the refund, or that no refund is due", Example = "A refund of €225.00 will be paid back to your original payment method." },
        new EmailPlaceholderDto { Tag = RoomsTable, Description = "HTML table of the cancelled rooms and their refunds", Example = "[Table of Rooms]" }
    ];
}

public static class BookingCancellationPlaceholders
{
    public const string GuestName = "{GuestName}";
    public const string BookingNumber = "{BookingNumber}";
    public const string CheckIn = "{CheckIn}";
    public const string CheckOut = "{CheckOut}";
    public const string CancelledRooms = "{CancelledRooms}";
    public const string RemainingRooms = "{RemainingRooms}";

    public static readonly IReadOnlyList<EmailPlaceholderDto> All =
    [
        new EmailPlaceholderDto { Tag = GuestName, Description = "Full name of the primary guest", Example = "John Doe" },
        new EmailPlaceholderDto { Tag = BookingNumber, Description = "Unique booking reference number", Example = "BK-2026-1001" },
        new EmailPlaceholderDto { Tag = CheckIn, Description = "Check-in date", Example = "15 July 2026" },
        new EmailPlaceholderDto { Tag = CheckOut, Description = "Check-out date", Example = "20 July 2026" },
        new EmailPlaceholderDto { Tag = CancelledRooms, Description = "HTML list of the rooms the guest just cancelled, not for the subject", Example = "[List of rooms]" },
        new EmailPlaceholderDto { Tag = RemainingRooms, Description = "HTML list of the rooms that stay booked, not for the subject", Example = "[List of rooms]" }
    ];
}

public static class PaymentLinkPlaceholders
{
    public const string GuestName = "{GuestName}";
    public const string BookingNumber = "{BookingNumber}";
    public const string CheckIn = "{CheckIn}";
    public const string CheckOut = "{CheckOut}";
    public const string Amount = "{Amount}";
    public const string ValidMinutes = "{ValidMinutes}";
    public const string PaymentLink = "{PaymentLink}";
    public const string RoomsHeld = "{RoomsHeld}";

    public static readonly IReadOnlyList<EmailPlaceholderDto> All =
    [
        new EmailPlaceholderDto { Tag = GuestName, Description = "Full name of the primary guest", Example = "John Doe" },
        new EmailPlaceholderDto { Tag = BookingNumber, Description = "Unique booking reference number", Example = "BK-2026-1001" },
        new EmailPlaceholderDto { Tag = CheckIn, Description = "Check-in date", Example = "15 July 2026" },
        new EmailPlaceholderDto { Tag = CheckOut, Description = "Check-out date", Example = "20 July 2026" },
        new EmailPlaceholderDto { Tag = Amount, Description = "Amount of the payment link with currency symbol", Example = "€130.00" },
        new EmailPlaceholderDto { Tag = ValidMinutes, Description = "Minutes the link stays valid", Example = "15" },
        new EmailPlaceholderDto { Tag = RoomsHeld, Description = "Sentence saying the rooms are held until then, empty when the booking keeps its rooms anyway (pay on site, already paid, stay started)", Example = "We hold your rooms for you until then." },
        new EmailPlaceholderDto { Tag = PaymentLink, Description = "Button to the Stripe payment page, not for the subject", Example = "[Pay now]" }
    ];
}

public static class ReviewRequestPlaceholders
{
    public const string GuestName = "{GuestName}";
    public const string BookingNumber = "{BookingNumber}";
    public const string CheckIn = "{CheckIn}";
    public const string CheckOut = "{CheckOut}";
    public const string ReviewLink = "{ReviewLink}";

    public static readonly IReadOnlyList<EmailPlaceholderDto> All =
    [
        new EmailPlaceholderDto { Tag = GuestName, Description = "Full name of the primary guest", Example = "John Doe" },
        new EmailPlaceholderDto { Tag = BookingNumber, Description = "Unique booking reference number", Example = "BK-2026-1001" },
        new EmailPlaceholderDto { Tag = CheckIn, Description = "Check-in date", Example = "15 July 2026" },
        new EmailPlaceholderDto { Tag = CheckOut, Description = "Check-out date", Example = "20 July 2026" },
        new EmailPlaceholderDto { Tag = ReviewLink, Description = "Button to the guest's booking page to write the review, required, not for the subject", Example = "[Write your review]" }
    ];
}
