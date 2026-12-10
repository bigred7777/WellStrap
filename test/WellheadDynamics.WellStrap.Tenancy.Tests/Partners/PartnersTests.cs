using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Validation;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Partners;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Tenancy.Reports;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Partners;

public class PartnersTests : ReportTestBase
{
    private IPartnersAppService Partners => GetRequiredService<IPartnersAppService>();

    private async Task RefusedAsync(string code, Func<Task> action) =>
        (await Should.ThrowAsync<BusinessException>(action)).Code.ShouldBe($"WellStrap:Partners:{code}");

    private async Task<Guid> PartnerAsync(string name, bool active = true) =>
        (await Partners.CreateAsync(new SavePartnerDto { Name = name, IsActive = active })).Id;

    private static SaveWellPartnerDto In(Guid partnerId, decimal? interest = null, string? comment = null) =>
        new() { PartnerId = partnerId, WorkingInterest = interest, Comment = comment };

    [Fact]
    public async Task The_list_is_kept_with_unique_names_and_a_partner_in_a_well_is_not_deleted()
    {
        var tenant = await NewTenantAsync("pt-list");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var wellId = (await AddWellAsync(b, "1")).well.Id;
            (await Partners.GetListAsync()).Items.ShouldBeEmpty();

            var dry = await Partners.CreateAsync(new SavePartnerDto
            {
                Name = " Dry Fork Partners LP ", Contact = " R. Alvarez ", Phone = "555-0131", Email = "ralvarez@dryfork.example",
                Address = "PO Box 12\nMidland", Notes = " ", IsActive = true
            });
            (dry.Name, dry.Contact, dry.Notes, dry.Address, dry.WellCount, dry.IsActive).ShouldBe(("Dry Fork Partners LP", "R. Alvarez", null, "PO Box 12\nMidland", 0, true));
            await RefusedAsync("DuplicateName", () => PartnerAsync("dry fork partners lp"));
            var old = await PartnerAsync("Sandhill Royalty Trust", active: false);
            await RefusedAsync("DuplicateName", () => Partners.UpdateAsync(old, new SavePartnerDto { Name = "Dry Fork Partners LP" }));
            await Should.ThrowAsync<AbpValidationException>(() => PartnerAsync(" "));

            // Inactive ones are left out unless asked for; the list is by name.
            (await Partners.GetListAsync()).Items.Select(x => x.Name).ShouldBe(new[] { "Dry Fork Partners LP" });
            await PartnerAsync("Caprock Ridge Energy");
            (await Partners.GetListAsync(true)).Items.Select(x => x.Name).ShouldBe(new[] { "Caprock Ridge Energy", "Dry Fork Partners LP", "Sandhill Royalty Trust" });

            var renamed = await Partners.UpdateAsync(dry.Id, new SavePartnerDto { Name = "Dry Fork Partners", IsActive = true });
            (renamed.Name, renamed.Contact, renamed.Phone).ShouldBe(("Dry Fork Partners", null, null));

            await Partners.AddToWellAsync(wellId, In(dry.Id));
            (await Partners.GetListAsync()).Items.Single(x => x.Id == dry.Id).WellCount.ShouldBe(1);
            await RefusedAsync("InUse", () => Partners.DeleteAsync(dry.Id));
            await Partners.DeleteAsync(old);
            (await Partners.GetListAsync(true)).Items.Count.ShouldBe(2);
        });
    }

    [Fact]
    public async Task A_wells_partners_are_listed_with_their_total()
    {
        var tenant = await NewTenantAsync("pt-well");
        Guid wellId = default;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            wellId = (await AddWellAsync(b, "5")).well.Id;
            var caprock = await PartnerAsync("Caprock Ridge Energy");
            var llano = await PartnerAsync("Llano Estacado Minerals");
            var dry = await PartnerAsync("Dry Fork Partners LP");
            var quiet = await PartnerAsync("Arroyo Seco Holdings");
            var gone = await PartnerAsync("Sandhill Royalty Trust");

            var empty = await Partners.GetForWellAsync(wellId);
            (empty.Items.Count, empty.TotalWorkingInterest, empty.IsOver).ShouldBe((0, null, false));

            await Partners.AddToWellAsync(wellId, In(dry, 0.125m, " Non-consent on the 2025 workover "));
            await Partners.AddToWellAsync(wellId, In(caprock, 0.625m, "Operator"));
            var well = await Partners.AddToWellAsync(wellId, In(llano, 0.25m));
            // Largest interest first.
            well.Items.Select(x => (x.PartnerName, x.WorkingInterest, x.Comment)).ShouldBe(new (string, decimal?, string?)[]
            {
                ("Caprock Ridge Energy", 0.625m, "Operator"), ("Llano Estacado Minerals", 0.25m, null), ("Dry Fork Partners LP", 0.125m, "Non-consent on the 2025 workover")
            });
            (well.TotalWorkingInterest, well.IsOver).ShouldBe((1m, false));

            // A partner with no interest entered is listed last and adds nothing; over 100% warns and still saves.
            await Partners.AddToWellAsync(wellId, In(quiet));
            well = await Partners.AddToWellAsync(wellId, In(gone, 0.04m));
            (well.Items.Count, well.Items.Last().PartnerName, well.TotalWorkingInterest, well.IsOver).ShouldBe((5, "Arroyo Seco Holdings", 1.04m, true));

            await RefusedAsync("AlreadyInWell", () => Partners.AddToWellAsync(wellId, In(llano, 0.1m)));
            await RefusedAsync("UnknownPartner", () => Partners.AddToWellAsync(wellId, In(Guid.NewGuid())));
            var sixth = await PartnerAsync("Pecos Bend Royalties");
            foreach (var bad in new[] { 1.5m, -0.1m })
            {
                await RefusedAsync("InterestOutOfRange", () => Partners.AddToWellAsync(wellId, In(sixth, bad)));
            }

            await RefusedAsync("InterestOutOfRange", () => Partners.UpdateInWellAsync(wellId, well.Items[0].Id, In(caprock, 1.0001m)));

            // A partner made inactive stays in the well and can still be edited there, and is not added anywhere new.
            await Partners.UpdateAsync(gone, new SavePartnerDto { Name = "Sandhill Royalty Trust", IsActive = false });
            var row = well.Items.Single(x => x.PartnerId == gone);
            well = await Partners.UpdateInWellAsync(wellId, row.Id, In(gone, 0.0m, "Sold out"));
            well.Items.Single(x => x.PartnerId == gone).ShouldSatisfyAllConditions(x => x.WorkingInterest.ShouldBe(0m), x => x.Comment.ShouldBe("Sold out"), x => x.PartnerIsActive.ShouldBeFalse());
            (well.TotalWorkingInterest, well.IsOver).ShouldBe((1m, false));
            var other = (await AddWellAsync(b, "6")).well.Id;
            await RefusedAsync("InactivePartner", () => Partners.AddToWellAsync(other, In(gone)));
            // Changing which partner a row is for is a removal and an addition, not an edit.
            await RefusedAsync("AlreadyInWell", () => Partners.UpdateInWellAsync(wellId, row.Id, In(llano)));

            well = await Partners.RemoveFromWellAsync(wellId, row.Id);
            well.Items.Count.ShouldBe(4);
        });

        // A later request sees the same.
        await InTenantAsync(tenant, async () => (await Partners.GetForWellAsync(wellId)).TotalWorkingInterest.ShouldBe(1m));
    }

    [Fact]
    public async Task Changing_partners_needs_edit_wells_and_the_list_needs_setup()
    {
        var tenant = await NewTenantAsync("pt-perm");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var wellId = (await AddWellAsync(b, "1")).well.Id;
            var partner = await PartnerAsync("Llano Estacado Minerals");
            var row = (await Partners.AddToWellAsync(wellId, In(partner, 0.25m))).Items.Single().Id;

            using (Permissions.Deny(WellStrapPermissions.Wells.Edit, WellStrapPermissions.Setup))
            {
                (await Partners.GetListAsync()).Items.Count.ShouldBe(1);
                (await Partners.GetForWellAsync(wellId)).Items.Count.ShouldBe(1);
                await Should.ThrowAsync<AbpAuthorizationException>(() => Partners.AddToWellAsync(wellId, In(partner)));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Partners.UpdateInWellAsync(wellId, row, In(partner)));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Partners.RemoveFromWellAsync(wellId, row));
                await Should.ThrowAsync<AbpAuthorizationException>(() => PartnerAsync("Another"));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Partners.UpdateAsync(partner, new SavePartnerDto { Name = "x" }));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Partners.DeleteAsync(partner));
            }

            // Field entry is not enough, and Setup alone does not put a partner in a well.
            using (Permissions.Deny(WellStrapPermissions.Wells.Edit))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Partners.AddToWellAsync(wellId, In(partner)));
                await PartnerAsync("Another");
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Partners.GetListAsync());
                await Should.ThrowAsync<AbpAuthorizationException>(() => Partners.GetForWellAsync(wellId));
            }
        });
    }

    [Fact]
    public async Task A_limited_user_has_partners_only_on_their_wells()
    {
        var tenant = await NewTenantAsync("pt-limited");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var near = (await AddWellAsync(b, "1")).well.Id;
            var far = (await AddWellAsync(b, "1", On(b, b.Active, place: 2), leaseId: b.Lease2Id)).well.Id;
            var far2 = (await AddWellAsync(b, "2", On(b, b.Active, place: 2), leaseId: b.Lease2Id)).well.Id;
            var partner = await PartnerAsync("Llano Estacado Minerals");
            var elsewhere = await PartnerAsync("Dry Fork Partners LP");
            await Partners.AddToWellAsync(near, In(partner, 0.25m));
            await Partners.AddToWellAsync(far, In(partner, 0.5m));
            var theirs = (await Partners.AddToWellAsync(far2, In(elsewhere, 0.5m))).Items.Single().Id;
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, b.RouteId));

            await AsUserAsync(user, async () =>
            {
                (await Partners.GetForWellAsync(near)).Items.Single().WorkingInterest.ShouldBe(0.25m);
                // The list names every partner, for the picker, and counts only the wells this user can see.
                (await Partners.GetListAsync()).Items.Select(x => (x.Name, x.WellCount)).ShouldBe(new[] { ("Dry Fork Partners LP", 0), ("Llano Estacado Minerals", 1) });

                async Task NotFoundAsync(Func<Task> call, Guid id) => (await Should.ThrowAsync<EntityNotFoundException>(call)).Id.ShouldBe(id);
                await NotFoundAsync(() => Partners.GetForWellAsync(far), far);
                await NotFoundAsync(() => Partners.AddToWellAsync(far, In(elsewhere)), far);
                await NotFoundAsync(() => Partners.UpdateInWellAsync(far2, theirs, In(elsewhere)), far2);
                await NotFoundAsync(() => Partners.RemoveFromWellAsync(far2, theirs), far2);
                // Another well's row sent through their own well.
                await NotFoundAsync(() => Partners.UpdateInWellAsync(near, theirs, In(elsewhere, 0.9m)), theirs);
                await NotFoundAsync(() => Partners.RemoveFromWellAsync(near, theirs), theirs);
            });

            (await Partners.GetForWellAsync(far2)).Items.Single().WorkingInterest.ShouldBe(0.5m);
            // In use on a well the deleter may not see is still in use.
            await AsUserAsync(user, () => RefusedAsync("InUse", () => Partners.DeleteAsync(elsewhere)));
        });
    }

    [Fact]
    public async Task Deleting_a_well_removes_its_partner_links()
    {
        var tenant = await NewTenantAsync("pt-delete");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var wellId = (await AddWellAsync(b, "1")).well.Id;
            var partner = await PartnerAsync("Llano Estacado Minerals");
            await Partners.AddToWellAsync(wellId, In(partner, 0.25m));

            await GetRequiredService<IWellsAppService>().DeleteAsync(wellId);

            (await GetRequiredService<IRepository<WellPartner, Guid>>().GetCountAsync()).ShouldBe(0);
            await Partners.DeleteAsync(partner);
        });
    }
}
