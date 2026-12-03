using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application;

/// <summary>
/// Keeps cards at Checkout.com for the host's clients and charges them later without the payer present. A card is
/// stored by a hosted page that takes no money, which the payer is sent to and returns from. Every card the host names
/// is first found among the cards of the customer it names, so one client's customer reference never reaches another
/// client's card. A charge is read back from Checkout.com before it is reported, so the host is told what the payment
/// really is, and it is found again by its idempotency key, which is the reference of the payment.
/// </summary>
internal sealed class CheckoutComStoredCredentials
{
    /// <summary>The client to ask with.</summary>
    private readonly ICheckoutComApi _client;

    /// <summary>The currency the plugin is set to charge in.</summary>
    private readonly CheckoutComCurrency _currency;

    /// <summary>The account settings that go into a page request.</summary>
    private readonly CheckoutComPageSettings _settings;

    /// <summary>Logger for the warnings written when an answer does not check out.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the stored credentials.</summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="currency">The currency the plugin is set to charge in.</param>
    /// <param name="settings">The account settings that go into a page request.</param>
    /// <param name="logger">Logger for the warnings written when an answer does not check out.</param>
    public CheckoutComStoredCredentials(
        ICheckoutComApi client,
        CheckoutComCurrency currency,
        CheckoutComPageSettings settings,
        ILogger logger)
    {
        _client = client;
        _currency = currency;
        _settings = settings;
        _logger = logger;
    }

    /// <summary>
    /// Finds the customer made for a client, or makes it. The customer is found by the e-mail address and used only
    /// when its metadata names this client, so two clients who share an address never share cards.
    /// </summary>
    /// <param name="context">The client reference and contact details.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The customer reference.</returns>
    /// <exception cref="CheckoutComRefusalException">
    /// The host sent no usable address, the address belongs to another client, or Checkout.com named no customer.
    /// </exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task<CredentialCustomerResult> EnsureCustomerAsync(CredentialCustomerContext context, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(context.ClientReference);
        var email = CheckoutComPayerEmails.Normalize(context.Email)
            ?? throw new CheckoutComRefusalException(
                CheckoutComRefusalKind.CustomerEmailMissing,
                "Checkout.com: a card cannot be stored for a client with no usable e-mail address.");
        var existing = await _client.GetCustomerAsync(email, ct);
        if (existing is null)
        {
            try
            {
                var created = await _client.CreateCustomerAsync(email, context.Name, context.ClientReference, ct);
                return new CredentialCustomerResult(created is { Length: > 0 }
                    ? created
                    : throw new CheckoutComRefusalException(
                        CheckoutComRefusalKind.MissingCustomer,
                        "Checkout.com: the answer names no customer."));
            }
            catch (CheckoutComApiException ex) when (ex.Kind == CheckoutComFailureKind.Refused)
            {
                // A second call for the same client may have made the customer between the read and the create; the
                // customer is read again, and anything else that is found there is judged below.
                existing = await _client.GetCustomerAsync(email, ct);
                if (existing is null)
                {
                    throw;
                }
            }
        }

        if (!string.Equals(existing.ClientReference, context.ClientReference, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(existing.Id))
        {
            throw new CheckoutComRefusalException(
                CheckoutComRefusalKind.CustomerOfAnotherClient,
                "Checkout.com: the customer with this e-mail address does not belong to this client.");
        }

        return new CredentialCustomerResult(existing.Id);
    }

    /// <summary>Opens the page the payer stores a card on.</summary>
    /// <param name="context">The customer and the address the payer returns to.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The session, which sends the payer to the page.</returns>
    /// <exception cref="ArgumentException">The return address is not an absolute https address.</exception>
    /// <exception cref="CheckoutComRefusalException">Checkout.com named no page or a page that is not its own.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<SaveMethodSession> BeginSaveMethodAsync(SaveMethodContext context, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(context.CustomerRef);

        // https only: the payer is sent back to this address, so it must not travel in clear.
        if (!Uri.TryCreate(context.ReturnUrl, UriKind.Absolute, out var returnUri)
            || returnUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The return URL must be an absolute https address.", nameof(context));
        }

        var page = await _client.CreateCardSavePageAsync(
            context.CustomerRef, CheckoutComCardSaves.NewReference(), context.ReturnUrl, _currency, _settings, ct);
        if (string.IsNullOrEmpty(page.Id) || string.IsNullOrEmpty(page.RedirectUrl))
        {
            throw new CheckoutComRefusalException(
                CheckoutComRefusalKind.MissingPage,
                "Checkout.com: the answer names no payment page or no address to send the payer to.");
        }

        if (!CheckoutComHosts.IsCheckoutHttpsUrl(page.RedirectUrl))
        {
            throw new CheckoutComRefusalException(
                CheckoutComRefusalKind.ForeignRedirect,
                "Checkout.com: the answer names an address to send the payer to that is not Checkout.com's own.");
        }

        return new SaveMethodSession(page.Id, SaveMethodMode.Redirect, null, page.RedirectUrl);
    }

    /// <summary>
    /// Reads what the payer did on the page and which card Checkout.com stored. It only reads, so it answers the same
    /// card however often it is called. A page nobody finished, or one that did not store a card, saves nothing.
    /// </summary>
    /// <param name="sessionId">The id of the page, from the session.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The stored card, or <c>Saved = false</c>.</returns>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task<SavedMethodResult> CompleteSaveMethodAsync(string sessionId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        var page = await _client.GetPaymentPageAsync(sessionId, ct);
        if (page is null
            || !page.IsFor(sessionId)
            || CheckoutComStatusWords.Parse(page.Status, CheckoutComPageStatus.Unknown) != CheckoutComPageStatus.PaymentReceived
            || string.IsNullOrEmpty(page.PaymentId))
        {
            return NotSaved();
        }

        var payment = await _client.GetPaymentAsync(page.PaymentId, ct);
        var status = CheckoutComStatusWords.Parse(payment.Status, CheckoutComPaymentStatus.Unknown);
        var verified = status == CheckoutComPaymentStatus.CardVerified
            || status == CheckoutComPaymentStatus.Authorized
            || CheckoutComPaymentStates.IsPaid(status);

        // The reference proves the payment is the one a card save made, not an ordinary purchase whose page id was
        // handed to this call.
        if (!payment.IsFor(page.PaymentId)
            || !verified
            || !CheckoutComCardSaves.IsCardSave(payment.Reference)
            || string.IsNullOrEmpty(payment.CustomerId)
            || payment.Source is null)
        {
            return NotSaved();
        }

        var customer = await _client.GetCustomerAsync(payment.CustomerId, ct);
        if (customer is null || !customer.IsFor(payment.CustomerId) || customer.Find(payment.Source.Id) is not { } card)
        {
            return NotSaved();
        }

        return new SavedMethodResult(true, ToSavedMethod(card, customer.DefaultInstrumentId));
    }

    /// <summary>Charges a stored card without the payer present.</summary>
    /// <param name="instruction">The customer, the card, the amount, the invoice and the idempotency key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How the charge ended.</returns>
    /// <exception cref="ArgumentException">The currency is not the one the plugin charges in.</exception>
    /// <exception cref="CheckoutComRefusalException">
    /// The card is not one of the customer's, or the answer is not for the payment that was made.
    /// </exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task<StoredChargeResult> ChargeAsync(StoredChargeInstruction instruction, CancellationToken ct)
    {
        if (!string.Equals(instruction.Currency, _currency.Numeric, StringComparison.Ordinal))
        {
            throw new ArgumentException("The currency is not the one this plugin charges in.", nameof(instruction));
        }

        await RequireCardOfCustomerAsync(instruction.CustomerRef, instruction.MethodRef, ct);
        var charge = await _client.CreateChargeAsync(
            instruction.CustomerRef,
            instruction.MethodRef,
            instruction.AmountMinor,
            _currency,
            instruction.IdempotencyKey,
            instruction.InvoiceReference,
            instruction.ReturnUrl,
            _settings.ProcessingChannelId,
            ct);
        if (string.IsNullOrEmpty(charge.PaymentId))
        {
            throw new CheckoutComRefusalException(
                CheckoutComRefusalKind.ChargeUnreadable,
                "Checkout.com: the answer to the charge names no payment.");
        }

        if (charge.RedirectUrl is not null)
        {
            if (!Uri.TryCreate(charge.RedirectUrl, UriKind.Absolute, out var action) || action.Scheme != Uri.UriSchemeHttps)
            {
                throw new CheckoutComRefusalException(
                    CheckoutComRefusalKind.ForeignAuthenticationAddress,
                    "Checkout.com: the address to authenticate the payer at is not an https address.");
            }

            return new StoredChargeResult(StoredChargeOutcome.ActionRequired, null, null, null, charge.RedirectUrl);
        }

        var payment = await _client.GetPaymentAsync(charge.PaymentId, ct);
        if (!string.Equals(payment.Reference, instruction.IdempotencyKey, StringComparison.Ordinal))
        {
            throw new CheckoutComRefusalException(
                CheckoutComRefusalKind.ChargeUnreadable,
                "Checkout.com: the payment read back is not the payment that was made.");
        }

        return ToChargeResult(CheckoutComPaymentStatusMapper.Map(payment, charge.PaymentId, _logger));
    }

    /// <summary>
    /// Answers whether an idempotency key ever charged. The payment is found by its reference, which is the key, and it
    /// is used only when it belongs to the customer asked about.
    /// </summary>
    /// <param name="customerRef">The customer the charge was made for.</param>
    /// <param name="idempotencyKey">The key the charge was made with.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The lookup.</returns>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<StoredChargeLookup> FindChargeAsync(string customerRef, string idempotencyKey, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerRef);
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        var found = await _client.FindPaymentsByReferenceAsync(idempotencyKey, ct);

        // An answer for another reference or another customer is not the charge; a payment that names no customer is
        // kept, because the key is unique per attempt and the list does not always carry the customer.
        var match = found.FirstOrDefault(p =>
            string.Equals(p.Reference, idempotencyKey, StringComparison.Ordinal)
            && !string.IsNullOrEmpty(p.Id)
            && (p.CustomerId is null || string.Equals(p.CustomerId, customerRef, StringComparison.Ordinal)));
        if (match?.Id is null)
        {
            return new StoredChargeLookup(false, null, null, null, null, null);
        }

        var payment = await _client.GetPaymentAsync(match.Id, ct);
        var result = ToChargeResult(CheckoutComPaymentStatusMapper.Map(payment, match.Id, _logger));
        return new StoredChargeLookup(
            true, result.Outcome, result.TransactionId, result.AmountMinor, result.Currency, null);
    }

    /// <summary>Lists the cards stored for a customer.</summary>
    /// <param name="customerRef">The customer reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The cards, the default one flagged; empty for a customer Checkout.com does not know.</returns>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<IReadOnlyList<SavedMethod>> ListMethodsAsync(string customerRef, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerRef);
        var customer = await _client.GetCustomerAsync(customerRef, ct);
        if (customer is null || !customer.IsFor(customerRef))
        {
            return [];
        }

        return customer.Instruments.Select(card => ToSavedMethod(card, customer.DefaultInstrumentId)).ToList();
    }

    /// <summary>Makes a stored card the default of its customer.</summary>
    /// <param name="customerRef">The customer reference.</param>
    /// <param name="methodRef">The card.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the default is set.</returns>
    /// <exception cref="CheckoutComRefusalException">The card is not one of the customer's.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task SetDefaultMethodAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        await RequireCardOfCustomerAsync(customerRef, methodRef, ct);
        await _client.SetDefaultInstrumentAsync(customerRef, methodRef, ct);
    }

    /// <summary>Removes a stored card.</summary>
    /// <param name="customerRef">The customer reference.</param>
    /// <param name="methodRef">The card.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the card is removed.</returns>
    /// <exception cref="CheckoutComRefusalException">The card is not one of the customer's.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task RemoveMethodAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        await RequireCardOfCustomerAsync(customerRef, methodRef, ct);
        await _client.DeleteInstrumentAsync(methodRef, ct);
    }

    /// <summary>Builds the answer for a session that stored no card.</summary>
    /// <returns>A result with <c>Saved = false</c>.</returns>
    private static SavedMethodResult NotSaved()
    {
        return new SavedMethodResult(false, null);
    }

    /// <summary>Turns a stored card into the host's saved method.</summary>
    /// <param name="card">The card.</param>
    /// <param name="defaultInstrumentId">The id of the customer's default card, or <see langword="null"/>.</param>
    /// <returns>The saved method.</returns>
    internal static SavedMethod ToSavedMethod(CheckoutComInstrument card, string? defaultInstrumentId)
    {
        return new SavedMethod(
            card.Id,
            card.Scheme,
            card.Last4,
            card.ExpiryMonth,
            card.ExpiryYear,
            string.Equals(card.Id, defaultInstrumentId, StringComparison.Ordinal));
    }

    /// <summary>
    /// Turns the mapped state of a payment into the outcome of a charge. Only a paid payment is a success, a declined
    /// one is final, and everything else is not settled yet and is resolved later by the lookup.
    /// </summary>
    /// <param name="status">The mapped status of the payment.</param>
    /// <returns>The result.</returns>
    private static StoredChargeResult ToChargeResult(GatewayPaymentStatus status)
    {
        return status.State switch
        {
            GatewayPaymentState.Paid => new StoredChargeResult(
                StoredChargeOutcome.Succeeded, status.TransactionId, status.AmountMinor, status.Currency, null),
            GatewayPaymentState.Declined => new StoredChargeResult(StoredChargeOutcome.Declined, null, null, null, null),
            _ => new StoredChargeResult(StoredChargeOutcome.Pending, null, null, null, null),
        };
    }

    /// <summary>Checks that a card is stored for the customer, before it is changed, removed or charged.</summary>
    /// <param name="customerRef">The customer reference.</param>
    /// <param name="methodRef">The card.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the card is found.</returns>
    /// <exception cref="CheckoutComRefusalException">The customer is unknown or the card is not one of its cards.</exception>
    private async Task RequireCardOfCustomerAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerRef);
        ArgumentException.ThrowIfNullOrWhiteSpace(methodRef);
        var customer = await _client.GetCustomerAsync(customerRef, ct);
        if (customer is null || !customer.IsFor(customerRef) || customer.Find(methodRef) is null)
        {
            throw new CheckoutComRefusalException(
                CheckoutComRefusalKind.CardNotOfCustomer,
                "Checkout.com: the card is not stored for this customer.");
        }
    }
}
