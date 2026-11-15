using System.Net.Http.Headers;

namespace Alarm112.Web;

/// <summary>
/// Attaches the player bearer token to every outgoing API call. Requests that
/// already carry their own Authorization header are left untouched, and calls
/// made before sign-in stay anonymous so the demo session keeps working.
/// </summary>
public sealed class PlayerAuthMessageHandler(PlayerAuthState state) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (request.Headers.Authorization is null && state.IsAuthenticated)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", state.AccessToken);

        return base.SendAsync(request, cancellationToken);
    }
}
