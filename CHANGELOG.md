# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.4.0] - Unreleased

### Added

- A location catalogue (`IVirtualServerLocationPlugin`, capability `virtualServerLocations`) from `GET /v2/regions`: each region once, named by city and country code, with the plans whose `locations` name it. A create uses the location the host chose and falls back to the `region` setting. This replaces the README note that the plugin had no locations catalog.

### Changed

- Built on Hostpanel SDK 3.19.0, so the minimum Hostpanel version is 0.12.0.

- A test and operator notes for the refusal of a create at the account's instance limit or without capacity (thrown, never mapped to `LimitReached`), and the documented limits on the root password reset and a locations catalog.

## [1.3.2] - 2026-11-25

### Fixed

- The minimum host version is now 0.10.0, the first Hostpanel release that ships Hostpanel.Sdk 3.11.0, which this plugin is built on. The marketplace refused the package with a lower minimum, because an older host would be offered a package it cannot load.

## [1.3.1] - 2026-11-25

### Changed

- The listing icon is now the brand's official square app icon instead of a wide wordmark, so it stays readable at small sizes and on dark backgrounds.

## [1.3.0] - 2026-11-21

This release needs a host that knows the Hostpanel.Sdk 3.11.0 contract, so the minimum host version is now 0.8.0.

### Added

- Snapshots, as the `virtualServerSnapshots` capability: list, take, restore and delete. Vultr lists the snapshots of
  the whole account and a snapshot does not name its instance, so the plugin writes the instance id and the name the
  host chose into the description and sees only the snapshots it described for that instance. A service can never list,
  restore or delete a snapshot of another instance or one taken by hand, and the plugin keeps no record of its own. A
  snapshot is taken in the background, so the call answers `Pending` until it exists and then `AlreadyApplied`. Only
  finished snapshots are listed and restored. A name is at most 100 characters of printable ASCII. A snapshot status the
  plugin does not know is thrown, never taken for a finished snapshot. A name with white space at either end is refused,
  because the platform may trim a description and a trimmed one would no longer match, which would start a second paid
  snapshot. When several snapshots carry one description, a finished one is preferred, then one being taken. A snapshot
  quota refusal of the platform (an HTTP 400) is thrown and not mapped to `LimitReached`, because it could not be verified.
- A restore sets a `restoring` mark before the call and answers `Pending`. A repeat sends nothing: it answers `Pending`
  while the instance is changing state and `Succeeded` once it has settled, so the destructive restore is never sent
  twice. If the call itself fails with an unknown outcome the mark stays and a repeat does not send it again either.
- Product options for a create: `backups` (`enabled` or `disabled`, default `disabled`) switches Vultr's paid automatic
  backups on, and `enableIpv6` (`true` or `false`, default `true`) decides whether the server gets an IPv6 address. Any
  other value is refused with `Other` before anything is sent. They replace the two fixed values the create sent before.

### Changed

- A repeated create whose earlier answer was lost is now answered `AlreadyApplied` with `PasswordUnknown` set, so the
  host knows the generated root password is gone and offers a reset instead of showing an empty password.
- A start, a stop, a suspend (its halt), a plan change or a terminate that Vultr accepted and has not shown after ninety
  seconds is now answered `Pending` instead of being thrown, and the host repeats the call. A plan change sets a mark
  before the call, so a repeat that still finds the instance changing and on the old plan answers `Pending` and does not
  send the move again. A create and a reinstall still throw when they do not show in time, because the root password is
  only in the answer of the call that makes it.

### Not declared

- The backups capability: the Vultr API has no call that takes a backup or deletes one, and the SDK contract does not
  accept `NotSupported` for those two.
- The firewall capability: the Vultr documentation does not say how a firewall group with no rule behaves, so an empty
  set of rules could not be shown to leave all traffic open.
- The console capability stays off, because the API has no call that opens a console session.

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
