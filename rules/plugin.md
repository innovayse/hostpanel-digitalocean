# The plugin

> **Required:** every member documented, every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md) · [testing.md](testing.md)

This repository holds one Hostpanel provisioning plugin for DigitalOcean virtual servers (droplets), published by Innovayse.
The plugin contract is the `Hostpanel.Sdk` NuGet package, pinned to one released version in `Directory.Packages.props`. Move
the pin deliberately, with a `CHANGELOG.md` entry.

## Layout

```
src/Innovayse.Hostpanel.Plugins.DigitalOcean/
  plugin.json                  the manifest the host reads
  Domain/                      pure rules and value types: names, slugs, sizes, addresses, tags, error classification, results
    Enums/                     the enums, with explicit values
    Exceptions/                the one exception for an answer that leaves the outcome unknown
  Application/                 the entry point (DigitalOceanProvisioningProvider) and the behaviour it orchestrates
    Interfaces/                ports: the calls the plugin makes to the platform, as IDigitalOceanApi
  Infrastructure/              everything that touches the outside world
    Configuration/             the endpoint and credentials, paths, query names, operation labels, polling and request limits
    Dtos/                      the platform's JSON shapes (the Wire records), mapped to Domain types before they leave
tests/Innovayse.Hostpanel.Plugins.DigitalOcean.Tests/   mirrors src/, plus Architecture/ and Support/
```

Dependencies point inward only: Infrastructure may use Application and Domain, Application may use Domain, Domain uses
nothing of ours. The entry point is the one Application class allowed to build the Infrastructure client, because the host
creates the plugin and the plugin has to compose itself. `Architecture/LayerDependencyTests` enforces this.

## The manifest (`plugin.json`)

- `id` is the plugin id: lower case, digits and single hyphens, never changed after release.
- `author` is `Innovayse`. `type` is `Provisioning`. `capabilities` lists `virtualServer`, `virtualServerList`,
  `virtualServerSnapshots` and `virtualServerFirewall`, the interfaces the provider implements, and never `virtualServerBackups`
  or `virtualServerConsole`, which it does not implement. `minHostVersion` is 0.10.0, the first host that ships SDK 3.11.0, because the plugin uses members of SDK 3.11.0.
  `serverModules` lists the module ids the plugin serves.
- `settings` declares the settings the plugin reads, with the keys written once in `DigitalOceanConfigKeys`. The names of the
  five choices a product can also make through the host's `ProductOptions` (`ipv6`, `monitoring`, `backups`, `vpcUuid`,
  `resizeDisk`) are written once in `DigitalOceanOptionNames`; a choice of the product wins over the setting.
- `entryPoint` is the full name of the provider class and must be updated if the class moves.
- `version` equals `<Version>` in the project file and the release tag, without the `v`.

## What a plugin may and may not do

- **Never carry the host's assemblies.** The SDK is referenced with `ExcludeAssets="runtime"`: the host already loads it.
- **Only the entry point is public.** The host creates the provider and refers to nothing else, so every other type is
  internal, the exception and its failure kinds included. A type is never widened only so a test can reach it: the test
  project sees the internals, and because xUnit needs public test classes and methods, a theory takes an internal enum
  by name and parses it inside the test. `Architecture/LayerDependencyTests` enforces it.
- **Reach the platform only through `IPanelTransport`.** The plugin never creates its own `HttpClient`.
- **Send the token to `api.digitalocean.com` on port 443 over HTTPS and nowhere else.** A server record that names another
  host or port, or no SSL, gets no endpoint and no request. An answer whose final request, after redirects, went to
  another address is thrown.
- **Never log or report the token or a root password, and never put one in an address.** The root password reaches the
  platform only inside the body of a create.
- **Refusals, missing droplets and unsupported operations are outcomes**, never exceptions. Throw only when the result is
  unknown (a rate limit, a server error, a busy droplet, a timeout, an answer that is too large), so the host retries.
  The exception carries a `Kind` and the HTTP status, never the body.
- **Never report a password as set when it was not.** DigitalOcean can apply a root password only in the first boot
  configuration of a create, so a rebuild and a root password reset are `NotSupported`.
- **A refusal is decided from the HTTP status and the platform's error id only**, never from its message text.
- **A snapshot and a restore take minutes, so the call answers `Pending` and a repeat finishes it.** The action id the
  platform returned is kept in the plugin store with a digest of what it is for, so a repeat reads the action and never
  starts a second snapshot, which bills, or a second destructive rebuild. Only a snapshot the droplet's own list shows is
  restored or deleted.
- **The firewall of a service is one cloud firewall named for the service.** The plugin never reads, changes or deletes a
  firewall of the customer, a rule a cloud firewall cannot say (deny, any protocol) is refused before a request, and an
  empty set deletes the firewall instead of leaving one that drops all traffic.
- **Every call has a deadline and a limit on the bytes it reads.**
- **Every operation is idempotent**, as the SDK contract states. A create is keyed on the droplet name and the tag of the
  service, because DigitalOcean keeps no name unique.
- **DigitalOcean bills a droplet by the hour until it is deleted**, so terminate really deletes, and a missing droplet is
  recognised only from the platform's own `404` with the error id `not_found`.
- **No external product names, internal system names or real server data** in code, comments, fixtures or documentation.

## Signing and release

An uploaded package carries a detached Ed25519 signature, `plugin.sig`, at its root, made by the release workflow in the
protected `release` environment. The private key never enters this repository.

1. Bump `<Version>` in the project file, `version` in `plugin.json`, and add a `CHANGELOG.md` section headed `## [X.Y.Z]`
   with at least 10 characters of notes.
2. Merge to `main`; `ci.yml` must be green.
3. Push the tag `vX.Y.Z`. `release.yml` verifies the versions, builds and tests, then stops at the `release` environment,
   signs the package and uploads it to the plugin marketplace.
