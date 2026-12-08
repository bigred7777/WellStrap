# First run on your machine

This gets WellStrap running against the SQL Server on your development machine,
with one tenant of each tier. It takes about fifteen minutes.

## What you need

- .NET SDK 11
- Node.js 22 or later (it includes npm)
- SQL Server on `localhost` (the default instance), with a Windows login that
  may create databases

## 1. Check the connection string

Both of these files hold the central database's connection string. They must
be the same:

- `src/WellheadDynamics.WellStrap.DbMigrator/appsettings.json`
- `src/WellheadDynamics.WellStrap.HttpApi.Host/appsettings.json`

They are set to:

```
Server=localhost;Database=WellStrap;Trusted_Connection=True;TrustServerCertificate=True
```

To use a named instance, change `localhost` to, for example,
`localhost\SQL2022` in both files.

## 2. Create the central database

From the repository root:

```powershell
dotnet run --project src/WellheadDynamics.WellStrap.DbMigrator
```

Expected: the output ends with `OK   Host`, and SQL Server now has a database
named `WellStrap`.

## 3. Build the web app

```powershell
cd react
npm install
npm run build
cd ..
```

Expected: `src/WellheadDynamics.WellStrap.HttpApi.Host/wwwroot/app` contains
`index.html` and an `assets` folder.

While you are changing the React app, run `npm run dev` in the `react` folder
instead. It rebuilds into the same folder on every change. There is no separate
front-end address: you always browse the site itself.

## 4. Start the site

```powershell
dotnet run --project src/WellheadDynamics.WellStrap.HttpApi.Host
```

From Visual Studio, choose the run profile
**WellheadDynamics.WellStrap.HttpApi.Host**. Do not run it under IIS Express:
IIS Express answers only to the name `localhost`, so every tenant address
(`shared1.dev.localhost` and so on) fails with "Bad Request - Invalid
Hostname". The project no longer offers an IIS Express profile for that reason.

Browse to <https://localhost:44355>. You are redirected to `/app/` and then to
the WellStrap sign-in page, which says "Host administration".

Sign in as the host administrator the template seeds:

- User name: `admin`
- Password: `1q2w3E*`

Change this password before anyone else can reach the site.

## 5. Create one tenant of each tier

In **Tenants**, choose **New tenant**:

| Name | Tier | Connection string |
|---|---|---|
| `shared1` | Shared | (none) |
| `ded1` | Dedicated | `Server=localhost;Database=WellStrap_ded1;Trusted_Connection=True;TrustServerCertificate=True` |

Give each an administrator email and password. For `ded1`, use **Test
connection** first; it should say "Connection succeeded." even though the
database does not exist yet, because WellStrap creates it.

Expected:

- Both tenants are listed, `shared1` as Shared and `ded1` as Dedicated.
- SQL Server has a new database `WellStrap_ded1`, and
  `SELECT COUNT(*) FROM WellStrap_ded1.dbo.AbpUsers` returns 1.
- `SELECT Value FROM WellStrap.dbo.AbpTenantConnectionStrings` shows a value
  that starts with `enc:`. The connection string is stored encrypted.

## 6. Sign in to each tenant

Each tenant has its own address:

- <https://shared1.dev.localhost:44355>
- <https://ded1.dev.localhost:44355>

Sign in with the administrator you gave each tenant: user name `admin` (or
the administrator email) and the password you entered for it. The host's own
`admin` account does not exist inside a tenant. The sign-in page shows
the tenant's name. Create a user and a role in each.

Expected:

- Each tenant sees only its own users and roles.
- <https://nobody.dev.localhost:44355> shows "Tenant not found".

If the browser warns about the certificate on these addresses, the development
certificate on your machine predates .NET 10, which added `*.dev.localhost` to
it. Replace it:

```powershell
dotnet dev-certs https --clean
dotnet dev-certs https --trust
```

## 7. Deactivate a tenant

Sign in on the host side again (<https://localhost:44355>), and in **Tenants**
deactivate `shared1`. Reload the `shared1` tab.

Expected: "This tenant is deactivated". Activate it again and it works.

## 8. Run the upgrade command again

Stop the site, then:

```powershell
dotnet run --project src/WellheadDynamics.WellStrap.DbMigrator
```

Expected: `OK   Host` and `OK   ded1`. See `database-upgrade.md` for what the
output means.

## 9. Wells and demo data (stage 1B)

If you ran steps 1 to 8 before the wells stage was added, bring everything up
to date first. Stop the site, then from the repository root:

```powershell
dotnet run --project src/WellheadDynamics.WellStrap.DbMigrator
cd react
npm install
npm run build
cd ..
dotnet run --project src/WellheadDynamics.WellStrap.HttpApi.Host
```

The upgrade command adds the wells tables to the central database and to every
dedicated tenant's database, gives each tenant its starting lists (statuses,
classes, lift types), and grants each tenant's `admin` role the new
permissions. Expected: `OK   Host` and `OK   ded1`.

Then, signed in to `https://shared1.dev.localhost:44355` as that tenant's
administrator:

1. The top of the page shows **Wells** and **Setup**.
2. Open **Setup**, then **Lists**. Expected: five statuses, starting with
   Active.
3. Open **Setup**, then **Demo data**, and choose **Load demo data**. It
   creates 300 wells and can take up to a minute.
4. Choose **Open the well list**. Expected: "Showing 1 to 25 of 300".
5. Type `mesa` in the search box. Expected: 20 wells on the lease
   "Mesa Verde Unit".
6. Open **Mesa Verde Unit # 2H**. Expected: two wellbores, "Original hole" and
   "Sidetrack 1", and a completion under each.
7. On "Mesa Verde Unit # 3", choose **Record a change**, pick a different
   status, and save. Expected: a new first row in its history dated today.
8. Go back to **Setup**, then **Demo data**. Expected: no button, and a note
   that the tenant already has 300 wells.

Repeat steps 3 to 6 on `https://ded1.dev.localhost:44355`. Its wells are
stored in its own database: in SQL Server Management Studio,
`SELECT COUNT(*) FROM WsWells` returns 300 in `WellStrap_ded1` and does not
change in `WellStrap` when you load into `ded1`.

## 10. Well detail (stage 2A)

This stage adds what is in the hole: casing, liners, tubing and rods with
their components, hole sections, cement, perforations, plugs, formation tops
and fluid levels. Stop the site, then from the repository root:

```powershell
dotnet run --project src/WellheadDynamics.WellStrap.DbMigrator
cd react
npm install
npm run build
cd ..
dotnet run --project src/WellheadDynamics.WellStrap.HttpApi.Host
```

The upgrade command adds the well detail tables to the central database and
to every dedicated tenant's database, and gives each tenant its starting
lists (string types, component types, plug types, cement-top methods).
Expected: `OK   Host` and `OK   ded1`.

Then, signed in to `https://shared1.dev.localhost:44355` as that tenant's
administrator:

1. Open **Setup**, then **Lists**. Expected: the list of lists now ends with
   Formations, String types, Component types, Plug types and Cement top
   methods. Choose **Component types**. Expected: a **Kind** filter, and
   "Casing" marked as main pipe.
2. Open **Setup**, then **Demo data**.
   - If you loaded demo data in step 9, the page offers **Add demo well
     detail**. Choose it. It can take up to a minute and touches only the
     demo wells.
   - If the tenant has no wells yet, choose **Load demo data** instead. It now
     loads the wells and their detail together and can take a minute or two.
3. Choose the link the page shows when it finishes, or open
   **Mesa Verde Unit # 9** from the well list and choose the **Strings** tab.
   Expected: three strings under "Wellbore 1": surface casing, production
   casing, and a production liner whose depths start several thousand feet
   down, not at 0. The liner's first component is a liner hanger, and each
   component shows a top and a bottom depth.
4. Open **Mesa Verde Unit # 11**, **Strings** tab, and tick **Show pulled
   strings**. Expected: four tubing strings, three of them marked "Pulled".
5. Open **Mesa Verde Unit # 15**. Expected: a yellow box at the top saying
   there is 1 thing to check (casing deeper than the total depth), and a
   count of 1 on the **Strings** tab. Wells 13, 16, 17 and 18 each show one
   warning of a different kind; the other wells on that lease show none.
6. Open **Mesa Verde Unit # 12**, **Perforations** tab. Expected: one row
   under "Open" and one under "Closed". On the **Plugs and junk** tab: a
   cement retainer.
7. On any well's **Strings** tab, choose **Pull string** on its tubing, give
   today's date, and save. Then choose **Run a string**, pick "Tubing", and in
   **Copy components from** pick the string you just pulled. Expected: a new
   tubing string with the same components, and the old one hidden until
   "Show pulled strings" is ticked.
8. Go back to **Setup**, then **Demo data**. Expected: no button.

Repeat steps 2 and 3 on `https://ded1.dev.localhost:44355`. In SQL Server
Management Studio, `SELECT COUNT(*) FROM WsStrings` is above zero in
`WellStrap_ded1` and does not change in `WellStrap` when you load into
`ded1`.

## 11. Wellbore schematic (stage 2B)

This stage draws each wellbore from the records of step 10. Stop the site,
then from the repository root:

```powershell
dotnet run --project src/WellheadDynamics.WellStrap.DbMigrator
cd react
npm install
npm run build
cd ..
dotnet run --project src/WellheadDynamics.WellStrap.HttpApi.Host
```

The upgrade command adds three columns (no new tables) and tells each
tenant's default component types and plug types how they are drawn. Expected:
`OK   Host` and `OK   ded1`.

Then, signed in to `https://shared1.dev.localhost:44355` as that tenant's
administrator:

1. Open **Setup**, then **Lists**, and choose **Component types**. Expected:
   a **Drawn as** column; "Packer" is drawn as Packer and "Float shoe" as
   Shoe.
2. Open **Mesa Verde Unit # 9** and choose the **Schematic** tab (second,
   after Overview). Expected: a drawing from 0 ft to total depth with a depth
   scale on the left, formation names on the left, and labels on the right.
   The production casing stops well above total depth, and a liner hangs
   inside it from a liner hanger down to total depth. Tubing and rods run
   inside the casing; a blue line marks the fluid level.
3. Click the liner hanger on the drawing. Expected: its details appear beside
   the drawing with a link **Open on the Strings tab**.
4. Type a depth 500 ft above total depth in **From (ft)** and press Enter.
   Expected: the drawing shows only the bottom of the well, larger. Choose
   **Fit** to go back. Holding Ctrl and turning the mouse wheel over the
   drawing zooms too.
5. Open **Mesa Verde Unit # 10**, **Schematic**. Expected: no tubing; a
   bridge plug with hatched cement on top of it above the perforations, and
   a cement plug at surface.
6. Open **Mesa Verde Unit # 11**, **Schematic**. Click the tubing and note
   its "Run" date. Set **As of** to a date ten years ago. Expected: a note
   "Showing the well as of" that date, and the tubing's "Run" date is now an
   earlier one. Choose **Back to today**.
7. Open **Mesa Verde Unit # 12**, **Schematic**. Expected: red perforation
   marks above grey, crossed ones. Clear **Show closed perforations** and the
   grey ones go.
8. Open **Mesa Verde Unit # 16**, **Schematic**. Expected: small yellow
   warning triangles on the production casing; clicking it shows the warning
   that the casing is larger than the hole.
9. Open **Mesa Verde Unit # 2H**. If you loaded demo data before this stage,
   first go to **Overview**, choose **Edit** on wellbore 2, set
   **Sidetracked from** to "Wellbore 1 · Original hole" and **Kick-off point**
   to 5000, and save. Then on **Schematic** choose **Wellbore 2 · Sidetrack
   1**. Expected: the original hole's casing in grey from surface to the
   kick-off point, a dashed "Sidetrack window" line there, and below it the
   sidetrack's liner and perforations in full colour.
10. Tick **Show as a list**. Expected: the same items as a table, shallowest
    first.
11. Choose **Print**. Expected in the preview: one page with the well's name,
    operator, wellbore and date at the top and the drawing below, without the
    site's menus or buttons. Cancel, then choose **Download SVG**. Expected: a file
    named like `Mesa Verde Unit 2H schematic 2026-12-08.svg` that opens in a
    browser as the same drawing.

## If a step does not match

Note the step and what you saw instead. The site's log is
`src/WellheadDynamics.WellStrap.HttpApi.Host/Logs/logs.txt`.

## Before anyone else uses it: secrets

The values below are in `appsettings.json` so that development works out of the
box. They are in the repository, and the repository is public. Treat them as
known to everyone, and never use them in production.

| Setting | What it protects |
|---|---|
| `StringEncryption:DefaultPassPhrase` | The encryption of every dedicated tenant's connection string |
| `AuthServer:CertificatePassPhrase` and `openiddict.pfx` | The signing of sign-in tokens |
| `ConnectionStrings:Default` | The central database |
| The seeded `admin` password | The host administrator |

In production, supply each one from outside the code: environment variables,
or your hosting platform's secret store. ASP.NET Core reads an environment
variable named `StringEncryption__DefaultPassPhrase` (two underscores) in place
of the setting.

Two rules about the encryption passphrase:

- The site and the upgrade command must use the same value.
- Choose it before creating real tenants and do not change it afterwards.
  Connection strings already stored cannot be decrypted with a different
  passphrase; each dedicated tenant's connection string would have to be
  entered again.
