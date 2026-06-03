using System.Net;

namespace Refunds.Tests.Fakes;

/// <summary>
/// A scriptable <see cref="HttpMessageHandler"/> for contract-testing the Adyen gateway
/// without real HTTP. Enqueue responses (or exceptions) in order; the handler records each
/// request's URI, body, and Idempotency-Key for assertions.
/// </summary>
public sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage>> _responses = new();

    public List<Uri?> RequestUris { get; } = [];
    public List<string?> Bodies { get; } = [];
    public List<string?> IdempotencyKeys { get; } = [];
    public List<string?> ApiKeys { get; } = [];

    public int RequestCount => RequestUris.Count;

    public void EnqueueJson(HttpStatusCode status, string json)
    {
        _responses.Enqueue(() => new HttpResponseMessage(status)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        });
    }

    public void EnqueueThrow(Exception exception) =>
        _responses.Enqueue(() => throw exception);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestUris.Add(request.RequestUri);
        Bodies.Add(request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        IdempotencyKeys.Add(request.Headers.TryGetValues("Idempotency-Key", out var idem) ? idem.FirstOrDefault() : null);
        ApiKeys.Add(request.Headers.TryGetValues("x-API-key", out var key) ? key.FirstOrDefault() : null);

        if (_responses.Count == 0)
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json"),
            };
        }

        return _responses.Dequeue()();
    }

    protected override void Dispose(bool disposing)
    {
        while (_responses.Count > 0)
        {
            // nothing to dispose for the factories; drain to be tidy
            _responses.Dequeue();
        }

        base.Dispose(disposing);
    }
}
