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

Sign in with the administrator you gave each tenant. The sign-in page shows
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

## If a step does not match

Note the step and what you saw instead. The site's log is
`src/WellheadDynamics.WellStrap.HttpApi.Host/Logs/logs.txt`.

## Before anyone else uses it: secrets

The values below are in `appsettings.json` so that development works out of the
box. They are in the repository's history, and for a few hours that repository
was public. Treat them as known to others, and never use them in production.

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
