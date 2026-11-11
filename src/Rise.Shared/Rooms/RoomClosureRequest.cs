using FluentValidation;

namespace Rise.Shared.Rooms;

public static class RoomClosureRequest
{
    public class Create
    {
        public required int RoomId { get; set; }
        public required DateOnly From { get; set; }
        public required DateOnly To { get; set; }
        public string? Reason { get; set; }

        public class Validator : AbstractValidator<Create>
        {
            public Validator()
            {
                RuleFor(x => x.RoomId).GreaterThan(0);
                RuleFor(x => x.From).NotEmpty();
                RuleFor(x => x.To).NotEmpty().GreaterThanOrEqualTo(x => x.From)
                    .WithMessage("To date must be greater than or equal to From date.");
                RuleFor(x => x.Reason).MaximumLength(500);
            }
        }
    }
}
