using System.Net;
using System.Text;
using Microsoft.Extensions.Http;

namespace AppInt.LogisticsWarehousing.Tests.Support;

public sealed class StubHttpClientFactory : IHttpClientFactory
{
    private readonly HttpClient _client;

    public StubHttpClientFactory(
        HttpResponseMessage responseMessage,
        Action<HttpRequestMessage, string?>? onRequest = null)
        : this([responseMessage], onRequest)
    {
    }

    public StubHttpClientFactory(
        IReadOnlyList<HttpResponseMessage> responseMessages,
        Action<HttpRequestMessage, string?>? onRequest = null)
    {
        _client = new HttpClient(new StubHttpMessageHandler(responseMessages, onRequest), disposeHandler: true);
    }

    public HttpClient CreateClient(string name) => _client;

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly IReadOnlyList<ResponseTemplate> _responseTemplates;
        private readonly Action<HttpRequestMessage, string?>? _onRequest;
        private int _requestCount;

        public StubHttpMessageHandler(
            IReadOnlyList<HttpResponseMessage> responseMessages,
            Action<HttpRequestMessage, string?>? onRequest)
        {
            if (responseMessages.Count == 0)
            {
                throw new ArgumentException("At least one response template is required.", nameof(responseMessages));
            }

            _responseTemplates = responseMessages
                .Select(ResponseTemplate.From)
                .ToList();
            _onRequest = onRequest;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var requestBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            _onRequest?.Invoke(request, requestBody);

            var templateIndex = Math.Min(_requestCount, _responseTemplates.Count - 1);
            _requestCount++;
            return _responseTemplates[templateIndex].ToHttpResponseMessage();
        }

        private sealed record ResponseTemplate(HttpStatusCode StatusCode, string? ReasonPhrase, string? Body)
        {
            public static ResponseTemplate From(HttpResponseMessage response)
            {
                var body = response.Content is null
                    ? null
                    : response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                return new ResponseTemplate(response.StatusCode, response.ReasonPhrase, body);
            }

            public HttpResponseMessage ToHttpResponseMessage()
            {
                var response = new HttpResponseMessage(StatusCode)
                {
                    ReasonPhrase = ReasonPhrase
                };

                if (Body is not null)
                {
                    response.Content = new StringContent(Body, Encoding.UTF8, "application/json");
                }

                return response;
            }
        }
    }
}
