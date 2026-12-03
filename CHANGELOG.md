# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.3.0] - 2026-12-03

### Added

- Built on Hostpanel.Sdk 3.19.0; the minimum host version is now 0.12.0, the first Hostpanel release that ships it, and the manifest names the SDK package version.
- Product options. A create and a package change read three per product choices the host stores: `diskQuotaMb` and `bandwidthMb` set the disk and traffic quota over the plan's (`modify-domain --quota` and `--bw`, sent only when the account does not already have the value, and again after a plan change, which resets them), and `letsEncrypt` set to `true` asks the panel for a Let's Encrypt certificate with renewal after a create (`generate-letsencrypt-cert --renew --check-first`; a refusal, for a domain that does not resolve yet, does not undo the account). An unusable value is refused before the panel is touched.
- `IProvisioningPanelAccountPlugin`: one account is read by its reference, with the capability `provisioningPanelAccount`.
- `IProvisioningPanelAccountRulesPlugin`: a user name and a domain are checked against the plugin's rules before an account is saved, with the capability `provisioningPanelAccountRules`.

### Changed

- Suspend, unsuspend, terminate and change password no longer read the account before the call: they send it, and read the account only when the panel refuses, which is what decides between already applied, not found and a real refusal. A first call is one request cheaper, and a repeat still ends in the same state.

## [1.2.3] - 2026-11-25

### Fixed

- The minimum host version is now 0.10.0, the first Hostpanel release that ships Hostpanel.Sdk 3.11.0, which this plugin is built on. The marketplace refused the package with a lower minimum, because an older host would be offered a package it cannot load.

## [1.2.2] - 2026-11-25

### Changed

- The listing icon is now the brand's official square app icon instead of a wide wordmark, so it stays readable at small sizes and on dark backgrounds.

## [1.2.1] - 2026-11-25

### Fixed

- A Virtualmin that does not have the `create-login-link` program answers the remote API's unknown program sentence. The
  plugin used to take that for an answer that is not the remote API's and fail the call. It now answers the single sign on
  with "not supported", so the host shows the login address instead of an error.

### Changed

- The README cites the program's documentation and records the lifetime of the link: one hour by default, from the
  program's own help text in the panel's source. The plugin does not pass `--lifetime`, because the documentation page does
  not list it and an older Virtualmin would refuse it. Whether a link works once is not stated and is listed under the
  assumptions to verify.
- `minHostVersion` is now 0.9.0. The 1.2.0 entry named 0.8.0, but that host ships Hostpanel.Sdk 3.10.0, and a host refuses a
  plugin built on a newer SDK than its own, so 0.9.0 is the first host release that can load this plugin.

## [1.2.0] - 2026-11-21

### Added

- Package listing: the plugin implements `IProvisioningPanelPackagesPlugin` and declares the `provisioningPanelPackages`
  capability. It reads the panel's `list-plans` program and lists one package per plan name with the disk quota (scaled
  from 1 KB blocks to bytes) and the mailbox, database and sub-server limits the plan states. The traffic limit is not
  reported, because the plan listing states no unit for it, and the inode limit is not reported, because the panel has
  no such figure.
- Usage: the mailbox, database and sub-server limits of an account are reported with the disk and traffic figures. The
  counts in use and the inode figures are not in the panel's listing and stay absent.

### Changed

- A reseller is refused instead of being created or listed as an ordinary account. A create or a listing for the
  reseller level answers refused for another reason and sends nothing to the panel.
- The server address is built by the shared `PanelServerAddress` helper of the SDK, and the plugin's own port check, host
  name check and address builder are gone. A host name or a port the helper does not accept still gives no endpoint.
- The plan listing is read and parsed in one place, which the plan lookup of a create and a package change shares with the
  package listing. The reading of a figure moved to one shared class used for servers and plans.
- The plugin is built on `Hostpanel.Sdk` 3.11.0, and `minHostVersion` is 0.8.0, the first host on that SDK. A host on an
  older SDK has no shared address helper and no package listing.
- A deep link target in a sign on request is documented as ignored: the landing link is returned and a one time link is
  never extended with a path. A test pins it.

## [1.1.0] - 2026-11-20

### Added

- Single sign on: the plugin asks the panel's `create-login-link` program for a link that signs a browser in as the
  owner of the account, and passes the link on only when it leads to the panel it reached itself. It was answered as not
  supported before, on the belief that the remote API had no such call.
- Login details: the plugin implements `IProvisioningPanelLoginPlugin` and declares the `provisioningPanelLogin`
  capability. The client is shown the owner's user name, the domain, the server's address and the panel's sign-in
  address.
- The connection test reports the panel's version, read from the `host` section of the `info` program. A panel without
  that program is still connected, with no version.

### Changed

- A names-only listing whose answer has no `output` member is raised as a malformed answer. It was read as a panel with
  no accounts, so the connection test and the account listing reported nothing instead of a broken answer.
- The account listing is paged. It reads the names of every top-level server (a small answer) and then the details of
  one page of 100 by domain name, and the cursor is the last name of the page. A server whose full listing passed 16 MB
  could not be listed or tested before. The connection test counts accounts from the names alone.
- The plugin is built on `Hostpanel.Sdk` 3.10.0, because the login details contract came with 3.9.0.
- `minHostVersion` is 0.7.0 (it was 0.4.0). The plugin calls `IPanelTransport.CreateClient(PanelServerConnection)`,
  which needs SDK 3.7.0 and so a host of 0.5.0 or later, and it declares a capability only a host of 0.7.0 accepts. A
  test pins the value.
- The README now states which labels and programs were checked against the panel's source and documentation, which
  panel user the plugin expects and why a limited user is not supported yet, and keeps only what is still unverified on a
  live server.


## [1.0.1] - 2026-11-12

### Changed

- HTTP 401 and 403 now mean wrong credentials: the connection test answers authentication failed and an operation fails
  instead of being refused. An access-denied refusal is answered only when the panel says the user may not run remote commands.
  A server record the plugin cannot use is refused for another reason.
- The answer body is read under a deadline and a declared length over the limit is refused before reading.
- A plan name matches exactly first, then ignoring case only when one plan fits. A malformed listing entry fails the call.
- A connection fault is wrapped without its detail, an answer from another host is refused before it is read, and the logged
  error text is never cut inside a surrogate pair.
- A password change looks the account up before it judges the password.
- The plugin is built on `Hostpanel.Sdk` 3.7.0, because it calls the new
  `IPanelTransport.CreateClient(PanelServerConnection)`.
- The client of a call is created for its server, so the operator's setting "accept a self signed certificate" now
  works for Virtualmin, which installs with a self signed certificate.
- The client uses `PluginHttp` of the SDK for the send, the bounded and timed read of the body and the check of the
  final host. The hand written body reader, host check, connection fault wrapping and deadline are gone. The wait for
  the headers now has its own deadline of a minute.
- Secrets print as `SecretMask.Text` of the SDK, and the plugin's own mask class is gone.
- Tests run the SDK checks `PluginHttpContract.AssertRedirectIsNotFollowedAsync` and the two
  `PanelTransportContract` self signed checks against a transport double, and cover that a call asks for the client
  of its server.

## [1.0.0]

### Added

- The first version of the Virtualmin provisioning plugin, built on `Hostpanel.Sdk` 3.5.0. It implements `IProvisioningPanelPlugin`: create, suspend, unsuspend, terminate, change package, change password, usage, connection test and account listing through the panel's remote API, reached only through the host's `IPanelTransport`.
- Single sign on is answered as not supported, because the remote API cannot start a session for another user.
- The tests run the SDK's `ProvisioningContract` checks against a fake panel.
- Marketplace listing: tags in `plugin.json`, a cover and three screenshots in `screenshots/` shipped in the package, with their editable SVG sources in `design/`.
- The plugin icon, the cover and the screenshots show the official Virtualmin logo, unaltered.
