using System.Net;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

/// <summary>One canned answer of the fake Checkout.com.</summary>
/// <param name="Status">The HTTP status to answer.</param>
/// <param name="Body">The JSON body to answer.</param>
/// <param name="FinalUri">
/// The address the answer says it came from, as after a redirect, or <see langword="null"/> for the address that was
/// called.
/// </param>
/// <param name="AnnouncesLength">
/// Whether the answer announces the length of its body; <see langword="false"/> answers like a chunked body.
/// </param>
/// <param name="KnowsItsRequest">
/// Whether the answer says which request it answers; <see langword="false"/> leaves that out.
/// </param>
internal sealed record FakeReply(
    HttpStatusCode Status,
    string Body,
    Uri? FinalUri = null,
    bool AnnouncesLength = true,
    bool KnowsItsRequest = true);
