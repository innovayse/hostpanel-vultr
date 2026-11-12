# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- The documentation now names the window in which a suspension can lose a tag added by someone else between the read
  and the write of the tags, and says that a rebuild which times out is retried by the host as a second, destructive
  reinstall.

## [1.0.0] - 2026-11-12

### Added

- First release: the Vultr virtual server plugin for Hostpanel, built on `Hostpanel.Sdk` 3.6.0. It creates, starts, halts, reboots, suspends, unsuspends and deletes instances, reinstalls them, upgrades the plan, reads usage, lists plans, operating systems and instances, and tests the connection. The console and the root password reset answer not supported, because the API has no call for them.
- The icon, cover and screenshots use the official Vultr logo from its brand assets page, unchanged.
