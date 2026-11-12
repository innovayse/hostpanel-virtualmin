# The plugin

> **Required:** every member documented, every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md) · [testing.md](testing.md)

This repository holds one Hostpanel provisioning plugin, published by Innovayse. The plugin contract
is the `Hostpanel.Sdk` NuGet package, pinned to one released version in
`Directory.Packages.props`. Move the pin deliberately, with a `CHANGELOG.md` entry.

## Layout

```
src/Innovayse.Hostpanel.Plugins.<Name>/
  plugin.json                  the manifest the host reads
  Domain/                      pure rules and value types: commands, replies, domains, name rules, refusal reasons
    Enums/                     the enums, with explicit values where they are stored or sent
    Exceptions/                typed panel failures
  Application/                 the entry point (<Name>PanelPlugin) and the behaviour it orchestrates
    Interfaces/                ports: the calls the plugin makes to the panel, as I<Name>Api
  Infrastructure/              everything that touches the outside world
    Dtos/                      the panel's JSON shapes, mapped to Domain types before they leave
tests/Innovayse.Hostpanel.Plugins.<Name>.Tests/   mirrors src/, plus Architecture/ and Support/
```

Dependencies point inward only: Infrastructure may use Application and Domain, Application may
use Domain, Domain uses nothing of ours. The entry point is the one Application class allowed
to build the Infrastructure client, because the host creates the plugin and the plugin has to
compose itself. `Architecture/LayerDependencyTests` enforces this.

## The manifest (`plugin.json`)

- `id` is the plugin id: lower case, digits and single hyphens, never changed after release.
- `author` is `Innovayse`. `type` is `Provisioning`. `capabilities` lists `provisioningPanel` and
  `serverModules` lists the server module ids the plugin serves. `sdkVersion` matches the SDK the plugin builds against.
- `entryPoint` is the full name of the plugin class,
  `Innovayse.Hostpanel.Plugins.<Name>.Application.<Name>PanelPlugin`, and must be updated if the class moves.
- The plugin declares no route and no page: the host calls a panel plugin through `IProvisioningPanelPlugin` only.
- `settings` declares every setting the code reads. This plugin reads none: the server address and credentials
  arrive in every call as a `PanelServerConnection`, which the host stores encrypted. A setting added later has
  `"type": "secret"` when it is one, and `PluginManifestTests` fails when the code reads a key the manifest does not declare.
- `version` equals `<Version>` in the project file and the release tag, without the `v`.

## What a plugin may and may not do

- **Never carry the host's assemblies.** The SDK and the logging packages are referenced with
  `ExcludeAssets="runtime"`: the host already loads them, and a second copy breaks every cast.
  The host also refuses a package holding an assembly it reserves. The package holds exactly
  the plugin assembly, `plugin.json`, `CHANGELOG.md`, `assets/icon.svg` (the icon the manifest names) and the `screenshots/` images before signing.
- **Reach the panel through `IPanelTransport` only.** The plugin never creates an `HttpClient`, a handler or a
  socket: the host's address guard, private routes, timeouts and no retry rule apply to the transport alone.
- **Never log or report a credential, a password, a sign-in link or a panel response body.** The panel's error
  text is logged at most, never returned: a refusal carries a `PanelRefusalReason`.
- **Answer outcomes, not exceptions, for what the panel says.** A missing account, a refused change and an
  operation the panel does not have are outcomes. An exception means the plugin does not know what happened.
- **Every operation is idempotent** as the SDK's `IProvisioningPanelPlugin` documents, and the tests run the SDK's
  `ProvisioningContract` against a fake panel.
- **No outbound call except to the server the host names** in the `PanelServerConnection` of the call.
- **No external product names, internal system names or real customer data** in code, comments,
  fixtures or documentation.

## Signing and release

An uploaded package carries a detached Ed25519 signature, `plugin.sig`, at its root. The host
verifies it at install and before load against the public keys its operator trusts. The
private key never enters this repository, a pull request or a developer machine.

1. Bump `<Version>` in the project file, `version` in `plugin.json`, and add a `CHANGELOG.md` section headed `## [X.Y.Z]` with at least 10 characters of notes: the file ships inside the package, the marketplace shows that section as the release notes, and the release stops without it.
2. Merge to `main`; `ci.yml` must be green (build with warnings as errors, tests, package check).
3. Push the tag `vX.Y.Z`. `release.yml` verifies the tag equals the project and manifest versions,
   builds and tests, then stops at the protected `release` environment, which needs a reviewer.
4. After approval the job stages the files, builds the signer from a pinned commit of the
   public Hostpanel repository (`HOSTPANEL_SIGNER_REF`), signs the folder with the environment
   secrets `PLUGIN_SIGNING_KEY` (the base64 of the 32-byte private key) and
   `PLUGIN_SIGNING_KEY_ID`, zips `plugin.json`, the assembly and `plugin.sig`, and attaches the
   zip and its SHA-256 to a GitHub release.
   The `publish` job then uploads that same zip, downloaded from the release, to the plugin
   marketplace with `HOSTPANEL_PLUGINS_API_KEY`; a re-run reuses the release and never signs twice.
5. Operators add the public key under the host's `PluginSigning:OperatorKeys` (key id and the
   base64 of the 32-byte public key), then upload the zip on the Plugins page.

The signer is pinned to a commit, never a branch, so the tool that touches the key cannot change
under a release. The signing format is the host's own; a plugin repository never reimplements it.
Removing a trusted key is the only revocation today, and an older signed version stays
installable for as long as its key is trusted.
