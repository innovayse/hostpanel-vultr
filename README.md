# Hostpanel Vultr plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A virtual server plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs servers on Vultr. It is owned and
published by Innovayse. It is an external plugin: a separate .NET class library that references only the published
`Hostpanel.Sdk` package and implements `IVirtualServerPlugin`, `IVirtualServerListPlugin` and
`IVirtualServerSnapshotPlugin`.

- Plugin id: `vultr`, type `Provisioning`, capabilities `virtualServer`, `virtualServerList`, `virtualServerLocations` and `virtualServerSnapshots`,
  server module `vultr`, minimum host version 0.12.0,
  manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

One plugin instance serves every Vultr account. The host sends the server record with each call and the plugin keeps no
state. The provisioning reference of a virtual server is its Vultr instance id, a UUID. A plan is a Vultr plan id (for
example `vc2-1c-1gb`), an image is a Vultr operating system, identified by its number as text (for example `215`).

| Host operation | Vultr API v2 call | Notes |
|---|---|---|
| Create | `GET /instances?label=`, `GET /plans`, `GET /os`, `POST /instances` | Keyed on the label and a tag. The plugin tags the instance `hostpanel-service-<service id>`. Vultr does not keep labels unique, so the plugin looks the label up first: an instance that holds the label and carries the tag of the same service is the earlier attempt (`AlreadyApplied` with its reference); an instance that holds the label without that tag makes the name `NameInvalid`. The plan (in the location the host chose, or else the region of the settings) and the system are looked up first (`PackageUnknown`, `ImageUnknown`). The paid automatic backups and the IPv6 address follow the product options (see Product options), `disabled` and on by default. The call waits until the instance is active, powered on and up, and answers its addresses and the root password from the create answer. An earlier attempt that is still being created is not answered but thrown, so the host asks again once its state is final. An SSH key is authorized for root through cloud-init user data. |
| Start, stop | `POST /instances/{id}/start`, `.../halt` | The state is read first; an instance already in the wanted state is `AlreadyApplied`. After the call the plugin waits until the platform shows the state. An instance that is changing state makes the call throw so the host retries. A change the platform accepted and has not shown after the wait is answered `Pending`, and the host repeats the call. |
| Reboot | `POST /instances/{id}/reboot` | Not waited for, because the platform shows no state that changes. A stopped instance is refused (`Other`). |
| Suspend, unsuspend | plugin store, `halt` | Suspend sets the suspended mark in the plugin store first, then halts the instance. Start, reboot, plan change, reinstall are refused with `AccessDenied` while the mark is set. Unsuspend clears the mark and does not start the instance. No tag is written. |
| Terminate | `DELETE /instances/{id}` | Really deletes the instance and waits until the platform no longer holds it. A delete the platform has not carried out after the wait is `Pending`. Only the platform's own 404 answer, whose body repeats the status 404, counts as already gone (`AlreadyApplied`). |
| Rebuild | `POST /instances/{id}/reinstall`, or `PATCH /instances/{id}` with `os_id` | The system the instance runs is reinstalled; another system is installed in its place. Erases the disk. Answers the root password the answer carries; an answer without one is refused (`Other`). The wait takes the instance as up only after it has been seen to change, because the platform may go on showing the old state for a moment. |
| Change plan | `PATCH /instances/{id}` with `plan` | The plan is looked up in the region of the instance. A plan with a smaller disk than the instance has is refused (`Other`), because a disk cannot shrink. Waits until the platform shows the instance settled on the plan, and answers `Pending` when it has not by then. |
| Reset root password | none | The API has no call for it. A known instance answers `NotSupported`. |
| Console | none | The API has no call for it. A known instance answers `NotSupported`, and the capability is not declared. |
| Snapshots | `GET /snapshots`, `POST /snapshots`, `DELETE /snapshots/{id}`, `POST /instances/{id}/restore` | See Snapshots below. Backups and a firewall are not implemented, see Not implemented. |
| Usage | `GET /instances/{id}`, `GET /instances/{id}/bandwidth` | Power state, the memory and disk of the plan, the outbound traffic of the current calendar month (UTC) and the monthly traffic the plan allows, in bytes. No processor or in use figures. |
| Locations | `GET /regions`, `GET /plans` | Every page is read. Each region once, with the city, the country code and the plans that name it in their `locations`. |
| Plans, images | `GET /plans`, `GET /os` | Every page is read. Plans the region of the settings does not offer, and systems that need more than an id (uploaded images, snapshots, backups, applications), are left out. |
| List servers | `GET /instances` | Pages of 100; the cursor is the one Vultr hands out. |
| Test connection | `GET /instances` | Never throws for a platform that cannot be reached. The count is `meta.total`; Vultr reports no version. |

All calls go through the host's `IPanelTransport`; the plugin never creates its own `HttpClient`.

### Fail closed

A refusal is decided from the HTTP status and the `status` member of the error body only, never from the message text, which
is not even read. Only these answers are outcomes: `404`, `401` and `403`, each with a body that repeats the same status,
which is what tells an answer of Vultr from one of a proxy in front of it. Everything else (429, 5xx, any other 4xx such as
a rejected request or a limit, a redirect, an answer that is not the platform's JSON, an answer larger than 4 MiB or
slower than 30 seconds, a platform that cannot be reached, a reinstall that has not shown after ninety seconds, or a create after
three minutes) is thrown as a `VultrApiException`, so the host retries. The exception has a kind
(`RateLimited`, `ServerError`, `Unreachable`, `TimedOut`, `Unsettled` or `Unexpected`) and carries nothing of the
transport's own fault, whose text names the host and the port. The waits are measured on the clock, reads included.

The API key is only ever sent in the authorization header, over HTTPS, to `api.vultr.com` on port 443: a server record that
names another host or a port, or that is saved without SSL, is treated as not configured, and an answer that finally came
from another address is thrown. JSON is read exactly: member names in their own case and numbers from numbers only. The key
and root passwords never appear in a log line, an exception message or a printed result.

## Credentials

The host server record supplies the **host name** `api.vultr.com` (no other host is accepted), SSL on, the port empty or
443 (no other port is accepted), and the **API token**: a Vultr API key. One server record is one account. If the key is limited to listed addresses on the Vultr side, the address
of the Hostpanel server has to be among them.

## Settings

| Key | Meaning |
|---|---|
| `region` | The id of the region new instances are created in when the host sends no location, for example `ewr`. Lower case letters and digits, 2 to 16 characters. Required. The plan list shows the plans this region offers. A location the host chose replaces it for that create; one that is not a well formed region id is refused with `Other` before anything is sent, and the plan is looked up in the chosen region. |

## Behaviour to know

- Vultr never applies the root password a client asked for: it generates one and returns it only in the answer of the create
  and of a reinstall. A repeated create whose answer was lost answers `AlreadyApplied` with its reference, no password and
  `PasswordUnknown` set, so the host offers a reset instead of showing an empty password. It happens when the answer of a
  create is lost, and when the wait for the new instance runs out (the password in hand goes with the exception). A client
  in that state gets a password by a rebuild. A rebuild whose answer carries no password is refused with `Other` instead.
- A create the platform refuses because the account is at its instance limit or the plan is out of capacity answers HTTP 400
  with the plain error body (`error`, `status`). Vultr documents no code that tells it from any other bad request, and the
  plugin never reads the message, so the answer is thrown (the host retries, nothing is created), never mapped to
  `LimitReached`.
- Locations come from `GET /v2/regions` (cursor paged, `id`, `city`, `country`, `continent`, `options`). Each region is
  listed once, named by its city and upper cased country code, and offers the plans whose `locations` (from `GET /plans`,
  read once) name it; a region no plan names is listed with no plan. A create uses the location the host chose and
  falls back to the `region` setting.
- Two first attempts of one create that run at the same moment can both find no instance and create two, because Vultr does
  not refuse a repeated label. Later retries find the instance that carries the tag of the service.
- A create retry that finds its earlier instance still being created throws until the platform has finished.
- A plan change that is interrupted leaves the instance changing state; the retry answers `Pending` until the platform has
  settled and then `AlreadyApplied`.
- **Pending.** A start, a stop, a suspend (its halt), a plan change or a terminate that Vultr accepted and has not shown
  within ninety seconds is answered `Pending`; the host repeats the same call, which finds the state the platform has
  reached. A plan change also sets the `changing-plan` mark before the call, and while the instance is still changing and
  shows the old plan a repeat answers `Pending` and does not send the move again. A create and a reinstall cannot answer
  `Pending`, because the root password is only in the answer of the call, so they still throw.
- **Product options.** The operator may enter two options on the product. `backups` is `enabled` or `disabled` (default
  `disabled`): `enabled` switches Vultr's paid automatic backups on for the new server, which cost extra. `enableIpv6` is
  `true` or `false` (default `true`). The words are exact; any other value is refused with `Other` before anything is sent,
  and any other key is ignored.
- **Snapshots.** Vultr lists the snapshots of the whole account and a snapshot does not name its instance. The plugin takes
  each snapshot with the description `hostpanel-<instance id>-<name>`, where the name is the one the host chose (at most 100
  characters of printable ASCII, otherwise refused with `Other`), and sees only the snapshots described that way for the
  instance, so it never lists, restores or deletes a snapshot of another instance or one taken by hand, and keeps no record
  of its own. A create answers `Pending` once Vultr has accepted it and for as long as the snapshot is being taken, then
  `AlreadyApplied`. Names with white space at either end are refused, because the platform may trim a description and a
  trimmed one would no longer match, which would start a second paid snapshot. When several snapshots carry one
  description (two first calls racing), a finished one is preferred, then one being taken, then one with an unknown
  status. Only finished snapshots are listed and restored; a snapshot status other than `pending` and `complete` is
  thrown. A snapshot quota refusal of the platform (an HTTP 400) is thrown, not mapped to `LimitReached`, because the
  documentation does not let a limit be told from another bad request without reading the message. A restore replaces the
  disk and is refused for a suspended instance. It sets the `restoring` mark before the call and answers `Pending`; a
  repeat sends nothing and answers `Pending` while the instance is changing state, then `Succeeded` and clears the mark.
  A restore call whose outcome is unknown (thrown) keeps the mark, so it is never sent twice; if that call never reached
  the platform, the repeat can wrongly answer `Succeeded`, as with a reinstall. A delete of a snapshot that is not the
  instance's, or is gone, is `AlreadyApplied` and sends nothing.
- **Marks live in the plugin store, not in tags.** Vultr replaces all tags of an instance in one write, so a mark kept in
  a tag could be lost when someone else wrote a tag. The plugin takes the host's plugin-wide store in its constructor and
  keeps the keys `instance:<id>:suspended`, `:reinstalling`, `:restoring` and `:changing-plan`, which are present or absent. The only tag the
  plugin writes is `hostpanel-service-<service id>`, once, at creation. A terminate clears the marks of the instance.
- **A rebuild is not erased twice.** The plugin sets the reinstalling mark before it sends the reinstall and clears it when
  the platform refused the call or the end of the reinstall was seen. A rebuild whose change the platform never shows
  within ninety seconds ends in an exception and the mark stays, because the disk may already be erased. The host's retry
  waits until the instance has settled, clears the mark and is refused with `Other` without a call, since the generated
  root password was only in the answer of the first call; the client asks for a new rebuild to get a password. If the
  first call never reached the platform, the retry is refused the same way and nothing is lost but one more request.
- **Account id label.** Vultr needs no `serverAccountIdLabel`: one server record is one account and the plugin never asks
  the host for an account id.
- A listing that runs while instances are created or deleted follows the platform's own cursors.

## Not implemented

- Backups: the API has no call that takes a backup on demand or deletes one, and the SDK contract does not accept
  `NotSupported` for those two, so the `virtualServerBackups` capability is not declared.
- Firewall: the Vultr documentation does not say how a firewall group with no rule behaves, so an empty set of rules could
  not be shown to leave all traffic open, and the `virtualServerFirewall` capability is not declared.
- Console: the API has no call that opens a console session.

## Assumptions to verify against a real account

The tests run against a fake written from the Vultr API documentation as it was understood when the plugin was written, not
against the real API. These points have not been checked and have to be before the first release:

- `GET /instances` takes `label`, `per_page` and `cursor`, answers `instances` and `meta` with `total` and `links.next`, and
  `links.next` is empty on the last page. The plugin does not rely on the label filter being exact: it keeps exact labels only.
- Error answers are `{"error": "...", "status": <HTTP status>}`, and an unknown instance is `404` with that body.
- `POST /instances` accepts `region`, `plan`, `label`, `hostname`, `os_id`, `tags`, `backups`, `enable_ipv6` and base64
  `user_data`, answers `202` with an `instance` that carries `default_password`, and the instance goes from `pending` to
  `active` with `power_status` `running` and `server_status` `ok`, `main_ip` being `0.0.0.0` until an address is assigned.
- `start`, `halt` and `reboot` answer `204`; `reinstall` answers `202` with an `instance` that carries `default_password`;
  `DELETE` answers `204` and a later read answers the platform's own `404`.
- `GET /instances/{id}/bandwidth` answers `{"bandwidth": {"yyyy-MM-dd": {"incoming_bytes": n, "outgoing_bytes": n}}}`; the
  plugin adds up `outgoing_bytes` of the days of the current UTC month, as Vultr counts outbound traffic against the
  allowance. That the period the platform bills is the calendar month, and that the days of the month are all in the
  answer, has to be seen on a real account.
- `PATCH /instances/{id}` takes `plan` (an upgrade; a disk cannot shrink) and `os_id`
  (installing that system and erasing the disk), and answers `202` with an `instance`.
- An instance moved to a new plan shows `status` `resizing` and then `active` with the new `plan`; whether it keeps running
  or must be started afterwards is not assumed, the plugin waits for the plan and a settled state only.
- A settled instance is `active` with `server_status` `none` or `ok`; the words are `none`, `locked`, `installingbooting`
  and `ok`.
- `GET /plans` lists `id`, `vcpu_count`, `ram` in megabytes, `disk` in gigabytes and `locations`; `GET /os` lists `id`, `name`
  and `family`, where the families `iso`, `snapshot`, `backup` and `application` stand for entries that need more than a
  system id.
- An instance carries `ram` in megabytes, `disk` and `allowed_bandwidth` in gigabytes, `os_id`, `region`, `tags` and
  `v6_main_ip`, which is empty when there is none.
- The API version 2 has no console session call and no root password reset call.
- `POST /snapshots` takes `instance_id` and `description`, `GET /snapshots` lists the snapshots of the account with `meta` and
  `links.next` like the other lists, each with `id`, `date_created`, `description`, `size` and `status`, and
  `DELETE /snapshots/{id}` removes one. The words of `status` are `pending` and `complete`; `complete` is the only one read as
  finished, and any other is unknown. The documentation names no longest description, so the plugin keeps its own limit.
- `POST /instances/{id}/restore` takes `snapshot_id`. The plugin does not know how the platform shows the instance while it
  restores. It answers `Pending` while the instance is not settled (not `active`, or its server not `ok`) and `Succeeded` on
  the first repeat that finds it settled, so if the platform shows a settled instance during the restore, that repeat can
  answer `Succeeded` too early.
- After a `reinstall` or an `os_id` change the platform shows the instance as changing (not active, or its server not `ok`)
  for at least one poll of three seconds before it is up again. The plugin waits for that change before it accepts the
  instance as up, and throws after ninety seconds if it never sees it.
- The answer of `PATCH /instances/{id}` with `os_id` carries `default_password`, as the answer of `reinstall` does.
- A plan lists the regions that offer it in `locations`; a plan that names none is not offered anywhere.
- The chosen systems apply cloud-init user data that names the root user and its `ssh_authorized_keys`.
- Instance names: the plugin accepts lower case host names only, and sends the name as the label and as the host name.

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

The marketplace pictures in `screenshots/` are rendered from the SVG sources in `design/`, which show the official logo.

Read `rules/` before changing anything. Releases are described in `rules/plugin.md`.

## Brand assets

The Vultr name and logo belong to their owner and are used here only to identify the integration. The logo comes from the
Vultr brand assets page (https://www.vultr.com/company/brand-assets/), from its logo package
(https://www.vultr.com/marketing-sales-files/vultr-brand-logo.zip), the file `vultr-brand-logo-v2/SVG/logo__on-white.svg`.

- `src/Innovayse.Hostpanel.Plugins.Vultr/assets/icon.png` is the official square Vultr app icon from https://www.vultr.com/,
  unaltered.
- The cover and the screenshots show the logo in its own colours on a light ground, with clear space around it, at 1600 by
  1000.
