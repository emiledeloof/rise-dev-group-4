namespace Rise.Shared.Email;

public static class EmailTemplateKeys
{
    public const string BookingConfirmation = "BookingConfirmation";
    public const string BookingCancellation = "BookingCancellation";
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
        new EmailPlaceholderDto { Tag = RoomsTable, Description = "HTML table showing room breakdown, rates, and costs", Example = "[Table of Rooms]" }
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
