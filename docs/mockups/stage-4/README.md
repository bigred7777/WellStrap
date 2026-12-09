# Stage 4 mockups: production views and allocation

Drawn before building, to settle what each screen shows. The design is
`docs/superpowers/specs/2026-12-09-wellstrap-stage-4-production-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| Production: batteries for a month | [production.html](production.html) | ![Production](images/production.png) |
| One battery's month | [battery-month.html](battery-month.html) | ![A battery's month](images/battery-month.png) |
| A well's Production tab | [well-production.html](well-production.html) | ![A well's Production tab](images/well-production.png) |

What they are meant to settle:

- A day that could not be allocated is amber and says why, with a link to
  where it is fixed. It is never a silent blank or a zero.
- Totals leave unallocated days out and say how many days they cover.
- The battery's month puts the sum of the wells' tests beside what the
  battery made, so a stale or wrong test shows up as a difference.
- The grid of days by wells shows one product at a time.
- An old test is pointed out where the wells' tests are listed.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.
