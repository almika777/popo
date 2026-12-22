using Popo.Recommendations.Models;
using FluentValidation;
using Popo.Api.Models;

namespace Popo.Api.Validators;

public sealed class UpdateExcludedIssuersRequestValidator : AbstractValidator<UpdateExcludedIssuersRequest>
{
    public UpdateExcludedIssuersRequestValidator()
    {
        RuleFor(x => x.IssuerIds).NotNull();
        RuleForEach(x => x.IssuerIds).GreaterThan(0);
    }
}
