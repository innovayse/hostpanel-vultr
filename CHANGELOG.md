# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.2.0] - 2026-11-21

### Changed

- The plugin is built on Hostpanel.Sdk 3.11.0. The virtual server console capability that release adds is not declared,
  because this plugin has no call that opens a console session and answers `NotSupported` to it.

### Fixed

- Usage no longer fails as a whole when the bandwidth call of the platform fails. A failed call leaves the traffic
  figure out while the rest of the usage is still answered.

## [1.1.0] - 2026-11-20

### Added

- Usage now reports the outbound traffic used in the current calendar month, from `GET /instances/{id}/bandwidth`.
  Processor load stays absent, because the API has no figure for it.

### Changed

- The suspended mark of an instance is kept in the host's plugin store, no longer in the tags of the instance, because
  Vultr replaces all tags in one write and a tag written by someone else could be lost. The only tag the plugin writes
  is `hostpanel-service-<service id>`, once, when it creates the instance, and it is never rewritten. The plugin takes
  the plugin store in its constructor. An instance that an earlier version tagged `hostpanel-suspended` is not
  recognised as suspended any more; no host called the plugin before this release. A terminate clears the marks of the
  deleted instance.
- A rebuild that is retried by the host after a timeout no longer erases the disk a second time. The plugin sets a
  reinstalling mark in the plugin store before it sends the reinstall and clears it when the platform has refused the
  call or the end of the reinstall has been seen. A retry that finds the mark waits until the instance has settled,
  clears the mark and answers `Other` without sending a call, because the root password the platform generated was only
  in the answer of the first call. The client asks for a new rebuild when it needs a password.
- The plugin is built on `Hostpanel.Sdk` 3.10.0, pinned as `[3.10.0]`. `minHostVersion` is unchanged, because the plugin
  uses no member that is new since 3.7.0.

## [1.0.1] - 2026-11-12

### Changed

- The documentation now names the window in which a suspension can lose a tag added by someone else between the read
  and the write of the tags, and says that a rebuild which times out is retried by the host as a second, destructive
  reinstall.
- The plugin is built on `Hostpanel.Sdk` 3.7.0, pinned as `[3.7.0]`.
- The secret mask of a printed root password is `SecretMask.Text` of the SDK, and the private copy of the text is gone.
- A call is sent, its body read and the address of the answer checked by `PluginHttp` of the SDK. The hand written
  bounded body reader, the deadline made with a linked token and `VultrEndpoint.IsApiAddress` are removed. The sender
  maps every `PluginHttpFault` to the plugin's own `VultrApiException` in one place, so the failure kinds and messages
  do not change. The headers and the body of an answer now each have the deadline of 30 seconds, where before one
  deadline covered both.
- A test proves with `PluginHttpContract.AssertRedirectIsNotFollowedAsync` that a client that does not follow redirects
  hands a redirect back as it is.

## [1.0.0] - 2026-11-12

### Added

- First release: the Vultr virtual server plugin for Hostpanel, built on `Hostpanel.Sdk` 3.6.0. It creates, starts, halts, reboots, suspends, unsuspends and deletes instances, reinstalls them, upgrades the plan, reads usage, lists plans, operating systems and instances, and tests the connection. The console and the root password reset answer not supported, because the API has no call for them.
- The icon, cover and screenshots use the official Vultr logo from its brand assets page, unchanged.
