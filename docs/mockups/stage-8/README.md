# Stage 8 mockups: reports

Drawn before building, to settle what each screen shows. The design is
`docs/superpowers/specs/2026-12-09-wellstrap-stage-8-reports-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| The Reports page | [reports-list.html](reports-list.html) | ![The Reports page](images/reports-list.png) |
| A report on screen | [report-daily-production.html](report-daily-production.html) | ![A report on screen](images/report-daily-production.png) |
| Print and Excel | [report-outputs.html](report-outputs.html) | ![Print and Excel](images/report-outputs.png) |

What they are meant to settle:

- Thirty reports in five groups on one page, each with a line saying what
  it is.
- Every report has the same filter bar, a Run button, and Print and
  Download Excel.
- Rows can be grouped, with a subtotal per group and a grand total.
- A long report says it was cut short on screen and points at the download.
- The workbook is flat and typed, so it can be sorted and summed.
- Pre-pull prints as a one-page sheet rather than a table.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.

## What was built differently

- A report's group heading can follow a choice: Daily well production and
  Injection, monthly group by lease or by battery.
- Injection, monthly has two volume columns, barrels and MCF, so that a
  subtotal never adds one to the other. Injection, daily has no total for
  the same reason.
- Estimated figures carry `est.` beside the row on screen; in the workbook
  that is a last column headed Note, present only when a row has one.
- Reports about one well (String tally, Pre-pull sheet) have a box to find
  the well by typing; String tally then offers that well's strings.
- The Pre-pull sheet's sections share the table's columns and drop the ones
  a section does not use. Its workbook has the flat table and a second
  sheet of the well's facts.
- Well status history has a Completion column. Cement shows sacks and the
  stages in words, since jobs store no volume. Run tickets has one barrels
  column.
- Gas is shown to two decimals throughout.
