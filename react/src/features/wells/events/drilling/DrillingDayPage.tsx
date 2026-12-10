import { Link, useParams } from '@tanstack/react-router'
import { useState, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { ApiError } from '@/lib/api/client'
import { usePermission } from '@/lib/permissions'
import { cn } from '@/lib/utils'
import { RowActions } from '../../detail/RecordDialog'
import { Section, TabState } from '../../detail/Section'
import { formatDate } from '../../format'
import { amount, money } from '../costs/format'
import { useDeleteLine, useDeleteRun, useDrillingDay, type BitRun, type TimeLine } from './api'
import { BitRunDialog, DrillingDayDialog, TimeLineDialog } from './DayDialogs'
import { clock, feet, logHours, tenths } from './format'

type Open = { kind: 'day' } | { kind: 'line'; line?: TimeLine } | { kind: 'delete-line'; line: TimeLine } | { kind: 'run'; run?: BitRun } | { kind: 'delete-run'; run: BitRun }

const whole = new Intl.NumberFormat('en-US')

/** A label and its value, left out when there is nothing to say. */
function Facts({ items }: { items: [string, ReactNode | null | undefined][] }) {
  return (
    <dl className="grid grid-cols-[10rem_1fr] gap-x-4 gap-y-1.5 text-sm">
      {items
        .filter(([, value]) => value != null && value !== '')
        .map(([label, value]) => (
          <div key={label} className="contents">
            <dt className="text-slate-500">{label}</dt>
            <dd className="whitespace-pre-line text-slate-900">{value}</dd>
          </div>
        ))}
    </dl>
  )
}

const withUnit = (value: number | null, text: (value: number) => string, unit: string) => (value == null ? null : `${text(value)}${unit}`)

/**
 * One daily drilling report: the day's figures, the mud check, the time log, the bits that ran and,
 * for a holder of Job costs, what the day cost. Printed, it is the morning report: the buttons and
 * the app's own frame are left off the paper.
 */
export function DrillingDayPage() {
  const { wellId, eventId, dayId } = useParams({ strict: false }) as { wellId: string; eventId: string; dayId: string }
  const canEdit = usePermission('WellStrap.Wells.Edit')
  const [open, setOpen] = useState<Open | null>(null)
  const close = () => setOpen(null)
  const query = useDrillingDay(eventId, dayId)
  const removeLine = useDeleteLine(eventId)
  const removeRun = useDeleteRun(eventId)
  const jobLink = { to: '/wells/$wellId/events/$eventId', params: { wellId, eventId } } as const

  if (query.error instanceof ApiError && query.error.status === 404) {
    return (
      <div className="space-y-3">
        <p className="text-sm text-slate-600">This day was not found. It may have been deleted.</p>
        <Link {...jobLink} className="text-sm text-brand-700 hover:underline">
          ← The job
        </Link>
      </div>
    )
  }

  if (!query.data) {
    return <TabState isPending={query.isPending} error={query.error} />
  }

  const day = query.data
  const dayLink = (id: string) => ({ to: '/wells/$wellId/events/$eventId/days/$dayId', params: { wellId, eventId, dayId: id } }) as const
  const heading = [day.rig, day.contractor, day.supervisor ? `Supervisor ${day.supervisor}` : null, `Day starts ${clock(day.startTime)}`].filter(Boolean).join(' · ')

  return (
    <div className="drilling-report space-y-6">
      <div className="flex flex-wrap items-center gap-3">
        <div>
          <Link {...jobLink} className="text-sm text-brand-700 hover:underline">
            {`${day.wellName} · ${day.eventSummary}`}
          </Link>
          <h2 className="text-xl font-semibold">{`Report ${day.number} · ${formatDate(day.date)}`}</h2>
          <p className="mt-1 text-sm text-slate-600">{heading}</p>
        </div>
        <div className="ml-auto flex gap-2 print:hidden">
          {day.previousDayId && (
            <Button asChild variant="outline" size="sm">
              <Link {...dayLink(day.previousDayId)}>Previous</Link>
            </Button>
          )}
          {day.nextDayId && (
            <Button asChild variant="outline" size="sm">
              <Link {...dayLink(day.nextDayId)}>Next</Link>
            </Button>
          )}
          <Button variant="outline" size="sm" onClick={() => window.print()}>
            Print
          </Button>
          {canEdit && (
            <Button variant="outline" size="sm" onClick={() => setOpen({ kind: 'day' })}>
              Edit
            </Button>
          )}
        </div>
      </div>

      <div className="grid gap-6 lg:grid-cols-2 print:grid-cols-2">
        <Section title="The day">
          <Facts
            items={[
              ['Depth', withUnit(day.depth, feet, ' ft')],
              ['True vertical depth', withUnit(day.trueVerticalDepth, feet, ' ft')],
              ['Made today', withUnit(day.made, feet, ' ft')],
              ['Present operations', day.presentOperations],
              ['Summary', day.summary],
              ['Comments', day.comments],
            ]}
          />
          {day.depth == null && day.presentOperations == null && day.summary == null && day.comments == null && (
            <p className="text-sm text-slate-600">Nothing has been entered for this day yet.</p>
          )}
        </Section>
        <Section title="Mud check">
          <Facts
            items={[
              ['Type', day.mudType],
              ['Weight', withUnit(day.mudWeight, String, ' lb/gal')],
              ['Viscosity', withUnit(day.viscosity, String, ' s/qt')],
              ['Plastic viscosity', withUnit(day.plasticViscosity, String, '')],
              ['Yield point', withUnit(day.yieldPoint, String, '')],
              ['Water loss', withUnit(day.waterLoss, String, ' mL')],
              ['Chlorides', withUnit(day.chlorides, (x) => whole.format(x), ' mg/L')],
              ['Solids', withUnit(day.solids, String, '%')],
            ]}
          />
          {[day.mudType, day.mudWeight, day.viscosity, day.plasticViscosity, day.yieldPoint, day.waterLoss, day.chlorides, day.solids].every((x) => x == null) && (
            <p className="text-sm text-slate-600">No mud check has been entered.</p>
          )}
        </Section>
      </div>

      <Section
        title="Time log"
        actions={
          <>
            {day.logHours != null && <span className="self-center text-sm text-slate-500">{`${tenths(day.logHours)} hours`}</span>}
            {canEdit && (
              <Button size="sm" variant="outline" className="print:hidden" onClick={() => setOpen({ kind: 'line' })}>
                Add a line
              </Button>
            )}
          </>
        }
      >
        {day.lines.length === 0 ? (
          <p className="text-sm text-slate-600">No time log has been kept for this day.</p>
        ) : (
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>From</TableHead>
                <TableHead>To</TableHead>
                <TableHead className="text-right">Hours</TableHead>
                <TableHead>Operation</TableHead>
                <TableHead>Description</TableHead>
                <TableHead className="text-right">Depth, ft</TableHead>
                {canEdit && <TableHead className="text-right print:hidden">Actions</TableHead>}
              </TableRow>
            </TableHeader>
            <TableBody>
              {day.lines.map((line) => (
                <TableRow key={line.id}>
                  <TableCell className="whitespace-nowrap text-slate-500">{clock(line.from)}</TableCell>
                  <TableCell className="whitespace-nowrap">
                    {clock(line.to)}
                    {line.isNextDay && <span className="ml-1.5 rounded bg-amber-100 px-1 text-[11px] font-semibold text-amber-800">next day</span>}
                  </TableCell>
                  <TableCell className="text-right tabular-nums">{logHours(line.hours)}</TableCell>
                  <TableCell>{line.operationName}</TableCell>
                  <TableCell>{line.description ?? ''}</TableCell>
                  <TableCell className="text-right tabular-nums">{feet(line.depth)}</TableCell>
                  {canEdit && (
                    <TableCell className="text-right print:hidden">
                      <RowActions
                        what={`the line ending ${clock(line.to)}`}
                        canEdit
                        canDelete
                        onEdit={() => setOpen({ kind: 'line', line })}
                        onDelete={() => {
                          removeLine.reset()
                          setOpen({ kind: 'delete-line', line })
                        }}
                      />
                    </TableCell>
                  )}
                </TableRow>
              ))}
              <TableRow className="font-semibold">
                <TableCell colSpan={2}>Total</TableCell>
                <TableCell className="text-right tabular-nums">{logHours(day.logHours)}</TableCell>
                <TableCell colSpan={canEdit ? 4 : 3} />
              </TableRow>
            </TableBody>
          </Table>
        )}
      </Section>

      <div className="space-y-6">
        <Section
          title="Bits that ran"
          actions={
            canEdit &&
            day.bits.length > 0 && (
              <Button size="sm" variant="outline" className="print:hidden" onClick={() => setOpen({ kind: 'run' })}>
                Add a bit run
              </Button>
            )
          }
        >
          {day.runs.length === 0 ? (
            <p className="text-sm text-slate-600">{day.bits.length === 0 ? "No bit ran. Bits are added on the job's page." : 'No bit has a line for this day.'}</p>
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Bit</TableHead>
                  <TableHead className="text-right">Hours</TableHead>
                  <TableHead className="text-right">Feet</TableHead>
                  <TableHead className="text-right">WOB, klb</TableHead>
                  <TableHead className="text-right">Rotary</TableHead>
                  <TableHead className="text-right">Motor</TableHead>
                  <TableHead className="text-right">Bit hours to date</TableHead>
                  <TableHead className="text-right">Bit feet to date</TableHead>
                  {canEdit && <TableHead className="text-right print:hidden">Actions</TableHead>}
                </TableRow>
              </TableHeader>
              <TableBody>
                {day.runs.map((run) => (
                  <TableRow key={run.id}>
                    <TableCell>{run.bitLabel}</TableCell>
                    <TableCell className="text-right tabular-nums">{tenths(run.hours)}</TableCell>
                    <TableCell className="text-right tabular-nums">{feet(run.feet)}</TableCell>
                    <TableCell className="text-right tabular-nums">{run.weightOnBit ?? ''}</TableCell>
                    <TableCell className="text-right tabular-nums">{run.rotaryRpm ?? ''}</TableCell>
                    <TableCell className="text-right tabular-nums">{run.motorRpm ?? ''}</TableCell>
                    <TableCell className="text-right tabular-nums">{tenths(run.hoursToDate)}</TableCell>
                    <TableCell className="text-right tabular-nums">{feet(run.feetToDate)}</TableCell>
                    {canEdit && (
                      <TableCell className="text-right print:hidden">
                        <RowActions
                          what={`the run of bit ${run.bitNumber}`}
                          canEdit
                          canDelete
                          onEdit={() => setOpen({ kind: 'run', run })}
                          onDelete={() => {
                            removeRun.reset()
                            setOpen({ kind: 'delete-run', run })
                          }}
                        />
                      </TableCell>
                    )}
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}
        </Section>

        {day.costsToday && (
          <Section
            title="Costs today"
            actions={
              <Link {...jobLink} className="text-sm text-brand-700 hover:underline print:hidden">
                Change on the job&apos;s Costs card
              </Link>
            }
          >
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Expense item</TableHead>
                  <TableHead>Service company</TableHead>
                  <TableHead className="text-right">Amount</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {day.costsToday.map((cost, index) => (
                  <TableRow key={index}>
                    <TableCell>{cost.expenseItemName}</TableCell>
                    <TableCell>{cost.serviceCompanyName ?? ''}</TableCell>
                    <TableCell className={cn('text-right tabular-nums', cost.amount < 0 && 'font-medium text-red-700')}>{amount(cost.amount)}</TableCell>
                  </TableRow>
                ))}
                <TableRow className="font-semibold">
                  <TableCell colSpan={2}>Today</TableCell>
                  <TableCell className="text-right tabular-nums">{money(day.costToday ?? 0)}</TableCell>
                </TableRow>
                <TableRow className="font-semibold">
                  <TableCell colSpan={2}>To date</TableCell>
                  <TableCell className="text-right tabular-nums">{money(day.costToDate ?? 0)}</TableCell>
                </TableRow>
              </TableBody>
            </Table>
          </Section>
        )}
      </div>

      {open?.kind === 'day' && <DrillingDayDialog day={day} onClose={close} />}
      {open?.kind === 'line' && <TimeLineDialog day={day} line={open.line} onClose={close} />}
      {open?.kind === 'run' && <BitRunDialog day={day} run={open.run} onClose={close} />}
      {open?.kind === 'delete-line' && (
        <ConfirmDialog
          title={`Delete the line ending ${clock(open.line.to)}?`}
          description={`${open.line.operationName}, ${logHours(open.line.hours)} hours. The line after it then runs from where the line before this one ended. This cannot be undone from the screen.`}
          confirmLabel="Delete"
          error={removeLine.error}
          busy={removeLine.isPending}
          onConfirm={() => removeLine.mutate(open.line.id, { onSuccess: close })}
          onClose={close}
        />
      )}
      {open?.kind === 'delete-run' && (
        <ConfirmDialog
          title={`Delete the run of bit ${open.run.bitNumber}?`}
          description="What the bit did this day is removed, and its hours and feet to date are added up again. This cannot be undone from the screen."
          confirmLabel="Delete"
          error={removeRun.error}
          busy={removeRun.isPending}
          onConfirm={() => removeRun.mutate(open.run.id, { onSuccess: close })}
          onClose={close}
        />
      )}
    </div>
  )
}
