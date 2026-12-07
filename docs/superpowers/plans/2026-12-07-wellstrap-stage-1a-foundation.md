# WellStrap Stage 1A (Foundation and Tenancy) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A running multi-tenant WellStrap site where a host administrator creates shared-tier and dedicated-tier tenants, and each tenant's users sign in on their own subdomain and manage users and roles in a React app.

**Architecture:** A free ABP layered solution (`WellheadDynamics.WellStrap`) on EF Core and SQL Server. A host-side `TenantProfile` record holds each tenant's tier and active state; a decorating tenant store decrypts connection strings and applies the active flag. A Vite React app in `react/` is built into the host's `wwwroot/app` and signs in through OpenIddict with authorization code and PKCE.

**Tech Stack:** .NET 10, ABP 10.7 (free modules only), EF Core, SQL Server, OpenIddict, xUnit, Shouldly, SQLite (tests), React, TypeScript, Vite, Tailwind CSS v4, shadcn/ui, TanStack Router, TanStack Query, `oidc-client-ts`, `react-oidc-context`, Vitest, Testing Library, MSW, pnpm.

**Spec:** `docs/superpowers/specs/2026-12-07-wellstrap-design.md`

## Global Constraints

- Repository root: `C:\Projects\WellheadDynamics\WellStrap`. All paths below are relative to it.
- Solution name and root namespace: `WellheadDynamics.WellStrap`. ABP class prefix: `WellStrap`.
- ABP free tier only. No package whose name starts with `Volo.Abp.` and ends in `.Pro`, no `Volo.Saas.*`, no `Volo.Abp.LeptonX*`, no `Volo.Abp.AspNetCore.Mvc.UI.Theme.LeptonXLite`.
- Server theme package is `Volo.Abp.AspNetCore.Mvc.UI.Theme.Basic`. No page it renders may be reachable without WellStrap's own layout.
- Front end is React, TypeScript, Vite, Tailwind, shadcn/ui. No Bootstrap in the React app.
- A connection string is stored encrypted and is never returned to a client or written to a log with its password. Use `ConnectionStringMasker.Mask` before either.
- Tenant tier is fixed at creation. There is no API that changes it.
- Self-registration is off.
- Product domain format is configuration key `App:TenantDomainFormat`. Production value `{0}.wellstrap.com`. Development value `{0}.localhost:44300`.
- `antosubash/abp-react` may be read for reference. Any code adapted from it carries its MIT notice in the file header.
- Steps marked **[Owner]** need the owner's Windows machine or SQL Server. The assistant's shell cannot reach either. All other steps run with SQLite-backed tests.
- Commit after every task with the message shown.

## Review Focus

Inputs and conditions the spec implies that are most likely to hurt a real user. Each has a test in the task named.

1. **A dedicated tenant is created with a connection string that cannot be reached.** Expect a clear error and no tenant record left behind. (Task 5)
2. **A request arrives on a subdomain that matches no tenant.** Expect a 404 "Tenant not found" page, never the host side or another tenant. (Task 8)
3. **A tenant is deactivated while its users hold valid tokens.** Expect their next API call to be refused. (Task 8)
4. **A connection string password appears in an API response or a log line.** Expect it masked everywhere. (Tasks 3 and 5)
5. **A user signs in on a dedicated tenant's subdomain.** The sign-in client record must exist in that tenant's database. (Task 6)

---

### Task 1: Create the solution

**Files:**
- Create: the whole solution under the repository root
- Create: `docs/notes/abp-template-inventory.md`
- Create: `.gitignore` additions for `**/wwwroot/app/` and `react/node_modules/`

**Interfaces:**
- Produces: projects `src/WellheadDynamics.WellStrap.{Domain.Shared,Domain,Application.Contracts,Application,EntityFrameworkCore,HttpApi,HttpApi.Client,HttpApi.Host,DbMigrator}` and `test/WellheadDynamics.WellStrap.{TestBase,Domain.Tests,Application.Tests,EntityFrameworkCore.Tests}`. Classes `WellStrapDbContext`, `WellStrapDbMigrationService`, `IWellStrapDbSchemaMigrator`, `WellStrapPermissions`, `WellStrapDomainErrorCodes`.

- [ ] **Step 1 [Owner]: Generate the solution.** In `C:\Projects\WellheadDynamics`, run:

```powershell
dotnet tool update -g Volo.Abp.Studio.Cli
abp new WellheadDynamics.WellStrap --template app --ui-framework no-ui --database-provider ef --database-management-system SqlServer --theme basic --skip-migrations --output-folder WellStrap
```

Expected: a `WellStrap` folder containing `WellheadDynamics.WellStrap.sln` (or `.slnx`), `src/` and `test/`.

- [ ] **Step 2: Record what the template supplied.** Write `docs/notes/abp-template-inventory.md` answering each of these with the file path or "absent": the ABP package version; the target framework; whether `WellStrapDbMigrationService` loops over tenants and migrates those with connection strings; whether any class handles `TenantCreatedEto`; whether `TenantConfiguration` has an `IsActive` property; whether `WellStrapDbContext` carries `[ReplaceDbContext]` for OpenIddict; the name of the OpenIddict data seed contributor and the appsettings section it reads; the API scope name.

- [ ] **Step 3: Check the constraints.** Run:

```bash
grep -rEl "LeptonX|Volo\.Saas|\.Pro\"" --include=*.csproj src test
```

Expected: no output. If any file is listed, remove the package and its module dependency.

- [ ] **Step 4: Build and run the generated tests.**

Run: `dotnet test`
Expected: all generated tests pass.

- [ ] **Step 5: Commit.**

```bash
git init
git add -A
git commit -m "chore: create WellStrap solution from ABP app template"
```

---

### Task 2: Tenancy test harness

A test project where each connection string is a real, separate SQLite file, so dedicated-tier behavior can be tested.

**Files:**
- Create: `test/WellheadDynamics.WellStrap.Tenancy.Tests/WellheadDynamics.WellStrap.Tenancy.Tests.csproj`
- Create: `test/WellheadDynamics.WellStrap.Tenancy.Tests/WellStrapTenancyTestModule.cs`
- Create: `test/WellheadDynamics.WellStrap.Tenancy.Tests/WellStrapTenancyTestBase.cs`
- Create: `test/WellheadDynamics.WellStrap.Tenancy.Tests/TestDatabases.cs`
- Create: `test/WellheadDynamics.WellStrap.Tenancy.Tests/TestSchemaMigrator.cs`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/HarnessTests.cs`

**Interfaces:**
- Consumes: `IWellStrapDbSchemaMigrator`, `WellStrapDbContext`, `WellStrapApplicationModule`, `WellStrapEntityFrameworkCoreModule`.
- Produces:
  - `TestDatabases` (singleton): `string HostConnectionString { get; }`, `string NewTenantConnectionString(string name)` returning `Data Source={tempDir}/{name}.db`, `bool FileExists(string name)`, `string UnreachableConnectionString` equal to `Data Source=/nonexistent-dir/unreachable.db;Mode=ReadWrite`.
  - `TestSchemaMigrator : IWellStrapDbSchemaMigrator` (singleton) that creates tables for the current connection if they do not exist. It has two test hooks: `void FailNextMigration()` makes the next `MigrateAsync` call throw once, and `void FailMigrationsFor(string name)` makes every `MigrateAsync` call throw while the current connection string points at `{name}.db`. The base class exposes them as `FailNextMigration()` and `FailMigrationsFor(name)`.
  - `WellStrapTenancyTestBase : WellStrapTestBase<WellStrapTenancyTestModule>` exposing `ICurrentTenant CurrentTenant` and `TestDatabases Databases`.

- [ ] **Step 1: Write the failing test.**

```csharp
public class HarnessTests : WellStrapTenancyTestBase
{
    [Fact]
    public async Task Host_database_is_a_file_and_has_identity_tables()
    {
        var users = GetRequiredService<IIdentityUserRepository>();
        (await users.GetCountAsync()).ShouldBeGreaterThanOrEqualTo(0);
        Databases.FileExists("host").ShouldBeTrue();
    }

    [Fact]
    public void Tenant_connection_strings_point_at_distinct_files()
    {
        Databases.NewTenantConnectionString("a")
            .ShouldNotBe(Databases.NewTenantConnectionString("b"));
    }
}
```

- [ ] **Step 2: Run it.** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests` Expected: FAIL, project does not exist.

- [ ] **Step 3: Implement the harness.** The module depends on `WellStrapApplicationModule`, `WellStrapEntityFrameworkCoreModule` and `WellStrapTestBaseModule`. It sets `ConnectionStrings:Default` to `TestDatabases.HostConnectionString`, configures `AbpDbContextOptions` with `options.Configure(c => c.DbContextOptions.UseSqlite(c.ConnectionString))`, replaces `IWellStrapDbSchemaMigrator` with `TestSchemaMigrator`, runs `TestSchemaMigrator` then `IDataSeeder.SeedAsync()` for the host on application initialization, and deletes the temp directory on shutdown. `TestSchemaMigrator.MigrateAsync` resolves `WellStrapDbContext` from the service provider and calls `GetService<IRelationalDatabaseCreator>()`, creating the database file and tables only when `HasTablesAsync()` is false. If Task 1's inventory shows OpenIddict has its own DbContext, the migrator does the same for that context.

- [ ] **Step 4: Run it.** Expected: PASS.

- [ ] **Step 5: Commit.** `git commit -am "test: add tenancy test harness with per-connection SQLite files"`

---

### Task 3: Tier model, tenant profile, connection string masking

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain.Shared/Tenants/TenantTier.cs`
- Create: `src/WellheadDynamics.WellStrap.Domain.Shared/Tenants/ConnectionStringMasker.cs`
- Create: `src/WellheadDynamics.WellStrap.Domain/Tenants/TenantProfile.cs`
- Create: `src/WellheadDynamics.WellStrap.Domain/Tenants/ITenantProfileRepository.cs`
- Create: `src/WellheadDynamics.WellStrap.EntityFrameworkCore/Tenants/EfCoreTenantProfileRepository.cs`
- Modify: `src/WellheadDynamics.WellStrap.EntityFrameworkCore/EntityFrameworkCore/WellStrapDbContext.cs` (add `DbSet<TenantProfile>`, map to table `WsTenantProfiles`, key `Id`)
- Modify: `src/WellheadDynamics.WellStrap.Domain.Shared/WellStrapDomainErrorCodes.cs`
- Test: `test/WellheadDynamics.WellStrap.Domain.Tests/Tenants/ConnectionStringMaskerTests.cs`
- Test: `test/WellheadDynamics.WellStrap.Domain.Tests/Tenants/TenantProfileTests.cs`

**Interfaces:**
- Produces:
  - `enum TenantTier { Shared = 0, Dedicated = 1 }`
  - `static string ConnectionStringMasker.Mask(string? connectionString)`; returns `""` for null or empty; replaces the value of any `Password` or `Pwd` key with `****`; returns `"****"` if the input cannot be parsed.
  - `class TenantProfile : AggregateRoot<Guid>` with `TenantTier Tier { get; }`, `bool IsActive { get; }`, constructor `TenantProfile(Guid tenantId, TenantTier tier)` (active by default), `void Activate()`, `void Deactivate()`. `Id` equals the tenant's ID. It does not implement `IMultiTenant`.
  - `ITenantProfileRepository : IBasicRepository<TenantProfile, Guid>`. Every method runs inside `CurrentTenant.Change(null)` so the host database is always used.
  - Error codes: `WellStrap:Tenant:ConnectionStringRequired`, `WellStrap:Tenant:ConnectionStringNotAllowed`, `WellStrap:Tenant:ConnectionFailed`, `WellStrap:Tenant:ProvisioningFailed`.

- [ ] **Step 1: Write the failing tests.**

```csharp
[Theory]
[InlineData("Server=db1;Database=Acme;User Id=ws;Password=s3cret;")]
[InlineData("Server=db1;Database=Acme;Uid=ws;Pwd=s3cret")]
public void Mask_hides_the_password_and_keeps_the_server(string input)
{
    var masked = ConnectionStringMasker.Mask(input);
    masked.ShouldNotContain("s3cret");
    masked.ShouldContain("****");
    masked.ShouldContain("db1");
}

[Fact] public void Mask_of_null_is_empty() => ConnectionStringMasker.Mask(null).ShouldBe("");
[Fact] public void Mask_of_garbage_reveals_nothing() => ConnectionStringMasker.Mask("=;=s3cret").ShouldBe("****");

[Fact]
public void New_profile_is_active_and_can_be_deactivated()
{
    var p = new TenantProfile(Guid.NewGuid(), TenantTier.Dedicated);
    p.IsActive.ShouldBeTrue();
    p.Deactivate();
    p.IsActive.ShouldBeFalse();
    p.Tier.ShouldBe(TenantTier.Dedicated);
}
```

- [ ] **Step 2: Run them.** `dotnet test test/WellheadDynamics.WellStrap.Domain.Tests --filter FullyQualifiedName~Tenants` Expected: FAIL, types not defined.
- [ ] **Step 3: Implement the types above.** `Mask` uses `System.Data.Common.DbConnectionStringBuilder`.
- [ ] **Step 4: Run them.** Expected: PASS.
- [ ] **Step 5: Commit.** `git commit -am "feat: add tenant tier, tenant profile and connection string masking"`

---

### Task 4: Encrypted connection strings and the WellStrap tenant store

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Tenants/ConnectionStringProtector.cs`
- Create: `src/WellheadDynamics.WellStrap.Domain/Tenants/WellStrapTenantStore.cs`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/TenantStoreTests.cs`

**Interfaces:**
- Consumes: `TenantProfile`, `ITenantProfileRepository`, ABP's `Volo.Abp.TenantManagement.TenantStore`, `IStringEncryptionService`.
- Produces:
  - `ConnectionStringProtector` (transient): `string Protect(string plain)` returns `"enc:" + encrypted`; `string Unprotect(string stored)` decrypts values starting with `enc:` and returns other values unchanged.
  - `WellStrapTenantStore : ITenantStore`, registered with `[Dependency(ReplaceServices = true)]` and `[ExposeServices(typeof(ITenantStore))]`. Every `Find` method calls ABP's `TenantStore`, then returns a copy of the `TenantConfiguration` whose connection string values are unprotected and whose `IsActive` is the tenant's `TenantProfile.IsActive` (true when no profile exists).

- [ ] **Step 1: Write the failing tests.**

```csharp
[Fact]
public async Task Stored_connection_string_is_encrypted_and_resolved_plain()
{
    var plain = Databases.NewTenantConnectionString("acme");
    var tenant = await CreateTenantEntityAsync("acme", Protector.Protect(plain)); // helper: ITenantManager + repository

    (await TenantRepository.GetAsync(tenant.Id)).FindDefaultConnectionString()
        .ShouldStartWith("enc:");
    (await TenantStore.FindAsync(tenant.Id))!.ConnectionStrings!.Default.ShouldBe(plain);
}

[Fact]
public async Task Deactivated_profile_makes_the_configuration_inactive()
{
    var tenant = await CreateTenantEntityAsync("beta", null);
    var profile = new TenantProfile(tenant.Id, TenantTier.Shared);
    profile.Deactivate();
    await Profiles.InsertAsync(profile, autoSave: true);

    (await TenantStore.FindAsync("BETA"))!.IsActive.ShouldBeFalse();
}

[Fact]
public void Unprotect_leaves_plain_values_alone()
    => Protector.Unprotect("Data Source=x.db").ShouldBe("Data Source=x.db");
```

- [ ] **Step 2: Run them.** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter FullyQualifiedName~TenantStoreTests` Expected: FAIL.
- [ ] **Step 3: Implement both classes.** If Task 1's inventory says `TenantConfiguration.IsActive` is absent, add `bool IsTenantActive(Guid id)` to a new `ITenantActivityChecker` in the same folder instead, and Task 8 enforces it in middleware.
- [ ] **Step 4: Run them.** Expected: PASS.
- [ ] **Step 5: Commit.** `git commit -am "feat: encrypt tenant connection strings and apply tenant active state"`

---

### Task 5: Tenant provisioning and the tenant administration service

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Tenants/ITenantDatabaseConnectionTester.cs`
- Create: `src/WellheadDynamics.WellStrap.EntityFrameworkCore/Tenants/SqlServerTenantDatabaseConnectionTester.cs`
- Create: `src/WellheadDynamics.WellStrap.Domain/Tenants/TenantDatabaseProvisioner.cs`
- Create: `src/WellheadDynamics.WellStrap.Application.Contracts/Tenants/ITenantAdminAppService.cs` and its DTOs in the same folder
- Create: `src/WellheadDynamics.WellStrap.Application/Tenants/TenantAdminAppService.cs`
- Modify: `src/WellheadDynamics.WellStrap.Application.Contracts/Permissions/WellStrapPermissions.cs` and `WellStrapPermissionDefinitionProvider.cs`
- Create: `test/WellheadDynamics.WellStrap.Tenancy.Tests/FakeConnectionTester.cs`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/TenantAdminAppServiceTests.cs`

**Interfaces:**
- Consumes: `TenantProfile`, `ITenantProfileRepository`, `ConnectionStringProtector`, `ConnectionStringMasker`, `IWellStrapDbSchemaMigrator`, `IDataSeeder`, `ITenantManager`, `ITenantRepository`.
- Produces:
  - `record ConnectionTestResult(bool Succeeded, string? Error)`
  - `ITenantDatabaseConnectionTester.TestAsync(string connectionString) : Task<ConnectionTestResult>`. The SQL Server implementation opens a `SqlConnection` with a 5 second timeout and returns the exception message, passed through `ConnectionStringMasker.Mask` if it contains the connection string.
  - `TenantDatabaseProvisioner.ProvisionAsync(Guid tenantId, string adminEmail, string adminPassword) : Task`. Inside `CurrentTenant.Change(tenantId)` it runs every `IWellStrapDbSchemaMigrator`, then `IDataSeeder.SeedAsync` with a `DataSeedContext(tenantId)` carrying the admin email and password under `IdentityDataSeedContributor.AdminEmailPropertyName` and `AdminPasswordPropertyName`.
  - Permissions `WellStrap.Tenants` and `WellStrap.Tenants.Manage`, both `MultiTenancySides.Host`.
  - `ITenantAdminAppService : IApplicationService`:
    - `Task<ListResultDto<TenantAdminDto>> GetListAsync()`
    - `Task<TenantAdminDto> CreateAsync(CreateTenantDto input)`
    - `Task<ConnectionTestResultDto> TestConnectionAsync(TestConnectionDto input)`
    - `Task UpdateConnectionStringAsync(Guid id, UpdateConnectionStringDto input)`
    - `Task ActivateAsync(Guid id)`
    - `Task DeactivateAsync(Guid id)`
  - `TenantAdminDto { Guid Id; string Name; TenantTier Tier; bool IsActive; string MaskedConnectionString; }`
  - `CreateTenantDto { string Name; TenantTier Tier; string AdminEmailAddress; string AdminPassword; string? ConnectionString; }`
  - `TestConnectionDto { string ConnectionString; }`, `UpdateConnectionStringDto { string ConnectionString; }`, `ConnectionTestResultDto { bool Succeeded; string? Error; }`
  - `FakeConnectionTester`: succeeds unless the string equals `TestDatabases.UnreachableConnectionString`, then returns `new(false, "cannot open")`.

`CreateAsync` order: validate tier against connection string; for `Dedicated`, test the connection and throw `WellStrap:Tenant:ConnectionFailed` on failure before saving anything; create the tenant through `ITenantManager.CreateAsync` and the repository with the protected connection string; insert the `TenantProfile`; complete the unit of work; call `ProvisionAsync`. If provisioning throws, delete the tenant and its profile, then throw `WellStrap:Tenant:ProvisioningFailed`. It does not use ABP's `TenantAppService`.

- [ ] **Step 1: Write the failing tests.**

```csharp
[Fact]
public async Task Creating_a_shared_tenant_seeds_its_admin_in_the_host_database()
{
    var dto = await Service.CreateAsync(new CreateTenantDto {
        Name = "shared1", Tier = TenantTier.Shared,
        AdminEmailAddress = "admin@shared1.test", AdminPassword = "1q2w3E*" });

    dto.Tier.ShouldBe(TenantTier.Shared);
    dto.IsActive.ShouldBeTrue();
    dto.MaskedConnectionString.ShouldBe("");
    using (CurrentTenant.Change(dto.Id))
        (await Users.FindByNormalizedEmailAsync("ADMIN@SHARED1.TEST")).ShouldNotBeNull();
}

[Fact]
public async Task Creating_a_dedicated_tenant_creates_and_seeds_its_own_database()
{
    var cs = Databases.NewTenantConnectionString("ded1");
    var dto = await Service.CreateAsync(new CreateTenantDto {
        Name = "ded1", Tier = TenantTier.Dedicated, ConnectionString = cs,
        AdminEmailAddress = "admin@ded1.test", AdminPassword = "1q2w3E*" });

    Databases.FileExists("ded1").ShouldBeTrue();
    using (CurrentTenant.Change(dto.Id))
        (await Users.FindByNormalizedEmailAsync("ADMIN@DED1.TEST")).ShouldNotBeNull();
}

[Fact]
public async Task Dedicated_without_a_connection_string_is_rejected()
    => (await Should.ThrowAsync<BusinessException>(() => Service.CreateAsync(new CreateTenantDto {
           Name = "x", Tier = TenantTier.Dedicated,
           AdminEmailAddress = "a@x.test", AdminPassword = "1q2w3E*" })))
       .Code.ShouldBe("WellStrap:Tenant:ConnectionStringRequired");

[Fact]
public async Task Shared_with_a_connection_string_is_rejected()
    => (await Should.ThrowAsync<BusinessException>(() => Service.CreateAsync(new CreateTenantDto {
           Name = "y", Tier = TenantTier.Shared, ConnectionString = Databases.NewTenantConnectionString("y"),
           AdminEmailAddress = "a@y.test", AdminPassword = "1q2w3E*" })))
       .Code.ShouldBe("WellStrap:Tenant:ConnectionStringNotAllowed");

[Fact] // Review Focus 1
public async Task Unreachable_connection_string_fails_and_leaves_no_tenant()
{
    var ex = await Should.ThrowAsync<BusinessException>(() => Service.CreateAsync(new CreateTenantDto {
        Name = "ghost", Tier = TenantTier.Dedicated, ConnectionString = Databases.UnreachableConnectionString,
        AdminEmailAddress = "a@ghost.test", AdminPassword = "1q2w3E*" }));

    ex.Code.ShouldBe("WellStrap:Tenant:ConnectionFailed");
    (await TenantRepository.FindByNameAsync("GHOST")).ShouldBeNull();
}

[Fact] // Review Focus 1
public async Task Provisioning_failure_removes_the_tenant_and_profile()
{
    FailNextMigration();   // helper on TestSchemaMigrator: next MigrateAsync throws
    var ex = await Should.ThrowAsync<BusinessException>(() => Service.CreateAsync(new CreateTenantDto {
        Name = "half", Tier = TenantTier.Dedicated, ConnectionString = Databases.NewTenantConnectionString("half"),
        AdminEmailAddress = "a@half.test", AdminPassword = "1q2w3E*" }));

    ex.Code.ShouldBe("WellStrap:Tenant:ProvisioningFailed");
    (await TenantRepository.FindByNameAsync("HALF")).ShouldBeNull();
    (await Profiles.GetCountAsync()).ShouldBe(await TenantRepository.GetCountAsync());
}

[Fact] // Review Focus 4
public async Task List_never_returns_a_password()
{
    await Service.CreateAsync(new CreateTenantDto {
        Name = "ded2", Tier = TenantTier.Dedicated,
        ConnectionString = Databases.NewTenantConnectionString("ded2") + ";Password=s3cret",
        AdminEmailAddress = "a@ded2.test", AdminPassword = "1q2w3E*" });

    var row = (await Service.GetListAsync()).Items.Single(t => t.Name == "ded2");
    row.MaskedConnectionString.ShouldNotContain("s3cret");
    row.MaskedConnectionString.ShouldContain("****");
}

[Fact]
public async Task Deactivate_then_activate_round_trips()
{
    var dto = await Service.CreateAsync(new CreateTenantDto { Name = "onoff", Tier = TenantTier.Shared,
        AdminEmailAddress = "a@onoff.test", AdminPassword = "1q2w3E*" });
    await Service.DeactivateAsync(dto.Id);
    (await TenantStore.FindAsync(dto.Id))!.IsActive.ShouldBeFalse();
    await Service.ActivateAsync(dto.Id);
    (await TenantStore.FindAsync(dto.Id))!.IsActive.ShouldBeTrue();
}

[Fact]
public async Task Update_connection_string_tests_it_first()
{
    var dto = await Service.CreateAsync(new CreateTenantDto { Name = "rot", Tier = TenantTier.Dedicated,
        ConnectionString = Databases.NewTenantConnectionString("rot"),
        AdminEmailAddress = "a@rot.test", AdminPassword = "1q2w3E*" });

    (await Should.ThrowAsync<BusinessException>(() => Service.UpdateConnectionStringAsync(dto.Id,
        new UpdateConnectionStringDto { ConnectionString = Databases.UnreachableConnectionString })))
        .Code.ShouldBe("WellStrap:Tenant:ConnectionFailed");
}
```

- [ ] **Step 2: Run them.** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter FullyQualifiedName~TenantAdminAppServiceTests` Expected: FAIL.
- [ ] **Step 3: Implement the interfaces above.** All service methods require `WellStrap.Tenants.Manage`, except `GetListAsync`, which requires `WellStrap.Tenants`. Tests run with authorization disabled in the test module, as the generated test modules do. Clear the tenant cache after activate, deactivate and connection string update. Add localization entries in `Localization/WellStrap/en.json` for the four error codes.
- [ ] **Step 4: Run them.** Expected: PASS.
- [ ] **Step 5: Commit.** `git commit -am "feat: provision tenants in shared and dedicated tiers"`

---

### Task 6: Tenant isolation tests

**Files:**
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/TenantIsolationTests.cs`

**Interfaces:**
- Consumes: `ITenantAdminAppService`, `IIdentityUserRepository`, `IdentityUserManager`, `IDataFilter`, `TestDatabases`, `IOpenIddictApplicationRepository`.

- [ ] **Step 1: Write the tests.** A helper `CreateAsync(name, tier)` creates a tenant through `ITenantAdminAppService`. A helper `CountUsersInFileAsync(name)` opens the SQLite file directly and returns `SELECT COUNT(*) FROM AbpUsers`.

```csharp
[Fact]
public async Task Shared_tenants_cannot_see_each_others_users()
{
    var a = await CreateAsync("iso-a", TenantTier.Shared);
    var b = await CreateAsync("iso-b", TenantTier.Shared);

    using (CurrentTenant.Change(a.Id))
    {
        var emails = (await Users.GetListAsync()).Select(u => u.Email).ToList();
        emails.ShouldContain("admin@iso-a.test");
        emails.ShouldNotContain("admin@iso-b.test");
    }
}

[Fact]
public async Task Shared_tenant_cannot_update_another_tenants_user()
{
    var a = await CreateAsync("upd-a", TenantTier.Shared);
    var b = await CreateAsync("upd-b", TenantTier.Shared);
    Guid bAdminId;
    using (CurrentTenant.Change(b.Id))
        bAdminId = (await Users.FindByNormalizedEmailAsync("ADMIN@UPD-B.TEST"))!.Id;

    using (CurrentTenant.Change(a.Id))
        (await Users.FindAsync(bAdminId)).ShouldBeNull();
}

[Fact]
public async Task Dedicated_tenant_users_live_only_in_its_own_database()
{
    var d = await CreateAsync("iso-d", TenantTier.Dedicated);

    (await CountUsersInFileAsync("iso-d")).ShouldBe(1);
    using (DataFilter.Disable<IMultiTenant>())
    using (CurrentTenant.Change(null))
        (await Users.GetListAsync()).ShouldNotContain(u => u.TenantId == d.Id);
}

[Fact]
public async Task Dedicated_tenant_cannot_see_shared_tenant_users()
{
    var s = await CreateAsync("mix-s", TenantTier.Shared);
    var d = await CreateAsync("mix-d", TenantTier.Dedicated);
    using (CurrentTenant.Change(d.Id))
        (await Users.GetListAsync()).Select(u => u.Email).ShouldBe(new[] { "admin@mix-d.test" });
}

[Fact] // Review Focus 5
public async Task Dedicated_tenant_database_has_the_react_sign_in_client()
{
    var d = await CreateAsync("oidc-d", TenantTier.Dedicated);
    using (CurrentTenant.Change(d.Id))
        (await OpenIddictApps.FindByClientIdAsync("WellStrap_React")).ShouldNotBeNull();
}
```

- [ ] **Step 2: Run them.** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter FullyQualifiedName~TenantIsolationTests` Expected: the first four PASS. The fifth FAILS until Task 8 seeds the client; mark it `[Fact(Skip = "enabled in Task 8")]` for this commit.
- [ ] **Step 3: If any of the first four fail, fix the cause in Tasks 3 to 5's code, not the test.**
- [ ] **Step 4: Commit.** `git commit -am "test: prove tenant isolation in shared and dedicated tiers"`

---

### Task 7: Upgrade command that reports each database

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Data/MigrationReport.cs`
- Modify: `src/WellheadDynamics.WellStrap.Domain/Data/WellStrapDbMigrationService.cs`
- Modify: `src/WellheadDynamics.WellStrap.DbMigrator/DbMigratorHostedService.cs`
- Create: `docs/operations/database-upgrade.md`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/MigrationReportTests.cs`

**Interfaces:**
- Produces:
  - `record MigrationResult(string Database, bool Succeeded, string? Error)`
  - `class MigrationReport { IReadOnlyList<MigrationResult> Results; bool HasFailures; }`
  - `WellStrapDbMigrationService.MigrateAsync() : Task<MigrationReport>`. `Database` is `"Host"` for the central database and the tenant name otherwise. Shared-tier tenants are seeded but produce no result line of their own.

Behavior: the host database is migrated first; a host failure stops the run. Each dedicated tenant is then migrated and seeded in its own try block; a failure is recorded with its message passed through `ConnectionStringMasker.Mask`, and the run continues. The DbMigrator logs one line per result as `OK   {Database}` or `FAIL {Database}: {Error}` and exits with code 1 when `HasFailures` is true.

- [ ] **Step 1: Write the failing test.**

```csharp
[Fact]
public async Task Report_lists_host_and_each_dedicated_tenant_and_continues_after_a_failure()
{
    await CreateAsync("up-ok", TenantTier.Dedicated);
    await CreateAsync("up-bad", TenantTier.Dedicated);
    await CreateAsync("up-shared", TenantTier.Shared);
    FailMigrationsFor("up-bad");   // helper on TestSchemaMigrator keyed by database file name

    var report = await MigrationService.MigrateAsync();

    report.HasFailures.ShouldBeTrue();
    report.Results.Select(r => r.Database).ShouldBe(new[] { "Host", "up-bad", "up-ok" }, ignoreOrder: true);
    report.Results.Single(r => r.Database == "up-bad").Succeeded.ShouldBeFalse();
    report.Results.Single(r => r.Database == "up-ok").Succeeded.ShouldBeTrue();
}
```

- [ ] **Step 2: Run it.** Expected: FAIL.
- [ ] **Step 3: Change `WellStrapDbMigrationService` and the hosted service as described.** Keep the template's existing checks for missing initial migrations.
- [ ] **Step 4: Run it.** Expected: PASS.
- [ ] **Step 5: Write `docs/operations/database-upgrade.md`:** the command `dotnet run --project src/WellheadDynamics.WellStrap.DbMigrator`, where the central connection string is configured, what each output line means, and that exit code 1 means at least one database failed.
- [ ] **Step 6: Commit.** `git commit -am "feat: report per-database results from the upgrade command"`

---

### Task 8: Subdomain resolution, tenant-not-found page, inactive tenants, React sign-in client

**Files:**
- Create: `test/WellheadDynamics.WellStrap.HttpApi.Host.Tests/` (project, `WellStrapHostTestModule.cs`, `WellStrapHostTestBase.cs`)
- Modify: `src/WellheadDynamics.WellStrap.HttpApi.Host/WellStrapHttpApiHostModule.cs`
- Modify: `src/WellheadDynamics.WellStrap.HttpApi.Host/appsettings.json` and `appsettings.Development.json`
- Modify: `src/WellheadDynamics.WellStrap.DbMigrator/appsettings.json`
- Modify: the OpenIddict data seed contributor named in the Task 1 inventory
- Create: `src/WellheadDynamics.WellStrap.HttpApi.Host/Tenancy/TenantNotFoundPage.cs`
- Test: `test/WellheadDynamics.WellStrap.HttpApi.Host.Tests/TenantResolutionTests.cs`
- Modify: `test/WellheadDynamics.WellStrap.Tenancy.Tests/TenantIsolationTests.cs` (remove the `Skip`)

**Interfaces:**
- Consumes: `ITenantAdminAppService`, `WellStrapTenantStore`.
- Produces:
  - Configuration keys `App:TenantDomainFormat` and `OpenIddict:Applications:WellStrap_React:RootUrl`.
  - OpenIddict application with client ID `WellStrap_React`: public client, authorization code and refresh token grants, PKCE required, redirect URI `{RootUrl}/app/auth/callback`, post-logout redirect URI `{RootUrl}/app/`, scopes `openid profile email roles offline_access` plus the API scope from the inventory.
  - `static string TenantNotFoundPage.Html` containing the text `Tenant not found`.
  - `WellStrapHostTestBase : AbpWebApplicationFactoryIntegratedTest<Program>` using the SQLite file setup from Task 2 and exposing `HttpClient ClientFor(string host)`, which sets the request `Host` header.

Module changes: `AbpTenantResolveOptions.AddDomainTenantResolver(config["App:TenantDomainFormat"])`; `AbpOpenIddictWildcardDomainOptions` with `EnableWildcardDomainSupport = true` and `WildcardDomainsFormat` containing `https://` plus the tenant domain format; `AbpAspNetCoreMultiTenancyOptions.MultiTenancyMiddlewareErrorPageBuilder` writing status 404 and `TenantNotFoundPage.Html`. If Task 4 produced `ITenantActivityChecker`, add middleware after `UseMultiTenancy()` that returns 403 for an inactive tenant. Set `"Settings": { "Abp.Account.IsSelfRegistrationEnabled": "false" }` in `appsettings.json`.

- [ ] **Step 1: Write the failing tests.** Hosts use the test value `App:TenantDomainFormat = {0}.wellstrap.test`.

```csharp
[Fact]
public async Task Subdomain_resolves_its_tenant()
{
    var t = await CreateAsync("acme", TenantTier.Shared);
    var json = await ClientFor("acme.wellstrap.test")
        .GetFromJsonAsync<JsonElement>("/api/abp/application-configuration");
    json.GetProperty("currentTenant").GetProperty("id").GetGuid().ShouldBe(t.Id);
}

[Fact]
public async Task Bare_domain_is_the_host_side()
{
    var json = await ClientFor("wellstrap.test")
        .GetFromJsonAsync<JsonElement>("/api/abp/application-configuration");
    json.GetProperty("currentTenant").GetProperty("isAvailable").GetBoolean().ShouldBeFalse();
}

[Fact] // Review Focus 2
public async Task Unknown_subdomain_is_a_404_tenant_not_found_page()
{
    var res = await ClientFor("nobody.wellstrap.test").GetAsync("/api/abp/application-configuration");
    res.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    (await res.Content.ReadAsStringAsync()).ShouldContain("Tenant not found");
}

[Fact] // Review Focus 3
public async Task Deactivated_tenant_requests_are_refused()
{
    var t = await CreateAsync("closed", TenantTier.Shared);
    await TenantAdmin.DeactivateAsync(t.Id);
    var res = await ClientFor("closed.wellstrap.test").GetAsync("/api/abp/application-configuration");
    ((int)res.StatusCode).ShouldBeInRange(400, 499);
}

[Fact]
public async Task Query_string_cannot_override_the_subdomain_tenant()
{
    var a = await CreateAsync("qa", TenantTier.Shared);
    var b = await CreateAsync("qb", TenantTier.Shared);
    var json = await ClientFor("qa.wellstrap.test")
        .GetFromJsonAsync<JsonElement>($"/api/abp/application-configuration?__tenant={b.Id}");
    json.GetProperty("currentTenant").GetProperty("id").GetGuid().ShouldBe(a.Id);
}
```

- [ ] **Step 2: Run them.** `dotnet test test/WellheadDynamics.WellStrap.HttpApi.Host.Tests` Expected: FAIL.
- [ ] **Step 3: Implement the module changes and the client seeding.** To make the last test pass, clear `AbpTenantResolveOptions.TenantResolvers` of the query string, route, header and cookie contributors, leaving the current-user and domain resolvers.
- [ ] **Step 4: Run them, and the Task 6 test with its `Skip` removed.** Expected: all PASS.
- [ ] **Step 5: Commit.** `git commit -am "feat: resolve tenants by subdomain and seed the React sign-in client"`

---

### Task 9: Sign-in pages in Tailwind

**Files:**
- Create: `react/package.json`, `react/pnpm-lock.yaml` (workspace root; the app itself arrives in Task 10)
- Create: `react/src/styles/account.css`
- Create: `src/WellheadDynamics.WellStrap.HttpApi.Host/Pages/Account/_WsAccountLayout.cshtml`
- Create: `src/WellheadDynamics.WellStrap.HttpApi.Host/Pages/Account/Login.cshtml`
- Create: `src/WellheadDynamics.WellStrap.HttpApi.Host/Pages/Account/ForgotPassword.cshtml`
- Create: `src/WellheadDynamics.WellStrap.HttpApi.Host/Pages/Account/ResetPassword.cshtml`
- Create: `src/WellheadDynamics.WellStrap.HttpApi.Host/Pages/Account/_ViewStart.cshtml`
- Generated, not committed: `src/WellheadDynamics.WellStrap.HttpApi.Host/wwwroot/css/account.css`
- Test: `test/WellheadDynamics.WellStrap.HttpApi.Host.Tests/AccountPagesTests.cs`

**Interfaces:**
- Consumes: ABP's page models `Volo.Abp.Account.Web.Pages.Account.LoginModel`, `ForgotPasswordModel`, `ResetPasswordModel`.
- Produces: `pnpm --dir react build:account-css`, which runs the Tailwind CLI with `react/src/styles/account.css` as input, the host's `Pages/**/*.cshtml` as content, and the generated file above as output. Each page's root element carries `data-ws-page` with value `login`, `forgot-password` or `reset-password`.

Each page keeps ABP's model and form field names and posts to the same handler, so sign-in logic is unchanged. `_ViewStart.cshtml` sets the layout to `_WsAccountLayout.cshtml`, which links only `/css/account.css`. The login page shows the tenant name from `ICurrentTenant`, has no tenant switch control, and has no register link.

- [ ] **Step 1: Write the failing tests.**

```csharp
[Theory]
[InlineData("/Account/Login", "login")]
[InlineData("/Account/ForgotPassword", "forgot-password")]
public async Task Account_page_is_ours(string path, string marker)
{
    await CreateAsync("pages", TenantTier.Shared);
    var html = await ClientFor("pages.wellstrap.test").GetStringAsync(path);

    html.ShouldContain($"data-ws-page=\"{marker}\"");
    html.ShouldContain("/css/account.css");
    html.ShouldNotContain("bootstrap", Case.Insensitive);
    html.ShouldNotContain("lepton", Case.Insensitive);
}

[Fact]
public async Task Login_page_offers_no_registration_and_no_tenant_switch()
{
    await CreateAsync("pages2", TenantTier.Shared);
    var html = await ClientFor("pages2.wellstrap.test").GetStringAsync("/Account/Login");
    html.ShouldNotContain("/Account/Register");
    html.ShouldNotContain("TenantSwitch", Case.Insensitive);
}

[Fact]
public async Task Register_page_is_not_available()
{
    await CreateAsync("pages3", TenantTier.Shared);
    var res = await ClientFor("pages3.wellstrap.test").GetAsync("/Account/Register");
    res.IsSuccessStatusCode.ShouldBeFalse();
}
```

- [ ] **Step 2: Run them.** Expected: FAIL.
- [ ] **Step 3: Create the workspace, the stylesheet and the four Razor files.** Add an MSBuild target to the host project that runs `build:account-css` before `Build` when `wwwroot/css/account.css` is missing.
- [ ] **Step 4: Run them.** Expected: PASS.
- [ ] **Step 5: Commit.** `git commit -am "feat: replace account pages with Tailwind-styled WellStrap pages"`

---

### Task 10: React shell and single-site hosting

**Files:**
- Create: `react/index.html`, `react/vite.config.ts`, `react/tsconfig.json`, `react/components.json`
- Create: `react/src/main.tsx`, `react/src/styles/app.css`
- Create: `react/src/lib/auth/oidc.ts`, `react/src/lib/auth/RequireAuth.tsx`
- Create: `react/src/lib/api/client.ts`, `react/src/lib/api/appConfig.ts`
- Create: `react/src/lib/permissions.ts`
- Create: `react/src/routes/router.tsx`, `react/src/routes/AuthCallback.tsx`, `react/src/routes/Home.tsx`
- Create: `react/src/components/layout/AppLayout.tsx`, `react/src/components/layout/navItems.ts`
- Create: `react/src/components/ui/` (shadcn: button, input, label, table, dialog, select, badge, dropdown-menu, sonner)
- Create: `react/src/test/setup.ts`, `react/src/test/server.ts`, `react/src/test/render.tsx`
- Modify: `src/WellheadDynamics.WellStrap.HttpApi.Host/WellStrapHttpApiHostModule.cs` and the host `.csproj`
- Test: `react/src/lib/permissions.test.tsx`, `react/src/components/layout/AppLayout.test.tsx`, `react/src/lib/auth/RequireAuth.test.tsx`
- Test: `test/WellheadDynamics.WellStrap.HttpApi.Host.Tests/SpaHostingTests.cs`

**Interfaces:**
- Produces:
  - Vite config with `base: "/app/"` and `build.outDir` of `../src/WellheadDynamics.WellStrap.HttpApi.Host/wwwroot/app`.
  - `oidcConfig`: `authority = window.location.origin`, `client_id = "WellStrap_React"`, `redirect_uri = origin + "/app/auth/callback"`, `post_logout_redirect_uri = origin + "/app/"`, `response_type = "code"`, scope as seeded in Task 8.
  - `apiFetch<T>(path: string, init?: RequestInit): Promise<T>`: same-origin fetch that adds the bearer token and throws `ApiError { status: number; code?: string; message: string }` built from ABP's `{ error: { code, message } }` body.
  - `useAppConfig()`: TanStack Query hook over `GET /api/abp/application-configuration` returning `{ currentUser: { isAuthenticated, userName, email }, currentTenant: { id, name, isAvailable }, auth: { grantedPolicies: Record<string, boolean> } }`.
  - `usePermission(name: string): boolean` and `<IfGranted permission="...">`.
  - `navItems: { label: string; to: string; permission: string }[]` with `Tenants` to `/tenants` requiring `WellStrap.Tenants`, `Users` to `/users` requiring `AbpIdentity.Users`, `Roles` to `/roles` requiring `AbpIdentity.Roles`.
  - Test helpers `renderWithProviders(ui, options)` and `renderHookWithProviders(hook, options)`, and an MSW server. `options` is `{ grantedPolicies?: Record<string, boolean>; tenant?: { name: string; isAvailable: boolean }; auth?: { isAuthenticated: boolean; signinRedirect?: () => void }; route?: string }`. The helpers answer the application configuration request from these options and default to a signed-in user on the host side with no permissions.
  - Host: `GET /` redirects to `/app/`; any `GET /app/{**path}` that is not a file returns `wwwroot/app/index.html`; `/api`, `/connect`, `/Account`, `/.well-known` and `/swagger` are untouched.
  - Scripts: `pnpm --dir react dev` runs `vite build --watch`; `pnpm --dir react test` runs Vitest. The owner browses the host site, not a Vite dev server, so sign-in stays same-origin.

- [ ] **Step 1: Write the failing tests.**

```tsx
// permissions.test.tsx
it("is true only for a granted policy", async () => {
  const { result } = renderHookWithProviders(() => [usePermission("A"), usePermission("B")],
    { grantedPolicies: { A: true } });
  await waitFor(() => expect(result.current).toEqual([true, false]));
});

// AppLayout.test.tsx
it("shows only navigation the user is granted", async () => {
  renderWithProviders(<AppLayout />, { grantedPolicies: { "AbpIdentity.Users": true } });
  expect(await screen.findByRole("link", { name: "Users" })).toBeInTheDocument();
  expect(screen.queryByRole("link", { name: "Tenants" })).not.toBeInTheDocument();
  expect(screen.queryByRole("link", { name: "Roles" })).not.toBeInTheDocument();
});

it("shows the tenant name, or Host when there is no tenant", async () => {
  renderWithProviders(<AppLayout />, { tenant: { name: "acme", isAvailable: true } });
  expect(await screen.findByText("acme")).toBeInTheDocument();
});

// RequireAuth.test.tsx
it("starts sign-in for a signed-out user and renders nothing protected", async () => {
  const signinRedirect = vi.fn();
  renderWithProviders(<RequireAuth><p>secret</p></RequireAuth>, { auth: { isAuthenticated: false, signinRedirect } });
  await waitFor(() => expect(signinRedirect).toHaveBeenCalled());
  expect(screen.queryByText("secret")).not.toBeInTheDocument();
});
```

```csharp
// SpaHostingTests.cs  (the test module writes a stub wwwroot/app/index.html containing "ws-spa")
[Theory]
[InlineData("/app/")]
[InlineData("/app/users")]
[InlineData("/app/tenants/123")]
public async Task Spa_routes_return_the_index_page(string path)
    => (await ClientFor("wellstrap.test").GetStringAsync(path)).ShouldContain("ws-spa");

[Fact]
public async Task Root_redirects_to_the_app()
{
    var res = await NoRedirectClientFor("wellstrap.test").GetAsync("/");
    res.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    res.Headers.Location!.ToString().ShouldBe("/app/");
}

[Fact]
public async Task Unknown_api_path_is_not_served_the_index_page()
{
    var res = await ClientFor("wellstrap.test").GetAsync("/api/does-not-exist");
    res.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    (await res.Content.ReadAsStringAsync()).ShouldNotContain("ws-spa");
}
```

- [ ] **Step 2: Run them.** `pnpm --dir react test` and `dotnet test test/WellheadDynamics.WellStrap.HttpApi.Host.Tests --filter FullyQualifiedName~SpaHostingTests` Expected: FAIL.
- [ ] **Step 3: Build the shell and the host mapping.** Add an MSBuild target to the host project that runs `pnpm --dir ../../react install --frozen-lockfile` and `pnpm --dir ../../react build` before `Publish`.
- [ ] **Step 4: Run them.** Expected: PASS.
- [ ] **Step 5: Commit.** `git commit -am "feat: add React shell served from the host"`

---

### Task 11: Tenants screen (host administrators)

**Files:**
- Create: `react/src/features/tenants/api.ts`, `TenantsPage.tsx`, `CreateTenantDialog.tsx`, `ConnectionStringDialog.tsx`
- Modify: `react/src/routes/router.tsx`
- Test: `react/src/features/tenants/TenantsPage.test.tsx`, `CreateTenantDialog.test.tsx`

**Interfaces:**
- Consumes: `apiFetch`, `usePermission`, `ITenantAdminAppService` over HTTP at `/api/app/tenant-admin` (confirm the generated routes in Swagger and record them at the top of `api.ts`).
- Produces: `useTenants()`, `useCreateTenant()`, `useTestConnection()`, `useUpdateConnectionString()`, `useSetTenantActive()`; route `/tenants`.

- [ ] **Step 1: Write the failing tests.**

```tsx
it("lists tenants with tier, state and masked connection string", async () => {
  server.use(http.get("*/api/app/tenant-admin", () => HttpResponse.json({ items: [
    { id: "1", name: "acme", tier: 1, isActive: true, maskedConnectionString: "Server=db1;Password=****" },
    { id: "2", name: "beta", tier: 0, isActive: false, maskedConnectionString: "" } ] })));
  renderWithProviders(<TenantsPage />, { grantedPolicies: { "WellStrap.Tenants": true } });

  const acme = await screen.findByRole("row", { name: /acme/ });
  expect(within(acme).getByText("Dedicated")).toBeInTheDocument();
  expect(within(acme).getByText("Active")).toBeInTheDocument();
  expect(within(acme).getByText(/Password=\*\*\*\*/)).toBeInTheDocument();
  expect(within(screen.getByRole("row", { name: /beta/ })).getByText("Inactive")).toBeInTheDocument();
});

it("hides create and row actions without the manage permission", async () => {
  renderWithProviders(<TenantsPage />, { grantedPolicies: { "WellStrap.Tenants": true } });
  await screen.findByRole("table");
  expect(screen.queryByRole("button", { name: "New tenant" })).not.toBeInTheDocument();
});

it("requires a connection string only for the dedicated tier", async () => {
  renderWithProviders(<CreateTenantDialog open />, manage);
  expect(screen.queryByLabelText("Connection string")).not.toBeInTheDocument();
  await userEvent.selectOptions(screen.getByLabelText("Tier"), "Dedicated");
  expect(screen.getByLabelText("Connection string")).toBeRequired();
});

it("shows the server's message when the connection test fails", async () => {
  server.use(http.post("*/api/app/tenant-admin/test-connection",
    () => HttpResponse.json({ succeeded: false, error: "cannot open" })));
  renderWithProviders(<CreateTenantDialog open />, manage);
  await userEvent.selectOptions(screen.getByLabelText("Tier"), "Dedicated");
  await userEvent.type(screen.getByLabelText("Connection string"), "Server=x");
  await userEvent.click(screen.getByRole("button", { name: "Test connection" }));
  expect(await screen.findByText("cannot open")).toBeInTheDocument();
});

it("shows the error and keeps the dialog open when create fails", async () => {
  server.use(http.post("*/api/app/tenant-admin", () => HttpResponse.json(
    { error: { code: "WellStrap:Tenant:ConnectionFailed", message: "Could not connect to the database." } },
    { status: 403 })));
  // fill the form, submit
  expect(await screen.findByText("Could not connect to the database.")).toBeInTheDocument();
  expect(screen.getByRole("dialog")).toBeInTheDocument();
});
```

- [ ] **Step 2: Run them.** `pnpm --dir react test tenants` Expected: FAIL.
- [ ] **Step 3: Implement the page and dialogs.** Row actions: activate or deactivate (with a confirmation naming the tenant), and for dedicated tenants "Change connection string". The form never displays a saved connection string in an input.
- [ ] **Step 4: Run them.** Expected: PASS.
- [ ] **Step 5: Commit.** `git commit -am "feat: add tenant administration screen"`

---

### Task 12: Users screen (per tenant)

**Files:**
- Create: `react/src/features/users/api.ts`, `UsersPage.tsx`, `UserDialog.tsx`
- Modify: `react/src/routes/router.tsx`
- Test: `react/src/features/users/UsersPage.test.tsx`, `UserDialog.test.tsx`

**Interfaces:**
- Consumes: ABP Identity HTTP API: `GET /api/identity/users?filter=&skipCount=&maxResultCount=`, `POST /api/identity/users`, `PUT /api/identity/users/{id}`, `GET /api/identity/users/{id}/roles`, `GET /api/identity/users/assignable-roles`. Confirm each in Swagger and record them at the top of `api.ts`.
- Produces: `useUsers(filter, page)`, `useSaveUser()`, `useAssignableRoles()`; route `/users`. Page size 20. Permissions `AbpIdentity.Users`, `AbpIdentity.Users.Create`, `AbpIdentity.Users.Update`.

- [ ] **Step 1: Write the failing tests.**

```tsx
it("lists users with name, email, and active state", ...);            // row shows "Active"/"Inactive"
it("searches by sending the filter to the server", ...);              // request URL contains filter=smith
it("pages 20 at a time", ...);                                         // second page request has skipCount=20
it("hides New user without the create permission", ...);
it("creates a user with selected roles", async () => {
  // fill User name, Email, Password; tick role "pumper"; Save
  expect(lastBody).toMatchObject({ userName: "jdoe", email: "j@d.test", roleNames: ["pumper"], isActive: true });
});
it("edits without sending a password when the field is left blank", async () => {
  expect(lastBody.password).toBeUndefined();
});
it("deactivates a user by saving isActive false", ...);
it("shows the server's validation message on a duplicate user name", ...);
```

Write each as a full test in the style of Task 11, with these exact field labels: `User name`, `Email`, `Password`, `Active`, and role checkboxes labelled by role name.

- [ ] **Step 2: Run them.** Expected: FAIL.
- [ ] **Step 3: Implement the page and dialog.**
- [ ] **Step 4: Run them.** Expected: PASS.
- [ ] **Step 5: Commit.** `git commit -am "feat: add user administration screen"`

---

### Task 13: Roles and permissions screen (per tenant)

**Files:**
- Create: `react/src/features/roles/api.ts`, `RolesPage.tsx`, `RoleDialog.tsx`, `PermissionsDialog.tsx`
- Modify: `react/src/routes/router.tsx`
- Test: `react/src/features/roles/RolesPage.test.tsx`, `PermissionsDialog.test.tsx`

**Interfaces:**
- Consumes: `GET /api/identity/roles`, `POST /api/identity/roles`, `PUT /api/identity/roles/{id}`, `DELETE /api/identity/roles/{id}`, `GET /api/permission-management/permissions?providerName=R&providerKey={roleName}`, `PUT` to the same URL with `{ permissions: [{ name, isGranted }] }`. Confirm each in Swagger and record them at the top of `api.ts`.
- Produces: `useRoles()`, `useSaveRole()`, `useDeleteRole()`, `useRolePermissions(roleName)`, `useSaveRolePermissions(roleName)`; route `/roles`. Permissions `AbpIdentity.Roles`, `.Create`, `.Update`, `.Delete`, `.ManagePermissions`.

- [ ] **Step 1: Write the failing tests.**

```tsx
it("lists roles and marks static roles", ...);                         // static role has no Delete action
it("asks for confirmation, naming the role, before deleting", ...);
it("groups permissions by their group display name", ...);            // headings from the response's groups
it("shows child permissions indented under their parent", ...);       // parentName drives nesting
it("sends only changed permissions on save", async () => {
  // response grants A, not B; user unticks A and ticks B
  expect(lastBody).toEqual({ permissions: [ { name: "A", isGranted: false }, { name: "B", isGranted: true } ] });
});
it("unticking a parent unticks its children", ...);
it("hides the Permissions action without ManagePermissions", ...);
```

Write each as a full test in the style of Task 11.

- [ ] **Step 2: Run them.** Expected: FAIL.
- [ ] **Step 3: Implement the page and dialogs.**
- [ ] **Step 4: Run them.** Expected: PASS.
- [ ] **Step 5: Commit.** `git commit -am "feat: add role and permission administration screen"`

---

### Task 14: First run on SQL Server

**Files:**
- Create: `src/WellheadDynamics.WellStrap.EntityFrameworkCore/Migrations/*` (generated)
- Create: `docs/operations/first-run.md`
- Modify: `src/WellheadDynamics.WellStrap.HttpApi.Host/appsettings.Development.json`, `src/WellheadDynamics.WellStrap.DbMigrator/appsettings.json` (development connection string `Server=localhost;Database=WellStrap;Trusted_Connection=True;TrustServerCertificate=True`)

- [ ] **Step 1: Generate the initial migration.**

Run: `dotnet ef migrations add Initial --project src/WellheadDynamics.WellStrap.EntityFrameworkCore --startup-project src/WellheadDynamics.WellStrap.DbMigrator`
Expected: a migration that creates the ABP tables and `WsTenantProfiles`.

- [ ] **Step 2: Run the full test suites.** `dotnet test` and `pnpm --dir react test` Expected: all PASS.
- [ ] **Step 3: Write `docs/operations/first-run.md`** with the owner steps below, the default host administrator credentials the template seeds, and how to change them.
- [ ] **Step 4: Commit.** `git commit -am "feat: add initial migration and first-run guide"`
- [ ] **Step 5 [Owner]: Create the central database.** Run `dotnet run --project src/WellheadDynamics.WellStrap.DbMigrator`. Expected: a line `OK   Host` and exit code 0. Database `WellStrap` exists on the default instance.
- [ ] **Step 6 [Owner]: Start the site.** Run `pnpm --dir react install`, `pnpm --dir react build`, then `dotnet run --project src/WellheadDynamics.WellStrap.HttpApi.Host`. Browse `https://localhost:44300`. Expected: redirect to `/app/`, then the WellStrap sign-in page with no Bootstrap or Lepton styling.
- [ ] **Step 7 [Owner]: Create one tenant of each tier.** Sign in as the host administrator. Create `shared1` (Shared). Create `ded1` (Dedicated) with `Server=localhost;Database=WellStrap_ded1;Trusted_Connection=True;TrustServerCertificate=True`, using Test connection first. Expected: both appear in the list; SSMS shows a new `WellStrap_ded1` database with one row in `AbpUsers`, and `SELECT ConnectionString FROM AbpTenantConnectionStrings` in `WellStrap` shows a value starting with `enc:`.
- [ ] **Step 8 [Owner]: Sign in to each tenant.** Browse `https://shared1.localhost:44300` and `https://ded1.localhost:44300`, sign in with each tenant's administrator, create a user and a role. Expected: each tenant sees only its own users. Browse `https://nobody.localhost:44300`. Expected: "Tenant not found".
- [ ] **Step 9 [Owner]: Deactivate `shared1` from the host side** and reload its tab. Expected: the tenant's requests are refused.
- [ ] **Step 10 [Owner]: Run the upgrade command again.** Expected: `OK   Host` and `OK   ded1`.

Report any step whose result differs. The stage is complete when steps 5 to 10 match.

---

## Stage 1B, not in this plan

The new well data model, the field organization, user assignments for row-level access, the demo data generator, and the well screens get their own plan. There is no research data import: the design was revised so that no existing customer is migrated. That plan starts with a read-only study of the research data's structure, which has not been read yet.
