namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

/// <summary>
/// The members of an instance that change while the platform works on it, as the fake shows them.
/// </summary>
/// <param name="Status">The <c>status</c> word.</param>
/// <param name="Power">The <c>power_status</c> word.</param>
/// <param name="Server">The <c>server_status</c> word.</param>
/// <param name="Plan">The id of the plan.</param>
/// <param name="OsId">The id of the installed system.</param>
/// <param name="MainIp">The <c>main_ip</c> text.</param>
internal sealed record FakeState(string Status, string Power, string Server, string Plan, int OsId, string MainIp);
