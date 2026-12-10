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

## What was built differently

- Each cost line has Edit and Delete, and a delete asks first. The mockup
  drew Edit only.
- "Copy from…" is a button on a day that has no lines, shown when another
  day has some. It opens a small dialog to choose the day to copy.
- An overspent job shows an **Over** tile in place of Remaining.
- The shared-AFE line says "events you can see" to a user whose access is
  limited, so the figure is not read as the whole.
- The amount box is a text box. It reads commas, a dollar sign, a minus
  sign or the parentheses of a credit, and refuses anything else on the
  screen.
- Remove AFE is in the AFE dialog.
- The event's own facts show Expense class and AFE number, to everyone who
  can open the event. The mockup drew the class as a badge by the title.
- The two Setup pages follow the other Setup pages: a "New expense item"
  button and an Active or Inactive badge, not "Add an expense item" and
  Yes or No.
- In the reports a negative Remaining prints with a minus sign, like any
  negative number in a report, not in red parentheses.
- The demo data button reads "Add demo job costs".
