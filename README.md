# Hostpanel Checkout.com plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

**Configuration.** The settings are listed below. For how payment gateways are set up and how online payments are confirmed, see the [payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) in the Hostpanel documentation.

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. Clients pay an invoice on Checkout.com's own
hosted payments page; the plugin reports the payment's state to the host, refunds a paid payment on request, keeps cards for renewals and reports a lost charge-back. It is an external plugin: a separate .NET class
library that references only the published `Hostpanel.Sdk` package.

- Plugin id: `checkoutcom`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Host: Hostpanel **0.12.0** or later (`minHostVersion`), the first host release that ships `Hostpanel.Sdk` 3.19.0. The manifest names the package in `sdkPackageVersion` (`3.19.0`).
- Target: `net8.0`.
- API: Checkout.com hosted payments, payments and refunds, on `https://api.sandbox.checkout.com` (sandbox) and `https://api.checkout.com` (production), each optionally behind the account prefix of its environment (see Settings).
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Host operation | Checkout.com API | Notes |
|---|---|---|
| Start a payment | `POST /hosted-payments` | One hosted payments page with the amount as the host's whole number of minor units, the currency, the order number as `reference` and in `metadata`, a description (the invoice text, else the order number), the return address as `success_url`, `cancel_url` and `failure_url`, the billing country of the client when the host knows one, else the billing country of the settings, and the page language as `locale` (see below). The payment is asked to be captured at once (`capture: true`). The e-mail address of the payer goes as `customer.email` when the host knows one and it can be sent as it is. The payment method lists of the settings go as `allow_payment_methods` and `disabled_payment_methods` when they name any. The processing channel is sent only when it is set. The payer is redirected to the `redirect` link. Only a `checkout.com` address is ever returned to the host. The return address must be an absolute `https` address and the amount must be above zero. The language of the host's instruction is sent as the `locale` of the page when Checkout.com has a page in it (Arabic, Danish, German, Greek, English, Spanish, Finnish, French, Hindi, Indonesian, Italian, Japanese, Malay, Norwegian Bokmal, Dutch, Portuguese, Swedish, Thai and Vietnamese); any other language, such as Russian or Armenian, and Chinese, which Checkout.com offers in three variants, sends no locale, so the page is in its default language, English (`en-GB`). |
| Read the status | `GET /hosted-payments/{id}`, then `GET /payments/{payment_id}` | The page is read first. `Payment Pending` and any unknown page status are `Pending`, `Expired` is `Declined`. When the page says `Payment Received` and names a payment, the payment is read. `Captured`, `Paid`, `Partially Refunded` and `Refunded` are `Paid`, with the payment id as transaction id and the amount and currency, which the host compares with the invoice, but only when the answer checks out: the page and the payment are the ones that were asked for, the currency is one the plugin knows, and the amount is a whole number above zero (a fraction, an exponent, a text or a value too large for 64 bits is never rounded and never read). Anything else that says paid is `Pending` and logs a warning, so it credits nothing. `Declined`, `Canceled`, `Expired` and `Voided` are `Declined`; every other status is `Pending`. A status word must equal the spelling Checkout.com documents, case included (`Payment Received`, `Partially Refunded`); the spellings are written out in one table, not derived from the names in the code. Nothing else matches, so a different case (`captured`, `PAID`), a list such as `Voided,Pending`, a word without its spaces or one spelt out letter by letter never reads as a status. The raw status handed to the host is cut to 64 characters. A page id Checkout.com does not know is declined, unless the key of the other environment is saved and knows it: then the plugin raises a mode mismatch refusal, because the page was made in the other environment. Every other refusal (401, 403, 422), a rate limit (429), an outage (5xx), a timeout and an answer that is too large or from another host are raised, never read as a state, so the host asks again. A payment the page names but Checkout.com does not know is raised too. |
| Refund | `GET` page, `GET` payment, `GET /payments/{id}/actions`, then `POST /payments/{id}/refunds` | Full or partial, only for a payment that was paid. A page Checkout.com does not know under the key of the mode but knows under the other mode's key is refused as a mode mismatch, as it is when the status is read, and one it knows in neither mode is refused as an unknown page. The host's refund id becomes the `Cko-Idempotency-Key` and the `reference` of the refund, digested whole into 46 characters. A retry first reads the total refunded of the payment, which must be a whole number of at least zero or nothing is sent, then looks the reference up among the approved refund actions and answers the id of the refund found, so it cannot refund twice even after Checkout.com has forgotten the idempotency key (it keeps one for 72 hours by default). When the total refunded minus what the host recorded already covers the amount and no refund carries the reference, a retry cannot be told from a new refund and nothing is sent. The answer must name a refund action, or the refund is refused. A payment that was authorized and never captured has nothing to refund: a refund of all of it is `POST /payments/{id}/voids` instead, with the same id as the idempotency key and the reference, and a retry finds the void by its reference (the payment then reads `Voided`). A part of an uncaptured payment is refused as not paid. The overload without a host refund id is refused with `NotSupportedException`, because a retry of it could refund twice; the host calls the other one. |

Stored cards and charge-backs are described under "Stored cards" and "Charge-backs" below.

Test Connection: the plugin implements `IPluginStatus`. It reads the settings a payment needs, then asks for a hosted payments page that cannot exist with the saved key of the mode. A 404 means the key works (healthy), a 401 or 403 means Checkout.com rejected it, and a missing or unusable setting is named. The detail holds the environment and never a key or a body.

There is no cancel operation: a hosted payments page nobody pays lapses on Checkout.com's side without a call, so the plugin does not implement `IPaymentCancelPlugin`.

Failures are typed. A call that fails raises `CheckoutComApiException` (kind: timeout, transport, unreadable answer, answer too large, answer from another address, not found, rate limited for 429, server error for 5xx, refused for every other failure status; the message holds the operation, the kind, the HTTP status and a short error type of lower case letters, digits and underscores, up to 64 characters, and nothing else, and the exception keeps no inner exception, so a network error never shows up in a printed exception). An answer is read only up to 1 MiB, whatever its status, and only when it comes from the host that was called: the host's HTTP client follows redirects on its own, so the plugin checks the final address of every answer and refuses one that ended elsewhere or over plain http. A refusal the plugin makes itself raises `CheckoutComRefusalException` (kind: mode mismatch, not paid, no payment on the page, page unknown, answer for another resource, refunded total unreadable, retry ambiguous, missing page, foreign redirect, missing refund id). The refund request carries the idempotency header only when the header is accepted; a refund id that cannot be a header value stops the refund before anything is sent.

Amounts: the host's minor units are sent as they are. The currency list is limited to the two-decimal currencies and the whole-unit yen and won, where the host's minor unit and Checkout.com's are the same.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `mode` | select: `sandbox`, `production` | yes | Which environment and which secret key are used. An empty value means sandbox; any other value is refused, so a typo cannot reach real money. |
| `sandbox_secret_key` | secret | for sandbox mode | The sandbox secret key, starting with `sk_sbox_`. Stored encrypted by the host and never logged. |
| `production_secret_key` | secret | for production mode | The production secret key, starting with `sk_` and not `sk_sbox_`. A key that does not belong to the active mode is refused before any call, and so is a public key. |
| `currency` | select (32 currencies) | yes | The one currency the plugin charges in. The host offers Checkout.com only for invoices in this currency. While the saved currency is one the plugin cannot charge in, the gateway reports an empty currency code that matches no invoice (it never throws while the host lists gateways), and a payment is refused with a message naming the setting. |
| `sandbox_account_prefix` | text | no | The first eight characters of the sandbox client ID without `cli_`, in lower case. Checkout.com gives each account its own address, `https://{prefix}.api.sandbox.checkout.com`. Lower case letters and digits only (up to 32); anything else is refused before any call. |
| `production_account_prefix` | text | no | The same for production, `https://{prefix}.api.checkout.com`. The sandbox and production prefixes differ, so each environment has its own setting, and only the prefix of the active environment is read. |
| `processing_channel_id` | text | no | Sent as `processing_channel_id` with every payment page. It must be `pc_` followed by lower case letters and digits (64 characters at most), or it is refused before any call. |
| `allowed_payment_methods` | text | no | The ids of the payment methods the page may offer, lower case and separated by commas, for example `card,applepay`. Sent as `allow_payment_methods`. Empty means the methods of the account. An id is 1 to 32 lower case letters, digits or underscores, and a list names 32 at most; anything else is refused before any call. |
| `disabled_payment_methods` | text | no | The ids of the payment methods the page must not offer, in the same form. Sent as `disabled_payment_methods`. |
| `billing_country` | text | yes | A two letter country code sent as the billing country for a client the host knows no country for. A client with a country on file is sent with that country. Checkout.com asks for a country when a page is created, so there is no payment without one, which is why the setting is required. Some payment methods only work with one country, so pick the country of most of your clients. |

The key of the inactive mode may stay empty, but when it is saved the plugin uses it for one extra look, to tell a page made in the other environment from one that does not exist. A key is trimmed before it is used. A page that belongs to another Checkout.com account answers 404 under this account's key, exactly like a page that never existed, so it reads as declined; check the account prefix and the key if every payment of a working setup suddenly reads as declined.

## Webhook

The plugin has one callback route, `POST /webhook`, for Checkout.com payment events. It never settles a payment: it only asks the host to read the order now (`IPluginHostPaymentApi.RequestOrderReadAsync`), and the host then calls `GetStatusAsync`, which always reads Checkout.com's own state. Without the webhook the host's polling settles the payment as before.

Set it up in the Checkout.com dashboard: create a workflow for the payment events, add a webhook action that posts to the callback address of this plugin's `/webhook` route, choose a key in that action, and save the same key in the `Sandbox webhook key` or `Production webhook key` setting of the mode the workflow belongs to.

- **Signature.** The delivery is accepted only when its `Cko-Signature` header equals the hex HMAC of the raw request body keyed with that key, compared in constant time and whatever the case of the hex digits. Checkout.com's documentation (https://www.checkout.com/docs/developer-resources/event-notifications/receive-webhooks) says "HMAC" without naming the hash; the plugin uses HMAC-SHA256, which is what Checkout.com's samples and every published verifier use. A delivery with no signature or a wrong one is refused with 403 (the SDK does not allow a raw 401) and nothing is read; while no key is saved for the mode the answer is 503, so Checkout.com delivers again once it is.
- **Which order is read.** A payment event (`payment_approved`, `payment_captured`, `payment_declined`, ...) names the order number in `data.reference` but not the hosted payments page (`hpp_...`) the host knows the order by (https://www.checkout.com/docs/developer-resources/webhooks/webhook-event-types/payment_approved). When a page is created the plugin therefore remembers the page id under the order number in its own plugin store (the key is a digest of the order number and the mode; the entry expires after 7 days), and the webhook reads it back. An event for an order number the plugin has no page for (another system's payment, an expired entry, the other mode) and an event that is not a payment event are acknowledged with 200 and nothing is read. A delivery that is repeated is accepted again and asks for the same read, which the host may repeat safely.
- **A full plugin store.** The entry is a hint: when the host's store is full the payment is still created, a warning is logged, and the host's polling settles it.

## Stored cards

The plugin implements `IStoredCredentialPlugin` (manifest capability `storedCredentials`), so the host can charge a renewal without the payer present. Checkout.com's hosted payments page can store the card (`payment_method_configuration.card.store_payment_details`, with the stored card then bound to the customer in `customer.id`), so no page of the plugin's own is needed.

| Host operation | Checkout.com API | Notes |
|---|---|---|
| Find or make the customer | `GET /customers/{email}`, then `POST /customers` | The customer is found by the e-mail address of the client and used only when its metadata `clientReference` is the host's client reference; a customer of the same address that belongs to another client is refused, so two clients never share cards. A client with no usable e-mail address is refused. |
| Begin saving a card | `POST /hosted-payments` | A page with `amount: 0` (a card verification), `customer.id`, `payment_method_configuration.card.store_payment_details: enabled` (the host holds the consent before it asks) and a reference starting `hp-card-` followed by 128 random bits. The payer is redirected to it and returns to the host's return address (`Redirect` mode). |
| Complete saving | `GET /hosted-payments/{id}`, `GET /payments/{id}`, `GET /customers/{id}` | Read-only, so it answers the same card however often it is called. It saves only when the page received a payment whose reference is a card save reference (an ordinary purchase page never stores a card), the payment names a customer and a card, and that card is among the customer's cards. An abandoned page answers `Saved = false`. |
| Charge | `POST /payments` | Only after the card is found among the cards of the customer. `source: { type: id }`, `customer.id`, `payment_type: Unscheduled`, `merchant_initiated: true`, `capture: true`, the host's idempotency key as `Cko-Idempotency-Key` and as `reference`. The payment is read back before it is reported: captured is `Succeeded` with the amount and currency, declined is `Declined`, an authorization that is not captured yet is `Pending`, and an authentication link (https only) is `ActionRequired`. |
| Find a charge | `GET /payments?reference={key}`, then `GET /payments/{id}` | A payment of another reference, or of another customer, is not the charge. |
| List, set default, remove | `GET /customers/{id}`, `PATCH /customers/{id}` (`default`), `DELETE /instruments/{id}` | A card that is not one of the customer's is refused before anything is sent. |

A purchase the payer agreed to store (`PaymentInstruction.SavePaymentMethod` with a customer reference) sends the same `customer.id` and `store_payment_details: enabled` on the purchase page, records `metadata.savePaymentMethod`, and, once the payment is paid, returns the stored card in `GatewayPaymentStatus.SavedMethod`. Every page also asks for 3-D Secure (`3ds.enabled: true`).

## Charge-backs

When a paid payment is read, the plugin lists its disputes (`GET /disputes?payment_id=`). A dispute whose status is `lost`, `accepted` or `arbitration_lost` makes the status `Reversed` (the state added in SDK 3.19.0), with no transaction id and no amount; every other dispute status, including one Checkout.com adds later, leaves the payment paid. A key that may not read disputes (a 4xx answer) leaves the payment paid and logs a warning; a failure that may pass is raised, so the host reads again. Dispute webhook events (`dispute_*`, naming the order in `data.payment_reference`) ask the host to read the order, which is how a lost dispute is noticed without waiting for the next poll.

## Retried payment creation

`POST /hosted-payments` is not among the endpoints for which Checkout.com documents the `Cko-Idempotency-Key` header (https://www.checkout.com/docs/developer-resources/api/idempotency lists `/payment-contexts`, `/payments`, authorizations, cancellations, captures, refunds, voids and `/transfers`), so the plugin sends none when it creates a page. The page id remembered for the order number closes the gap instead: before it creates a page, the plugin reads the page remembered for the order number and, when it still reads `Payment Pending` and carries the same reference, amount and currency, hands the same page to the payer again. A page that has lapsed, was already paid, is unknown to Checkout.com or was made for another amount or currency is not reused and a new page is created. A failed read of the earlier page is raised, not worked around, so no second page is made for an order that may already have one. If the plugin store has no entry (it expired, or was full), a retry creates a new page. Refunds and voids, which Checkout.com does document, are sent under an idempotency key (see Refund above).

## What the Checkout.com documentation confirms, and what is still assumed

The plugin follows Checkout.com's published documentation (the Hosted Payments Page, get payment details, get payment actions, refund and idempotency pages, read in November 2026). Nothing has been run against Checkout.com from this repository, because the tests never reach the network.

Confirmed in the documentation:

- `POST /hosted-payments` answers `id` and `_links.redirect.href`, and `GET /hosted-payments/{id}` answers `status` (`Payment Pending`, `Payment Received`, `Expired`) and `payment_id`, which holds the text `undefined` while no payment was received (the plugin reads it only for `Payment Received`).
- Account hosts are `https://{prefix}.api.checkout.com` and `https://{prefix}.api.sandbox.checkout.com`, the prefix is the first eight characters of the client ID without `cli_`, and the sandbox and production client IDs differ.
- `GET /payments/{id}` answers `status` (for example `Captured`), a whole-number `amount`, `currency` and `balances.total_refunded`.
- `GET /payments/{id}/actions` answers a JSON array of actions with `id`, `type` (for example `Refund`), `amount`, `approved` and `reference`.
- `POST /hosted-payments` takes a `locale` of `ar`, `da-DK`, `de-DE`, `el`, `en-GB`, `es-ES`, `fi-FI`, `fil-PH`, `fr-FR`, `hi-IN`, `id-ID`, `it-IT`, `ja-JP`, `ms-MY`, `nb-NO`, `nl-NL`, `pt-PT`, `sv-SE`, `th-TH`, `vi-VN`, `zh-CN`, `zh-HK` or `zh-TW` (default `en-GB`), and the status words are `Payment Pending`, `Payment Received` and `Expired` for a page, and `Captured`, `Partially Refunded`, `Refunded`, `Voided`, `Declined`, `Canceled`, `Expired` and `Paid` among the payment statuses (all from the published API reference). The plugin never sends `fil-PH`: Filipino has no ISO 639-1 code, which is what the host passes, so it is left out on purpose.
- `POST /payments/{id}/refunds` answers `action_id` and `reference`, and honours `Cko-Idempotency-Key` for 72 hours by default, saving the answer only for a `2xx`; a concurrent request with the same key answers 409, which the plugin raises.

Still assumed:

- A hosted payments page request accepts `capture`, `customer` (`email` or `id`), `allow_payment_methods`, `disabled_payment_methods`, `3ds`, `payment_type` and `payment_method_configuration.card.store_payment_details` (confirmed by the request model of Checkout.com's own .NET SDK and the stored card documentation), and ids such as `card`, `applepay`, `googlepay` and `paypal` are the ones to write.
- A hosted payments page accepts `amount: 0` for a card verification and ends as a payment with the status `Card Verified`, naming the stored card in `source.id` and the customer in `customer.id`. The Flow documentation says a zero amount verifies a card; the hosted page request model allows an amount of zero or more.
- `GET /customers/{email}` finds a customer by its e-mail address (Checkout.com documents the identifier as an id or an e-mail address), a customer keeps the `metadata` it is created with, and `GET /payments?reference=` lists payments by reference.
- A payment with a stored card source (`type: id`), `payment_type: Unscheduled` and `merchant_initiated: true` is accepted without `previous_payment_id`.
- The disputes list `GET /disputes?payment_id=` answers `data` with `status` and `payment_id`, a dispute event names the order in `data.payment_reference`, and the status words are `lost`, `accepted` and `arbitration_lost` for a charge-back that stands.
- `POST /payments/{id}/voids` takes a `reference`, honours `Cko-Idempotency-Key`, answers an `action_id`, and the void shows in the actions list as the type `Void` with the reference; a payment that is only authorized reads `Authorized`.
- A key Checkout.com accepts is answered 404 for a hosted payments page that does not exist, and a key it refuses 401.

- Checkout.com marks `billing` as required on the hosted payments request (the request model of its .NET SDK), so the plugin always sends a country: the country of the client when the host gives a valid two letter code, else the `billing_country` setting, which stays required and is the fallback for a client with no country on file (and for a card save, which has no payer). The setting cannot be removed until the host always knows a country. The payer name, phone, tax number and invoice lines the host can give are not sent: the public documentation read for this release does not list the shape of the products and customer name members on the hosted payments request, and an invoice line total that differs from the amount could be refused.
- The `reference` of a refund shows on its action in the actions list (the documentation shows it on an authorization action), and a reference may hold at least the 46 characters the plugin sends.
- The processing channel id is `pc_` followed by lower case letters and digits. Checkout.com's SDK documents it as `pc_` and 26 word characters; the plugin accepts the wider form and leaves the refusal to Checkout.com.
- A page that belongs to no account of the key answers 404.
- A whole number of minor units is what Checkout.com expects for every currency on the list, with no extra rule for the two-decimal ones or for yen and won.

## Marketplace listing

The cover and three screenshots are in `screenshots/` and ship in the package, each 1600 by 1000 pixels; their editable SVG sources are in `design/`. Only generic example data is shown.

## Brand assets

The plugin icon is the official square Checkout.com app icon, a PNG taken from the Checkout.com website and used unaltered. The cover and the screenshots show the official Checkout.com logo, taken as served from the site header of https://www.checkout.com/ (the inline SVG of the navigation bar, loaded in a headless browser): the version for dark backgrounds on the cover and the hero, scaled only. The Checkout.com name and logo belong to their owner and are used here only to identify the service this plugin connects to; they are not licensed under this repository's license.

## Development

Rules for changing this repository are in [rules/](rules/README.md). Build and test in a container with the repository's `.editorconfig`; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

Releases are made only by a maintainer, as described in [rules/plugin.md](rules/plugin.md).
