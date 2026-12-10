# Stage 10 mockups: job costs and AFE

Drawn before building, to settle what each screen shows. The design is
`docs/superpowers/specs/2026-12-10-wellstrap-stage-10-job-costs-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| An event's costs and its AFE | [event-costs.html](event-costs.html) | ![An event's costs](images/event-costs.png) |
| Entering a cost, the AFE, and the two lists | [cost-dialogs-and-lists.html](cost-dialogs-and-lists.html) | ![Dialogs and lists](images/cost-dialogs-and-lists.png) |
| The job cost reports | [cost-reports.html](cost-reports.html) | ![Job cost summary](images/cost-reports.png) |

What they are meant to settle:

- Costs sit on the event's page in a card of their own, under each day of
  the log, with the day's total and the event's.
- The AFE shows its amount, what is spent, what remains or is over, and the
  total across every event that carries the same number.
- A credit is a negative amount, shown in parentheses.
- Who sees the card (Job costs) and who sees its buttons (Edit job costs).
- Expense items carry an optional accounting code; service companies are a
  short list of names and numbers.
- The reports sit in a group of their own that only holders of Job costs
  see, and AFE amounts are never added together.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.
