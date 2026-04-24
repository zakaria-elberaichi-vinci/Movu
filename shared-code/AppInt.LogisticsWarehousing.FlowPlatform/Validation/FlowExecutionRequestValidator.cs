using AppInt.LogisticsWarehousing.FlowExecutors.Contracts;
using FluentValidation;

namespace AppInt.LogisticsWarehousing.FlowExecutors.Validation;

public sealed class FlowExecutionRequestValidator : AbstractValidator<FlowExecutionRequest>
{
    public FlowExecutionRequestValidator()
    {
        RuleFor(request => request.FlowKey)
            .NotEmpty()
            .WithMessage("The flowKey field is required.");
    }
}
