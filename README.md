# Hostpanel DigitalOcean plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A virtual server plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs droplets on DigitalOcean. It
is owned and published by Innovayse. It is an external plugin: a separate .NET class library that references only the
published `Hostpanel.Sdk` package and implements `IVirtualServerPlugin`, `IVirtualServerListPlugin`,
`IVirtualServerLocationPlugin`, `IVirtualServerSnapshotPlugin` and `IVirtualServerFirewallPlugin`.

- Plugin id: `digitalocean`, type `Provisioning`, capabilities `virtualServer`, `virtualServerList`,
  `virtualServerLocations`, `virtualServerSnapshots` and `virtualServerFirewall`, server module
  `digitalocean`, manifest version 2, `minHostVersion`
  0.12.0 (the first host that ships SDK 3.19.0, which adds the location catalogue and the location of a create; 3.11.0
  added the product options and the pending outcome).
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

One plugin instance serves every DigitalOcean account. The host sends the server record with each call and the plugin
keeps no state in memory (what it must remember about a service lives in its own store, see below). The provisioning reference of a virtual server is its droplet id. A plan is a DigitalOcean size, named
by its slug (for example `s-1vcpu-2gb`), and an image is a distribution image, named by its slug (for example
`ubuntu-24-04-x64`).

| Host operation | DigitalOcean call (API v2) | Notes |
|---|---|---|
| Create | `GET /droplets?tag_name=`, `GET /sizes`, `GET /images/{slug}`, `POST /droplets` | Keyed on the droplet name and the tag `hostpanel-service-<service id>`. A droplet the service tagged that holds the name is the earlier attempt: `AlreadyApplied` with its reference, once the platform has finished creating it. DigitalOcean keeps no name unique, so another droplet with the same name does not stop the create. The size, which the chosen location (or else the configured region) must offer, and the image are looked up first (`PackageUnknown`, `ImageUnknown`). The body carries `ipv6`, `monitoring`, `backups` and, when set, `vpc_uuid` from the settings. The call waits for the create action and reads the droplet again for its addresses. The root password and an SSH key reach the droplet in its first boot configuration (cloud-init user data). |
| Start | `power_on` action | The droplet is read first; one already running is `AlreadyApplied`. A droplet that is new, locked or archived makes the call throw so the host retries. |
| Stop | `shutdown` action, then `power_off` | The system is asked to shut down and the call waits up to a minute for it. If the shutdown action errors or does not end within that minute, the power is cut with a `power_off` action; a call that times out, cannot reach the platform or cannot read the action leaves the outcome unknown and throws. A droplet that is already off is `AlreadyApplied`. |
| Reboot | `reboot` action | A soft reboot. A stopped droplet is refused (`Other`). |
| Suspend, unsuspend | `shutdown` and `power_off` actions, the plugin's own store | DigitalOcean has no suspension. Suspend writes the key `suspended:<service id>` in the plugin's store first, then powers the droplet off as a stop does. Nothing is written on the droplet: no tag is created, put on or taken off. Start, reboot and plan change are refused with `AccessDenied` while the key is set. Unsuspend removes the key and does not start the droplet. |
| Terminate | `DELETE /droplets/{id}` | Really deletes the droplet, because DigitalOcean bills it by the hour until it is deleted. Only the platform's own `404` with the error id `not_found` counts as already gone (`AlreadyApplied`). A reference the plugin never issued names no droplet and is `AlreadyApplied` without a request. When the host never got a reference, because a create ended before its answer arrived, the droplets that carry the tag of the service are listed: one is deleted, none is `AlreadyApplied`, and more than one makes the call throw with nothing deleted, as every other operation does. |
| Rebuild | none | `NotSupported` for a droplet that exists (`NotFound` for one that does not). The rebuild action takes no first boot configuration, so the password the host sends cannot be applied, and the plugin does not pretend. |
| Change plan | `shutdown` and `power_off`, `resize`, `power_on` actions, the plugin's own store | The disk grows to the size of the new plan only when the `resizeDisk` setting is on (the default), which cannot be undone, so a plan with a smaller disk than the droplet has is refused either way. A running droplet is marked with the key `was-running:<service id>` in the plugin's store before it is powered off and the key is removed after it is powered on, so a retry after an interruption, also one that finds the droplet already on the new size, still starts it again. A droplet that was off stays off. When the platform refuses the power off or the resize outright, the droplet is powered on again if it was running and stopped, the key is removed, and the refusal is the answer; if powering it on is itself refused, the key stays and that refusal is the answer. A service the host has no reference for is found by its service tag. |
| Reset root password | none | `NotSupported` for a droplet that exists. The password reset action mails a generated password to the account owner and cannot set the one the host sends. |
| Console | none | DigitalOcean offers no console session over its API: `NotSupported`, and `virtualServerConsole` is not declared. |
| Backups | none | `virtualServerBackups` is not declared: the SDK contract check wants every repeat of a backup create and delete to answer `Succeeded`, `AlreadyApplied` or `Pending`, and DigitalOcean backups are switched on or off for a droplet as a whole, not taken or deleted one by one. Backups stay what they were: the `backups` option turns the automatic backups on at a create. |
| List snapshots | `GET /droplets/{id}/snapshots` | Every page is read. The list holds snapshots and automatic backups, told apart by `type`; only the snapshots are listed, so a backup is never offered. The id is the snapshot's numeric id, the size is `size_gigabytes` in bytes (1024 based). |
| Take a snapshot | `GET /droplets/{id}/snapshots`, `POST /droplets/{id}/actions` with `snapshot` | A snapshot takes minutes, so the call answers `Pending` at once and the host repeats it. A snapshot of that name in the list is `AlreadyApplied`. The action id the platform returned is kept in the plugin's store (`pending:snapshot:<service id>`), so a repeat reads that action (`Pending` while it runs, and once when it ended but the list does not show the snapshot yet; when the list is read again and still lacks the snapshot, the call answers `AlreadyApplied` and the key is cleared, so it is never pending for ever) and never starts a second snapshot, which would bill. An action that errored is forgotten and the snapshot is started again. A name that is empty, longer than 255 characters or holds a control character is refused (`Other`) without a request, a suspended service is refused (`AccessDenied`), and a locked droplet makes the call throw so the host retries. DigitalOcean documents no error id for a droplet at its snapshot limit, so that case is not `LimitReached`: it is the same 422 as every other and is thrown. |
| Restore a snapshot | `GET /droplets/{id}/snapshots`, `POST /droplets/{id}/actions` with `rebuild` and the snapshot id | Only an id the droplet's own list shows is restored (`NotFound` otherwise, also for a backup, an id of another droplet and text that is not an id). The call answers `Pending` and the host repeats it; the rebuild is sent once. The intent to send it is written to `pending:restore:<service id>` before the request, and the action id replaces it once the platform answers. A repeat that finds only the intent (the answer was lost, or the store write after it failed) reads the recent actions of the droplet and goes on from a rebuild started since the intent, so it never sends a second destructive rebuild; DigitalOcean does not say which image a rebuild is for, so any rebuild of the droplet since the intent counts. A repeat that finds no such rebuild sends it. The repeat that finds the action completed answers `Succeeded`. A suspended service is refused. The rebuild replaces the disk, so the host sends it only on the client's explicit request. |
| Delete a snapshot | `GET /droplets/{id}/snapshots`, `DELETE /snapshots/{id}` | Only a snapshot the droplet's list shows is deleted. An id the list does not show, an automatic backup, an id of another droplet and text that is not an id are `AlreadyApplied` without a delete, so a snapshot of someone else is never removed. A `404` at the delete is `AlreadyApplied`. |
| Firewall rules | `GET /firewalls`, `POST /firewalls`, `PUT /firewalls/{id}`, `DELETE /firewalls/{id}` | The rules are one cloud firewall named `hostpanel-<service id>` and applied to the droplet only; see "Firewall" below. |
| Usage | `GET /droplets/{id}`, `GET /monitoring/metrics/droplet/cpu`, `memory_total`, `memory_available` | Power state, and the memory, disk and included traffic of the size in bytes. For a running droplet that is not suspended also the processor load (the share of the growth of the processor time counters that was not idle, over the last five minutes) and the memory in use (total less available). A droplet without the monitoring agent, a token that may not read metrics or an answer the plugin cannot read leave those two figures out; they are not a refusal. No disk in use and no traffic used: DigitalOcean reports traffic only as a rate series and the SDK usage has no place for a series yet. |
| Locations | `GET /regions`, `GET /sizes` | Every page is read. Regions that take new droplets, once each, with the orderable sizes that name them (see below). |
| Plans, images | `GET /sizes`, `GET /images?type=distribution` | Every page is read. Sizes that cannot be ordered, sizes the configured region does not offer (a size that names no regions is not trusted), and images that are private, retired or not available, are left out. With no region setting the sizes are not filtered by region. |
| List servers | `GET /droplets` | Pages of 200; the cursor is the next page number. A droplet whose service tag names a suspended service is listed as suspended (one read of the plugin's store per tagged droplet). |
| Test connection | `GET /droplets?per_page=1` | Never throws for a platform that cannot be reached. The count is `meta.total`; DigitalOcean reports no version. |

All calls go through the host's `IPanelTransport`; the plugin never creates its own `HttpClient`. Reads are GET and
every change is a POST or a DELETE with a JSON body, so no secret is ever in an address.

### Fail closed

A refusal is decided from the HTTP status and the error `id` only, never from the message text, which can echo what the
caller sent. Only these answers are outcomes: `404 not_found`, `401 unauthorized`, `403 forbidden`, and, on a create
only, `422 unprocessable_entity`. Everything else (429, 5xx, a 422 on a change of an existing droplet, an unknown id, an
answer that is not the platform's JSON, an action that errors or is still in progress after about three minutes) is
thrown, so the host retries. The exception is a `DigitalOceanApiException`, internal to the plugin because the host only
sees that the operation threw, with a `Kind` (`RateLimited`, `ServerError`, `ActionTimedOut`, `TooLarge`,
`InvalidAnswer`, `ActionFailed`, `Busy`, `Unreachable` or `TimedOut`) and, when the platform answered, the HTTP status.

- Every call has a deadline of 30 seconds, measured on the injected clock, and the plugin reads at most 8 MiB of an
  answer; a call that is slower or an answer that is larger is thrown.
- A platform that cannot be reached, or a connection that breaks while an answer is read, is thrown as `Unreachable`
  with no inner exception: the message of a transport fault names the host and the port, so only the operation is in
  the message and only the type of the fault is logged.
- A wait for an action has an overall deadline of three minutes on the injected clock, and a graceful shutdown one
  minute, so a slow read cannot stretch a wait.
- A call that carries no body in its answer, such as a delete, is a success only with exactly HTTP 204.
- JSON members are matched by the exact name the platform documents, case included; `{"ID": 1}` is not an `id`.
- The token is sent only to `api.digitalocean.com` on port 443 over HTTPS. A server record that names another host or
  another port, or that is saved without SSL, is treated as not configured and nothing is sent. If the client followed a
  redirect, the answer must still come from that address, or it is thrown.
- The token and root passwords never appear in a log line, an exception message or a printed result.

## Credentials

The host server record supplies the **host name** `api.digitalocean.com`, SSL on, the port empty (or 443), and the
**API token**: a personal access token with read and write scope. One server record is one account.

## Settings

| Key | Meaning |
|---|---|
| `region` | The slug of the region new droplets are created in when the host sends no location, for example `fra1`. A location the host chose replaces it for that create. Required. A create is refused (`Other`) without a request when it is missing or is not a slug. It also narrows the plan list to the sizes the region offers. |
| `ipv6` | `true` or `false`, default `true`: give new droplets an IPv6 address. |
| `monitoring` | `true` or `false`, default `true`: install the monitoring agent on new droplets. The processor load and memory in use of the usage need it. |
| `backups` | `true` or `false`, default `false`: turn on automatic backups for new droplets. DigitalOcean bills them extra. |
| `vpcUuid` | The UUID of the private network (VPC) new droplets join. Empty means the default network of the region. |
| `resizeDisk` | `true` or `false`, default `true`: grow the disk to the size of the new plan on a plan change. DigitalOcean cannot undo this. |

### Options per product

The settings above are the defaults for the whole plugin. A product can make its own choice for `ipv6`, `monitoring`,
`backups`, `vpcUuid` and `resizeDisk`: the host stores it next to the plan and sends it in `ProductOptions` of a create
and of a plan change, under the same names. A choice the product makes wins over the setting of the same name, and a
choice it leaves out, or leaves empty, keeps the setting, so an operator who only uses settings sees no change.
`ipv6`, `monitoring`, `backups` and `vpcUuid` apply to a create and `resizeDisk` to a plan change; a name the plugin
does not know is ignored. A flag that is neither `true` nor `false`, or a network id that is not a UUID, in a setting or
in a choice of the product, refuses a create and a plan change (`Other`) without a request. `resizeDisk` cannot be
undone on DigitalOcean: leave it off for a product whose droplets may move to a smaller plan later.
`serverAccountIdLabel` is not needed for DigitalOcean: one server record is one account and its API token, so the
manifest leaves it out.

The plugin keeps a few marks in the plugin store the host provides, one key per service: `suspended:<service id>` while a service is suspended, `was-running:<service id>` while a plan change has powered a running droplet off, `pending:snapshot:<service id>` and `pending:restore:<service id>` while a snapshot or a restore runs (the action id and a digest of the snapshot name or id, never the name itself; before a rebuild is sent, the digest and the time of the intent with no action id), and `firewall:<service id>` once the plugin made a firewall for the service. A terminate removes all of them. Nothing but the service tag `hostpanel-service-<service id>`, which lets a retried create recognise its own droplet, is ever written on a droplet. The host caps the keys of a plugin store (1000 by default), so that many services with such a mark at the same moment is the limit.

### Firewall

The host's rules become one DigitalOcean cloud firewall named `hostpanel-<service id>` and applied to the droplet only.
The plugin reads, replaces and deletes only a firewall of that name that holds the droplet. The firewalls of the
customer are never read, changed or deleted, and the droplet may also be in other firewalls, whose rules add up with
ours on the platform's side. A cloud firewall only allows traffic, so:

- A rule that denies is refused, and so is a rule for any protocol (`Any`), and a rule with invalid ports or an address
  that is not an IP address or a network. The whole set is refused (`Other`) before any request is sent.
- A rule that carries a description is refused (`Other`) before any request, because a cloud firewall rule has no description and the text would be dropped silently.
- A direction with no rule drops all of its traffic. A set that has inbound rules and no outbound rule would cut the
  droplet off, so the plugin adds the rules that allow all outbound traffic (TCP and UDP on every port, and ICMP, to
  any address) and hides them again when the rules are read back, so the set reads back as it was written. A set that has outbound rules and no inbound rule would lock the droplet out, SSH included, so it gets the same rules that allow all inbound traffic, from any address, hidden again on read.
- A set with no rule has no firewall: the plugin deletes its firewall, because a firewall with no rule would drop all
  traffic. A repeat is `AlreadyApplied`.
- A rule with no ports is every port (`0` on the platform's side, also what ICMP has), a rule with no address is any
  address (`0.0.0.0/0` and `::/0`), and each rule of the host is one rule of the firewall, so a set that was written
  reads back the same. A set the firewall already holds is `AlreadyApplied`, without a change.
- A terminate deletes the firewall the plugin made, once the droplet is deleted, and only when the plugin's store says it
  made one. A token that may not manage firewalls does not hold the terminate back: the refusal is logged and the
  droplet, which bills, is deleted.
- The token must be allowed to manage firewalls. A
  token that may not gets `AccessDenied` for the firewall calls.
- DigitalOcean documents no limit on the number of rules, so none is checked and `LimitReached` is never reported.


## Behaviour to know

- The `Pending` outcome is used only by the snapshot and the restore. Power on, stop, reboot, suspend and the plan change
  wait for their action inside the call and answer `Succeeded` or
  `AlreadyApplied`; answering `Pending` for power, reboot and resize is not implemented in this release.
- The root password a client asked for is written into the cloud-init user data of the create. DigitalOcean keeps the
  user data with the droplet and serves it to the droplet's own processes through the metadata service for as long as
  the droplet lives, so anyone who can run a command inside the droplet can read the root password from there. Tell
  clients to change it on first login. It is never sent in an address and never logged.
- With an SSH public key the password stays for the console, but SSH password login is switched off (`ssh_pwauth:
  false`). Without a key it is switched on, because the password is then the only way in.
- A rebuild and a root password reset are `NotSupported`: the only moment DigitalOcean takes a chosen root password is
  the first boot configuration of a create.
- The plugin cannot tell why DigitalOcean refused a create (an unknown region, a droplet limit, an invalid size): all
  of them are `422 unprocessable_entity` with no separate error id, so the refusal is `Other` and nothing is created.
  `LimitReached` is never reported, and the platform's sentence is never read or logged.
- These limits are the platform's, checked against the API reference
  (https://docs.digitalocean.com/reference/api/reference/droplet-actions/): the `rebuild` action takes only `type` and
  `image`, with no user data, password or SSH key, and `password_reset` "Resets the root password for a Droplet. A new
  password will be provided via email", so no caller-chosen password can be set after the create.
- A create at the account's droplet limit and a create of a size the region has no capacity for are both refused
  `Other` with nothing created (covered by `Create_QuotaOrCapacityRefusal_IsRefusedWithOtherAndNothingIsCreated`); the
  reference documents no error id for either.
- Locations come from `GET /v2/regions` (paged, `slug`, `name`, `available`, `features`, `sizes`). A region is listed
  once, only when `available` is true, named as DigitalOcean names it (the API gives no country or city), with the
  orderable sizes from `GET /sizes` whose `regions` name it (the same rule as the plan list and the create). A create
  uses the location the host chose and falls back to the `region` setting; a `vpcUuid` belongs to one region, so a
  product with a private network must use a location of that network's region (the platform refuses the create
  otherwise, `Other`). The token needs `regions:read` for the list. A rebuild cannot be implemented: DigitalOcean's rebuild action takes
  only an image and does not answer a root password, while the SDK's `VirtualServerRootPassword` reads a null password
  as "the requested password was applied".
- DigitalOcean keeps no name unique, so two creates for the same service and name that run at the same moment can make
  two droplets, and the plugin does not guard against it.
- A plan change that is interrupted by a fault or an answer that leaves the outcome unknown leaves the droplet off and
  marked with the key `was-running:<service id>` in the plugin store; the retry finishes the resize if it is not done and
  starts the droplet again. A plan change the platform refuses outright starts the droplet again and removes the key
  before it answers the refusal, so the key is left only where a retry is needed.
- After a create whose answer was lost, the platform may not list the new droplet under its service tag at once. The
  tag listing can lag behind a create by a short while, and a retry inside that window finds nothing under the tag, so
  it creates a second droplet that bills. The plugin cannot close the window; a retry should come after it.
- Two droplets under the tag of one service cannot be told apart. Every operation on a service without a reference,
  a terminate included, throws and changes nothing, and an operator has to delete the extra droplet.
- DigitalOcean documents no sort order for the droplet list, so a listing that runs while droplets are created or
  deleted can show one twice or miss one.

## Assumptions to verify against a real account

The tests run against a fake written from the DigitalOcean documentation, not against the real API. Check these with a
test account before the first release:

- `GET /droplets?tag_name=` filters by tag and answers an empty list, not a 404, for a tag that does not exist.
- A droplet created with a tag shows up under `GET /droplets?tag_name=` at once. If the listing lags behind the create,
  a create retried after a lost answer can make a second droplet, and the length of the window is not known.
- `POST /droplets` accepts `tags` (creating a tag it does not know yet), `ipv6`, `monitoring`, `backups`, `vpc_uuid`
  (left out when not set) and `user_data` as top level members, answers 202 with the droplet and `links.actions` holding an action whose `rel` is `create`, and the droplet's networks are empty until the
  action completed.
- An action's `status` is `in-progress`, `completed` or `errored`, `GET /actions/{id}` reads it, and a droplet action
  answers 201. The `shutdown` action errors or stays in progress when the system does not shut down.
- `DELETE /droplets/{id}` answers 204.
- The error body is `{"id": "...", "message": "..."}` with the ids `not_found` (404), `unauthorized` (401), `forbidden`
  (403) and `unprocessable_entity` (422), and a 404 for a missing droplet carries `not_found`.
- `cloud-init` on the official distribution images is recent enough to read `chpasswd` with `users` entries of type
  `text`, `ssh_pwauth` and the `users` entry for root, which is how the requested root password and the SSH key are
  applied.
- `GET /images/{slug}` finds a public distribution image by its slug, and `GET /images?type=distribution` lists the
  public distributions with `slug`, `public` and a `status` of `available` for the ones that can be installed.
- `GET /sizes` lists `slug`, `vcpus`, `memory` (megabytes), `disk` (gigabytes), `transfer` (terabytes), `regions` and
  `available`, and a size that is not offered in the configured region makes the create answer 422.
- `resize` with `disk: true` needs a powered off droplet.
- `GET /droplets` answers `links.pages.next` when there is a next page, accepts `per_page` from 1 up to 200 and reports
  `meta.total`.
- A droplet reports `locked` while another action holds it, and `size_slug`, `memory` (megabytes), `disk` (gigabytes)
  and a `size` object with `transfer` (terabytes).
- `GET /monitoring/metrics/droplet/cpu`, `memory_total` and `memory_available` take `host_id`, `start` and `end` (seconds
  since the epoch) and answer `data.result[]` series with `metric` labels (`mode` for processor time, which is a counter
  of seconds per mode, one series per mode) and `values` as `[time, "value"]` pairs, memory in bytes. A droplet without
  the agent answers 422, 404 or an empty result, which the plugin reads as no figure.
- `resize` with `disk: false` keeps the disk, and still needs a powered off droplet. The plugin refuses a plan with a
  smaller disk than the droplet has in both cases; verify that `disk: false` may not go to a smaller disk before
  relaxing it.
- A size lists every region it is offered in under `regions`, so a size that is not offered in the configured region is
  recognised from that list, as the plan list and the create rely on.
- `GET /droplets/{id}/snapshots` lists `id` (a number), `name`, `created_at`, `size_gigabytes` and a `type` of `snapshot`
  or `backup`, and the snapshot made by a `snapshot` action appears in it once the action completed. The `snapshot`
  action takes a `name`, and a droplet held by another action answers 422.
- The `rebuild` action takes the numeric id of a snapshot as `image`, and replaces the disk by it.
- `DELETE /snapshots/{id}` answers 204, and 404 with `not_found` for a snapshot that is gone.
- A cloud firewall takes `name`, `inbound_rules`, `outbound_rules`, `droplet_ids` and `tags`, in a `POST` and in a `PUT`
  that replaces the whole description. A rule has `protocol`, `ports` and `sources` (inbound) or `destinations`
  (outbound) with `addresses`; a rule without `action` allows.
- An ICMP rule is accepted with `ports` `0`: the documentation says only that an ICMP rule always reads back as `0`, and
  its examples hold no ICMP rule. The all outbound rules the plugin adds contain one, so a `422` on the first
  create of a firewall points here.
- A firewall with an empty direction drops all of that direction's traffic, which is why the plugin adds the rules that
  allow all traffic of a direction to a set that names none for it.
- `GET /firewalls` lists every firewall of the account with its `droplet_ids`, and the names of the firewalls the
  plugin makes are accepted (letters, digits and hyphens).
- A `422` on a snapshot of a droplet at its snapshot limit, and a `422` on a snapshot name the platform does not accept,
  are the same answer as a locked droplet, which is why neither is mapped to a refusal.

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

The marketplace pictures in `screenshots/` are rendered from the SVG sources in `design/`.

Read `rules/` before changing anything. Releases are described in `rules/plugin.md`.

## Brand assets

The DigitalOcean name and logo belong to their owner and are used here only to identify the integration. The logo comes
from the official DigitalOcean press kit (https://www.digitalocean.com/press, the archive `DO Logo Assets.zip`).

- `src/Innovayse.Hostpanel.Plugins.DigitalOcean/assets/icon.png` is the plugin icon: the official square DigitalOcean
  app icon (180 by 180 pixels, unaltered), so it stays readable at small sizes and on dark backgrounds.
- The cover and the screenshots in `screenshots/`, and their sources in `design/`, embed that same logo unchanged on a
  white ground, with clear space around it.
