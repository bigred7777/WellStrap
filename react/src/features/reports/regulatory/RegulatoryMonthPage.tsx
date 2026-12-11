import { Link, useNavigate, useSearch } from '@tanstack/react-router'
import { useState, type FormEvent, type ReactNode } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { addMonths, isMonth, monthDays, monthLabel, thisMonth } from '@/features/production/month'
import { useAppConfig } from '@/lib/api/appConfig'
import { cn } from '@/lib/utils'
import { useReportChoices } from '../api'
import {
  downloadRegulatoryFile,
  lineKinds,
  noCodeReasons,
  useRegulatoryMonth,
  type BatteryDays,
  type NoCodeVolume,
  type RegulatoryFigures,
  type RegulatoryLine,
  type RegulatorySearch,
} from './api'

const whole = new Intl.NumberFormat('en-US', { maximumFractionDigits: 0 })
const shortDay = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', timeZone: 'UTC' })
const day = (isoDate: string) => shortDay.format(new Date(`${isoDate}T00:00:00Z`))
const plural = (count: number, one: string, many = `${one}s`) => `${whole.format(count)} ${count === 1 ? one : many}`

/** Days as people say them: "Mar 9", "Mar 30 and Mar 31", "Mar 4 to Mar 31", runs of days joined by commas. */
export function daysText(dates: string[]): string {
  const runs: string[][] = []
  for (const date of [...dates].sort()) {
    const run = runs[runs.length - 1]
    const next = run ? new Date(Date.parse(`${run[run.length - 1]}T00:00:00Z`) + 86_400_000).toISOString().slice(0, 10) : null
    if (run && next === date) {
      run.push(date)
    } else {
      runs.push([date])
    }
  }

  return runs
    .map((run) => (run.length === 1 ? day(run[0]) : `${day(run[0])} ${run.length === 2 ? 'and' : 'to'} ${day(run[run.length - 1])}`))
    .join(', ')
}

/** A few names, then how many more. */
function names(all: string[]): string {
  const distinct = [...new Set(all)]
  return distinct.length <= 2 ? distinct.join(', ') : `${distinct.slice(0, 2).join(', ')} and ${distinct.length - 2} more`
}

type CheckKey = 'closed' | 'code' | 'id' | 'allocated'

/** The monthly regulatory statement: what is not ready, each regulatory ID's month, and the file. */
export function RegulatoryMonthPage() {
  const config = useAppConfig()
  const search: RegulatorySearch = useSearch({ strict: false })
  const navigate = useNavigate()
  const month = search.month ?? addMonths(thisMonth(), -1)
  const [draft, setDraft] = useState({ month, operatorId: search.operatorId ?? '' })
  const [opened, setOpened] = useState<CheckKey | null>(null)
  const [downloadError, setDownloadError] = useState<unknown>(null)
  const [downloading, setDownloading] = useState(false)

  const granted = config.data?.auth.grantedPolicies
  const allowed = granted?.['WellStrap.Reports'] === true && granted?.['WellStrap.Production'] === true
  const choices = useReportChoices()
  const query = useRegulatoryMonth(month, search.operatorId, allowed)

  if (config.data && !allowed) {
    return (
      <div className="space-y-2">
        <h1 className="text-2xl font-semibold">Regulatory month</h1>
        <p className="text-sm text-slate-700">The regulatory month needs the Reports and Production permissions. An administrator decides what your role may see.</p>
      </div>
    )
  }

  function show(event: FormEvent) {
    event.preventDefault()
    if (!isMonth(draft.month)) {
      return
    }

    setOpened(null)
    void navigate({ to: '/reports/regulatory', search: { month: draft.month, ...(draft.operatorId ? { operatorId: draft.operatorId } : {}) } })
  }

  async function download() {
    setDownloadError(null)
    setDownloading(true)
    try {
      await downloadRegulatoryFile(month, search.operatorId)
    } catch (error) {
      setDownloadError(error)
    } finally {
      setDownloading(false)
    }
  }

  const data = query.data
  const title = monthLabel(month)
  const days = monthDays(month)
  const reportSearch = { from: `${month}-01`, to: `${month}-01`, ...(search.operatorId ? { operatorId: search.operatorId } : {}), run: 1 as const }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Link to="/reports" className="text-sm text-slate-500 underline hover:text-slate-700">
            Reports
          </Link>
          <h1 className="text-2xl font-semibold">Regulatory month</h1>
        </div>
        <Button variant="outline" onClick={() => void download()} disabled={downloading || !allowed}>
          Download file
        </Button>
      </div>
      <ErrorMessage error={downloadError} />

      <form onSubmit={show} className="flex flex-wrap items-end gap-4 rounded-xl border border-slate-200 bg-white p-5">
        <div className="w-48">
          <Label htmlFor="regulatory-month">Month</Label>
          <Input id="regulatory-month" type="month" required value={draft.month} onChange={(event) => setDraft({ ...draft, month: event.target.value })} />
        </div>
        <div className="w-56">
          <Label htmlFor="regulatory-operator">Operator</Label>
          <Select id="regulatory-operator" value={draft.operatorId} onChange={(event) => setDraft({ ...draft, operatorId: event.target.value })}>
            <option value="">All operators</option>
            {(choices.data?.operators ?? []).map((x) => (
              <option key={x.id} value={x.id}>
                {x.name}
              </option>
            ))}
          </Select>
        </div>
        <Button type="submit">Show</Button>
      </form>

      {query.isPending && allowed && <p role="status" className="text-sm text-slate-500">Working out {title}…</p>}
      <ErrorMessage error={query.error} />

      {data && (
        <>
          <section aria-labelledby="ready-heading" className="rounded-xl border border-slate-200 bg-white p-5">
            <h2 id="ready-heading" className="mb-3 text-lg font-semibold">
              Ready or not
            </h2>
            <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
              <Check
                label="Days not closed"
                count={data.checks.daysNotClosed.reduce((sum, x) => sum + x.dates.length, 0)}
                detail={names(data.checks.daysNotClosed.map((x) => x.batteryName))}
                fine="Every day is closed"
                open={opened === 'closed'}
                onToggle={() => setOpened(opened === 'closed' ? null : 'closed')}
              />
              <Check
                label="Oil and gas with no code"
                count={data.checks.noCode.length}
                value={volumes(data.checks.noCode)}
                detail={plural(data.checks.noCode.length, 'source')}
                fine="Every volume has a code"
                open={opened === 'code'}
                onToggle={() => setOpened(opened === 'code' ? null : 'code')}
              />
              <Check
                label="Production with no regulatory ID"
                count={data.checks.noId.length}
                value={plural(data.checks.noId.length, 'well')}
                detail={names(data.checks.noId.map((x) => x.wellName))}
                fine="Every producing well has one"
                open={opened === 'id'}
                onToggle={() => setOpened(opened === 'id' ? null : 'id')}
              />
              <Check
                label="Battery days not allocated"
                count={data.checks.daysNotAllocated.reduce((sum, x) => sum + x.dates.length, 0)}
                detail={names(data.checks.daysNotAllocated.map((x) => x.batteryName))}
                fine="Every day with figures is allocated"
                open={opened === 'allocated'}
                onToggle={() => setOpened(opened === 'allocated' ? null : 'allocated')}
              />
            </div>

            {opened === 'closed' && <DaysList label="Days not closed" days={data.checks.daysNotClosed} month={month} />}
            {opened === 'allocated' && <DaysList label="Battery days not allocated" days={data.checks.daysNotAllocated} month={month} />}
            {opened === 'id' && (
              <ul aria-label="Production with no regulatory ID" className="mt-3 space-y-1 text-sm text-slate-700">
                {data.checks.noId.map((x) => (
                  <li key={x.wellId}>
                    <Link to="/wells/$wellId" params={{ wellId: x.wellId }} className="text-brand-700 underline">
                      {x.wellName}
                    </Link>
                    . Give the completion, the well or its lease a regulatory ID.
                  </li>
                ))}
              </ul>
            )}
            {opened === 'code' && (
              <ul aria-label="Oil and gas with no code" className="mt-3 space-y-1 text-sm text-slate-700">
                {data.checks.noCode.map((x, index) => (
                  <li key={index}>
                    <NoCode item={x} from={days[0]} to={days[days.length - 1]} />
                  </li>
                ))}
              </ul>
            )}
            <p className="mt-3 text-xs text-slate-500">
              Nothing here stops the report or the file. Each count opens its list, and each line of a list links to where it is put right.
            </p>
          </section>

          <section className="rounded-xl border border-slate-200 bg-white p-5">
            <h2 id="statement-heading" className="mb-3 text-lg font-semibold">
              {title}
            </h2>
            {data.isPartial && (
              <p className="mb-3 rounded-md border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-900">
                This statement is partial. It holds only the wells you can see.
              </p>
            )}
            {data.lines.length === 0 && <p className="text-sm text-slate-600">Nothing was produced or moved in {title}.</p>}
            {data.lines.length > 0 && <Statement lines={data.lines} totals={data.totals} />}
            {data.lines.length > 0 && (
              <p className="mt-3 text-xs text-slate-500">
                For every line, opening plus production less dispositions and no code is closing. The lines of a battery add up to the battery&rsquo;s own stock at
                the end of the month. Figures are rounded where they are shown, so a total can differ by one from the lines above it.
              </p>
            )}
            <p className="mt-3 text-sm text-slate-700">
              Open for {title}:{' '}
              <Link to="/reports/$key" params={{ key: 'regulatory-oil' }} search={reportSearch} className="text-brand-700 underline">
                Monthly oil statement
              </Link>
              {' · '}
              <Link to="/reports/$key" params={{ key: 'regulatory-gas' }} search={reportSearch} className="text-brand-700 underline">
                Monthly gas statement
              </Link>
              {' · '}
              <Link to="/reports/$key" params={{ key: 'regulatory-dispositions' }} search={reportSearch} className="text-brand-700 underline">
                Dispositions by code
              </Link>
            </p>
          </section>
        </>
      )}
    </div>
  )
}

/** "120 bbl · 40 MCF": what has no code, oil and gas each in its own unit. */
function volumes(items: NoCodeVolume[]): string {
  const oil = items.filter((x) => x.product === 1).reduce((sum, x) => sum + x.volume, 0)
  const gas = items.filter((x) => x.product === 2).reduce((sum, x) => sum + x.volume, 0)
  return [oil !== 0 ? `${whole.format(oil)} bbl` : null, gas !== 0 ? `${whole.format(gas)} MCF` : null].filter(Boolean).join(' · ') || '0'
}

/** One thing that may not be ready: a count that opens its list, amber when there is something to look at. */
function Check({
  label, count, value, detail, fine, open, onToggle,
}: {
  label: string
  count: number
  /** What is shown large, when it is not the bare count. */
  value?: string
  detail: string
  fine: string
  open: boolean
  onToggle: () => void
}) {
  const some = count > 0
  return (
    <button
      type="button"
      aria-expanded={open}
      disabled={!some}
      onClick={onToggle}
      className={cn(
        'rounded-lg border px-4 py-3 text-left',
        some ? 'border-amber-300 bg-amber-50 hover:bg-amber-100' : 'border-slate-200 bg-white',
        open && 'ring-2 ring-amber-400',
      )}
    >
      <span className="block text-xs text-slate-600">{label}</span>
      <span className="block text-xl font-semibold tabular-nums text-slate-900">{some ? (value ?? whole.format(count)) : (value?.replace(/^\d[\d,]*/, '0') ?? '0')}</span>
      <span className={cn('block text-sm', some ? 'text-brand-700 underline' : 'text-slate-500')}>{some ? detail : fine}</span>
    </button>
  )
}

function DaysList({ label, days, month }: { label: string; days: BatteryDays[]; month: string }) {
  return (
    <ul aria-label={label} className="mt-3 space-y-1 text-sm text-slate-700">
      {days.map((x) => (
        <li key={x.batteryId}>
          <Link to="/production/$batteryId/$month" params={{ batteryId: x.batteryId, month }} className="text-brand-700 underline">
            {x.batteryName}
          </Link>
          : {daysText(x.dates)}
        </li>
      ))}
    </ul>
  )
}

/** A volume with no code, said so that it is plain what to do, with a link to where that is done. */
function NoCode({ item, from, to }: { item: NoCodeVolume; from: string; to: string }) {
  const product = item.product === 1 ? 'oil' : 'gas'
  const volume = `${whole.format(item.volume)} ${item.product === 1 ? 'bbl' : 'MCF'} of ${product}`
  const link = 'text-brand-700 underline'
  let text: string
  let where: ReactNode
  switch (item.reason) {
    case noCodeReasons.meterHasNoType:
      text = `through the meter ${item.label}, which has no type.`
      where = (
        <Link to="/setup/batteries/$batteryId" params={{ batteryId: item.batteryId }} className={link}>
          Give the meter a type
        </Link>
      )
      break
    case noCodeReasons.typeHasNoCode:
      text = `through meters of type ${item.label}, which has no ${product} code.`
      where = (
        <Link to="/setup/lists" className={link}>
          Give the type a code in Lists
        </Link>
      )
      break
    case noCodeReasons.ticketHasNoDisposition:
      text = 'on run tickets with no disposition.'
      where = (
        <Link to="/reports/$key" params={{ key: 'run-tickets' }} search={{ from, to, batteryId: item.batteryId, run: 1 }} className={link}>
          Open the run tickets
        </Link>
      )
      break
    case noCodeReasons.dispositionHasNoCode:
      text = `on run tickets with the disposition ${item.label}, which has no code.`
      where = (
        <Link to="/setup/lists" className={link}>
          Give the disposition a code in Lists
        </Link>
      )
      break
    default:
      text = `typed in by direct entry, and no ${product} code takes direct entry.`
      where = (
        <Link to="/setup/disposition-codes" className={link}>
          Choose the code that takes it
        </Link>
      )
  }

  return (
    <>
      {item.batteryName}: {volume} {text} {where}
    </>
  )
}

const number = (value: number) => whole.format(value)
/** A no-code column is empty when there is nothing in it, so what is there stands out. */
const orBlank = (value: number) => (value === 0 ? '' : whole.format(value))

function Statement({ lines, totals }: { lines: RegulatoryLine[]; totals: RegulatoryFigures }) {
  const head = 'px-2 py-2 text-xs font-medium text-slate-600'
  const cell = 'px-2 py-2'
  const figure = `${cell} text-right tabular-nums`
  return (
    <div className="overflow-x-auto">
      <table aria-labelledby="statement-heading" className="w-full text-sm">
        <thead>
          <tr>
            <td colSpan={5} />
            <th scope="colgroup" colSpan={5} className={cn(head, 'border-b border-slate-200 text-center')}>
              Oil, bbl
            </th>
            <th scope="colgroup" colSpan={3} className={cn(head, 'border-b border-l border-slate-200 text-center')}>
              Gas, MCF
            </th>
          </tr>
          <tr className="border-b border-slate-200">
            {['District', 'Regulatory ID', 'Lease or well', 'Class', 'Battery'].map((x) => (
              <th key={x} scope="col" className={cn(head, 'text-left')}>
                {x}
              </th>
            ))}
            {['Opening', 'Production', 'Dispositions', 'No code', 'Closing', 'Production', 'Dispositions', 'No code'].map((x, index) => (
              <th key={index} scope="col" className={cn(head, 'text-right', index === 5 && 'border-l border-slate-200')}>
                {x}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {lines.map((line, index) => (
            <tr key={index} className={cn('border-b border-slate-100', line.kind === lineKinds.notAllocated && 'text-slate-500')}>
              <td className={cell}>{line.district}</td>
              <td className={cn(cell, 'tabular-nums')}>{line.kind === lineKinds.noId ? <Badge className="bg-amber-100 text-amber-800">none</Badge> : line.regulatoryId}</td>
              <td className={cn(cell, line.kind === lineKinds.notAllocated && 'italic')}>{line.label}</td>
              <td className={cell}>{line.className}</td>
              <td className={cell}>{line.batteryName}</td>
              <td className={figure}>{number(line.oilOpening)}</td>
              <td className={figure}>{number(line.oilProduction)}</td>
              <td className={figure}>{number(line.oilDispositions)}</td>
              <td className={cn(figure, 'text-amber-800')}>{orBlank(line.oilNoCode)}</td>
              <td className={figure}>{number(line.oilClosing)}</td>
              <td className={cn(figure, 'border-l border-slate-200')}>{number(line.gasProduction)}</td>
              <td className={figure}>{number(line.gasDispositions)}</td>
              <td className={cn(figure, 'text-amber-800')}>{orBlank(line.gasNoCode)}</td>
            </tr>
          ))}
          <tr className="border-t border-slate-300 font-semibold">
            <td colSpan={5} className={cell}>
              Total
            </td>
            <td className={figure}>{number(totals.oilOpening)}</td>
            <td className={figure}>{number(totals.oilProduction)}</td>
            <td className={figure}>{number(totals.oilDispositions)}</td>
            <td className={figure}>{orBlank(totals.oilNoCode)}</td>
            <td className={figure}>{number(totals.oilClosing)}</td>
            <td className={cn(figure, 'border-l border-slate-200')}>{number(totals.gasProduction)}</td>
            <td className={figure}>{number(totals.gasDispositions)}</td>
            <td className={figure}>{orBlank(totals.gasNoCode)}</td>
          </tr>
        </tbody>
      </table>
    </div>
  )
}
