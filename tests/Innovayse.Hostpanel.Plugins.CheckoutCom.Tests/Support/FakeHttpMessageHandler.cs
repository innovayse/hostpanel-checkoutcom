using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

/// <summary>
/// The fake Checkout.com: answers canned JSON per method and path and records every request. A route with several
/// replies answers them in order and repeats the last one; a request to a route nobody set up fails the test loudly.
/// </summary>
internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    /// <summary>The queued replies per <c>METHOD path</c> route.</summary>
    private readonly Dictionary<string, Queue<FakeReply>> _routes = new();

    /// <summary>The replies a route gives when no reply was set up for it by <see cref="Reply"/> or <see cref="ReplyWith"/>.</summary>
    private readonly Dictionary<string, FakeReply> _fallbacks = new();

    /// <summary>Gets every request received, in order.</summary>
    public List<RecordedRequest> Requests { get; } = new();

    /// <summary>Sets up the reply a route gives; later calls for the same route add to its sequence.</summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route, without the query.</param>
    /// <param name="status">The status to answer.</param>
    /// <param name="body">The JSON body to answer.</param>
    /// <param name="apiKey">
    /// The secret key the reply is for; <see langword="null"/> answers a call made with any key.
    /// </param>
    public void Reply(HttpMethod method, string path, HttpStatusCode status, string body, string? apiKey = null)
    {
        Enqueue(method, path, apiKey, new FakeReply(status, body));
    }

    /// <summary>
    /// Sets up the reply a route gives only when a test set up none for it, so a test that does set one up always wins.
    /// </summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route, without the query.</param>
    /// <param name="status">The status to answer.</param>
    /// <param name="body">The JSON body to answer.</param>
    public void Fallback(HttpMethod method, string path, HttpStatusCode status, string body)
    {
        _fallbacks[RouteKey(method, path, null)] = new FakeReply(status, body);
    }

    /// <summary>Sets up a route with a reply that is more than a status and a body.</summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route, without the query.</param>
    /// <param name="reply">The reply, given to a call made with any key.</param>
    public void ReplyWith(HttpMethod method, string path, FakeReply reply)
    {
        Enqueue(method, path, null, reply);
    }

    /// <summary>Adds a reply to the sequence of a route.</summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route.</param>
    /// <param name="apiKey">The secret key the reply is for, or <see langword="null"/> for any.</param>
    /// <param name="reply">The reply.</param>
    private void Enqueue(HttpMethod method, string path, string? apiKey, FakeReply reply)
    {
        var key = RouteKey(method, path, apiKey is null ? null : "Bearer " + apiKey);
        if (!_routes.TryGetValue(key, out var queue))
        {
            queue = new Queue<FakeReply>();
            _routes[key] = queue;
        }

        queue.Enqueue(reply);
    }

    /// <summary>Builds the key a route is stored under.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The absolute path.</param>
    /// <param name="authorization">
    /// The <c>Authorization</c> header value the route is specific to, or <see langword="null"/> for any.
    /// </param>
    /// <returns>The key.</returns>
    private static string RouteKey(HttpMethod method, string path, string? authorization)
    {
        return authorization is null ? $"{method} {path}" : $"{method} {path} {authorization}";
    }

    /// <summary>Builds the body of a canned reply.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>A body that breaks when read, one that announces no length, or a plain sized one.</returns>
    private static HttpContent BuildContent(FakeReply reply)
    {
        if (reply.BodyReadFails)
        {
            return new StreamContent(new FailingReadStream());
        }

        return reply.AnnouncesLength
            ? new StringContent(reply.Body, Encoding.UTF8, "application/json")
            : new UnsizedContent(reply.Body);
    }

    /// <summary>Answers a request from the canned routes and records it.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The canned response.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var contentHeaders = request.Content?.Headers ?? Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>();
        var headers = request.Headers.Concat(contentHeaders)
            .ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new RecordedRequest(request.Method, uri.Host, uri.AbsolutePath, uri.Query, headers, body));

        headers.TryGetValue("Authorization", out var authorization);
        var key = RouteKey(request.Method, uri.AbsolutePath, authorization);
        var anyKey = RouteKey(request.Method, uri.AbsolutePath, null);
        FakeReply reply;
        if (_routes.TryGetValue(key, out var queue) || _routes.TryGetValue(anyKey, out queue))
        {
            reply = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        }
        else if (!_fallbacks.TryGetValue(anyKey, out reply!))
        {
            throw new InvalidOperationException($"The fake Checkout.com has no reply for {key}.");
        }

        return new HttpResponseMessage(reply.Status)
        {
            Content = BuildContent(reply),

            // The client of the host fills in the request an answer belongs to; a fake has to do the same.
            RequestMessage = reply.KnowsItsRequest
                ? new HttpRequestMessage(request.Method, reply.FinalUri ?? uri)
                : null,
        };
    }
}
