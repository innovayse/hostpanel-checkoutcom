# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.5.0]

### Added

- Stored cards for renewals: the plugin implements `IStoredCredentialPlugin` (capability `storedCredentials`). A card is stored by a hosted page that takes no money and is bound to a Checkout.com customer, or by a purchase the payer agreed to store (the stored card then comes back in the paid status). A renewal is a merchant initiated payment with the stored card, idempotent on the host's key and found again by it. A card is only listed, changed, removed or charged after it is found among the cards of the customer the host names, and a customer is never shared between clients: the e-mail address is matched to the client reference in the customer's metadata.
- A paid payment whose dispute was lost is reported as `Reversed`, a state of SDK 3.19.0. The webhook also reacts to `dispute_*` events, which ask the host to read the order.
- Every page asks for 3-D Secure (`3ds.enabled`).

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.19.0, the manifest names it in `sdkPackageVersion`, and `minHostVersion` is 0.12.0, the first host release that ships it.
- The README's list of unverified assumptions is rechecked against Checkout.com's request model: the billing requirement is confirmed, the capture assumption is dropped because every page sends `capture: true`, and the new calls are listed.

## [1.4.0]

### Added

- A `/webhook` callback route for Checkout.com payment events. A delivery is accepted only when its `Cko-Signature`
  (the hex HMAC-SHA256 of the raw body, keyed with the new per-mode `sandbox_webhook_secret` or
  `production_webhook_secret`) matches, compared in constant time. It never settles a payment: it only asks the host to
  read the order, so a payer who finished is seen at once.
- The plugin remembers, in its own store, which hosted payments page it created for each order number, for the webhook
  to name the order and for a retried creation.

### Changed

- A retried creation for an order number whose page still accepts a payment of the same amount and currency returns
  that page instead of creating a second one; a lapsed page, or a changed amount, creates a new page.

## [1.3.2]

### Fixed

- `minHostVersion` is now 0.10.0, the first host release that ships Hostpanel.Sdk 3.11.0. The marketplace refuses a
  package whose minimum host is older than that, so the earlier value of 0.8.0 could not be published.

## [1.3.1]

### Changed

- The listing icon is now the brand's official square app icon instead of a wide wordmark, so it stays readable at small sizes and on dark backgrounds.

## [1.3.0]

### Changed

- The billing country sent with a payment is now the country of the client, `PaymentInstruction.BillingCountry`, when the host knows one and it is two letters. The `billing_country` setting is only the fallback for a client the host knows no country for, so it stays required and its label and help in English, Russian and Armenian now say so. A client country that is not two letters is ignored and the setting is used.

### Not changed

- Refunds still find the payment through the payment page. The refund instruction carries the payment id but not the order number, so the plugin cannot prove that a payment read by that id belongs to the order being refunded.
- The payer name, phone, tax number and invoice lines are not sent, and the plugin has no webhook yet. The public documentation read for this release does not confirm those fields on the hosted payments request, nor the webhook event fields the plugin would rely on.

## [1.2.0]

### Changed

- `minHostVersion` is now 0.8.0, the first host release that ships `Hostpanel.Sdk` 3.11.0. The plugin no longer overrides the old `RefundAsync(string, long, CancellationToken)`, which only the SDK 3.11.0 gives a default body. On a host with an older SDK that member is abstract, so the plugin would fail to load.
- The plugin is built on `Hostpanel.Sdk` 3.11.0.
- The overload of `RefundAsync` that carries no refund id is no longer overridden. The SDK's default refuses it with `NotSupportedException`, as the plugin did, so the behaviour for the host is the same.
- Checkout.com takes a whole number of minor units, as the host does, so the plugin has no minor unit table or decimal text conversion to replace with the SDK's `PluginMoney`. The list of currencies it offers stays in the plugin.

## [1.1.0]

The version in `plugin.json` and the project is 1.1.0. The plugin is still built against `Hostpanel.Sdk` 3.7.0.

### Added

- The payment page asks for capture explicitly (`capture: true`), so an account whose default is to authorize only never leaves a payment authorized and unpaid.
- The e-mail address of the payer, `PaymentInstruction.PayerEmail`, goes to Checkout.com as `customer.email` when the host knows one and the address can be sent as it is. A missing or odd address is left out, never cut.
- Payment method control: the new `allowed_payment_methods` and `disabled_payment_methods` settings are comma separated lists of the lower case ids Checkout.com uses, sent as `allow_payment_methods` and `disabled_payment_methods`. A list that holds something that is not an id is refused before any call, naming the setting.
- Voids. A payment that was authorized and never captured has nothing to refund, so a refund of all of it is made with `POST /payments/{id}/voids` under the host's refund id, which is the idempotency key and the reference of the void. A retry finds the void by its reference and answers it. A part of an uncaptured payment is still refused.
- `IPluginStatus`: the Test Connection button reads a page that cannot exist with the saved key. A 404 means the key works, a 401 or 403 means Checkout.com rejected it, and a missing or unusable setting is reported by name. The detail never holds a key or a body.

### Changed

- The failure exceptions live in one layer, `Domain/Exceptions`: `CheckoutComApiException` moved there from `Infrastructure/Exceptions`, `CheckoutComRefusalException` moved there from `Domain`, and `CheckoutComFailureKind` moved to `Domain/Enums`. An architecture test keeps every exception of the plugin in that namespace.
- The labels of the mode select are locale keys in English, Russian and Armenian.
- `rules/plugin.md` states that the manifest `sdkVersion` is the manifest format version the host accepts and not the version of the SDK package.

## [1.0.1]

### Changed

- Built on `Hostpanel.Sdk` 3.7.0.
- The HTTP steps go through the SDK `PluginHttp`: the bounded read of an answer, the check of where it came from, the 30 second deadline on the injected clock and the wrapping of a refused or dropped connection. The plugin's own copies of these steps are removed. The plugin keeps its own error type, to which every fault is mapped in one place. The warning for a call that could not be reached now names the fault, `Transport`, instead of the exception type.
- The tests use the SDK `PluginHttpContract` to check that the client does not follow a redirect.

## [1.0.0]

The first release; the version in `plugin.json` and the project is 1.0.0, and the release tag is `v1.0.0`.

### Added

- Checkout.com payment gateway plugin published by Innovayse, built against `Hostpanel.Sdk` 3.5.0, manifest version 2.
- Payments through Checkout.com's hosted payments page. The payer is redirected only to a `checkout.com` address, and the return address must be an absolute `https` address.
- A status read that follows the page to the payment made on it. A payment is `Paid` only when Checkout.com says the money was taken and the answer checks out: it is the payment the page names, its currency is one the plugin knows and its amount is a positive whole number of minor units. Anything else that says paid is `Pending` and logs a warning. Amounts are never rounded and never wrap. A status word matches one documented spelling exactly, case included, from one table, so a comma list never reads as the status its numbers add up to, and the raw status handed to the host is cut to 64 characters.
- Only a page Checkout.com does not know is `Declined`, apart from the final statuses of Checkout.com itself. Every refusal, outage and timeout is raised, so the host asks again.
- Full and partial refunds of a paid payment, safe to retry: the host's refund id is the `Cko-Idempotency-Key` and the reference of the refund, a retry looks the reference up among the payment's actions, and a refund is not sent when the total refunded cannot be read or already covers it with no earlier refund to answer. The overload without a host refund id is refused.
- Typed failures: `CheckoutComApiException` carries a kind (timeout, transport, unreadable answer, answer too large, answer from another address, not found, rate limited, server error, refused) and keeps no inner exception and `CheckoutComRefusalException` carries a kind for every refusal the plugin makes itself. The error type in a message is bounded to 64 characters of lower case letters, digits and underscores. The 30 second timeout of a call runs on a `TimeProvider`.
- The account prefix is one setting per environment, `sandbox_account_prefix` and `production_account_prefix`. An earlier draft had a single `account_prefix`; it was replaced before this first release, so no installation holds it and nothing reads it.
- Typed settings: mode, sandbox and production secret keys (secrets, trimmed and checked against the mode before any call), currency, the account prefix of each environment, the processing channel (checked to be a `pc_` id) and the billing country, which is required, with English, Russian and Armenian texts. The currency code never throws while the host lists gateways.
- A page unknown under the key of the mode but known under the key of the other mode is raised as a mode mismatch, on a refund as well as on a status read. An unusable key or account prefix of the other mode means no look is made.
- Answers are read up to 1 MiB and only from the host that was called; the refund idempotency header is added with validation.
- The language of the payment instruction is sent as the `locale` of the page when Checkout.com has a page in it; other languages keep the default page.
- No webhook and no external origin: the SDK gives a callback no way to settle a payment, so settlement is the host's polling of the status.
- The plugin icon, the cover and the screenshots show the official Checkout.com logo, taken unaltered from the site header of checkout.com (only a role and a title are added to the icon, which keeps the site's own width and class). The cover and screenshots are in `screenshots/`, with their SVG sources in `design/`, shipped in the package.
- Unit tests over a fake HTTP handler, a layer architecture test, the house rules in `rules/`, `ci.yml` and a signed `release.yml`.
