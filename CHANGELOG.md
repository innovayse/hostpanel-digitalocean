# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-11-12

### Added

- First release: the DigitalOcean virtual server plugin for Hostpanel, built on `Hostpanel.Sdk` 3.6.0. It creates,
  starts, stops, reboots, suspends, unsuspends and deletes droplets, changes the plan, reads usage, lists plans, images
  and droplets, and tests the connection. A rebuild and a root password reset are not supported, because DigitalOcean
  cannot apply a chosen root password to a droplet that exists.
- The icon, cover and screenshots use the official DigitalOcean logo from the DigitalOcean press kit, unchanged.
