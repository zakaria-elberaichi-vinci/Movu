using AppInt.LogisticsWarehousing.Mapper.Resources.Contracts;
using AppInt.LogisticsWarehousing.Mapper.Resources.Exceptions;
using AppInt.LogisticsWarehousing.Mapper.Resources.Interfaces;
using AppInt.LogisticsWarehousing.Mapper.Resources.Serialization;
using System.Text.Json;

namespace AppInt.LogisticsWarehousing.Mapper.Resources.Services;

public sealed class RequestContractParser : IRequestContractParser
{
    public Task<MappingExecutionRequest> ParseAsync(string requestBody, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(requestBody))
        {
            throw new RequestValidationException(
                "The request body must contain valid JSON.",
                [new ErrorDetail("body", "The request body cannot be empty.")]);
        }

        try
        {
            var request = JsonSerializer.Deserialize<MappingExecutionRequest>(requestBody, MapperJsonSerializer.Options);
            if (request is null)
            {
                throw new RequestValidationException(
                    "The request body must contain a JSON object.",
                    [new ErrorDetail("body", "The request body could not be deserialized into the request contract.")]);
            }

            return Task.FromResult(request);
        }
        catch (JsonException exception)
        {
            throw new RequestValidationException(
                "The request body must contain valid JSON.",
                [new ErrorDetail("body", "Malformed JSON was provided for the request body.", exception.Path)]);
        }
    }
}
