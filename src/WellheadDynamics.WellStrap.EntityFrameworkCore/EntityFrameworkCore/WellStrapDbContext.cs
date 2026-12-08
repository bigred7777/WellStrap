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
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;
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

    // Operators
    public DbSet<Operator> Operators { get; set; }
    public DbSet<Lease> Leases { get; set; }
    public DbSet<Battery> Batteries { get; set; }

    // Wells
    public DbSet<Well> Wells { get; set; }
    public DbSet<Wellbore> Wellbores { get; set; }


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

    /// <summary>Lets a soft-deleted record's name or number be used again.</summary>
    private const string NotDeleted = "[IsDeleted] = 0";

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

        builder.Entity<Operator>(b =>
        {
            b.ToTable("WsOperators", WellStrapConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(OperatorConsts.MaxNameLength);
            b.Property(x => x.LeaseIdLabel).HasMaxLength(OperatorConsts.MaxLabelLength);
            b.Property(x => x.WellIdLabel).HasMaxLength(OperatorConsts.MaxLabelLength);
            b.Property(x => x.AuxId1Label).HasMaxLength(OperatorConsts.MaxLabelLength);
            b.Property(x => x.AuxId2Label).HasMaxLength(OperatorConsts.MaxLabelLength);
            b.HasIndex(x => new { x.TenantId, x.Name }).IsUnique().HasFilter(NotDeleted);
        });

        builder.Entity<Lease>(b =>
        {
            b.ToTable("WsLeases", WellStrapConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(OperatorConsts.MaxNameLength);
            b.Property(x => x.OfficialName).HasMaxLength(OperatorConsts.MaxOfficialNameLength);
            b.Property(x => x.RegulatoryId).HasMaxLength(OperatorConsts.MaxRegulatoryIdLength);
            b.Property(x => x.CompanyLeaseId).HasMaxLength(OperatorConsts.MaxCompanyIdLength);
            b.Property(x => x.Comments).HasMaxLength(OperatorConsts.MaxCommentsLength);
            b.HasOne<Operator>().WithMany().HasForeignKey(x => x.OperatorId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.OperatorId, x.Name }).IsUnique().HasFilter(NotDeleted);
        });

        builder.Entity<Battery>(b =>
        {
            b.ToTable("WsBatteries", WellStrapConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(OperatorConsts.MaxNameLength);
            b.HasOne<Operator>().WithMany().HasForeignKey(x => x.OperatorId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.TenantId, x.Name }).IsUnique().HasFilter(NotDeleted);
        });

        builder.Entity<Well>(b =>
        {
            b.ToTable("WsWells", WellStrapConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.WellNumber).IsRequired().HasMaxLength(WellConsts.MaxWellNumberLength);
            b.Property(x => x.OfficialWellNumber).HasMaxLength(WellConsts.MaxOfficialWellNumberLength);
            b.Property(x => x.ApiNumber).HasMaxLength(WellConsts.MaxApiNumberLength);
            b.Property(x => x.ApiWellPart).HasMaxLength(WellConsts.ApiWellPartLength);
            b.Property(x => x.State).HasMaxLength(2);
            b.Property(x => x.County).HasMaxLength(WellConsts.MaxCountyLength);
            b.Property(x => x.CompanyWellId).HasMaxLength(WellConsts.MaxIdLength);
            b.Property(x => x.RegulatoryId).HasMaxLength(WellConsts.MaxRegulatoryIdLength);
            b.Property(x => x.AuxId1).HasMaxLength(WellConsts.MaxIdLength);
            b.Property(x => x.AuxId2).HasMaxLength(WellConsts.MaxIdLength);
            b.Property(x => x.Comments).HasMaxLength(WellConsts.MaxCommentsLength);
            b.HasOne<Lease>().WithMany().HasForeignKey(x => x.LeaseId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<ListItem>().WithMany().HasForeignKey(x => x.WellGroupId).OnDelete(DeleteBehavior.Restrict);
            b.HasMany(x => x.Wellbores).WithOne().HasForeignKey(x => x.WellId).OnDelete(DeleteBehavior.Cascade);
            b.Navigation(x => x.Wellbores).UsePropertyAccessMode(PropertyAccessMode.Field);
            b.HasIndex(x => new { x.LeaseId, x.WellNumber }).IsUnique().HasFilter(NotDeleted);
            b.HasIndex(x => new { x.TenantId, x.ApiWellPart }).IsUnique()
                .HasFilter(NotDeleted + " AND [ApiWellPart] IS NOT NULL");
        });

        builder.Entity<Wellbore>(b =>
        {
            b.ToTable("WsWellbores", WellStrapConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).HasMaxLength(WellConsts.MaxNameLength);
            b.Property(x => x.Latitude).HasPrecision(9, 6);
            b.Property(x => x.Longitude).HasPrecision(9, 6);
            b.Property(x => x.Section).HasMaxLength(WellConsts.MaxLegalLength);
            b.Property(x => x.Block).HasMaxLength(WellConsts.MaxLegalLength);
            b.Property(x => x.Survey).HasMaxLength(WellConsts.MaxLegalLength);
            b.Property(x => x.FootageCalls).HasMaxLength(WellConsts.MaxLegalLength);
            b.Property(x => x.GeneralLocation).HasMaxLength(WellConsts.MaxLocationLength);
            b.Property(x => x.DrivingDirections).HasMaxLength(WellConsts.MaxDirectionsLength);
            b.Property(x => x.GroundElevation).HasPrecision(9, 2);
            b.Property(x => x.KellyBushingHeight).HasPrecision(9, 2);
            b.Property(x => x.TotalDepth).HasPrecision(9, 2);
            b.Property(x => x.PlugBackDepth).HasPrecision(9, 2);
            b.Property(x => x.KickOffPoint).HasPrecision(9, 2);
            b.Property(x => x.EndOfCurve).HasPrecision(9, 2);
            b.Property(x => x.Comments).HasMaxLength(WellConsts.MaxCommentsLength);
            b.HasIndex(x => new { x.WellId, x.Number }).IsUnique().HasFilter(NotDeleted);
        });

        //builder.Entity<YourEntity>(b =>
        //{
        //    b.ToTable(WellStrapConsts.DbTablePrefix + "YourEntities", WellStrapConsts.DbSchema);
        //    b.ConfigureByConvention(); //auto configure for the base class props
        //    //...
        //});
    }
}
