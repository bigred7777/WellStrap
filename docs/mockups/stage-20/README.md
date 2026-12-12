# Stage 20 mockups: dated interests

Drawn before building. The design is
`docs/superpowers/specs/2026-12-12-wellstrap-stage-20-dated-interests-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| A completion's interests on the well, with their history, and the two dialogs | [interests-on-the-well.html](interests-on-the-well.html) | ![A completion's interests](images/interests-on-the-well.png) |
| The net and working interest listing, run as of a date | [interest-listing-as-of.html](interest-listing-as-of.html) | ![Interest listing as of a date](images/interest-listing-as-of.png) |
| Net production across a change of interest, in a report and on the well | [net-across-a-change.html](net-across-a-change.html) | ![Net production across a change](images/net-across-a-change.png) |

What they are meant to settle:

- Interests are a dated history on the completion, shown under status and
  assignment, with a record, correct and delete like the assignment
  history's.
- A change dated into a closed month is allowed and the dialog says what
  moves (net) and what does not (gross).
- The listing report takes an "as of" date.
- Each day's net uses the interests in force that day; a report says when
  the interest changed inside its range.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.
