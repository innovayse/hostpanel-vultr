using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Vultr.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Storage;

/// <summary>
/// Keeps the marks of the instances in the host's plugin store. A mark is a key that is present or absent, named by
/// <see cref="VultrMarkKeys"/>.
/// </summary>
internal sealed class VultrMarkStore : IVultrMarks
{
    /// <summary>
    /// The plugin-wide store the host provides, scoped to this plugin alone.
    /// </summary>
    private readonly IPluginStore _store;

    /// <summary>
    /// Initializes the store of marks.
    /// </summary>
    /// <param name="store">The plugin-wide store the host provides.</param>
    public VultrMarkStore(IPluginStore store)
    {
        _store = store;
    }

    /// <inheritdoc/>
    public async Task<bool> IsSetAsync(Guid id, VultrMark mark, CancellationToken ct)
    {
        return await _store.GetAsync(VultrMarkKeys.For(id, mark), ct) is not null;
    }

    /// <inheritdoc/>
    public async Task SetAsync(Guid id, VultrMark mark, bool present, CancellationToken ct)
    {
        var key = VultrMarkKeys.For(id, mark);
        if (present)
        {
            await _store.SetAsync(key, VultrMarkKeys.SetValue, ct);
        }
        else
        {
            _ = await _store.RemoveAsync(key, ct);
        }
    }

    /// <inheritdoc/>
    public async Task ClearAsync(Guid id, CancellationToken ct)
    {
        foreach (var mark in Enum.GetValues<VultrMark>())
        {
            _ = await _store.RemoveAsync(VultrMarkKeys.For(id, mark), ct);
        }
    }
}
