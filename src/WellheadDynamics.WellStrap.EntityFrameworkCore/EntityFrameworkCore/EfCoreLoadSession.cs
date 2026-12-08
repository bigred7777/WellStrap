using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using WellheadDynamics.WellStrap.DemoData;

namespace WellheadDynamics.WellStrap.EntityFrameworkCore;

public class EfCoreLoadSession : ILoadSession, ITransientDependency
{
    private readonly IDbContextProvider<WellStrapDbContext> _dbContextProvider;

    public EfCoreLoadSession(IDbContextProvider<WellStrapDbContext> dbContextProvider)
    {
        _dbContextProvider = dbContextProvider;
    }

    public async Task SaveAndReleaseAsync()
    {
        var db = await _dbContextProvider.GetDbContextAsync();
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }
}
