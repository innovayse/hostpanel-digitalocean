# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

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
