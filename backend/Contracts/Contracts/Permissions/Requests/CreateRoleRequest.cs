using FluentValidation;

namespace HootOut.Contracts.Permissions.Requests
{
    public sealed record CreateRoleRequest
    {
        public string Name { get; set; } = string.Empty;

        public void Validate() => new CreateRoleRequestValidator().ValidateAndThrow(this);
    }

    public class CreateRoleRequestValidator : AbstractValidator<CreateRoleRequest>
    {
        public CreateRoleRequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(50);
        }
    }
}
