# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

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
