# The plugin

> **Required:** every member documented, every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md) · [testing.md](testing.md)

This repository holds one Hostpanel provisioning plugin for Vultr virtual servers, published by Innovayse. The plugin
contract is the `Hostpanel.Sdk` NuGet package, pinned to one released version in `Directory.Packages.props`. Move the pin
deliberately, with a `CHANGELOG.md` entry.

## Layout

```
src/Innovayse.Hostpanel.Plugins.Vultr/
  plugin.json                  the manifest the host reads
  Domain/                      pure rules and value types: names, sizes, addresses, tags, status words, error classification, results
    Enums/                     the enums, with explicit values
    Exceptions/                the one exception for an answer that leaves the outcome unknown
  Application/                 the entry point (VultrProvisioningProvider) and the behaviour it orchestrates
    Interfaces/                ports: the calls the plugin makes to the platform, as IVultrApi
  Infrastructure/              everything that touches the outside world
    Configuration/             the endpoint and credentials, paths, query names, operation labels, polling and read limits
    Dtos/                      the platform's JSON shapes (the Wire records), mapped to Domain types before they leave
    Storage/                   the marks of an instance (suspended, reinstalling, restoring, changing plan) in the host's plugin store
tests/Innovayse.Hostpanel.Plugins.Vultr.Tests/   mirrors src/, plus Architecture/ and Support/
```

Dependencies point inward only: Infrastructure may use Application and Domain, Application may use Domain, Domain uses
nothing of ours. The entry point is the one Application class allowed to build the Infrastructure client, because the host
creates the plugin and the plugin has to compose itself. `Architecture/LayerDependencyTests` enforces this.

## The manifest (`plugin.json`)

- `id` is the plugin id: lower case, digits and single hyphens, never changed after release.
- `author` is `Innovayse`. `type` is `Provisioning`. `capabilities` lists `virtualServer`, `virtualServerList` and
  `virtualServerSnapshots`, the interfaces the provider implements; a capability is declared only when it is implemented,
  and backups, firewall and console are not (a regression test says so). `minHostVersion` is 0.10.0, the first host that knows
  the SDK 3.11.0 contract. `serverModules` lists the module ids the plugin serves.
- `entryPoint` is the full name of the provider class and must be updated if the class moves.
- `version` equals `<Version>` in the project file and the release tag, without the `v`.

## What a plugin may and may not do

- **Never carry the host's assemblies.** The SDK is referenced with `ExcludeAssets="runtime"`: the host already loads it.
- **Reach the platform only through `IPanelTransport`.** The plugin never creates its own `HttpClient`.
- **The key goes only to the API's own host and port**, `api.vultr.com` on 443. A server record that names another host or
  port gets no endpoint. An answer that finally came from another address, and a redirect, are thrown.
- **A transport fault is wrapped, never passed on.** Infrastructure turns every `HttpRequestException` and `IOException` into
  a `VultrApiException` of kind `Unreachable` without the inner exception, because the message of a fault names the host
  and the port. Every unknown outcome is a `VultrApiException` with a kind (`RateLimited`, `ServerError`, `Unreachable`,
  `TimedOut`, `Unsettled`, `Unexpected`), and Application catches that type only.
- **JSON is read exactly**: plain `JsonSerializerOptions`, member names in their own case, numbers from numbers only.
- **Time is the injected `TimeProvider`**: the deadline of a call, the pause between two reads and the total time of a wait
  (90 seconds, 180 for a create, reads included). Tests move a fake clock and wait for nothing.
- **The root password is returned once.** Vultr generates it and returns it only in the answer of the create and of a
  reinstall. A repeated create answers `AlreadyApplied` without one and with `PasswordUnknown` set; a rebuild without a
  password is refused with `Other`.
- **Never log or report the API key or a root password, and never put one in an address.** The key travels only in the
  authorization header.
- **Refusals, missing servers and unsupported operations are outcomes**, never exceptions. Throw only when the result is
  unknown (a transient answer, a rate limit, a locked server, a timeout), so the host retries.
- **A refusal is decided from the HTTP status and the structured `status` member of the error body only**, never from its
  message text. The message is not even read.
- **A rate limit (429) and a server error (5xx) are thrown**, never turned into an outcome.
- **Every read of an answer is bounded**: by a size limit and by a deadline, so a slow or endless answer cannot hold a worker.
- **A state change is waited for within a bounded time.** For a power change, a plan change or a delete that has not
  happened by then, the answer is `Pending` and the host repeats the call, which reads the state first. A create and a
  reinstall are thrown instead, because their answer carries the only copy of a root password. For a
  reinstall or a rebuild the reinstalling mark stays, so the host's retry does not erase the disk a second time.
- **Snapshots are found by their description.** The platform lists the snapshots of the whole account and a snapshot names
  no instance, so the plugin writes `hostpanel-<instance id>-<name>` and works only on the snapshots described that way for
  the instance. It never acts on a snapshot of another instance, keeps no record and reads a status word by its exact name.
- **Tags are written as a whole, so the plugin writes only one, once.** The service tag is sent when an instance is
  created and the tags are never rewritten. The suspended, reinstalling, restoring and changing plan marks live in the plugin store
  (`Infrastructure/Storage`), keyed by the instance id, so a tag someone else writes can never be lost.
- **A vendor word is read by its exact name** (a `switch` on constants), never with `Enum.TryParse`, which also accepts
  comma lists and numbers.
- **Every operation is idempotent**, as the SDK contract states.
- **Vultr bills an instance until it is deleted**, so terminate really deletes, and a missing instance is
  recognised only from the platform's own `404` answer whose body repeats `status` 404.
- **A create is keyed on the label and a `hostpanel-service-<id>` tag**: Vultr does not keep labels unique, so the plugin
  looks the label up first and treats only an instance that carries the tag of the same service as its earlier attempt.
- **No external product names, internal system names or real server data** in code, comments, fixtures or documentation.

## Signing and release

An uploaded package carries a detached Ed25519 signature, `plugin.sig`, at its root, made by the release workflow in the
protected `release` environment. The private key never enters this repository.

1. Bump `<Version>` in the project file, `version` in `plugin.json`, and add a `CHANGELOG.md` section headed `## [X.Y.Z]`
   with at least 10 characters of notes.
2. Merge to `main`; `ci.yml` must be green.
3. Push the tag `vX.Y.Z`. `release.yml` verifies the versions, builds and tests, then stops at the `release` environment,
   signs the package and uploads it to the plugin marketplace.
