# Hostpanel Vultr plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A virtual server plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs servers on Vultr. It is owned and
published by Innovayse. It is an external plugin: a separate .NET class library that references only the published
`Hostpanel.Sdk` package and implements `IVirtualServerPlugin` and `IVirtualServerListPlugin`.

- Plugin id: `vultr`, type `Provisioning`, capabilities `virtualServer` and `virtualServerList`, server module `vultr`,
  manifest version 2.
- SDK: `Hostpanel.Sdk` **3.11.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

One plugin instance serves every Vultr account. The host sends the server record with each call and the plugin keeps no
state. The provisioning reference of a virtual server is its Vultr instance id, a UUID. A plan is a Vultr plan id (for
example `vc2-1c-1gb`), an image is a Vultr operating system, identified by its number as text (for example `215`).

| Host operation | Vultr API v2 call | Notes |
|---|---|---|
| Create | `GET /instances?label=`, `GET /plans`, `GET /os`, `POST /instances` | Keyed on the label and a tag. The plugin tags the instance `hostpanel-service-<service id>`. Vultr does not keep labels unique, so the plugin looks the label up first: an instance that holds the label and carries the tag of the same service is the earlier attempt (`AlreadyApplied` with its reference); an instance that holds the label without that tag makes the name `NameInvalid`. The plan (in the region of the settings) and the system are looked up first (`PackageUnknown`, `ImageUnknown`). The paid automatic backups are sent as `disabled`. The call waits until the instance is active, powered on and up, and answers its addresses and the root password from the create answer. An earlier attempt that is still being created is not answered but thrown, so the host asks again once its state is final. An SSH key is authorized for root through cloud-init user data. |
| Start, stop | `POST /instances/{id}/start`, `.../halt` | The state is read first; an instance already in the wanted state is `AlreadyApplied`. After the call the plugin waits until the platform shows the state. An instance that is changing state makes the call throw so the host retries. |
| Reboot | `POST /instances/{id}/reboot` | Not waited for, because the platform shows no state that changes. A stopped instance is refused (`Other`). |
| Suspend, unsuspend | plugin store, `halt` | Suspend sets the suspended mark in the plugin store first, then halts the instance. Start, reboot, plan change, reinstall are refused with `AccessDenied` while the mark is set. Unsuspend clears the mark and does not start the instance. No tag is written. |
| Terminate | `DELETE /instances/{id}` | Really deletes the instance and waits until the platform no longer holds it. Only the platform's own 404 answer, whose body repeats the status 404, counts as already gone (`AlreadyApplied`). |
| Rebuild | `POST /instances/{id}/reinstall`, or `PATCH /instances/{id}` with `os_id` | The system the instance runs is reinstalled; another system is installed in its place. Erases the disk. Answers the root password the answer carries; an answer without one is refused (`Other`). The wait takes the instance as up only after it has been seen to change, because the platform may go on showing the old state for a moment. |
| Change plan | `PATCH /instances/{id}` with `plan` | The plan is looked up in the region of the instance. A plan with a smaller disk than the instance has is refused (`Other`), because a disk cannot shrink. Waits until the platform shows the instance settled on the plan. |
| Reset root password | none | The API has no call for it. A known instance answers `NotSupported`. |
| Console | none | The API has no call for it. A known instance answers `NotSupported`. |
| Usage | `GET /instances/{id}`, `GET /instances/{id}/bandwidth` | Power state, the memory and disk of the plan, the outbound traffic of the current calendar month (UTC) and the monthly traffic the plan allows, in bytes. No processor or in use figures. |
| Plans, images | `GET /plans`, `GET /os` | Every page is read. Plans the region of the settings does not offer, and systems that need more than an id (uploaded images, snapshots, backups, applications), are left out. |
| List servers | `GET /instances` | Pages of 100; the cursor is the one Vultr hands out. |
| Test connection | `GET /instances` | Never throws for a platform that cannot be reached. The count is `meta.total`; Vultr reports no version. |

All calls go through the host's `IPanelTransport`; the plugin never creates its own `HttpClient`.

### Fail closed

A refusal is decided from the HTTP status and the `status` member of the error body only, never from the message text, which
is not even read. Only these answers are outcomes: `404`, `401` and `403`, each with a body that repeats the same status,
which is what tells an answer of Vultr from one of a proxy in front of it. Everything else (429, 5xx, any other 4xx such as
a rejected request or a limit, a redirect, an answer that is not the platform's JSON, an answer larger than 4 MiB or
slower than 30 seconds, a platform that cannot be reached, a state change that has not happened after ninety seconds, or
three minutes for a create) is thrown as a `VultrApiException`, so the host retries. The exception has a kind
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
| `region` | The id of the region new instances are created in, for example `ewr`. Lower case letters and digits, 2 to 16 characters. Required. The plan list shows the plans this region offers. |

## Behaviour to know

- Vultr never applies the root password a client asked for: it generates one and returns it only in the answer of the create
  and of a reinstall. The SDK has no value for "password unknown", and its contract wants a repeated create to answer
  `AlreadyApplied`, so an answer without a password means that the plugin has none to hand back, not that the requested
  password was applied. It happens when the answer of a create is lost, and when the wait for the new instance runs out (the
  password in hand goes with the exception): the retry finds the instance and answers `AlreadyApplied` with its reference
  and without a password. A client in that state gets a password by a rebuild. A rebuild whose answer carries no password
  is refused with `Other` instead.
- Two first attempts of one create that run at the same moment can both find no instance and create two, because Vultr does
  not refuse a repeated label. Later retries find the instance that carries the tag of the service.
- A create retry that finds its earlier instance still being created throws until the platform has finished.
- A plan change that is interrupted leaves the instance changing state; the retry throws until the platform has settled and
  then answers `AlreadyApplied`.
- **Marks live in the plugin store, not in tags.** Vultr replaces all tags of an instance in one write, so a mark kept in
  a tag could be lost when someone else wrote a tag. The plugin takes the host's plugin-wide store in its constructor and
  keeps the keys `instance:<id>:suspended` and `instance:<id>:reinstalling`, which are present or absent. The only tag the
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

The marketplace pictures in `screenshots/` are rendered from the SVG sources in `design/`, which embed `assets/icon.svg`.

Read `rules/` before changing anything. Releases are described in `rules/plugin.md`.

## Brand assets

The Vultr name and logo belong to their owner and are used here only to identify the integration. The logo comes from the
Vultr brand assets page (https://www.vultr.com/company/brand-assets/), from its logo package
(https://www.vultr.com/marketing-sales-files/vultr-brand-logo.zip), the file `vultr-brand-logo-v2/SVG/logo__on-white.svg`.

- `src/Innovayse.Hostpanel.Plugins.Vultr/assets/icon.svg` is that file, with its paths, style and colours unchanged. Only
  `role="img"` was added and the `<title>` was set to `Vultr`.
- The cover and the screenshots show the logo in its own colours on a light ground, with clear space around it, at 1600 by
  1000.
