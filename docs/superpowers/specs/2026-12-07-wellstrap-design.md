# WellStrap Design

**Company:** Wellhead Dynamics
**Product:** WellStrap
**Solution and root namespace:** `WellheadDynamics.WellStrap`
**Status:** Approved by the owner on 2026-12-07
**Domains (to be confirmed at a registrar):** wellstrap.com (product), wellheaddynamics.com (company)

## 1. Intent

WellStrap is a multi-tenant web product for oil and gas operators. It covers
well management, production gauging, and a wellbore schematic drawn live from
data. It is a new product that replaces the existing research data application for its
customers.

The legacy research data database (the research database, SQL Server, one database per customer)
is the functional specification and the source of imported data. It is not the
runtime schema.

## 2. Goals, non-goals, anti-goals

**Goals**

- Operators manage wells, zones, leases and their status.
- Pumpers enter daily tank gauges, meter readings and run tickets per battery,
  and see daily production with allocation back to each well.
- Each well page shows a wellbore schematic drawn from current data.
- Operators are tenants. A tenant is on one of two tiers:
  - **Shared:** its data lives in the central database beside other tenants.
  - **Dedicated:** its data lives in its own database.
- Connection strings for dedicated tenants are stored in the central database
  with the tenant record.
- A customer's research data database can be imported into a tenant.

**Non-goals (not in any stage planned so far)**

- Drilling reports, pumping unit inspections, injection entry, well service
  report entry.
- Billing, payments, self-service sign-up.
- Offline or weak-signal data entry.
- Keeping the legacy research data application working against WellStrap databases.

**Anti-goals (the product has failed if any of these happen)**

- One tenant can read or change another tenant's data.
- Volumes or allocations differ from what the legacy stored procedures produce
  for the same inputs, without a documented and agreed reason.
- A database credential for a dedicated tenant is exposed to a browser, a log,
  or a user who is not a host administrator.

## 3. Constraints

- **ABP free tier only.** No ABP commercial licence. No Pro modules, no SaaS
  module, no LeptonX or LeptonX Lite theme, no ABP React template, no ABP
  Admin Console.
- **Front end:** React, TypeScript, Vite, Tailwind CSS, shadcn/ui.
- **No Lepton theme visible anywhere.** Sign-in pages are our own, styled with
  Tailwind.
- **Database:** SQL Server. One schema for both tiers. Every tenant-owned
  table carries a tenant ID.
- **Deployment:** one site. The ASP.NET Core host serves the API, the sign-in
  pages and the built React app.
- **Tenant addressing:** each tenant has its own subdomain of the product
  domain, `{tenant}.wellstrap.com`.
- **Reference only:** `antosubash/abp-react` (MIT) may be read for how it wires
  sign-in and the tenant, user, role and permission screens. WellStrap must not
  depend on it. Any adapted code keeps its MIT notice.

## 4. Approaches considered

| Approach | Outcome |
|---|---|
| Single ASP.NET Core app with Blazor | Rejected. The owner wants React. |
| ASP.NET Core API with a separately deployed Angular or React app | Rejected. Two deployables for no benefit at this size. |
| Keep the research data schema and add a tenant column to its ~150 tables and ~200 procedures and views | Rejected. Same rewrite cost as a new schema, more fragile, and the legacy application breaks anyway. |
| ABP Team licence with the official React UI, Admin Console and SaaS module | Rejected by the owner on cost. It would have supplied tiers, tenant database management and admin screens. |
| Free ABP with Angular | Rejected. The owner wants React. |
| **Free ABP with a custom React front end and a new schema** | **Chosen.** |

Consequence of the chosen approach: WellStrap builds for itself what the Team
licence would have supplied, namely tier handling, the connection string
screen, the tooling that creates and upgrades dedicated tenant databases, and
the tenant and user administration screens in React.

## 5. Architecture

- **Server:** ABP layered application (Domain, Application, EntityFrameworkCore,
  HttpApi, HttpApi.Host, DbMigrator) on EF Core and SQL Server.
- **Identity and sign-in:** ABP Identity and OpenIddict. The React app signs in
  with OpenID Connect authorization code flow with PKCE. Passwords are entered
  only on server-rendered pages.
- **Tenancy:** ABP multi-tenancy. Tenant resolved from the subdomain. Tenant
  records, tiers and connection strings live in the central (host) database.
  ABP's own module tables (identity, permissions, settings, audit) for a
  dedicated tenant live in that tenant's database.
- **Front end:** a Vite React app in `react/`, built into the host's static
  files. Server state through TanStack Query. Routing through TanStack Router.
- **Calculations:** tank volume, battery production and well allocation logic
  is rewritten in C# in the domain layer and tested until it reproduces the
  legacy procedures' output on the the research database copy.
- **Row-level access:** a user sees only the wells and batteries assigned to
  them through beats, batteries, foremen and leases, as in research data.
- **Import:** a console command loads one research data database into one tenant.
  research data passwords are not imported. Imported users set a new password.

## 6. Stages

Each stage ends with working, testable software. Each gets its own plan.

| Stage | Contents |
|---|---|
| **1A Foundation** | Solution, tiers, tenant database tooling, subdomain resolution, sign-in pages, React shell, tenant administration, user and role administration, tenant isolation tests |
| **1B Wells** | Lease, well, wellbore, zone, status history, lookup lists, field organization, user assignments for row-level access, research data import for those tables, well list and well overview screens |
| **2 Well detail and schematic** | Equipment (casing, tubing, rods), perforations, cement, hole sizes, plugs, surveys, formations, fluid levels, their import, the well detail tabs, and the schematic |
| **3 Gauging** | Batteries, tanks, meters, gauges, readings, run tickets, well tests, the ported calculations, the gauge entry sheet |
| **4 Production views** | Battery daily production and per-well allocation views |

## 7. Stage 1A requirements

**Tiers**

- A tenant has a tier, `Shared` or `Dedicated`.
- A `Dedicated` tenant must have a connection string. A `Shared` tenant must
  not.
- A tenant's tier cannot be changed once it holds data. Moving data between
  tiers is out of scope.

**Tenant administration (host administrators only)**

- List tenants with name, tier and active state.
- Create a tenant with a name, tier, administrator email and password, and for
  `Dedicated` a connection string.
- Test a connection string before saving it.
- Activate and deactivate a tenant. A deactivated tenant's users cannot sign in
  or call the API.
- A connection string is encrypted at rest. It is never returned to the
  browser with its password; the password is masked.

**Tenant database tooling**

- Creating a `Dedicated` tenant creates its database, applies the schema and
  seeds its administrator user and default roles.
- Creating a `Dedicated` tenant with a connection string that cannot be reached
  fails with a clear message and leaves no tenant record behind.
- One upgrade command applies pending schema changes to the central database
  and to every dedicated tenant database, and reports each database's result.

**Addressing and sign-in**

- `{tenant}.wellstrap.com` resolves the tenant by its name. An unknown
  subdomain shows a "tenant not found" response and never falls back to the
  host or to another tenant.
- The bare product domain is the host side, for host administrators.
- Sign-in, forgot-password and reset-password pages are WellStrap's own,
  styled with Tailwind. Self-registration is off.

**React shell**

- Signed-out users are sent to sign-in. Signed-in users see a layout with
  navigation that shows only what their permissions allow.
- The app reads the current user, tenant and granted permissions from ABP's
  application configuration endpoint.

**User and role administration (per tenant)**

- List, create, edit, deactivate users. Assign roles.
- List, create, edit roles. Grant and revoke permissions for a role.
- Assignment of users to beats, batteries, foremen and leases belongs to
  stage 1B, because those records do not exist until then.

**Tests**

- A user in one tenant cannot read or change another tenant's users, in the
  shared tier and in the dedicated tier.
- A dedicated tenant's users are stored in its own database and not in the
  central database.

## 8. Decisions made by the builder, for the owner to correct

- shadcn/ui is used on top of Tailwind.
- TanStack Router and TanStack Query are used in the React app.
- ABP's plain "Basic" theme package stays installed underneath because ABP's
  server-side account module needs a theme, but none of its pages are shown.
- The React app is developed in `react/` and published into the host's
  `wwwroot`.
- The repository root is `C:\Projects\WellheadDynamics\WellStrap`.

## 9. How the work is carried out

The assistant's shell cannot reach the owner's SQL Server. The assistant writes
the code and runs automated tests that use an in-process SQLite database.
Steps that need the real SQL Server (creating databases, running the upgrade
command, running the import) are run by the owner with commands the plan
provides.

## 10. Open items

- Confirm both domains at a registrar and run a trademark check on both names.
- Stage 1B needs the column definitions of the research data organization and lookup
  tables, which have not been read yet.
- The legacy database has triggers that have not been read. They matter from
  stage 3.
