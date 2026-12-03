# Hostpanel Virtualmin plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Discord](https://discord.gg/NfqTkyTgD)

A provisioning plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. It lets the
host create, suspend, change and remove hosting accounts on servers that run the Virtualmin control panel, through the
panel's remote API. It is an external plugin: a separate .NET class library that references only the published
`Hostpanel.Sdk` package and reaches the panel only through the host's `IPanelTransport`.

- Plugin id: `virtualmin`, type `Provisioning`, capabilities `provisioningPanel`, `provisioningPanelLogin`, `provisioningPanelPackages`, `provisioningPanelAccount` and `provisioningPanelAccountRules`, server module `virtualmin`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

The plugin implements `IProvisioningPanelPlugin`, `IProvisioningPanelLoginPlugin`, `IProvisioningPanelPackagesPlugin`, `IProvisioningPanelAccountPlugin` (one account read by reference) and `IProvisioningPanelAccountRulesPlugin` (user name and domain checked before an account is saved, with the same rules the create applies; the panel states no name policy of its own through the remote API, so it can still refuse a name this check accepts). An account is a top-level virtual server; its reference is the domain name. Only the ordinary account level is served: a request for a reseller is refused as another reason, and no user account is created or listed in its place.

| Host operation | Remote API program | Notes |
|---|---|---|
| Create | `create-domain` | Idempotent on the user name: an account the panel already holds for that user is answered as already existing, with its domain. The plan is checked against `list-plans` first (a plan name in another case is sent as the panel spells it). The plan's features and limits are applied. The client's e-mail address and name are sent when the host has them. |
| Suspend | `disable-domain` | The reason is sent as the disable reason. A server that is already disabled is a success: the panel refuses the repeat and the plugin reads the account to see it is. |
| Unsuspend | `enable-domain` | A server that is already enabled is a success, read after the panel refuses the repeat. |
| Terminate | `delete-domain` | A server that is already gone is answered as already applied, never as not found. |
| Change package | `modify-domain` with the plan | The new plan's limits are applied. An account already on the plan is a success without a call. |
| Change password | `modify-domain` with the password | Sets the owner's password. |
| Single sign on | `create-login-link` | Returns the link the panel prints for the account's domain, when it leads to the panel the plugin reached itself. See below. |
| Login details | `list-domains` | The owner's user name, the domain, the server's address and the panel's sign-in address. No password: the panel never reveals one. |
| Usage | `list-domains` (multi-line) | Disk used and quota, traffic used and quota, in bytes, and the mailbox, database and sub-server limits (the sub-servers limit counts sub-servers and aliases together). A figure the panel does not state, states as unlimited or states as zero is absent. The counts in use and the inode quota are not in the listing and are never reported. |
| List packages | `list-plans` (multi-line) | The plans the panel offers, one package per plan name, with the disk quota (in bytes, from 1 KB blocks) and the mailbox, database and sub-server limits the plan states. The traffic limit is never reported, because the plan listing states no unit for it. |
| Test connection | `list-domains` (names only), `info` | Connects, counts the top-level accounts from their names, and reads the panel's version from the `host` section of `info` (no version when the panel has no such program). Wrong credentials, an unreachable address and missing settings are different answers. |
| List accounts | `list-domains` (names only, then multi-line) | Pages of 100 top-level accounts by domain name: reference, domain, status, plan and the panel's login address. The cursor is the last domain name of the page. Each page reads the names of every server (a small answer) and then the details of its own 100, so no answer grows with the server. |

Every call is a form POST to `/virtual-server/remote.cgi` with HTTP basic authentication and `json=1`, so no argument and no
password is ever in an address. A repeat after a lost answer ends in the same state: when the panel refuses a change, the plugin reads the account,
because the change may have been made anyway.

## Product options

The host stores per product choices next to the package and hands them to a create and a package change. The plugin reads
these keys and ignores any other:

| Key | Value | Effect |
|---|---|---|
| `diskQuotaMb` | whole megabytes, 1 to 10,000,000 | Sets the disk quota over the plan's with `modify-domain --quota`, counted in 1 KB quota blocks (the same assumption as the usage figures below). |
| `bandwidthMb` | whole megabytes, 1 to 10,000,000 | Sets the traffic quota over the plan's with `modify-domain --bw`, which takes bytes. |
| `letsEncrypt` | `true` or `false` | After a create, runs `generate-letsencrypt-cert --renew --check-first`. The panel checks that the domain is reachable first, so a domain that does not resolve to the server yet is refused by the panel; that does not undo the account and is not retried, so request the certificate in the panel once the domain resolves. |

A quota is sent only when the account does not already have that value, so a repeat of a create or a package change sends
nothing more, and a create that was cut off between the account and its quota finishes the quota on the host's retry.
A plan change resets the limits to the plan's, so the quotas are applied again after it. A value that is not usable is
refused before anything is sent. The panel's remote API documents no flag that adds or removes single features
on an existing server (`modify-domain` has `--plan-features` only), so features follow the plan.

## Server settings

The plugin has no settings of its own. The server record in Hostpanel supplies everything:

| Server field | Meaning for this plugin |
|---|---|
| Host name | The name the panel's web interface answers on; the address is built from it, so the certificate is checked against it. An IPv6 address is accepted and put in brackets in the address. |
| Port | The web interface port. Empty means `10000`. |
| Use SSL | HTTPS when on, plain HTTP when off. With it off the panel user and password travel in clear text (HTTP basic authentication), so switch it off only on a network you trust. |
| Username | The panel user that makes the calls, normally the master administrator. |
| API token | That user's password. |

## Single sign on

The panel's own `create-login-link` program (`virtualmin create-login-link --domain name`, documented at
https://www.virtualmin.com/docs/development/api-programs/create-login-link/ and listed in the panel's remote API program list
at https://www.virtualmin.com/docs/development/remote-api/) prints a URL that signs a browser in as the owner of a virtual
server. The plugin runs it as the panel's
administrator for the account's domain and passes the printed link on only when it leads to the panel the plugin reached
itself: the same scheme, host and port as the server record, no user info. A path the panel prints without a host is
joined to the panel's address. Any other text, a link to another host, or a refused call is answered as a refusal for
another reason, and the host falls back to its login address (the account's `ControlPanelUrl`). The link is never written
to a log. The documentation page does not say how long a link lives or whether it works once. The program's own help text in the
panel's source (`create-login-link.pl`, public `virtualmin-gpl` repository) says a link lasts one hour by default and that a
`--lifetime` flag, in seconds, changes that. The plugin does not pass the flag, because the documentation page does not list
it and an older Virtualmin would refuse it, so a link lives one hour and the plugin cannot shorten it. It treats the link as a
secret and keeps no copy. A deep link target the host passes is ignored and the landing link is returned, because a one time
link is never extended with a path.

Needs a Virtualmin that has the program. A panel that answers the remote API's "Remote program NAME does not exist" sentence
(`remote_eprogram2` in the panel's language file) for it is an older Virtualmin: the plugin answers "not supported", not a
refusal, and the host shows the login address instead.

## Login details

The details the host shows a client are read from the panel: the owner's user name (the `Username` line of the domain's
listing), the domain, the server's address as the host holds it, and the panel's sign-in address. The password is
always absent, because the panel never reveals one. An account whose listing states no user name is refused rather than
shown with a made-up one.

## The panel user

The server's **Username** and **API token** are a panel user and its password, sent with HTTP basic authentication to
`/virtual-server/remote.cgi`. Virtualmin's documentation limits the remote API to the master administrator, because it can
do almost anything in the panel; this plugin therefore expects the master administrator, or a user the panel treats as one,
and needs these programs: `list-domains`, `list-plans`, `create-domain`, `modify-domain`, `disable-domain`,
`enable-domain`, `delete-domain`, `create-login-link` and `info`. A user without the right to run remote commands is
answered `access denied` by every operation. Forum reports say a Webmin user restricted to the Virtualmin module can call the
API; that is not in the documentation and has not been tested here, so a limited user is not supported yet. Keep the
password for this user for the plugin alone and rotate it when staff change.

## Install

Needs Hostpanel 0.12.0 or later, the first release on SDK 3.19.0 (product options and the account and account rules capabilities). The plugin asks the transport for the client of a server (SDK 3.7.0), declares the login details capability (SDK 3.9.0), and builds the server address and lists packages with SDK 3.11.0, which the first host on that SDK, 0.10.0, reads.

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
  assets/icon.png    the plugin icon named by "icon" in plugin.json (the brand's official square app icon, PNG)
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

## What was checked against the panel's source

The plugin follows the panel's own source (the public `virtualmin-gpl` repository: `remote.cgi`, `json-lib.pl`,
`list-domains.pl`, `list-plans.pl`, `create-domain.pl`, `modify-domain.pl`, `disable-domain.pl` and
`virtual-server-lib-funcs.pl`), and the fake panel in the tests answers the way that source does:

- `remote.cgi` reads the arguments with `ReadParse`, so a POST body works like a query string; an argument with an empty value is
  passed as a switch; a value is split at each line break into separate arguments, which is why a password, a reason or a
  description with a control character is never sent.
- The JSON form of a multi-line listing names each block by its first line and lower-cases each printed label, replacing spaces
  with underscores. The plugin reads `plan`, `disabled`, `server_block_quota`, `server_byte_quota_used`, `bandwidth_byte_limit`
  and `bandwidth_byte_usage` of a server, the limits `maximum_mailboxes`, `maximum_databases` and `maximum_sub-servers` of a
  server, and `name`, `server_block_quota`, `maximum_mailbox`, `maximum_dbs` and `maximum_doms` of a plan
  (`Domain/VirtualminFields.cs`; a plan prints each limit as `Maximum` and the limit kind of `list-plans.pl`). A plan listing names each block by
  the plan's id. The disk quota is counted in quota blocks, taken as 1 KB (`Domain/VirtualminFigures.cs`); a figure that
  overflows once scaled is dropped.
- `list-domains --domain x` and `--user x` do not answer an empty list for a name the panel does not hold: they fail with
  `Virtual server x does not exist` and `No top-level domain owned by x exists`. The plugin recognises exactly those two
  sentences as "not there" (`Domain/VirtualminNoMatch.cs`) and treats every other failure as a failure.
- `disable-domain` and `enable-domain` fail on a repeat, so the plugin reads the account before and after.

## Behaviour to know

- A refusal is reported to the host only when its text is a recognised final one (a rejected password, user name or domain, a
  reached limit). Any other refusal is an unknown outcome: the call throws and the host retries. The panel's text is first cleaned
  of the call's own values, so a domain such as `mypassword.com` is not read as a password refusal.
- A create for a user name that already owns another domain is refused as a user name problem; one that owns the requested domain
  is the host's own earlier attempt and answers already applied.
- An e-mail address that is clearly not one is left out of a create. Free texts (the suspend reason, the client name) have control
  characters replaced by spaces.
- A package change reads the account first: an account already on the plan is a success even if the panel no longer lists the plan. Suspend, unsuspend, terminate and change password send their call first and read the account only after a refusal, because the panel refuses a repeat.
- A plan name is matched exactly first. Only when no plan has exactly that name does a name that differs in case match, and
  only if exactly one plan fits; a name that fits several plans is answered as an unknown package.
- An answer is read up to 16 MB. A declared length over that is refused before a byte is read, and a body that stops
  arriving is cut off after 60 seconds. The listing no longer depends on that size: it reads names only and then the
  details of one page of 100, so a server of any size can be listed and connection-tested.
- A transport fault (the panel cannot be reached, or the connection breaks before the answer is complete) is wrapped in a
  failure of its own kind without its detail: the fault's text and inner exception are dropped, and the log holds only the
  program and the fault's type. An operation then throws so the host retries, and the connection test answers unreachable.
- An answer is read only when it comes from the scheme, host and port of the server record. A redirect to another host, or a
  response that names no request, is refused before its body is read, and the call fails like any other unknown outcome.
- A listing entry that is not a named block of values, or holds a null value, makes the call fail; it is never skipped.
- Access is told apart by what the panel answers. HTTP 401 or 403 means the user name or password is wrong: the connection test
  answers authentication failed and every other operation fails (the host retries), because the plugin cannot know what a panel
  that rejects it would have done. Only HTTP 200 with the status word `error` and the sentence `You are not allowed to run remote
  commands` means the user signed in but may not use the remote API: every operation then answers a refusal for access denied,
  and the connection test answers authentication failed. A server record that lacks a user, a password, a usable host name or
  a port is not an access problem: the test answers not configured and an operation answers a refusal for another reason, and
  nothing is sent to the panel.

## Assumptions still to verify on a server

Checked against the panel's source (`list-domains.pl`, public `virtualmin-gpl` repository) and documentation: the labels
`Username`, `Plan`, `Disabled`, `Server block quota` (`Unlimited` when empty), `Server byte quota used`,
`Bandwidth byte limit` (`Unlimited` when empty), and `Bandwidth byte usage`; the `--name-only`, `--toplevel` and repeated
`--domain` arguments of `list-domains`; the `create-login-link --domain` program; the `info` program and its `host`
section with a `virtualmin version` line. Still not seen on a live server:

- The words of the recognised refusals (`Domain/VirtualminRefusals.cs`) are matched by keyword. A refusal that a domain
  already exists is recognised by the words `virtual server` and `already exists` together; a text with only
  `already exists` is an unknown refusal, because it could be about a mail alias or a user.
- The remote program refuses a user without the permission by answering HTTP 200, the status word `error` and the
  sentence `You are not allowed to run remote commands` (`Domain/VirtualminRefusals.cs`). The wording is from the panel's
  language file; another text under `error` is treated as an answer that is not the remote API's.
- The disk quota in `server_block_quota` is counted in the panel's home quota block size (`quota_bsize("home")` in the
  source), which the plugin takes as 1 KB, the usual size. The listing does not state it. A panel with another block size
  reports a wrong disk quota; the used disk space is in bytes and is exact.
- No test server was available for this release, so the items below stay unverified on a live panel; the flag names the plugin sends were checked against the panel's documentation pages for `create-domain`, `modify-domain` (`--quota`, `--bw`, `--apply-plan`) and `generate-letsencrypt-cert` (`--renew`, `--check-first`), which do not state the unit of `--quota`.
- The panel's `Bandwidth` figures exist only when bandwidth accounting is switched on; with it off they are absent.
- The sentence a panel prints for a program it does not have is `Remote program NAME does not exist`, as in the panel's
  language file and with the status word `error`, and the first Virtualmin release that has `create-login-link` is not
  stated in the documentation. Until a live older panel is seen, "not supported" depends on that sentence alone.
- A login link lives one hour and works for more than one request (the source creates a session for the lifetime and says
  nothing of a single use); the documentation page states neither.
- The JSON form of a program that prints plain text (`--name-only`, `create-login-link`, `info`) carries the text in an
  `output` member. A panel that answers it another way, with no `output` member, is treated as an answer that is not the remote
  API's: the connection test reports the panel as unreachable instead of as one with no accounts, and no link is made. A panel
  with no accounts still prints an empty `output`.
- The limit labels are read from the panel's source and not seen on a live server: `maximum_mailboxes`, `maximum_databases`
  and `maximum_sub-servers` in `list-domains`, and `maximum_mailbox`, `maximum_dbs` and `maximum_doms` in `list-plans`. A
  limit of `0` or the words `Cannot create` is reported as no limit (an unknown figure), the same as `Unlimited`.
- The password and user name rules in `Domain/VirtualminDomainRules.cs` are the plugin's own and stricter than a plain
  Unix name; the panel's own limits (a minimum password length, a template's name rules) are not read from the panel.

## Brand assets

Virtualmin and its logo belong to their owner. The plugin icon `assets/icon.png` is the official square app icon of https://www.virtualmin.com/, unaltered. The logo in the
images under `design/` and `screenshots/` is the official mark, unaltered, from
https://github.com/virtualmin/virtualmin-gpl/blob/master/images/brand.svg (the logo file of the panel's own repository). Both
are used only to identify the integration; they do not mean the owner endorses this plugin.

## Security

- The panel password is the server's API token: it is held by the host encrypted, masked in every printed record, and never
  logged or put in an exception message. A password the panel echoes in an error text is masked before it is logged.
- The panel's error text and answers are never returned to the host: a refusal carries a reason only.
- Domain and user names are checked before anything is sent.
- Report vulnerabilities privately to Innovayse; do not open a public issue with credentials in it.
