# Stage 15: the test that failed about once per full run

Status: fixed in the test harness. No product code changed.

## What was seen

About once per full run of the .NET tests, one test failed while it was seeding
its first well, and passed when run alone. It was a different test each time
(stages 10, 12 and 14). The failure took three shapes:

- `FOREIGN KEY constraint failed` on inserting a completion,
- "reference not found" for a battery the test had just created,
- "no such entity" for an operator the test had just created.

## Cause

A row the test had just saved was missing from the database, with no error.

Three things in the test harness had to meet for that to happen:

1. **Each test's databases are SQLite files that several connections share.**
   The harness does this so that dedicated-tier tenants really are in separate
   databases. The ABP template it grew from uses one in-memory connection.
2. **The harness had SQLite's lock wait turned off** (`BusyTimeout = null`).
   That line came with the ABP template, where it is harmless because there is
   only one connection. With files and several connections it is not.
3. **Something else reads the same file while the test writes.** ABP's setting
   module saves its setting definitions to the host database on a background
   task when each test's application starts. Its 33 rows are in every test's
   host database.

Unit-of-work transactions are off in the tests (the ABP template's choice for
SQLite), so each insert commits by itself. Entity Framework writes an insert as
`INSERT ... RETURNING`, reads the returned row, and closes the statement. SQLite
commits the insert when the statement closes. If another connection is reading
the file at that moment and there is no lock wait, the commit cannot get its
lock, SQLite rolls the insert back, and the close does not report it. Entity
Framework has already been told the row was written.

The row is lost only when the background read and a test's insert land in the
same instant, which is why it was rare and why it was always early in a test.

## Evidence

- A full Tenancy run with a diagnostic in the well-seeding helper caught the
  failure: one unit of work, one database context, the right tenant, and every
  parent row tracked as saved. A foreign-key check of the file then named the
  missing parent (a wellbore; in one case an identity user).
- A loop of forty "new tenant, seed, three wells" rounds: 0 failures alone,
  6 failures with a second unit of work reading the host database beside it,
  showing all three shapes above.
- Plain SQLite with no ABP or Entity Framework, 3,000 inserts beside a reader:
  12 rows lost when the insert is `INSERT ... RETURNING` read once and closed
  with no transaction; 0 lost with a lock wait set; 0 lost inside a
  transaction.

## Fix

`WellStrapTenancyTestModule` no longer sets `BusyTimeout = null`, so ABP's
default lock wait applies to the test databases. A save that meets a reader now
waits for it.

`HarnessLockTests.A_save_waits_for_another_connection_that_is_reading` holds a
read on the host database from a second connection for half a second while an
operator is created, then reads the operator back. It failed before the change
(the operator was gone) and passes after it. The forty-round loop with a reader
beside it went from 6 failures to 0, twice.

A full run of the .NET tests after the change, run alone: Domain 316 of 316,
Entity Framework 3 of 3, Host 37 of 37, Tenancy 620 of 620.

## What was left alone

- **Product code.** The product runs on SQL Server inside unit-of-work
  transactions. Nothing here applies to it.
- **The background save of setting definitions in tests.** With the lock wait
  in place it is harmless. Turning it off in the test module (as the harness
  already does for permissions and features) would remove the one known
  concurrent reader; it was not needed for the fix.
- **`DemoDataAppServiceTests.Second_load_while_the_first_runs_is_refused_and_leaves_300_wells`**
  failed once in stage 4. It runs two loads at the same moment on one file, so
  the same cause is likely, but that was not shown here.

## The demo-load tests

Looked at, not changed. Thirteen tests each run a full demo load of five to six
minutes; together they are about 73 of the 99 test-minutes in a full run.

- Three test the load itself (an empty tenant, a dedicated tenant, two loads at
  once) and have to keep their own.
- Ten only need a tenant that has had a full load. They read it, and some then
  press one more button. These could each start from a copy of one loaded
  database file made once per run. Each test would still have its own private
  database, so nothing they check gets weaker; what changes is that the load
  those ten read was made by one run of the loader, not ten.

That would take a full run from about 50 minutes to roughly 25.
