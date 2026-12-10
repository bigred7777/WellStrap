import { useParams } from '@tanstack/react-router'
import { Fragment, useState } from 'react'
import { ErrorMessage } from '@/components/ui/error-message'
import { barrels, dayText, plain } from '@/features/gauging/format'
import { allocationStatus, useWellMonth, useWellProduction, type WellDay, type WellMonth } from '@/features/production/api'
import { monthLabel } from '@/features/production/month'
import { dayReason, productLabels, products, type Product } from '@/features/production/status'
import { completionPart } from '@/features/gauging/testsApi'
import { ProductionChart } from './ProductionChart'
import { Section, TabState } from './Section'

const th = 'px-3 py-2 text-left text-xs font-semibold tracking-wide text-slate-500 uppercase'
const td = 'px-3 py-2'
const right = 'text-right tabular-nums'
const dash = <span className="text-slate-400">—</span>

/** What the well was allocated of its batteries' production: the last ninety days as a chart, and month by month. */
export function ProductionTab() {
  const { wellId } = useParams({ strict: false }) as { wellId: string }
  const [product, setProduct] = useState<Product>('oil')
  const [open, setOpen] = useState<string | null>(null)
  const query = useWellProduction(wellId)
  const days = useWellMonth(wellId, open)

  if (!query.data) {
    return <TabState isPending={query.isPending} error={query.error} />
  }

  const { completions, months, recent } = query.data
  const several = completions.length > 1
  const names = new Map(completions.map((x) => [x.completionId, completionPart(x.name)]))
  const columns = several ? 8 : 7

  if (months.length === 0) {
    return (
      <Section title="Production">
        <p className="text-sm text-slate-600">
          Nothing has been allocated to this well yet. A well is allocated a share of its battery&apos;s production on every day the battery is
          gauged.
        </p>
      </Section>
    )
  }

  return (
    <div className="space-y-6">
      <Section
        title="Last 90 days"
        actions={
          <div className="inline-flex overflow-hidden rounded-md border border-slate-300">
            {products.map((x) => (
              <button
                key={x}
                type="button"
                aria-pressed={x === product}
                onClick={() => setProduct(x)}
                className={`px-3 py-1 text-sm ${x === product ? 'bg-slate-900 text-white' : 'bg-white text-slate-600 hover:bg-slate-50'}`}
              >
                {productLabels[x]}
              </button>
            ))}
          </div>
        }
      >
        {recent.length === 0 ? (
          <p className="text-sm text-slate-600">Nothing was allocated to this well in the last ninety days.</p>
        ) : (
          <ProductionChart rows={recent} product={product} />
        )}
      </Section>

      <section aria-label="By month" className="rounded-xl border border-slate-200 bg-white p-4">
        <h2 className="mb-2 text-base font-semibold">By month</h2>
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="border-b border-slate-200">
                <th className={th}>Month</th>
                {several && <th className={th}>Completion</th>}
                <th className={th}>Battery</th>
                <th className={`${th} text-right`}>Oil (bbl)</th>
                <th className={`${th} text-right`}>Water (bbl)</th>
                <th className={`${th} text-right`}>Gas (MCF)</th>
                <th className={`${th} text-right`}>Days allocated</th>
                <th className={`${th} text-right`}>Days producing</th>
              </tr>
            </thead>
            <tbody>
              {months.map((month, index) => {
                const first = index === 0 || months[index - 1].month !== month.month
                const lastOfMonth = index === months.length - 1 || months[index + 1].month !== month.month
                return (
                  <Fragment key={`${month.month}-${month.completionId}`}>
                    <MonthRow month={month} first={first} completion={several ? names.get(month.completionId) : undefined} open={open === month.month} onToggle={() => setOpen(open === month.month ? null : month.month)} />
                    {open === month.month && lastOfMonth && (
                      <tr className="bg-slate-50">
                        <td colSpan={columns} className="px-3 pt-1 pb-3 pl-8">
                          <ErrorMessage error={days.error} />
                          {days.isPending && <p role="status" className="py-2 text-sm text-slate-500">Loading the days…</p>}
                          {days.data && <DaysOfMonth month={month.month} days={days.data} names={several ? names : null} />}
                        </td>
                      </tr>
                    )}
                  </Fragment>
                )
              })}
            </tbody>
          </table>
        </div>
        <p className="mt-2 text-xs text-slate-500">
          A month with days that could not be allocated shows what was allocated and says how many days that covers. Choose a month to see its
          days.
        </p>
      </section>
    </div>
  )
}

interface MonthRowProps {
  month: WellMonth
  /** The first row of its month carries the month's name. */
  first: boolean
  completion?: string
  open: boolean
  onToggle: () => void
}

function MonthRow({ month, first, completion, open, onToggle }: MonthRowProps) {
  const partial = month.daysAllocated < month.days
  return (
    <tr className={`border-b border-slate-100 ${open ? 'bg-slate-50' : ''}`}>
      <td className={`${td} whitespace-nowrap font-medium`}>
        {first && (
          <button
            type="button"
            aria-expanded={open}
            onClick={onToggle}
            className={`text-brand-700 underline-offset-2 before:mr-1 before:inline-block hover:underline ${open ? "before:content-['▾']" : "before:content-['▸']"}`}
          >
            {monthLabel(month.month)}
          </button>
        )}
      </td>
      {completion !== undefined && <td className={td}>{completion}</td>}
      <td className={td}>{month.batteryNames.join(', then ')}</td>
      <td className={`${td} ${right}`}>{barrels(month.oil)}</td>
      <td className={`${td} ${right}`}>{barrels(month.water)}</td>
      <td className={`${td} ${right}`}>{plain(month.gas)}</td>
      <td className={`${td} ${right}`}>
        <span className={partial ? 'font-semibold text-amber-700' : undefined}>
          {month.daysAllocated} of {month.days}
        </span>
      </td>
      <td className={`${td} ${right}`}>{month.daysProducing}</td>
    </tr>
  )
}

function DaysOfMonth({ month, days, names }: { month: string; days: WellDay[]; names: Map<string, string> | null }) {
  return (
    <table aria-label={`Days of ${monthLabel(month)}`} className="w-full text-sm">
      <thead>
        <tr className="border-b border-slate-200">
          <th className={th}>Day</th>
          {names && <th className={th}>Completion</th>}
          <th className={th}>Battery</th>
          <th className={`${th} text-right`}>Oil</th>
          <th className={`${th} text-right`}>Water</th>
          <th className={`${th} text-right`}>Gas</th>
          <th className={`${th} text-right`}>Down (h)</th>
          <th className={th}>Test used</th>
          <th className={`${th} text-right`}>Share of oil</th>
        </tr>
      </thead>
      <tbody>
        {days.map((day, index) => {
          const why = dayReason(day)
          const none = day.oil === null && day.water === null && day.gas === null
          const figure = (value: number | null, gas = false) => (value === null ? <span className="font-semibold text-amber-700">—</span> : gas ? plain(value) : barrels(value))
          return (
            <tr key={`${day.date}-${day.completionId}`} className="border-b border-slate-100">
              <td className={`${td} whitespace-nowrap`}>{index === 0 || days[index - 1].date !== day.date ? dayText(day.date) : ''}</td>
              {names && <td className={td}>{names.get(day.completionId)}</td>}
              <td className={td}>{day.batteryName}</td>
              {none && why ? (
                <td colSpan={3} className={`${td} font-semibold text-amber-700`}>
                  Not allocated: {why.text.charAt(0).toLowerCase() + why.text.slice(1)}
                </td>
              ) : (
                <>
                  <td className={`${td} ${right}`}>{figure(day.oil)}</td>
                  <td className={`${td} ${right}`}>{figure(day.water)}</td>
                  <td className={`${td} ${right}`}>{figure(day.gas, true)}</td>
                </>
              )}
              <td className={`${td} ${right} ${day.hoursDown > 0 ? 'font-semibold text-red-700' : ''}`}>{day.hoursDown > 0 ? day.hoursDown.toFixed(1) : ''}</td>
              <td className={`${td} whitespace-nowrap text-slate-600`}>
                {day.testDate === null ? (
                  <span className="text-slate-400">none</span>
                ) : (
                  `${dayText(day.testDate)} · ${barrels(day.testOilRate ?? 0)} / ${barrels(day.testWaterRate ?? 0)} / ${plain(day.testGasRate ?? 0)}`
                )}
              </td>
              <td className={`${td} ${right}`}>
                {!day.isProducing ? (
                  <span className="text-slate-500">not producing</span>
                ) : day.oilShare === null || day.oilStatus !== allocationStatus.allocated ? (
                  dash
                ) : (
                  `${(day.oilShare * 100).toFixed(1)}%`
                )}
              </td>
            </tr>
          )
        })}
      </tbody>
    </table>
  )
}
