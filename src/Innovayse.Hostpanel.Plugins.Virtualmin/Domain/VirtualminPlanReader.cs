using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// Turns an entry of the panel's plan listing into the package the host shows. The only place that knows the labels of
/// a plan; only the limits the panel states in a unit the plugin knows are reported, and every other limit is absent.
/// </summary>
internal static class VirtualminPlanReader
{
    /// <summary>Reads one entry of a plan listing.</summary>
    /// <param name="entry">The entry; a plan listing names each entry by the plan's id.</param>
    /// <returns>
    /// The package, or <see langword="null"/> when the entry states no plan name. The disk quota is scaled from quota
    /// blocks to bytes; the traffic and inode limits are never reported, because the plan listing states no unit for
    /// the first and has no label for the second. A limit that is missing, written in words (such as unlimited) or zero
    /// is absent.
    /// </returns>
    public static PanelPackageDetails? Read(VirtualminEntry entry)
    {
        var name = entry.First(VirtualminFields.PlanEntryName);
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        return new PanelPackageDetails(
            name,
            VirtualminFigures.Figure(entry.First(VirtualminFields.QuotaBlocks), VirtualminFigures.QuotaBlockBytes, allowZero: false),
            null,
            null,
            VirtualminFigures.Count(entry.First(VirtualminFields.PlanMaximumMailboxes)),
            VirtualminFigures.Count(entry.First(VirtualminFields.PlanMaximumDatabases)),
            VirtualminFigures.Count(entry.First(VirtualminFields.PlanMaximumDomains)));
    }
}
