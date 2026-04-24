using AppInt.LogisticsWarehousing.FlowPlatform.Contracts;
using FluentValidation;

namespace AppInt.LogisticsWarehousing.FlowPlatform.Validation;

public sealed class FlowExecutionRequestValidator : AbstractValidator<FlowExecutionRequest>
{
    public FlowExecutionRequestValidator()
    {
        RuleFor(request => request.FlowKey)
            .NotEmpty()
            .WithMessage("The flowKey field is required.");
    }
}
