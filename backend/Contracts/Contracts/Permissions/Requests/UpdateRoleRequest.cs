using FluentValidation;

namespace HootOut.Contracts.Permissions.Requests
{
    public sealed record UpdateRoleRequest
    {
        public string Name { get; set; } = string.Empty;

        public void Validate() => new UpdateRoleRequestValidator().ValidateAndThrow(this);
    }

    public class UpdateRoleRequestValidator : AbstractValidator<UpdateRoleRequest>
    {
        public UpdateRoleRequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(50);
        }
    }
}
