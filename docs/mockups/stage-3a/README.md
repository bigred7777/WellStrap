# Stage 3A mockups: battery gauging

Static pages that show how the stage 3A screens are meant to look and read,
before they are built. They use fictional demo data and save nothing. Open
them in a browser from a checkout, or see the pictures in `images/`.

| Mockup | Screen | Picture |
|---|---|---|
| [gauging-list.html](gauging-list.html) | Gauging: the batteries for a day and how far each has got | [images/gauging-list.png](images/gauging-list.png) |
| [entry-sheet.html](entry-sheet.html) | The entry sheet for one battery and day, on a desk and on a phone | [images/entry-sheet.png](images/entry-sheet.png) |
| [edit-dialogs.html](edit-dialogs.html) | Every edit dialog (battery, tank, meter, strap table, list entry, closing), what a refusal looks like, and how an entered day is changed on the sheet | [images/edit-dialogs.png](images/edit-dialogs.png) |
| [battery-equipment.html](battery-equipment.html) | Setup: a battery's tanks, strap tables, meters and closing | [images/battery-equipment.png](images/battery-equipment.png) |

The design they illustrate is
`docs/superpowers/specs/2026-12-08-wellstrap-stage-3a-gauging-design.md`.
Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history. What was built differently:

- Strap tables are edited only in the dialog; the equipment page has no
  inline strap-table card.
- A run ticket is a block of labelled fields that wraps on a narrow screen,
  the same on a desk and on a phone; there is no separate ticket dialog.
- On the list the state column is headed "Entries", and the sheet's first
  column of figures is "Last gauge" (with its date when it was not
  yesterday) rather than "Yesterday".
- "Leave without saving?" and the other prompts name the other person as
  "someone else"; the sheet does not know who saved.

The numbers on the entry sheet are worked by the rules in the design, so they
can be checked by hand: tank 1 at 1.67 barrels per inch goes from 10' 2"
(203.74 bbl) to 14' 3" (285.57 bbl); tank 2 is hauled from 8' 0 1/4" to
3' 9" (85.59 bbl on the ticket); oil for the day is the stock change
(-3.76) plus the ticket (85.59) = 81.83 bbl.
