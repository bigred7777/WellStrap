import { Fragment, useState } from 'react'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { SelectField } from '@/components/ui/form-fields'
import { usePermission } from '@/lib/permissions'
import { cn } from '@/lib/utils'
import { RecordDialog, RowActions } from '../../detail/RecordDialog'
import { TabState } from '../../detail/Section'
import { formatDate } from '../../format'
import { formatHours } from '../format'
import { AfeDialog } from './AfeDialog'
import { useCopyDay, useDeleteCost, useEventCosts, type CostDay, type CostLine, type EventCosts } from './api'
import { CostDialog } from './CostDialog'
import { amount, money } from './format'

type Open = { kind: 'afe' } | { kind: 'cost'; day: CostDay; line?: CostLine } | { kind: 'delete'; day: CostDay; line: CostLine } | { kind: 'copy'; day: CostDay }

const th = 'px-2 py-2 text-left text-xs font-semibold text-slate-600'
const td = 'px-2 py-2 align-top'

/** "AFE W-2611 is also on 1 other event. Across both: $21,940.00 of $28,000.00 spent." */
function sharedInWords(costs: EventCosts): string | null {
  const shared = costs.sharedAfe
  if (!shared) {
    return null
  }

  const others = shared.eventCount - 1
  const seen = shared.ofVisibleOnly ? ' you can see' : ''
  const across = shared.eventCount === 2 && !shared.ofVisibleOnly ? 'both' : `the ${shared.eventCount}${seen}`
  const of = shared.budget == null ? '' : ` of ${money(shared.budget)}`
  return `AFE ${costs.afeNumber} is also on ${others} other ${others === 1 ? 'event' : 'events'}${seen}. Across ${across}: ${money(shared.spent)}${of} spent.`
}

/**
 * What an event has cost: its AFE, each day's lines and total, and the spending by expense item.
 * Rendered only for someone who holds Job costs; the buttons are for someone who may edit them.
 */
export function CostsCard({
  eventId,
  summary,
  wellName,
  byClass,
}: {
  eventId: string
  summary: string
  wellName: string
  /** A drilling job's costs by drilling class. With it the right-hand table can be switched between items and classes. */
  byClass?: { label: string; amount: number }[]
}) {
  const [grouping, setGrouping] = useState<'item' | 'class'>('item')
  const canEdit = usePermission('WellStrap.JobCosts.Edit')
  const query = useEventCosts(eventId)
  const [open, setOpen] = useState<Open | null>(null)
  const close = () => setOpen(null)
  const remove = useDeleteCost(eventId)

  if (!query.data) {
    return (
      <section className="rounded-xl border border-slate-200 bg-white p-6" aria-label="Costs">
        <TabState isPending={query.isPending} error={query.error} />
      </section>
    )
  }

  const costs = query.data
  const lineCount = costs.days.reduce((n, day) => n + day.lines.length, 0)
  const over = costs.remaining != null && costs.remaining < 0
  const tiles: [string, string][] = [
    ...(costs.afeAmount == null ? [] : [['AFE amount', money(costs.afeAmount)] as [string, string]]),
    ['Spent', money(costs.spent)],
    ...(costs.remaining == null ? [] : [[over ? 'Over' : 'Remaining', money(Math.abs(costs.remaining))] as [string, string]]),
    ...(costs.percentSpent == null ? [] : [['Of the AFE', `${costs.percentSpent.toFixed(1)}%`] as [string, string]]),
  ]
  const shared = sharedInWords(costs)
  const sources = costs.days.filter((x) => x.lines.length > 0)

  return (
    <section className="rounded-xl border border-slate-200 bg-white p-6" aria-label="Costs">
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <h2 className="text-base font-semibold text-slate-900">Costs</h2>
        <span className="text-sm text-slate-500">{costs.afeNumber ? `AFE ${costs.afeNumber}` : 'No AFE'}</span>
        {canEdit && (
          <Button className="ml-auto" size="sm" variant="outline" onClick={() => setOpen({ kind: 'afe' })}>
            {costs.afeNumber ? 'Edit AFE' : 'Add an AFE'}
          </Button>
        )}
      </div>

      <dl className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        {tiles.map(([label, value]) => (
          <div key={label} className="rounded-lg border border-slate-200 px-3 py-2.5">
            <dt className="text-xs text-slate-500">{label}</dt>
            <dd className={cn('text-lg font-semibold tabular-nums', label === 'Over' && 'text-red-700')}>{value}</dd>
          </div>
        ))}
      </dl>
      {costs.percentSpent != null && (
        <div
          role="progressbar"
          aria-label="Spent of the AFE"
          aria-valuemin={0}
          aria-valuemax={100}
          aria-valuenow={costs.percentSpent}
          className="mt-3 h-2 overflow-hidden rounded-full bg-slate-200"
        >
          <div className={cn('h-full', over ? 'bg-red-600' : 'bg-brand-600')} style={{ width: `${Math.min(100, Math.max(0, costs.percentSpent))}%` }} />
        </div>
      )}
      {shared && <p className="mt-2 text-xs text-slate-600">{shared}</p>}

      {costs.days.length === 0 ? (
        <p className="mt-4 text-sm text-slate-600">Costs are entered against the days of the daily log. Add a day to the log first.</p>
      ) : (
        <div className="mt-5 grid gap-8 lg:grid-cols-2">
          <div>
            {lineCount === 0 && <p className="mb-2 text-sm text-slate-600">No costs have been entered.</p>}
            <table aria-label="Cost lines" className="w-full text-sm">
              <thead>
                <tr className="border-b border-slate-200">
                  <th className={th}>Expense item</th>
                  <th className={th}>Service company</th>
                  <th className={th}>Comment</th>
                  <th className={cn(th, 'text-right')}>Amount</th>
                  {canEdit && <th className={cn(th, 'text-right')}>Actions</th>}
                </tr>
              </thead>
              <tbody>
                {costs.days.map((day) => {
                  const date = formatDate(day.workDate)
                  return (
                    <Fragment key={day.dayId}>
                      <tr className="border-b border-slate-200 bg-slate-50 font-semibold">
                        <td className={td} colSpan={3}>
                          {date}
                          {day.hours != null && ` · ${formatHours(day.hours)} h`}
                        </td>
                        <td className={cn(td, 'text-right tabular-nums')}>{money(day.total)}</td>
                        {canEdit && (
                          <td className={cn(td, 'space-x-2 whitespace-nowrap text-right font-normal')}>
                            {day.lines.length === 0 && sources.length > 0 && (
                              <Button size="sm" variant="outline" aria-label={`Copy costs to ${date}`} onClick={() => setOpen({ kind: 'copy', day })}>
                                Copy from…
                              </Button>
                            )}
                            <Button size="sm" variant="outline" aria-label={`Add a cost on ${date}`} onClick={() => setOpen({ kind: 'cost', day })}>
                              Add a cost
                            </Button>
                          </td>
                        )}
                      </tr>
                      {day.lines.map((line) => (
                        <tr key={line.id} className="border-b border-slate-100">
                          <td className={td}>{line.expenseItemName}</td>
                          <td className={td}>{line.serviceCompanyName ?? ''}</td>
                          <td className={cn(td, 'whitespace-pre-line')}>{line.comment ?? ''}</td>
                          <td className={cn(td, 'text-right tabular-nums', line.amount < 0 && 'font-medium text-red-700')}>{amount(line.amount)}</td>
                          {canEdit && (
                            <td className={cn(td, 'text-right')}>
                              <RowActions
                                what={`${line.expenseItemName}, ${date}`}
                                canEdit
                                canDelete
                                onEdit={() => setOpen({ kind: 'cost', day, line })}
                                onDelete={() => {
                                  remove.reset()
                                  setOpen({ kind: 'delete', day, line })
                                }}
                              />
                            </td>
                          )}
                        </tr>
                      ))}
                    </Fragment>
                  )
                })}
                <tr className="font-semibold">
                  <td className={td} colSpan={3}>
                    Total
                  </td>
                  <td className={cn(td, 'text-right tabular-nums')}>{money(costs.spent)}</td>
                  {canEdit && <td />}
                </tr>
              </tbody>
            </table>
          </div>

          <div className="self-start">
          {byClass && costs.byExpenseItem.length > 0 && (
            <div className="mb-2 inline-flex overflow-hidden rounded-md border border-slate-300 text-xs">
              {(['item', 'class'] as const).map((value) => (
                <button
                  key={value}
                  type="button"
                  aria-pressed={grouping === value}
                  className={cn('px-3 py-1', grouping === value ? 'bg-brand-600 text-white' : 'bg-white text-slate-700')}
                  onClick={() => setGrouping(value)}
                >
                  {value === 'item' ? 'By expense item' : 'By class'}
                </button>
              ))}
            </div>
          )}
          {byClass && grouping === 'class' && costs.byExpenseItem.length > 0 && (
            <table aria-label="By class" className="w-full text-sm">
              <thead>
                <tr className="border-b border-slate-200">
                  <th className={th}>Class</th>
                  <th className={cn(th, 'text-right')}>Amount</th>
                </tr>
              </thead>
              <tbody>
                {byClass.map((item) => (
                  <tr key={item.label} className="border-b border-slate-100">
                    <td className={td}>{item.label}</td>
                    <td className={cn(td, 'text-right tabular-nums')}>{amount(item.amount)}</td>
                  </tr>
                ))}
                <tr className="font-semibold">
                  <td className={td}>Total</td>
                  <td className={cn(td, 'text-right tabular-nums')}>{money(costs.spent)}</td>
                </tr>
              </tbody>
            </table>
          )}
          {costs.byExpenseItem.length > 0 && !(byClass && grouping === 'class') && (
            <table aria-label="By expense item" className="w-full text-sm">
              <thead>
                <tr className="border-b border-slate-200">
                  <th className={th}>By expense item</th>
                  <th className={th}>Code</th>
                  <th className={cn(th, 'text-right')}>Amount</th>
                </tr>
              </thead>
              <tbody>
                {costs.byExpenseItem.map((item) => (
                  <tr key={item.name} className="border-b border-slate-100">
                    <td className={td}>{item.name}</td>
                    <td className={cn(td, 'tabular-nums')}>{item.code ?? ''}</td>
                    <td className={cn(td, 'text-right tabular-nums')}>{amount(item.amount)}</td>
                  </tr>
                ))}
                <tr className="font-semibold">
                  <td className={td}>Total</td>
                  <td className={td} />
                  <td className={cn(td, 'text-right tabular-nums')}>{money(costs.spent)}</td>
                </tr>
              </tbody>
            </table>
          )}
          </div>
        </div>
      )}

      {open?.kind === 'afe' && <AfeDialog costs={costs} summary={summary} onClose={close} />}
      {open?.kind === 'cost' && <CostDialog eventId={eventId} description={`${summary} · ${wellName}`} day={open.day} line={open.line} onClose={close} />}
      {open?.kind === 'copy' && <CopyDialog eventId={eventId} day={open.day} sources={sources} onClose={close} />}
      {open?.kind === 'delete' && (
        <ConfirmDialog
          title={`Delete this cost?`}
          description={`${open.line.expenseItemName}, ${amount(open.line.amount)}, on ${formatDate(open.day.workDate)}. This cannot be undone from the screen.`}
          confirmLabel="Delete"
          error={remove.error}
          busy={remove.isPending}
          onConfirm={() => remove.mutate(open.line.id, { onSuccess: close })}
          onClose={close}
        />
      )}
    </section>
  )
}

/** A rig job repeats most of its lines from day to day: a day with none takes a copy of another's. */
function CopyDialog({ eventId, day, sources, onClose }: { eventId: string; day: CostDay; sources: CostDay[]; onClose: () => void }) {
  const [from, setFrom] = useState(sources[sources.length - 1]?.dayId ?? '')
  const copy = useCopyDay(eventId, day.dayId)
  return (
    <RecordDialog
      title={`Copy costs to ${formatDate(day.workDate)}`}
      description="Every line of the day you choose is copied onto this one. Change or delete the copies afterwards as the day needs."
      error={copy.error}
      fields={[]}
      busy={copy.isPending}
      submitLabel="Copy"
      onClose={onClose}
      onSubmit={() => copy.mutate(from, { onSuccess: onClose })}
    >
      <SelectField id="copy-from" label="Copy from" required value={from} onChange={setFrom}>
        {sources.map((x) => (
          <option key={x.dayId} value={x.dayId}>
            {`${formatDate(x.workDate)} · ${x.lines.length} ${x.lines.length === 1 ? 'line' : 'lines'} · ${money(x.total)}`}
          </option>
        ))}
      </SelectField>
    </RecordDialog>
  )
}
