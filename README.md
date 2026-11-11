# Hostpanel Virtualmin plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Discord](https://discord.gg/NfqTkyTgD)

A provisioning plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. It lets the
host create, suspend, change and remove hosting accounts on servers that run the Virtualmin control panel, through the
panel's remote API. It is an external plugin: a separate .NET class library that references only the published
`Hostpanel.Sdk` package and reaches the panel only through the host's `IPanelTransport`.

- Plugin id: `virtualmin`, type `Provisioning`, capability `provisioningPanel`, server module `virtualmin`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.5.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

The plugin implements `IProvisioningPanelPlugin`. An account is a top-level virtual server; its reference is the domain name.

| Host operation | Remote API program | Notes |
|---|---|---|
| Create | `create-domain` | Idempotent on the user name: an account the panel already holds for that user is answered as already existing, with its domain. The plan is checked against `list-plans` first (a plan name in another case is sent as the panel spells it). The plan's features and limits are applied. The client's e-mail address and name are sent when the host has them. |
| Suspend | `disable-domain` | The reason is sent as the disable reason. A server that is already disabled is a success without a call. |
| Unsuspend | `enable-domain` | A server that is already enabled is a success without a call. |
| Terminate | `delete-domain` | A server that is already gone is answered as already applied, never as not found. |
| Change package | `modify-domain` with the plan | The new plan's limits are applied. An account already on the plan is a success without a call. |
| Change password | `modify-domain` with the password | Sets the owner's password. |
| Single sign on | none | Always answered as not supported, see below. |
| Usage | `list-domains` (multi-line) | Disk used and quota, traffic used and quota, in bytes. A figure the panel does not state or states as unlimited is absent. |
| Test connection | `list-domains` | Connects and counts the top-level accounts. Wrong credentials, an unreachable address and missing settings are different answers. |
| List accounts | `list-domains` (multi-line) | One page with every top-level account: reference, domain, status, plan and the panel's login address. |

Every call is a form POST to `/virtual-server/remote.cgi` with HTTP basic authentication and `json=1`, so no argument and no
password is ever in an address. The plugin reads each account before it changes it, which is what makes a repeat after a lost
answer end in the same state. When a change is refused, it reads the account again, because the change may have been made
anyway.

## Server settings

The plugin has no settings of its own. The server record in Hostpanel supplies everything:

| Server field | Meaning for this plugin |
|---|---|
| Host name | The name the panel's web interface answers on; the address is built from it, so the certificate is checked against it. |
| Port | The web interface port. Empty means `10000`. |
| Use SSL | HTTPS when on, plain HTTP when off. |
| Username | The panel user that makes the calls, normally the master administrator. |
| API token | That user's password. |

## Single sign on

The remote API signs in as the panel's administrator and has no call that starts a session for another user, and the plugin
does not hold the account owner's password. A link that signs the client in therefore cannot be issued honestly, so
`CreateSsoLinkAsync` answers `NotSupported` and the host falls back to its login address (the account's `ControlPanelUrl`,
which is the panel's login page).

## Install

1. Download the signed ZIP from the plugin marketplace and check it against the `.sha256` file.
2. Add the public key of the release to the host (`PluginSigning__OperatorKeys__0__KeyId` and
   `PluginSigning__OperatorKeys__0__PublicKey`).
3. In Hostpanel open Settings, Plugin Manager, Install Plugin and upload the ZIP. Restart from the banner.
4. Open Integrations, enable the Virtualmin plugin, and add a server with the module Virtualmin.

## Development

```bash
dotnet restore Innovayse.Hostpanel.Plugins.Virtualmin.sln
dotnet build Innovayse.Hostpanel.Plugins.Virtualmin.sln -c Release
dotnet test Innovayse.Hostpanel.Plugins.Virtualmin.sln -c Release
```

The tests run the real plugin against a fake panel that is only an HTTP handler: it keeps accounts in memory, answers the
remote API in its JSON shape and enforces the panel's own rules (a second disable is an error, a short password is refused).
They need no network and no credentials. They also run the SDK's `ProvisioningContract` checks for idempotent create, suspend,
unsuspend, terminate, change package and change password, unknown accounts, the connection test, a complete listing and
secrets that stay hidden.

Layout:

```
src/Innovayse.Hostpanel.Plugins.Virtualmin/
  Domain/            commands, replies, domain records, name rules, refusal reasons, typed failures
  Application/       VirtualminPanelPlugin (the entry point), the writing and reading operations, Interfaces/IVirtualminApi (the port)
  Infrastructure/    VirtualminApiClient, program names, Dtos/ (the panel's JSON)
  plugin.json        the manifest shipped in the package
  assets/icon.svg    the plugin icon named by "icon" in plugin.json (plain SVG, no script or external reference)
screenshots/virtualmin-cover.webp   the cover image the marketplace shows (WebP, at most 2 MiB), shipped in the package with the other screenshots
design/                             the editable SVG source of every image in screenshots/ (not packaged)
tests/Innovayse.Hostpanel.Plugins.Virtualmin.Tests/   mirrors src/, plus Architecture/ and Support/
rules/                                                the house rules for this repository (start with rules/README.md)
.github/workflows/                                    ci.yml, release.yml
```

See `CONTRIBUTING.md` and `rules/`. In short: XML documentation on every type and member including private ones and tests,
braces on every block, one type per file, closed value sets are enums, and a secret is never logged or put in an exception
message.

## Signing and release

The package is signed with an Ed25519 key that belongs to Innovayse. The private key exists only as a secret of the protected
`release` environment of this repository; it is never in the repository, in a log or on a branch workflow.
[rules/plugin.md](rules/plugin.md) describes the steps: bump the version in the project file and in `plugin.json`, add a
`CHANGELOG.md` section, merge to `main` with a green `ci.yml`, push the tag `vX.Y.Z`, and approve the `release` environment.

## Assumptions to verify against a real server

The behaviour below follows the panel's published remote API and has been tested only against the fake panel. Confirm it on a
Virtualmin server before the first release:

- `remote.cgi` reads the program, `json` and the arguments from a POST body as it does from a query string, and an argument
  with an empty value is read as a switch.
- A `list-domains` that matches nothing answers success with no `data` member, not a failure.
- The labels of the multi-line listing are `Plan name`, `Disabled`, `Server block quota`, `Server quota used`,
  `Bandwidth limit` and `Bandwidth usage` (all in `Domain/VirtualminFields.cs`); quota is counted in 1 KB blocks and traffic in
  bytes (`Domain/VirtualminDomainReader.cs`); `Disabled` is present only for a disabled server.
- `create-domain` accepts `limits-from-plan` and `default-features`, and `modify-domain` accepts `apply-plan` to change the
  plan and apply its limits.
- The words in an error text that tell a rejected password, user name, domain or limit apart
  (`Domain/VirtualminRefusals.cs`). A text with none of them is reported as the other reason.
- The connection test reports no panel version: the plugin does not read one.

## Security

- The panel password is the server's API token: it is held by the host encrypted, masked in every printed record, and never
  logged or put in an exception message. A password the panel echoes in an error text is masked before it is logged.
- The panel's error text and answers are never returned to the host: a refusal carries a reason only.
- Domain and user names are checked before anything is sent.
- Report vulnerabilities privately to Innovayse; do not open a public issue with credentials in it.
