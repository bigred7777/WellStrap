using System.Collections.Generic;

namespace WellheadDynamics.WellStrap.Identity;

/// <summary>A role a tenant is given to start from, and what it may do.</summary>
public record StarterRole(string Name, string[] Permissions);

/// <summary>
/// The roles every tenant starts with besides its administrator. They are ordinary roles once
/// created: a tenant may change, rename or delete them. All may run reports, which show each of them only what their
/// other permissions and assignments let them see. None may reach setup, users or roles.
/// Money is kept from the pumper and the read-only role: only the engineer and the clerk see job costs.
/// The permission names are written out because this layer does not see the application's
/// constants; a test holds the two together.
/// </summary>
public static class StarterRoles
{
    private const string Wells = "WellStrap.Wells";
    private const string FieldEntry = "WellStrap.Wells.FieldEntry";
    private const string ChangeStatus = "WellStrap.Wells.Status";
    private const string EditWells = "WellStrap.Wells.Edit";
    private const string DeleteWells = "WellStrap.Wells.Delete";
    private const string Gauging = "WellStrap.Gauging";
    private const string Enter = "WellStrap.Gauging.Enter";
    private const string Close = "WellStrap.Gauging.Close";
    private const string Production = "WellStrap.Production";
    private const string Reports = "WellStrap.Reports";
    private const string JobCosts = "WellStrap.JobCosts";
    private const string EditJobCosts = "WellStrap.JobCosts.Edit";

    public static readonly IReadOnlyList<StarterRole> All = new[]
    {
        // Enters what is measured in the field and sees the rest.
        new StarterRole("Pumper", new[] { Wells, FieldEntry, Gauging, Enter, Production, Reports }),
        // A pumper who also decides a well's status: shut in, back to active. Cannot move or edit the well.
        new StarterRole("Foreman", new[] { Wells, FieldEntry, ChangeStatus, Gauging, Enter, Production, Reports }),
        // Keeps the wells' records; sees gauging and production.
        new StarterRole("Engineer", new[] { Wells, FieldEntry, ChangeStatus, EditWells, DeleteWells, Gauging, Production, Reports, JobCosts, EditJobCosts }),
        // Enters and corrects gauging, and closes the month.
        new StarterRole("Production clerk", new[] { Wells, Gauging, Enter, Close, Production, Reports, JobCosts }),
        new StarterRole("Read only", new[] { Wells, Gauging, Production, Reports })
    };

    /// <summary>
    /// The roles there were when a tenant's offer was recorded as a plain yes. A tenant marked that way
    /// was offered these and no others.
    /// </summary>
    public static readonly IReadOnlyList<string> FirstOffered = new[] { "Pumper", "Engineer", "Production clerk", "Read only" };
}
