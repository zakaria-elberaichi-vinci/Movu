using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using FluentValidation;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Validation;

public sealed class MappingExecutionRequestValidator : AbstractValidator<MappingExecutionRequest>
{
    public MappingExecutionRequestValidator()
    {
        RuleFor(request => request.MappingKey)
            .NotEmpty()
            .WithMessage("The mappingKey field is required.");

        RuleFor(request => request.SourceFormat)
            .NotEmpty()
            .WithMessage("The sourceFormat field is required.");

        RuleFor(request => request.TargetFormat)
            .NotEmpty()
            .WithMessage("The targetFormat field is required.");

        RuleFor(request => request.Payload)
            .NotEmpty()
            .WithMessage("The payload field is required.");
    }
}

