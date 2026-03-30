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

            RuleFor(request => request.Input!.FileName)
                .NotEmpty()
                .WithMessage("The input.fileName field is required.")
                .Must(fileName => !ContainsPathSeparator(fileName))
                .WithMessage("The input.fileName field cannot contain path separators.")
                .Must(fileName => !string.IsNullOrWhiteSpace(fileName))
                .WithMessage("The input.fileName field must contain a file name.");
        });

        When(request => request.Output is not null, () =>
        {
            RuleFor(request => request.Output!.AccountName)
                .NotEmpty()
                .WithMessage("The output.accountName field is required.");

            RuleFor(request => request.Output!.Container)
                .NotEmpty()
                .WithMessage("The output.container field is required.");

            RuleFor(request => request.Output!.FileName)
                .NotEmpty()
                .WithMessage("The output.fileName field is required.")
                .Must(fileName => !ContainsPathSeparator(fileName))
                .WithMessage("The output.fileName field cannot contain path separators.")
                .Must(fileName => !string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(fileName)))
                .WithMessage("The output.fileName field must contain a file name.");
        });
    }

    private static bool ContainsPathSeparator(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
            (value.Contains('/') || value.Contains('\\'));
    }
}
