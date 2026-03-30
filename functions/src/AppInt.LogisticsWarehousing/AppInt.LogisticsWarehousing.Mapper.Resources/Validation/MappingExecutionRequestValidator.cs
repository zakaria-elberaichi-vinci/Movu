using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Models;
using AppInt.LogisticsWarehousing.Mapper.Resources.Services;
using FluentValidation;
using Microsoft.Extensions.Options;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Validation;

public sealed class MappingExecutionRequestValidator : AbstractValidator<MappingExecutionRequest>
{
    private readonly string? _defaultAccountName;

    public MappingExecutionRequestValidator(IOptions<MapperStorageOptions>? storageOptions = null)
    {
        _defaultAccountName = storageOptions?.Value.DefaultAccountName;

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
            RuleFor(request => request.Input!)
                .Custom((reference, context) => ValidateReference(reference, "input", context));
        });

        When(request => request.Output is not null, () =>
        {
            RuleFor(request => request.Output!)
                .Custom((reference, context) => ValidateReference(reference, "output", context));
        });
    }

    private void ValidateReference(BlobStorageReference reference, string fieldPathPrefix, ValidationContext<MappingExecutionRequest> context)
    {
        var usesFullFilePath = BlobStorageReferenceParser.UsesFullFilePath(reference);
        var usesStructuredFields = BlobStorageReferenceParser.UsesStructuredFields(reference);

        if (usesFullFilePath && usesStructuredFields)
        {
            context.AddFailure(
                $"{fieldPathPrefix}.fullFilePath",
                $"The {fieldPathPrefix}.fullFilePath field cannot be combined with {fieldPathPrefix}.container, {fieldPathPrefix}.folderPath, or {fieldPathPrefix}.fileName.");
            return;
        }

        if (!usesFullFilePath && !usesStructuredFields)
        {
            context.AddFailure(
                fieldPathPrefix,
                $"The {fieldPathPrefix} field must provide either {fieldPathPrefix}.fullFilePath or {fieldPathPrefix}.container and {fieldPathPrefix}.fileName.");
            return;
        }

        if (string.IsNullOrWhiteSpace(reference.AccountName) && string.IsNullOrWhiteSpace(_defaultAccountName))
        {
            context.AddFailure(
                $"{fieldPathPrefix}.accountName",
                $"The {fieldPathPrefix}.accountName field is required when no default storage account is configured.");
        }

        if (usesFullFilePath)
        {
            if (!BlobStorageReferenceParser.TryParseFullFilePath(reference.FullFilePath, out _))
            {
                context.AddFailure(
                    $"{fieldPathPrefix}.fullFilePath",
                    $"The {fieldPathPrefix}.fullFilePath field must include both a container and file name.");
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(reference.Container))
        {
            context.AddFailure($"{fieldPathPrefix}.container", $"The {fieldPathPrefix}.container field is required.");
        }

        if (string.IsNullOrWhiteSpace(reference.FileName))
        {
            context.AddFailure($"{fieldPathPrefix}.fileName", $"The {fieldPathPrefix}.fileName field is required.");
            return;
        }

        if (ContainsPathSeparator(reference.FileName))
        {
            context.AddFailure(
                $"{fieldPathPrefix}.fileName",
                $"The {fieldPathPrefix}.fileName field cannot contain path separators.");
        }

        var fileName = reference.FileName.Trim();
        var hasValidFileName = string.Equals(fieldPathPrefix, "output", StringComparison.OrdinalIgnoreCase)
            ? !string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(fileName))
            : !string.IsNullOrWhiteSpace(fileName);

        if (!hasValidFileName)
        {
            context.AddFailure(
                $"{fieldPathPrefix}.fileName",
                $"The {fieldPathPrefix}.fileName field must contain a file name.");
        }
    }

    private static bool ContainsPathSeparator(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
            (value.Contains('/') || value.Contains('\\'));
    }
}
