using FluentValidation;

namespace Rise.Shared.Email;

public static class EmailTemplateRequest
{
    public class GetByKey
    {
        public string Key { get; set; } = string.Empty;

        public class Validator : AbstractValidator<GetByKey>
        {
            public Validator()
            {
                RuleFor(x => x.Key)
                    .NotEmpty().WithMessage("Template key is required.");
            }
        }
    }

    public class Edit
    {
        public int Id { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;

        public class Validator : AbstractValidator<Edit>
        {
            public Validator()
            {
                RuleFor(x => x.Id).GreaterThan(0);
                RuleFor(x => x.Subject)
                    .NotEmpty().WithMessage("Subject is required.")
                    .MaximumLength(200).WithMessage("Subject cannot exceed 200 characters.");
                RuleFor(x => x.Body)
                    .NotEmpty().WithMessage("Email content is required.");
            }
        }
    }
}
