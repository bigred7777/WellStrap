# Stage 12 mockups: daily drilling reports

Drawn before building, to settle what each screen shows. The design is
`docs/superpowers/specs/2026-12-10-wellstrap-stage-12-drilling-reports-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| A drilling job: its daily reports, depth chart, bits and costs | [drilling-job.html](drilling-job.html) | ![A drilling job](images/drilling-job.png) |
| A drilling day, which prints as the morning report | [drilling-day.html](drilling-day.html) | ![A drilling day](images/drilling-day.png) |
| The three reports, the Setup list and the dialogs | [drilling-reports-and-setup.html](drilling-reports-and-setup.html) | ![Reports and Setup](images/drilling-reports-and-setup.png) |

What they are meant to settle:

- A drilling job is a well event with the category Drilling, and each
  daily report is one of its days.
- In the time log only the end time, the operation and the description
  are typed; hours are worked out and a day cannot run past 24 hours.
- A bit's feet, hours and feet per hour are the sums of its daily runs.
- Costs and the AFE are stage 10's, with a running total by day and a
  view by drilling class. No amount shows without Job costs.
- The morning report is the day page printed, and the three reports are
  tables with no amounts.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.

## What was built differently

- The job's facts are one card across the page, in two columns, above the
  daily reports.
- The chart and the bits sit side by side only on a wide screen, and the
  chart has no title of its own inside the card.
- On the day's page Bits that ran and Costs today are each the full
  width, one above the other.
- A line that ends the next day is marked in the To column; the dialog
  says "Next day" or "Same day" with the hours it adds.
- The time-log dialog has no "Delete this line"; a line is deleted from
  its row.
- Drilling days and Bit record are grouped by lease and show the well's
  number. Drilling time by operation heads its share "% of logged hours"
  and gives it no total.
- A bit whose runs disagree with its depths gets a line under the table
  rather than a mark in its row.
- The Setup page offers Delete only for an operation that is on no time
  log.
