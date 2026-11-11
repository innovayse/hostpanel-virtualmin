# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0]

### Added

- The first version of the Virtualmin provisioning plugin, built on `Hostpanel.Sdk` 3.5.0. It implements `IProvisioningPanelPlugin`: create, suspend, unsuspend, terminate, change package, change password, usage, connection test and account listing through the panel's remote API, reached only through the host's `IPanelTransport`.
- Single sign on is answered as not supported, because the remote API cannot start a session for another user.
- The tests run the SDK's `ProvisioningContract` checks against a fake panel.
- Marketplace listing: tags in `plugin.json`, a cover and three screenshots in `screenshots/` shipped in the package, with their editable SVG sources in `design/`.
- The plugin icon, the cover and the screenshots show the official Virtualmin logo, unaltered.
