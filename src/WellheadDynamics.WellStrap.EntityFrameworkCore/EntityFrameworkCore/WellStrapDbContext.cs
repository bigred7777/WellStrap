using Microsoft.EntityFrameworkCore;
using Volo.Abp.AuditLogging.EntityFrameworkCore;
using Volo.Abp.BackgroundJobs.EntityFrameworkCore;
using Volo.Abp.BlobStoring.Database.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.FeatureManagement.EntityFrameworkCore;
using Volo.Abp.Identity;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;
using Volo.Abp.OpenIddict.EntityFrameworkCore;
using Volo.Abp.TenantManagement;
using WellheadDynamics.WellStrap.Tenants;
using WellheadDynamics.WellStrap.Lists;
using Volo.Abp.TenantManagement.EntityFrameworkCore;

namespace WellheadDynamics.WellStrap.EntityFrameworkCore;

[ReplaceDbContext(typeof(IIdentityDbContext))]
[ReplaceDbContext(typeof(ITenantManagementDbContext))]
[ConnectionStringName("Default")]
public class WellStrapDbContext :
    AbpDbContext<WellStrapDbContext>,
    ITenantManagementDbContext,
    IIdentityDbContext
{
    /* Add DbSet properties for your Aggregate Roots / Entities here. */
    public DbSet<TenantProfile> TenantProfiles { get; set; }

    // Lists
    public DbSet<ListItem> ListItems { get; set; }
    public DbSet<CompletionStatus> CompletionStatuses { get; set; }
    public DbSet<CompletionClass> CompletionClasses { get; set; }
    public DbSet<LiftType> LiftTypes { get; set; }


    #region Entities from the modules

    /* Notice: We only implemented IIdentityProDbContext and ISaasDbContext
     * and replaced them for this DbContext. This allows you to perform JOIN
     * queries for the entities of these modules over the repositories easily. You
     * typically don't need that for other modules. But, if you need, you can
     * implement the DbContext interface of the needed module and use ReplaceDbContext
     * attribute just like IIdentityProDbContext and ISaasDbContext.
     *
     * More info: Replacing a DbContext of a module ensures that the related module
     * uses this DbContext on runtime. Otherwise, it will use its own DbContext class.
     */

    // Identity
    public DbSet<IdentityUser> Users { get; set; }
    public DbSet<IdentityRole> Roles { get; set; }
    public DbSet<IdentityClaimType> ClaimTypes { get; set; }
    public DbSet<OrganizationUnit> OrganizationUnits { get; set; }
    public DbSet<IdentitySecurityLog> SecurityLogs { get; set; }
    public DbSet<IdentityLinkUser> LinkUsers { get; set; }
    public DbSet<IdentityUserDelegation> UserDelegations { get; set; }
    public DbSet<IdentitySession> Sessions { get; set; }

    // Tenant Management
    public DbSet<Tenant> Tenants { get; set; }
    public DbSet<TenantConnectionString> TenantConnectionStrings { get; set; }

    #endregion

    public WellStrapDbContext(DbContextOptions<WellStrapDbContext> options)
        : base(options)
    {

    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        /* Include modules to your migration db context */

        builder.ConfigurePermissionManagement();
        builder.ConfigureSettingManagement();
        builder.ConfigureBackgroundJobs();
        builder.ConfigureAuditLogging();
        builder.ConfigureFeatureManagement();
        builder.ConfigureIdentity();
        builder.ConfigureOpenIddict();
        builder.ConfigureTenantManagement();
        builder.ConfigureBlobStoring();

        /* Configure your own tables/entities inside here */

        builder.Entity<TenantProfile>(b =>
        {
            b.ToTable("WsTenantProfiles", WellStrapConsts.DbSchema);
            b.ConfigureByConvention();
        });

        builder.Entity<ListItem>(b =>
        {
            b.ToTable("WsListItems", WellStrapConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(ListConsts.MaxNameLength);
            b.HasIndex(x => new { x.TenantId, x.Kind, x.Name }).IsUnique();
        });

        builder.Entity<CompletionStatus>(b =>
        {
            b.ToTable("WsCompletionStatuses", WellStrapConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Code).IsRequired().HasMaxLength(ListConsts.MaxCodeLength);
            b.Property(x => x.Name).IsRequired().HasMaxLength(ListConsts.MaxNameLength);
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        builder.Entity<CompletionClass>(b =>
        {
            b.ToTable("WsCompletionClasses", WellStrapConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Code).IsRequired().HasMaxLength(ListConsts.MaxCodeLength);
            b.Property(x => x.Name).IsRequired().HasMaxLength(ListConsts.MaxNameLength);
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        builder.Entity<LiftType>(b =>
        {
            b.ToTable("WsLiftTypes", WellStrapConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Code).IsRequired().HasMaxLength(ListConsts.MaxCodeLength);
            b.Property(x => x.Name).IsRequired().HasMaxLength(ListConsts.MaxNameLength);
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        //builder.Entity<YourEntity>(b =>
        //{
        //    b.ToTable(WellStrapConsts.DbTablePrefix + "YourEntities", WellStrapConsts.DbSchema);
        //    b.ConfigureByConvention(); //auto configure for the base class props
        //    //...
        //});
    }
}
