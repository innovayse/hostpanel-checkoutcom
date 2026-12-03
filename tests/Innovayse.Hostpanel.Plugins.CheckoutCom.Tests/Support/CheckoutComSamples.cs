using System.Text;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

/// <summary>
/// Synthetic Checkout.com answers and the paths they are served on. No real id, key or payer data appears here.
/// </summary>
internal static class CheckoutComSamples
{
    /// <summary>The page id every sample uses unless a test says otherwise.</summary>
    public const string PageId = "hpp_synthetic_1";

    /// <summary>The payment id every sample uses unless a test says otherwise.</summary>
    public const string PaymentId = "pay_synthetic_1";

    /// <summary>The path hosted payments pages are created at.</summary>
    public const string HostedPaymentsPath = "/hosted-payments";

    /// <summary>The redirect address of a sandbox page, which is on a Checkout.com host.</summary>
    public const string RedirectUrl = "https://pay.sandbox.checkout.com/page/hpp_synthetic_1";

    /// <summary>
    /// A marker that sits in an error body where a secret or payer data could be, to prove it is dropped.
    /// </summary>
    public const string LeakMarker = "leaky_detail_marker";

    /// <summary>Gets the path of one page.</summary>
    /// <param name="id">The page id.</param>
    /// <returns>The path.</returns>
    public static string PagePath(string id = PageId)
    {
        return $"{HostedPaymentsPath}/{id}";
    }

    /// <summary>Gets the path of one payment.</summary>
    /// <param name="id">The payment id.</param>
    /// <returns>The path.</returns>
    public static string PaymentPath(string id = PaymentId)
    {
        return $"/payments/{id}";
    }

    /// <summary>Gets the path of the actions of one payment.</summary>
    /// <param name="id">The payment id.</param>
    /// <returns>The path.</returns>
    public static string ActionsPath(string id = PaymentId)
    {
        return $"/payments/{id}/actions";
    }

    /// <summary>Gets the path of the refunds of one payment.</summary>
    /// <param name="id">The payment id.</param>
    /// <returns>The path.</returns>
    public static string RefundsPath(string id = PaymentId)
    {
        return $"/payments/{id}/refunds";
    }

    /// <summary>Gets the path of the voids of one payment.</summary>
    /// <param name="id">The payment id.</param>
    /// <returns>The path.</returns>
    public static string VoidsPath(string id = PaymentId)
    {
        return $"/payments/{id}/voids";
    }

    /// <summary>Builds the answer of a page create.</summary>
    /// <param name="id">The page id; <see langword="null"/> leaves it out.</param>
    /// <param name="redirect">The redirect address; <see langword="null"/> leaves the link out.</param>
    /// <returns>The JSON body.</returns>
    public static string PageCreated(string? id = PageId, string? redirect = RedirectUrl)
    {
        var idMember = id is null ? string.Empty : $"\"id\": \"{id}\",";
        var links = redirect is null ? "{}" : $"{{ \"redirect\": {{ \"href\": \"{redirect}\" }} }}";
        return $"{{ {idMember} \"reference\": \"INV-1001\", \"_links\": {links} }}";
    }

    /// <summary>Builds the answer of a page read.</summary>
    /// <param name="status">The page status word.</param>
    /// <param name="paymentId">The id of the payment made on the page; <see langword="null"/> leaves it out.</param>
    /// <param name="id">The page id the answer carries.</param>
    /// <returns>The JSON body.</returns>
    public static string Page(string status, string? paymentId = PaymentId, string id = PageId)
    {
        var payment = paymentId is null ? string.Empty : $", \"payment_id\": \"{paymentId}\"";
        return $"{{ \"id\": \"{id}\", \"status\": \"{status}\"{payment} }}";
    }

    /// <summary>
    /// Builds the answer of a page read as the documented get-page response writes it, with the amount, currency,
    /// reference and redirect link (https://www.checkout.com/docs/payments/accept-payments/accept-a-payment-on-a-hosted-page/manage-your-hosted-payments-page).
    /// </summary>
    /// <param name="status">The page status word.</param>
    /// <param name="amountJson">The amount as a raw JSON token.</param>
    /// <param name="currency">The currency code.</param>
    /// <param name="reference">The reference the page was created with.</param>
    /// <param name="id">The page id the answer carries.</param>
    /// <returns>The JSON body.</returns>
    public static string FullPage(
        string status,
        string amountJson = "1050",
        string currency = "EUR",
        string reference = "INV-1001",
        string id = PageId)
    {
        return $"{{ \"id\": \"{id}\", \"status\": \"{status}\", \"amount\": {amountJson}, "
            + $"\"currency\": \"{currency}\", \"reference\": \"{reference}\", "
            + $"\"_links\": {{ \"redirect\": {{ \"href\": \"{RedirectUrl}\" }} }} }}";
    }

    /// <summary>Builds the answer of a payment read.</summary>
    /// <param name="status">The payment status word.</param>
    /// <param name="amountJson">
    /// The amount as a raw JSON token, so a test can send a fraction, a string or nothing; <see langword="null"/>
    /// leaves the amount out of the answer.
    /// </param>
    /// <param name="currency">The currency code; <see langword="null"/> leaves it out.</param>
    /// <param name="refundedJson">
    /// The total refunded as a raw JSON token; <see langword="null"/> leaves the balances out.
    /// </param>
    /// <param name="id">The payment id the answer carries.</param>
    /// <returns>The JSON body.</returns>
    public static string Payment(
        string status,
        string? amountJson = "2500",
        string? currency = "EUR",
        string? refundedJson = "0",
        string id = PaymentId)
    {
        var members = new StringBuilder($"\"id\": \"{id}\", \"status\": \"{status}\"");
        if (amountJson is not null)
        {
            members.Append($", \"amount\": {amountJson}");
        }

        if (currency is not null)
        {
            members.Append($", \"currency\": \"{currency}\"");
        }

        if (refundedJson is not null)
        {
            members.Append($", \"balances\": {{ \"total_refunded\": {refundedJson} }}");
        }

        return $"{{ {members} }}";
    }

    /// <summary>The customer id every sample uses unless a test says otherwise.</summary>
    public const string CustomerId = "cus_synthetic_1";

    /// <summary>The stored card id every sample uses unless a test says otherwise.</summary>
    public const string CardId = "src_synthetic_1";

    /// <summary>The host's reference of the client every sample uses.</summary>
    public const string ClientReference = "client-77";

    /// <summary>The e-mail address of the client every sample uses.</summary>
    public const string ClientEmail = "payer@example.org";

    /// <summary>The path of the payments collection.</summary>
    public const string PaymentsPath = "/payments";

    /// <summary>The path of the customers collection.</summary>
    public const string CustomersPath = "/customers";

    /// <summary>The path of the disputes list.</summary>
    public const string DisputesPath = "/disputes";

    /// <summary>
    /// Gets the path of one customer the way the request reaches the fake: escaped by the plugin and then normalized by
    /// the address parser, so a test names the route the same way the fake sees it.
    /// </summary>
    /// <param name="id">The customer id or e-mail address.</param>
    /// <returns>The path.</returns>
    public static string CustomerPath(string id = CustomerId)
    {
        return new Uri("https://api.sandbox.checkout.com/customers/" + Uri.EscapeDataString(id)).AbsolutePath;
    }

    /// <summary>Gets the path of one stored card.</summary>
    /// <param name="id">The instrument id.</param>
    /// <returns>The path.</returns>
    public static string InstrumentPath(string id = CardId)
    {
        return $"/instruments/{id}";
    }

    /// <summary>Builds a customer answer with cards stored for it.</summary>
    /// <param name="clientReference">The client reference in the metadata; <see langword="null"/> leaves it out.</param>
    /// <param name="defaultId">The id of the default card; <see langword="null"/> leaves it out.</param>
    /// <param name="cardIds">The ids of the cards stored for the customer.</param>
    /// <returns>The JSON body.</returns>
    public static string Customer(string? clientReference, string? defaultId, params string[] cardIds)
    {
        var cards = string.Join(
            ", ",
            cardIds.Select(id => $"{{ \"id\": \"{id}\", \"type\": \"card\", \"scheme\": \"Visa\", "
                + "\"last4\": \"4242\", \"expiry_month\": 12, \"expiry_year\": 2031 }"));
        var metadata = clientReference is null ? string.Empty : $", \"metadata\": {{ \"clientReference\": \"{clientReference}\" }}";
        var defaultMember = defaultId is null ? string.Empty : $", \"default\": \"{defaultId}\"";
        return $"{{ \"id\": \"{CustomerId}\"{defaultMember}{metadata}, \"instruments\": [{cards}] }}";
    }

    /// <summary>Builds the answer of a payment made with a stored card.</summary>
    /// <param name="status">The payment status word.</param>
    /// <param name="approved">Whether the payment was approved.</param>
    /// <param name="redirect">The authentication address; <see langword="null"/> leaves the link out.</param>
    /// <returns>The JSON body.</returns>
    public static string Charge(string status, bool approved = true, string? redirect = null)
    {
        var links = redirect is null ? string.Empty : $", \"_links\": {{ \"redirect\": {{ \"href\": \"{redirect}\" }} }}";
        return $"{{ \"id\": \"{PaymentId}\", \"approved\": {(approved ? "true" : "false")}, \"status\": \"{status}\"{links} }}";
    }

    /// <summary>Builds a payment answer that carries a reference, a customer and a stored card.</summary>
    /// <param name="status">The payment status word.</param>
    /// <param name="reference">The reference of the payment.</param>
    /// <param name="saveRequested">Whether the metadata records the request to store the card.</param>
    /// <returns>The JSON body.</returns>
    public static string CardPayment(string status, string reference, bool saveRequested = false)
    {
        var metadata = saveRequested ? ", \"metadata\": { \"savePaymentMethod\": true }" : string.Empty;
        return $"{{ \"id\": \"{PaymentId}\", \"status\": \"{status}\", \"amount\": 2500, \"currency\": \"EUR\", "
            + $"\"reference\": \"{reference}\", \"customer\": {{ \"id\": \"{CustomerId}\" }}, "
            + $"\"source\": {{ \"id\": \"{CardId}\", \"type\": \"card\", \"scheme\": \"Visa\", \"last4\": \"4242\", "
            + $"\"expiry_month\": 12, \"expiry_year\": 2031 }}{metadata} }}";
    }

    /// <summary>Builds the disputes list answer.</summary>
    /// <param name="statuses">The status of each dispute.</param>
    /// <returns>The JSON body.</returns>
    public static string Disputes(params string[] statuses)
    {
        var items = string.Join(
            ", ",
            statuses.Select((status, i) => $"{{ \"id\": \"dsp_{i}\", \"status\": \"{status}\", \"payment_id\": \"{PaymentId}\" }}"));
        return $"{{ \"data\": [{items}] }}";
    }

    /// <summary>Pads a JSON body with trailing white space to an exact length in bytes.</summary>
    /// <param name="json">The body; ASCII only, so that its length in characters is its length in bytes.</param>
    /// <param name="length">The length to reach; not shorter than the body.</param>
    /// <returns>The padded body, which is still the same JSON.</returns>
    public static string PadTo(string json, int length)
    {
        return json + new string(' ', length - json.Length);
    }

    /// <summary>Builds one action of the actions list.</summary>
    /// <param name="id">The action id.</param>
    /// <param name="type">The action type word.</param>
    /// <param name="reference">The reference of the action.</param>
    /// <param name="approved">Whether the action was approved.</param>
    /// <returns>The JSON object.</returns>
    public static string Action(string id, string type, string? reference, bool approved = true)
    {
        var referenceMember = reference is null ? string.Empty : $", \"reference\": \"{reference}\"";
        var approval = approved ? "true" : "false";
        return $"{{ \"id\": \"{id}\", \"type\": \"{type}\", \"approved\": {approval}{referenceMember} }}";
    }

    /// <summary>Builds the actions list answer.</summary>
    /// <param name="actions">
    /// The actions, each from <see cref="Action(string, string, string?, bool)"/> or the text <c>null</c>.
    /// </param>
    /// <returns>The JSON array.</returns>
    public static string Actions(params string[] actions)
    {
        return "[" + string.Join(", ", actions) + "]";
    }

    /// <summary>Builds the answer of a refund request.</summary>
    /// <param name="actionId">The refund action id; <see langword="null"/> leaves it out.</param>
    /// <returns>The JSON body.</returns>
    public static string Refund(string? actionId = "act_synthetic_refund")
    {
        return actionId is null ? "{}" : $"{{ \"action_id\": \"{actionId}\", \"reference\": \"ignored\" }}";
    }

    /// <summary>Builds the answer of a void request.</summary>
    /// <param name="actionId">The void action id; <see langword="null"/> leaves it out.</param>
    /// <returns>The JSON body.</returns>
    public static string Void(string? actionId = "act_synthetic_void")
    {
        return actionId is null ? "{}" : $"{{ \"action_id\": \"{actionId}\", \"reference\": \"ignored\" }}";
    }

    /// <summary>
    /// Builds an error body whose request id and error codes carry a marker, so a test can prove that nothing but the
    /// error type is ever reported.
    /// </summary>
    /// <param name="errorType">The error type.</param>
    /// <returns>The JSON body.</returns>
    public static string Error(string errorType = "request_invalid")
    {
        return $"{{ \"request_id\": \"req_synthetic\", \"error_type\": \"{errorType}\", " +
            $"\"error_codes\": [\"{LeakMarker}\"] }}";
    }
}
