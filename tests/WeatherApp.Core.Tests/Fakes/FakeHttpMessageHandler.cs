using System.Net;
using System.Text;

namespace WeatherApp.Core.Tests.Fakes;

/// <summary>
/// Stands in for the network: records each request and answers with whatever the test configures.
/// </summary>
public sealed class FakeHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    /// <summary>Answers every request with 200 OK and the given JSON body.</summary>
    public static FakeHttpMessageHandler Json(string json) =>
        Status(HttpStatusCode.OK, json);

    public static FakeHttpMessageHandler Status(HttpStatusCode status, string body = "") =>
        Sequence(() => Response(status, body));

    public static FakeHttpMessageHandler Throws(Exception exception) =>
        Sequence(() => throw exception);

    /// <summary>
    /// Answers each request with the next response in turn; the last one repeats.
    /// A response that throws simulates a network failure.
    /// </summary>
    public static FakeHttpMessageHandler Sequence(params Func<HttpResponseMessage>[] responses)
    {
        var requestCount = 0;
        return new((_, _) =>
        {
            var nextResponse = responses[Math.Min(requestCount++, responses.Length - 1)];
            try
            {
                return Task.FromResult(nextResponse());
            }
            catch (Exception ex)
            {
                return Task.FromException<HttpResponseMessage>(ex);
            }
        });
    }

    /// <summary>Never answers until the request is canceled, like a server that hangs.</summary>
    public static FakeHttpMessageHandler Hangs() =>
        new(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new UnreachableException();
        });

    public static HttpResponseMessage Response(HttpStatusCode status, string body = "") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    /// <summary>An HttpClient over this handler, with the base address the app's clients expect.</summary>
    public HttpClient CreateClient(string baseAddress) =>
        new(this) { BaseAddress = new Uri(baseAddress) };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return respond(request, cancellationToken);
    }
}
