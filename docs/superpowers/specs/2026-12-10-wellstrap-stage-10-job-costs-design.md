# WellStrap Stage 10: Job costs and AFE

Part of the WellStrap design (`2026-12-07-wellstrap-design.md`). This covers
stage 10. Where they disagree, this document is right for stage 10.

Mockups: `docs/mockups/stage-10/`.

## 1. Intent

Stage 9 records what was done to a well, day by day. It does not record
what that cost. So nobody can see what a pump change ran to, whether a
workover is still inside its approved budget, or what was spent on rig time
this quarter. After stage 10 each day of an event's log carries its cost
lines, an event can carry an AFE (the approved budget for the job) and says
how much of it is spent, and three reports add costs up. Costs are the
first thing in WellStrap that not everyone who can see a well should see,
so they get a permission of their own.

## 2. Goals, non-goals, anti-goals

**Goals**

- Cost lines under each day of an event's log: what it was for, how much,
  optionally who was paid, and a comment.
- An AFE number and amount on an event, with spent, remaining and over
  shown wherever the event's costs are.
- When several events share an AFE number, the total across them.
- Two tenant lists to keep: expense items and service companies.
- A permission that decides who sees money and who enters it.
- Three reports: by job, by expense item, and day by day.

**Non-goals**

- Invoices, bills, payments, approvals and purchase orders.
- An AFE register: an AFE is a number and an amount typed on an event.
- Partners' shares of a cost (interests are not modelled).
- Drilling costs and any cost not on a well event.
- More than one currency, exchange rates, or tax.
- Non-productive hours and "recurring cost" marks.

**Anti-goals**

- A cost, an AFE amount or any total built from them reaching someone
  without the permission to see job costs: on a screen, in the API, in a
  report or in a workbook.
- A total on screen that is not the sum of the lines it stands over.
- Someone without the permission to edit job costs removing costs by
  deleting the day or the event they hang on.
- A limited user seeing costs on a well outside their access, or an AFE
  total that counts events they cannot see.

## 3. What the study of the research data showed

Cost lines hang off a day of a job's log, about four to a day: an expense
item and a whole-dollar amount, a comment now and then, and almost never a
service company. A few lines are credits. The list of expense items is long
and mostly retired, with nearly all of it in one unclassified group; the
named classes are barely used. An AFE is a number and an amount on the job.
Some numbers are shared by several jobs, and about a third of jobs with
both an AFE and costs ran over. Totals are worked out per day, to date per
job, to date per expense item, and per AFE number across every job that
carries it. A day's lines can be copied to another day.

## 4. Decisions

1. Cost lines live under a day of an event's log.
2. A line holds an expense item, an amount, an optional service company and
   a comment. No recurring flag and no non-productive hours.
3. Amounts are dollars and cents. A negative amount is a credit.
4. Expense items are a tenant list with starter entries, each with an
   optional accounting code.
5. An event may carry an expense class: lease operating expense, workover
   or capital.
6. Service companies are a simple tenant list. The event's free-text "rig
   or contractor" stays as it is.
7. An event may carry an AFE number and amount; its page shows spent,
   remaining and over.
8. Events sharing an AFE number show the total across them. The number is
   free text; there is no AFE register.
9. A new permission, Job costs, to see; and under it, Edit job costs.
10. One day's cost lines can be copied to another day of the same event.
11. Three reports, making thirty-five.
12. The demo data gains costs and AFEs.

## 5. Approaches considered

- **Lines under each day (chosen).** A line belongs to a day of the log, so
  the day's cost, the running total and "what did Thursday cost" come for
  free, and it matches how the work is written up. An event with costs
  must have a log line for each day that has any.
- **A flat list of costs on the event, each with its own date.** Simpler to
  store, and allows a cost on a day with no log line. But then a day's
  narrative and its costs are two lists to keep in step, and the copy-a-day
  habit has nothing to copy from.
- **One total per event.** Enough for "over or under the AFE", and far less
  to type. It cannot answer what was spent on what, which is most of what
  the reports are for.

## 6. The records

**Cost line** (under one day of an event's log)

| Field | Notes |
|---|---|
| Expense item | From the tenant's list. Required. |
| Amount | Dollars and cents. Not zero. Negative is a credit. At most 9,999,999.99 either way. |
| Service company | From the tenant's list. Optional. |
| Comment | Free text, optional. |

**On the event** (added to stage 9's record)

| Field | Notes |
|---|---|
| Expense class | Lease operating expense, workover, capital, or none. |
| AFE number | Free text, up to 30 characters. Compared without regard to case or surrounding spaces. |
| AFE amount | Dollars and cents, more than zero. Needs an AFE number. |

**Expense item:** name (unique in the tenant), accounting code (optional),
active, order. **Service company:** name (unique), short name, vendor
number, phone, active.

Rules:

- An inactive expense item or service company cannot be chosen for a new
  line; a line that already has it keeps it.
- An expense item or service company that is used on a line cannot be
  deleted; it can be made inactive.
- A day of the log that has cost lines cannot be deleted, and neither can
  its event, by someone who may not edit job costs. Someone who may is
  told how many lines go with it before it is deleted.
- An event with a cost line or an AFE is not "only a mark" (stage 9): field
  entry alone cannot delete it.
- Copying a day's costs adds a copy of each of its lines to another day of
  the same event that has none yet.

## 7. Totals

All are sums of cost lines, worked out when asked for and never stored.

- **Day:** the lines of one day.
- **Event:** the lines of all its days. With an AFE amount: **remaining** =
  amount − spent, shown as **over** when negative, and the percent spent.
- **By expense item** within an event.
- **AFE:** the lines of every event carrying the same AFE number that the
  user can see, and how many events that is. The budget shown beside it is
  the largest AFE amount among them: the same AFE typed on three events is
  one budget, not three.

A limited user's AFE total counts only events on wells they can see, and
says "events you can see" so that it is not read as the whole.

## 8. Permissions and access

| Action | Needs |
|---|---|
| See cost lines, AFE amounts and every total; run the cost reports | Job costs |
| Add, change, delete and copy cost lines; set an event's AFE number and amount | Edit job costs |
| Set an event's expense class | Edit wells (it is not money) |
| See the AFE number | Wells (a reference, not money) |
| Keep the expense item and service company lists | Setup |

All of it also needs Wells, and is inside the user's access (stage 5).

Edit job costs does not need Edit wells: someone who keeps the costs need
not be able to change the casing record. Without Job costs, the event's
page has no costs card, the API's cost methods refuse, and the AFE amount
is not sent.

Starter roles in new tenants: **Engineer** holds Job costs and Edit job
costs; **Production clerk** holds Job costs; **Pumper** and **Read only**
hold neither. The tenant administrator holds both. Existing roles are not
changed by the upgrade; the guide says where to tick.

## 9. Screens

- **Event page.** For holders of Job costs, a **Costs** card: the AFE (the
  number, the amount, spent, remaining or over, and a bar), the total by
  expense item, and each day of the log with its cost lines and the day's
  total. Edit job costs adds **Add a cost** on each day, Edit and Delete on
  each line, **Copy from** on a day with none, and **Edit AFE**.
- **Cost dialog.** Expense item, amount, service company, comment.
- **Event dialog.** Gains expense class.
- **Well's Events tab.** A **Cost** column for holders of Job costs.
- **Setup.** Two pages: **Expense items** and **Service companies**.
- The Events page is unchanged.

Amounts are shown as dollars with thousands separators and two decimals;
a credit in parentheses.

## 10. Reports

A sixth group on the Reports page, **Job costs**, all three needing Job
costs as well as Reports.

| Report | Shows | Dates |
|---|---|---|
| Job cost summary | Per event with costs or an AFE: well, summary, class, AFE number, AFE amount, spent, remaining, days worked; subtotals by lease | Range, by the event's date |
| Costs by expense item | Per expense item: code, lines, amount; totalled. A choice subtotals by lease or by expense class | Range, by work date |
| Daily job costs | Per event and work date: the day's cost and the event's running total | Range, by work date |

Each row names its well, so the reports are held to the user's access like
every other.

## 11. API

- On an event: its costs (the AFE, the totals and the lines by day), add,
  change and delete a line, copy a day's lines, and set the AFE.
- Expense items and service companies: list, add, change, delete.
- The stage 9 event methods send what they sent before, with the expense
  class and the AFE number added. No amount travels with them: amounts come
  only from the cost methods, which need Job costs.
- All go through the access scope and the every-method guard.

## 12. Demo data

The demo rig jobs gain three to six cost lines a day from the starter
expense items, a few with a service company. About a dozen jobs carry an
AFE; two are over it, and two events share one AFE. A tenant loaded before
this stage gets them from an **Add demo costs** button, once.

## 13. Testing

- The totals in section 7, including credits, an event with no AFE, an AFE
  shared by three events with different amounts, and a limited user who can
  see two of the three.
- Every row of section 8 both ways through the service; without Job costs
  no method, DTO or report carries an amount.
- Deleting a day or an event that has costs: refused without Edit job
  costs, done with it.
- The rules of section 6: amounts, inactive and in-use list entries, AFE
  amount needing a number, copying onto a day that already has lines.
- A limited user sees costs only on their wells; the reports pass the
  every-report guard.
- An upgrade adds the lists once, changes no role, and changes no event.
- Screens: the costs card appears only with Job costs; its buttons only
  with Edit job costs; totals on screen are the sums of the lines shown.

## As built

Where this section and the ones above or below disagree, this section is
right.

- **Cost lines are their own records**, not part of the event, so reading
  an event never brings an amount with it. Each carries its well, its
  event and the day of the log it is on.
- **Routes** are under `/api/app/job-costs`; every id is the event's
  unless said. `GET /{id}`; `GET /{id}/for-well` (the well's id: each
  event's total); `POST /{id}/cost/{dayId}` adds a line to a day;
  `PUT` and `DELETE /{id}/cost/{costId}`;
  `POST /{id}/copy-day?dayId=&fromDayId=`; `POST /{id}/set-afe`. Every
  change answers with the event's costs as they now are. The two lists
  are under `/api/app/job-cost-lists`.
- **Amounts** are stored as `decimal(12,2)`: never zero, at most
  9,999,999.99 either way, and refused rather than rounded when they have
  more than two decimals. An AFE amount is more than zero and needs a
  number; taking the number away takes the amount with it.
- **An AFE number** is stored trimmed and as typed. Two events share an AFE
  when their numbers are the same without regard to case.
- **Percent spent** is to one decimal. Totals are plain sums and are
  worked out when asked for; nothing is stored.
- **Only a mark.** An event with an expense class, an AFE number or a cost
  line is no longer "only a mark", so field entry alone cannot delete it.
  That an event has costs shows through that flag to someone without Job
  costs; no amount does.
- **Copying a day** refuses when the source day has no lines, then when
  the target has some. A copied line keeps an item or company that has
  since been made inactive.
- **Expense class** is set in the event's Edit dialog with Edit wells. The
  AFE number is set only from the Costs card, with Edit job costs.
- **Reports.** Costs by expense item adds up several wells in each row, so
  it names none; it reads only the wells the user may see, and a test of
  its own holds it to that. The summary lists a job by the event's date
  with all its costs; the other two go by the date of the work. Days
  worked is the number of days in the job's log.
- **Starter items** are twenty, from Rig time to Other, with made-up codes
  from 8310 to 8399.
- **Demo data.** The cost plan is built from the rig jobs the tenant has
  (events with a log of two days or more). Thirteen get an AFE under
  twelve numbers; two are overspent; the shared AFE's amount is on the
  first of its two jobs. Three service companies are added when absent.
- **Not built:** a currency, taxes, invoices or vendor tickets, approval
  of an AFE, supplements to an AFE, AFE lines by expense item, a cost that
  is not on a day of a log, budgets by lease or month, and export to an
  accounting system.

## 14. Left to the builder

- Whether cost lines are stored under the event or as their own records.
- The starter expense items.
- How "copy from" chooses its source when several days have costs.
- Where the expense item and service company pages sit in Setup.
