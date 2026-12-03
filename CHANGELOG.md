# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.4.0] - Unreleased

### Added

- A location catalogue (`IVirtualServerLocationPlugin`, capability `virtualServerLocations`) from `GET /v2/regions`: the regions that take new droplets, once each, with the orderable sizes that name them. A create uses the location the host chose and falls back to the `region` setting. This replaces the README note that the region could only be the single plugin setting.
- Built on Hostpanel SDK 3.19.0, so the version is 1.4.0 and the minimum Hostpanel version is 0.12.0.

- A test for a create refused for quota or capacity (the droplet limit, or a size without capacity in the region).

### Documentation

- The README records why rebuild, root password reset and a locations catalog are not offered (SDK contract), with the vendor
  API reference for the rebuild and password reset limits.

## [1.3.2] - 2026-11-25

### Fixed

- `minHostVersion` is now 0.10.0, the first host that ships `Hostpanel.Sdk` 3.11.0, so the marketplace accepts the
  package and an older host is not offered a plugin it cannot load.

## [1.3.1] - 2026-11-25

### Changed

- The listing icon is now the brand's official square app icon instead of a wide wordmark, so it stays readable at
  small sizes and on dark backgrounds.

## [1.3.0] - 2026-11-21

### Added

- Snapshots (`IVirtualServerSnapshotPlugin`, capability `virtualServerSnapshots`). A snapshot of a droplet is taken, listed,
  returned to and deleted. A snapshot and a restore take minutes, so the call answers `Pending` and the host repeats it.
  The action the platform accepted is kept in the plugin store (`pending:snapshot:<service id>` and
  `pending:restore:<service id>`, the action id and a digest of the snapshot name or id), so a repeat reads that action
  and never starts a second snapshot or a second rebuild. The intent to rebuild is stored before the request is sent, so
  a repeat after a lost answer reads the recent actions of the droplet and goes on from the rebuild it finds. A snapshot
  whose action ended but which the list never shows is answered `Pending` once, then `AlreadyApplied` with its key
  cleared. A snapshot of the requested name in the list is
  `AlreadyApplied`. Only a snapshot the droplet's own list shows is restored or deleted, and the automatic backups the
  list also holds are never offered. The listing is `GET /droplets/{id}/snapshots`, a snapshot is taken with the
  `snapshot` action, restored with the `rebuild` action and deleted with `DELETE /snapshots/{id}`. A droplet at its
  snapshot limit is not told apart from a locked droplet by DigitalOcean's error id, so it is thrown, not `LimitReached`.
- Firewall rules (`IVirtualServerFirewallPlugin`, capability `virtualServerFirewall`). The rules are one cloud firewall
  named `hostpanel-<service id>` applied to the droplet only. A rule that denies and a rule for any protocol cannot be
  carried out by a cloud firewall and are refused before a request, and so is a rule that carries a description, which a
  cloud firewall rule cannot hold. A set with rules for one direction only gets
  explicit rules that allow all traffic of the other direction, hidden again when the rules are read back, so the set
  reads back as it
  was written. An empty set deletes the firewall. The plugin never touches a firewall of the customer, and a terminate
  deletes the firewall it made, without holding the terminate back when the token may not manage firewalls.
- Per product options. The host's `ProductOptions` of a create and of a plan change can carry `ipv6`, `monitoring`,
  `backups`, `vpcUuid` and `resizeDisk`. A choice of the product wins over the plugin wide setting of the same name, and
  a choice it leaves out keeps the setting. A flag that is neither `true` nor `false`, or a network id that is not a
  UUID, refuses the call without a request.

### Changed

- `minHostVersion` is 0.8.0, because the plugin now uses the product options and the pending outcome of SDK 3.11.0.
- Backups are not a capability: `virtualServerBackups` is not declared, because the SDK contract check does not accept
  `NotSupported` for a backup create and a backup delete, and DigitalOcean backups are switched on or off for a droplet
  as a whole, not taken or deleted one by one. The `backups` option still turns the automatic backups on at a create.
  The console capability stays undeclared as before.

## [1.2.0] - 2026-11-21

### Changed

- The plugin is built on Hostpanel.Sdk 3.11.0. The virtual server console capability that release adds is not declared,
  because this plugin has no call that opens a console session and answers `NotSupported` to it.

### Fixed

- A terminate now removes the suspended and the was running marks of the deleted droplet from the plugin's store, so
  keys of deleted services no longer pile up towards the store's key limit.

## [1.1.0] - 2026-11-20

### Added

- Usage now reports the processor load and the memory in use of a running droplet, read from the DigitalOcean
  monitoring metrics (`/v2/monitoring/metrics/droplet/cpu`, `memory_total` and `memory_available`) over the last five
  minutes, and the public traffic the size includes as the bandwidth limit. A droplet without the monitoring agent, or
  a token that may not read metrics, leaves those figures out and the rest of the usage is still answered. A droplet
  that is off or suspended is not asked for metrics.
- New settings, all optional: `ipv6` (default on), `monitoring` (default on), `backups` (default off), `vpcUuid`
  (the private network new droplets join) and `resizeDisk` (default on). They are plugin wide until the SDK can carry
  options per product. A flag that is not `true` or `false`, or a network id that is not a UUID, makes a create and a
  plan change refuse with `Other` and send nothing.
- The plan list and the plan lookup of a create only hold the sizes the configured region offers, so a size that
  would fail a create with a 422 is never offered. Without a region setting nothing is filtered.

### Changed

- The suspended mark and the mark of a plan change in progress moved out of the droplet tags into the plugin's own
  store, one key per service (`suspended:<service id>` and `was-running:<service id>`). The plugin no longer creates,
  puts on or takes off any tag except the service tag written at create, so a tag a customer wrote is never touched and
  the tag list stays clean. A droplet suspended by an earlier version with the `hostpanel-suspended` tag is not
  recognised as suspended any more. The host did not call this plugin yet, so no such droplet is expected.
- The provider takes `IPluginStore` in its public constructor.
- `ipv6: true` on a create and `disk: true` on a resize are no longer constants but follow the `ipv6` and `resizeDisk`
  settings, whose defaults keep the old behaviour.
- The plugin is built on `Hostpanel.Sdk` 3.10.0, pinned as `[3.10.0]`. It uses no member newer than 3.7.0, so
  `minHostVersion` stays 0.4.0. `serverAccountIdLabel` is not needed for DigitalOcean: one server record is one account
  and its token, and the manifest leaves the member out on purpose.

## [1.0.1] - 2026-11-12

### Changed

- `DigitalOceanApiFailureKind` is internal, like the `DigitalOceanApiException` that carries it, because the host never
  refers to either. The only public type of the plugin is now the provider, and an architecture test keeps it so.
- The plugin is built on `Hostpanel.Sdk` 3.7.0, pinned as `[3.7.0]`.
- The secret mask of a printed droplet request is `SecretMask.Text` of the SDK, and the private copy of the text is
  gone.
- A call is sent, its body read and the address of the answer checked by `PluginHttp` of the SDK. The hand written
  bounded body reader, `DigitalOceanBodyReader`, the final address check and the hand made deadline are removed. A
  refused or dropped connection arrives as a `PluginHttpException` with the `Transport` fault, and the sender maps every
  fault to the plugin's own exception in one place, so the failure kinds and messages do not change. The headers and the
  body of an answer now each have the deadline of 30 seconds, where before one deadline covered both.
- A test proves with `PluginHttpContract.AssertRedirectIsNotFollowedAsync` that a client that does not follow redirects
  hands a redirect back as it is.

## [1.0.0] - 2026-11-12

### Added

- First release: the DigitalOcean virtual server plugin for Hostpanel, built on `Hostpanel.Sdk` 3.6.0. It creates,
  starts, stops, reboots, suspends, unsuspends and deletes droplets, changes the plan, reads usage, lists plans, images
  and droplets, and tests the connection. A rebuild and a root password reset are not supported, because DigitalOcean
  cannot apply a chosen root password to a droplet that exists.
- An answer that leaves the outcome of an operation unknown is thrown, so the host retries, and the exception carries a
  failure kind: `RateLimited`, `ServerError`, `ActionTimedOut`, `TooLarge`, `InvalidAnswer`, `ActionFailed`, `Busy`,
  `Unreachable` and `TimedOut`. A platform that cannot be reached, or a connection that breaks while an answer is read,
  is `Unreachable`, and a call that does not finish within its deadline of 30 seconds is `TimedOut`. The message of an
  exception names the operation, the HTTP status and a short problem, and never a response body, an address, a token or
  a droplet name.
- A plan change that the platform refuses outright, at the power off or at the resize, does not leave the droplet
  stopped: it is powered on again if it was running, the `hostpanel-was-running` tag is taken off, and the refusal is
  the answer. If putting the droplet back is itself refused, the tag stays so that a retry can finish the job, and that
  refusal is the answer. A plan with a smaller disk than the droplet has is refused before anything is changed.
- The icon, cover and screenshots use the official DigitalOcean logo from the DigitalOcean press kit, unchanged.
