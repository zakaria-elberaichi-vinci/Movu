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

        RuleFor(request => request.Input)
            .NotNull()
            .WithMessage("The input field is required.");

        RuleFor(request => request.Output)
            .NotNull()
            .WithMessage("The output field is required.");

        When(request => request.Input is not null, () =>
        {
            RuleFor(request => request.Input!.AccountName)
                .NotEmpty()
                .WithMessage("The input.accountName field is required.");

            RuleFor(request => request.Input!.Container)
                .NotEmpty()
                .WithMessage("The input.container field is required.");

            RuleFor(request => request.Input!.BlobName)
                .NotEmpty()
                .WithMessage("The input.blobName field is required.");
        });

        When(request => request.Output is not null, () =>
        {
            RuleFor(request => request.Output!.AccountName)
                .NotEmpty()
                .WithMessage("The output.accountName field is required.");

            RuleFor(request => request.Output!.Container)
                .NotEmpty()
                .WithMessage("The output.container field is required.");

            RuleFor(request => request.Output!.TargetFileName)
                .NotEmpty()
                .WithMessage("The output.targetFileName field is required.")
                .Must(targetFileName => !ContainsPathSeparator(targetFileName))
                .WithMessage("The output.targetFileName field cannot contain path separators.")
                .Must(targetFileName => !string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(targetFileName)))
                .WithMessage("The output.targetFileName field must contain a file name.");
        });
    }

    private static bool ContainsPathSeparator(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
            (value.Contains('/') || value.Contains('\\'));
    }
}
