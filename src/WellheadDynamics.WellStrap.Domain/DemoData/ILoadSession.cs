using System.Threading.Tasks;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// Lets a long load save what it has written and let go of it. Without this every record written
/// stays in memory until the request ends, and each save gets slower than the one before.
/// </summary>
public interface ILoadSession
{
    /// <summary>
    /// Saves pending changes and forgets every loaded entity. Entities read before this call must not
    /// be changed afterwards; read them again.
    /// </summary>
    Task SaveAndReleaseAsync();
}
