# Hostpanel Checkout.com plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

**Configuration.** The settings are listed below. For how payment gateways are set up and how online payments are confirmed, see the [payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) in the Hostpanel documentation.

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. Clients pay an invoice on Checkout.com's own
hosted payments page; the plugin reports the payment's state to the host and refunds a paid payment on request. It is an external plugin: a separate .NET class
library that references only the published `Hostpanel.Sdk` package.

- Plugin id: `checkoutcom`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.5.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- API: Checkout.com hosted payments, payments and refunds, on `https://api.sandbox.checkout.com` (sandbox) and `https://api.checkout.com` (production), each optionally behind the account prefix below.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Host operation | Checkout.com API | Notes |
|---|---|---|
| Start a payment | `POST /hosted-payments` | One hosted payments page with the amount as the host's whole number of minor units, the currency, the order number as `reference` and in `metadata`, a description (the invoice text, else the order number) and the return address as `success_url`, `cancel_url` and `failure_url`. The processing channel and the billing country are sent only when they are set. The payer is redirected to the `redirect` link. Only a `checkout.com` address is ever returned to the host. The return address must be an absolute `https` address and the amount must be above zero. |
| Read the status | `GET /hosted-payments/{id}`, then `GET /payments/{payment_id}` | The page is read first. `Payment Pending` and any unknown page status are `Pending`, `Expired` is `Declined`. When the page says `Payment Received` and names a payment, the payment is read. `Captured`, `Paid`, `Partially Refunded` and `Refunded` are `Paid`, with the payment id as transaction id and the amount and currency, which the host compares with the invoice, but only when the answer checks out: the page and the payment are the ones that were asked for, the currency is one the plugin knows, and the amount is a whole number above zero (a fraction, an exponent, a text or a value too large for 64 bits is never rounded and never read). Anything else that says paid is `Pending` and logs a warning, so it credits nothing. `Declined`, `Canceled`, `Expired` and `Voided` are `Declined`; every other status is `Pending`. A page id Checkout.com does not know is declined, unless the key of the other environment is saved and knows it: then the plugin raises a clear mode mismatch error, because the page was made in the other environment. Every other refusal (401, 403, 422, 429), an outage and a timeout are raised, never read as a state, so the host asks again. A payment the page names but Checkout.com does not know is raised too. |
| Refund | `GET` page, `GET` payment, `GET /payments/{id}/actions`, then `POST /payments/{id}/refunds` | Full or partial, only for a payment that was paid. The host's refund id becomes the `Cko-Idempotency-Key` and the `reference` of the refund, digested whole into 46 characters. A retry first reads the total refunded of the payment, which must be a whole number of at least zero or nothing is sent, then looks the reference up among the approved refund actions and answers the id of the refund found, so it cannot refund twice even after Checkout.com has forgotten the idempotency key. When the total refunded minus what the host recorded already covers the amount and no refund carries the reference, a retry cannot be told from a new refund and nothing is sent. The answer must name a refund action, or the refund is a failure. The overload without a host refund id sends a new key and reference on every call and looks nothing up. |

There is no cancel operation: a hosted payments page nobody pays lapses on Checkout.com's side without a call, so the plugin does not implement `IPaymentCancelPlugin`.

Amounts: the host's minor units are sent as they are. The currency list is limited to the two-decimal currencies and the whole-unit yen and won, where the host's minor unit and Checkout.com's are the same.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `mode` | select: `sandbox`, `production` | yes | Which environment and which secret key are used. An empty value means sandbox; any other value is refused, so a typo cannot reach real money. |
| `sandbox_secret_key` | secret | for sandbox mode | The sandbox secret key, starting with `sk_sbox_`. Stored encrypted by the host and never logged. |
| `production_secret_key` | secret | for production mode | The production secret key, starting with `sk_` and not `sk_sbox_`. A key that does not belong to the active mode is refused before any call, and so is a public key. |
| `currency` | select (32 currencies) | yes | The one currency the plugin charges in. The host offers Checkout.com only for invoices in this currency. |
| `account_prefix` | text | no | The prefix of the account's API address, lower case letters and digits only (up to 32). When set, the API host is `{prefix}.api.sandbox.checkout.com` or `{prefix}.api.checkout.com`. Anything else is refused before any call. |
| `processing_channel_id` | text | no | Sent as `processing_channel_id` with every payment page. |
| `billing_country` | text | no | A two letter country code, sent as the billing country of every payment page. Anything else is refused before any call. |

The key of the inactive mode may stay empty, but when it is saved the plugin uses it for one extra look, to tell a page made in the other environment from one that does not exist. A key is trimmed before it is used.

## No webhook

The plugin has no webhook route and declares no external origin. The SDK gives a callback no way to settle a payment, so such an endpoint would only cost a call to Checkout.com for every anonymous request and change nothing. Payments settle through `GetStatusAsync`, which the host's reconciliation polls and which always reads Checkout.com's own state.

## Assumptions to verify in the sandbox

These follow Checkout.com's published API as understood when the plugin was written and have not been run against Checkout.com from this repository, because the tests never reach the network:

- `POST /hosted-payments` answers `id` and `_links.redirect.href`, and `GET /hosted-payments/{id}` answers `status` (`Payment Pending`, `Payment Received`, `Expired`) and, once paid, `payment_id`.
- The hosted payments page may require `billing.address.country`; when the create call is refused for want of it, set the billing country setting.
- An account with more than one processing channel may require `processing_channel_id` on the create call.
- `GET /payments/{id}` answers `status`, `currency`, an `amount` that is a whole number of minor units and `balances.total_refunded`.
- `GET /payments/{id}/actions` answers a JSON array whose refund actions carry `type` `Refund`, the `reference` the refund was made under and `approved`.
- `POST /payments/{id}/refunds` accepts a `reference` of 46 characters (the limit is taken to be 50), honours `Cko-Idempotency-Key` for a day, and answers `action_id`.
- The sandbox and production secret keys start with `sk_sbox_` and `sk_` respectively, and an account prefix, when the account has one, is the same for both environments.
- A whole number of minor units is what Checkout.com expects for every currency on the list, with no extra rule for the two-decimal ones or for yen and won.
- A payment page that is paid reaches `Captured` without a separate capture call, as it does when capture is left at its default.
- The hosted page and the redirect link are on `checkout.com` hosts, and a page id Checkout.com does not know answers 404.

## Marketplace listing

The cover and three screenshots are in `screenshots/` and ship in the package, each 1600 by 1000 pixels; their editable SVG sources are in `design/`. Only generic example data is shown.

## Brand assets

This repository does not contain the Checkout.com logo. Checkout.com offers its logos only in a media kit that its newsroom page, https://www.checkout.com/newsroom ("Download the media kit"), hands out behind a request form; no public brand page with a direct download was found. Rather than draw a lookalike, the plugin icon is a neutral payment card glyph and the cover and screenshots show the name as plain text. When a maintainer has the official logo from the media kit, it replaces `src/Innovayse.Hostpanel.Plugins.CheckoutCom/assets/icon.svg` unaltered (only a role and a title are added), the design sources in `design/` and the images in `screenshots/` are rebuilt with it, and this section names the source. The Checkout.com name belongs to its owner and is used here only to identify the service this plugin connects to; it is not licensed under this repository's license.

## Development

Rules for changing this repository are in [rules/](rules/README.md). Build and test in a container with the repository's `.editorconfig`; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

Releases are made only by a maintainer, as described in [rules/plugin.md](rules/plugin.md).
