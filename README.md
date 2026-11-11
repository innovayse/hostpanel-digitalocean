# Hostpanel DigitalOcean plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A virtual server plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs droplets on DigitalOcean. It is owned
and published by Innovayse. It is an external plugin: a separate .NET class library that references only the published
`Hostpanel.Sdk` package and implements `IVirtualServerPlugin` and `IVirtualServerListPlugin`.

- Plugin id: `digitalocean`, type `Provisioning`, capabilities `virtualServer` and `virtualServerList`, server module
  `digitalocean`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.6.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

One plugin instance serves every DigitalOcean account. The host sends the server record with each call and the plugin keeps no
state. The provisioning reference of a virtual server is its droplet id. A plan is a DigitalOcean size, named by its slug (for
example `s-1vcpu-2gb`), and an image is a distribution image, named by its slug (for example `ubuntu-24-04-x64`).

| Host operation | DigitalOcean call (API v2) | Notes |
|---|---|---|
| Create | `GET /droplets?tag_name=`, `GET /sizes`, `GET /images/{slug}`, `POST /droplets` | Keyed on the droplet name and the tag `hostpanel-service-<service id>`. A droplet the service tagged that holds the name is the earlier attempt: `AlreadyApplied` with its reference. DigitalOcean keeps no name unique, so another droplet with the same name does not stop the create. The size and the image are looked up first (`PackageUnknown`, `ImageUnknown`). The call waits for the create action and reads the droplet again for its addresses. The root password and an SSH key reach the droplet in its first boot configuration (cloud-init user data). |
| Start, stop | `power_on`, `power_off` actions | The droplet is read first; one already in the wanted state is `AlreadyApplied`. Stop is a hard power off. A droplet that is new, locked or archived makes the call throw so the host retries. |
| Reboot | `reboot` action | A soft reboot. A stopped droplet is refused (`Other`). |
| Suspend, unsuspend | `POST` and `DELETE /tags/hostpanel-suspended/resources`, `power_off` action | DigitalOcean has no suspension. Suspend puts the tag `hostpanel-suspended` on the droplet first (creating the tag when the account does not know it), then powers the droplet off. Start, reboot, plan change, rebuild and password reset are refused with `AccessDenied` while the tag is on. Unsuspend takes the tag off and does not start the droplet. |
| Terminate | `DELETE /droplets/{id}` | Really deletes the droplet, because DigitalOcean bills it by the hour until it is deleted. Only the platform's own `404` with the error id `not_found` counts as already gone (`AlreadyApplied`). A reference the plugin never issued names no droplet and is `AlreadyApplied` without a request. |
| Rebuild | `rebuild` action | Erases the disk. The image is looked up first. The answer carries no password. |
| Change plan | `power_off`, `resize` with `disk: true`, `power_on` actions | The disk grows to the size of the new plan, which cannot be undone, so a plan with a smaller disk than the droplet has is refused. A droplet that was running ends running; one that was off stays off. |
| Reset root password | `password_reset` action | Needs a running droplet. DigitalOcean mails the new password to the owner of the account and does not return it, so the answer carries no password. |
| Console | none | DigitalOcean offers no console session over its API: `NotSupported`. |
| Usage | `GET /droplets/{id}` | Power state, and the memory and disk of the size, in bytes. No processor load, no figure in use and no traffic. |
| Plans, images | `GET /sizes`, `GET /images?type=distribution` | Every page is read. Sizes that cannot be ordered, and images that are private, retired or not available, are left out. |
| List servers | `GET /droplets` | Pages of 200; the cursor is the next page number. A droplet with the suspended tag is listed as suspended. |
| Test connection | `GET /droplets` | Never throws for a platform that cannot be reached. The count is `meta.total`; DigitalOcean reports no version. |

All calls go through the host's `IPanelTransport`; the plugin never creates its own `HttpClient`. Reads are GET and every change is
a POST or a DELETE with a JSON body, so no secret is ever in an address.

### Fail closed

A refusal is decided from the HTTP status and the error `id` only, never from the message text, which can echo what the caller
sent. Only these answers are outcomes: `404 not_found`, `401 unauthorized`, `403 forbidden`, and, on a create only,
`422 unprocessable_entity`. Everything else (429, 5xx, a 422 on a change of an existing droplet, an unknown id, an answer that is
not the platform's JSON, an action that errors or is still in progress after about three minutes) is thrown, so the host retries.
Every call has a deadline of 30 seconds and the plugin reads at most 8 MiB of an answer; a call that is slower or an answer that is
larger is thrown. The token is only ever sent in the authorization header over HTTPS; a server record saved without SSL is treated
as not configured. The token and root passwords never appear in a log line, an exception message or a printed result.

## Credentials

The host server record supplies the **host name** `api.digitalocean.com`, SSL on, the port empty (443), and the **API token**: a
personal access token with read and write scope. One server record is one account.

## Settings

| Key | Meaning |
|---|---|
| `region` | The slug of the region new droplets are created in, for example `fra1`. Required. A create is refused (`Other`) without a request when it is missing or is not a slug. |

## Behaviour to know

- The root password a client asked for is written into the cloud-init user data of the create, which DigitalOcean keeps with the
  droplet. It is never sent in an address and never logged.
- Rebuild and password reset cannot set a chosen password. After a rebuild the password may be the one of the first boot, or one
  DigitalOcean mails to the account owner.
- The plugin cannot tell why DigitalOcean refused a create (an unknown region, a droplet limit, an invalid size): all of them are
  `422 unprocessable_entity`, so the refusal is `Other`. `LimitReached` is never reported.
- DigitalOcean keeps no name unique, so two creates for the same service and name that run at the same moment can make two
  droplets, and the plugin does not guard against it.
- A plan change that is interrupted after the power off leaves the droplet stopped; the retry answers `AlreadyApplied` and the host
  starts the droplet.
- DigitalOcean documents no sort order for the droplet list, so a listing that runs while droplets are created or deleted can show
  one twice or miss one.

## Assumptions to verify against a real account

The tests run against a fake written from the DigitalOcean documentation, not against the real API. Check these with a test
account before the first release:

- `GET /droplets?tag_name=` filters by tag and answers an empty list, not a 404, for a tag that does not exist.
- `POST /droplets` accepts `tags` (creating a tag it does not know yet), `ipv6` and `user_data`, answers 202 with the droplet and
  `links.actions` holding an action whose `rel` is `create`, and the droplet's networks are empty until the action completed.
- An action's `status` is `in-progress`, `completed` or `errored`, `GET /actions/{id}` reads it, and a droplet action answers 201.
- `GET /tags/{name}` answers 404 for a tag that does not exist, `POST /tags` creates it, and `POST` and `DELETE`
  `/tags/{name}/resources` with `{"resources":[{"resource_id":"<id>","resource_type":"droplet"}]}` answer 204.
- The error body is `{"id": "...", "message": "..."}` with the ids `not_found` (404), `unauthorized` (401), `forbidden` (403) and
  `unprocessable_entity` (422), and a 404 for a missing droplet carries `not_found`.
- `cloud-init` on the official distribution images honours `chpasswd` with `list` and `ssh_pwauth: true` and the `users` entry for
  root, which is how the requested root password and the SSH key are applied.
- `GET /images/{slug}` finds a public distribution image by its slug, and `GET /images?type=distribution` lists the public
  distributions with `slug`, `public` and a `status` of `available` for the ones that can be installed.
- `GET /sizes` lists `slug`, `vcpus`, `memory` (megabytes), `disk` (gigabytes) and `available`, and a size that is not offered in
  the configured region makes the create answer 422.
- `resize` with `disk: true` needs a powered off droplet, and `password_reset` needs a running one.
- `GET /droplets` answers `links.pages.next` when there is a next page, accepts `per_page` up to 200 and reports `meta.total`.
- A droplet reports `locked` while another action holds it, and `size_slug`, `memory` (megabytes) and `disk` (gigabytes).

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

The marketplace pictures in `screenshots/` are rendered from the SVG sources in `design/`.

Read `rules/` before changing anything. Releases are described in `rules/plugin.md`.

## Brand assets

The DigitalOcean name and logo belong to their owner and are used here only to identify the integration. The logo comes from the
official DigitalOcean press kit (https://www.digitalocean.com/press, the archive `DO Logo Assets.zip`).

- `src/Innovayse.Hostpanel.Plugins.DigitalOcean/assets/icon.svg` is `Logos-RGB/Stacked/svg/logo-stacked-black-RGB.svg` from that
  archive with its paths, shapes and colours unchanged. Only `role="img"` and a `<title>` were added, and the editor comment of
  the generator was dropped.
- The cover and the screenshots in `screenshots/`, and their sources in `design/`, embed that same logo unchanged on a white
  ground, with clear space around it.
