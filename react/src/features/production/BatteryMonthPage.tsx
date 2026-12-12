import { Link, useNavigate, useParams } from '@tanstack/react-router'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { barrels, dayText, plain } from '@/features/gauging/format'
import { daysBetween } from '@/features/gauging/math'
import { formatDate, todayIso } from '@/features/wells/format'
import { usePermission } from '@/lib/permissions'
import { allocationStatus, useBatteryMonth, useRecalculateMonth, type BatteryDay, type BatteryMonth, type BatteryMonthWell } from './api'
import { BatteryMonthChart } from './BatteryMonthChart'
import { addMonths, isMonth, monthLabel, thisMonth } from './month'
import { Badge, dayReason, isAllocated, productLabels, products, type Product } from './status'

/** A test older than this is pointed out: the well may no longer make what it shares by. */
export const oldTestDays = 60

/** One battery's month, from the address. */
export function BatteryMonthPage() {
  const params = useParams({ strict: false }) as { batteryId: string; month: string }
  const now = thisMonth()
  if (!isMonth(params.month) || params.month > now) {
    return (
      <div>
        <BackLink />
        <p className="mt-4 text-sm text-slate-700">
          {isMonth(params.month) ? 'That month has not come yet.' : 'That is not a month.'}{' '}
          <Link to="/production/$batteryId/$month" params={{ batteryId: params.batteryId, month: now }} className="text-brand-700 underline">
            Open this month
          </Link>
        </p>
      </div>
    )
  }

  return <MonthFor key={`${params.batteryId}/${params.month}`} batteryId={params.batteryId} month={params.month} />
}

function BackLink() {
  return (
    <Link to="/production" className="text-sm text-brand-700 underline-offset-2 hover:underline">
      ← Production
    </Link>
  )
}

const sum = (values: number[]) => values.reduce((total, x) => total + Math.round(x * 100), 0) / 100
const amount = (value: number, product: Product) => (product === 'gas' ? plain(value) : barrels(value))
const dash = <span className="text-slate-400">—</span>
const th = 'px-3 py-2 text-left text-xs font-semibold tracking-wide text-slate-500 uppercase'
const td = 'px-3 py-2'
const right = 'text-right tabular-nums'

function MonthFor({ batteryId, month }: { batteryId: string; month: string }) {
  const navigate = useNavigate()
  const query = useBatteryMonth(batteryId, month)
  const recalculate = useRecalculateMonth(batteryId, month)
  const [asking, setAsking] = useState(false)
  const [product, setProduct] = useState<Product>('oil')
  const now = thisMonth()

  if (!query.data) {
    return (
      <div>
        <BackLink />
        <div className="mt-4">
          <ErrorMessage error={query.error} />
          {query.isPending && <p role="status" className="text-sm text-slate-500">Loading the month…</p>}
        </div>
      </div>
    )
  }

  const data = query.data
  const go = (to: string) => void navigate({ to: '/production/$batteryId/$month', params: { batteryId, month: to } })
  const notAllocated = data.batteryDays.filter((x) => !isAllocated(x)).length
  // Closed days in this month are only touched when asked for by name.
  const hasClosedDays = data.closedThrough !== null && data.batteryDays.some((x) => x.date <= data.closedThrough!)

  function run(includeClosed: boolean) {
    recalculate.mutate(includeClosed, { onSuccess: () => setAsking(false) })
  }

  return (
    <div className="space-y-5">
      <div>
        <BackLink />
        <div className="mt-2 flex flex-wrap items-end justify-between gap-3">
          <div>
            <h1 className="text-2xl font-semibold">{data.batteryName}</h1>
            <p className="text-sm text-slate-600">
              {[monthLabel(month), data.routeName, data.closedThrough ? `closed through ${formatDate(data.closedThrough)}` : null].filter(Boolean).join(' · ')}
            </p>
          </div>
          <div className="flex flex-wrap items-end gap-2">
            <Button variant="outline" aria-label={`Previous month, ${monthLabel(addMonths(month, -1), 'short')}`} onClick={() => go(addMonths(month, -1))}>
              ← {monthLabel(addMonths(month, -1), 'short')}
            </Button>
            <Input
              aria-label="Month"
              type="month"
              max={now}
              value={month}
              onChange={(e) => isMonth(e.target.value) && e.target.value <= now && go(e.target.value)}
              className="w-44"
            />
            <Button variant="outline" aria-label="Next month" disabled={month >= now} onClick={() => go(addMonths(month, 1))}>
              Next month →
            </Button>
            {data.canRecalculate && (
              <Button variant="outline" disabled={recalculate.isPending} onClick={() => (hasClosedDays ? setAsking(true) : run(false))}>
                Recalculate
              </Button>
            )}
          </div>
        </div>
      </div>

      {!asking && <ErrorMessage error={recalculate.error} />}
      {recalculate.isSuccess && !recalculate.isPending && (
        <p role="status" className="text-sm text-emerald-800">
          Recalculated.
        </p>
      )}

      {data.batteryDays.length === 0 ? (
        <p className="text-sm text-slate-600">This battery has no production figures in {monthLabel(month)}.</p>
      ) : (
        <>
          {notAllocated > 0 && (
            <p role="alert" className="rounded-md border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-900">
              {notAllocated} {notAllocated === 1 ? 'day was' : 'days were'} not allocated. Each says why below; totals by well leave those days out.
            </p>
          )}
          <BatteryMonthChart month={month} days={data.batteryDays} />
          <DaysTable data={data} month={month} now={now} />
          <WellGrid data={data} product={product} onProduct={setProduct} />
          <TestsInUse wells={data.wells} />
        </>
      )}

      {asking && (
        <Dialog open onOpenChange={(open) => !open && setAsking(false)}>
          <DialogContent>
            <DialogHeader>
              <DialogTitle>Recalculate {monthLabel(month)}?</DialogTitle>
              <DialogDescription>
                {data.batteryName} is closed through {formatDate(data.closedThrough!)}. The open days of the month are shared out again from the
                tests and statuses as they stand. Closed days are left as they were shared out, unless you choose to redo them too.
              </DialogDescription>
            </DialogHeader>
            <ErrorMessage error={recalculate.error} />
            <DialogFooter>
              <Button variant="outline" className="mr-auto" onClick={() => setAsking(false)}>
                Cancel
              </Button>
              <Button variant="outline" disabled={recalculate.isPending} onClick={() => run(true)}>
                Closed days too
              </Button>
              <Button disabled={recalculate.isPending} onClick={() => run(false)}>
                Open days only
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>
      )}
    </div>
  )
}

/** Day by day: what the battery made, the sum of its wells' tests beside the oil, and whether it was shared out. */
function DaysTable({ data, month, now }: { data: BatteryMonth; month: string; now: string }) {
  const canGauge = usePermission('WellStrap.Gauging')
  const days = data.batteryDays
  const allocated = days.filter(isAllocated).length

  function reason(day: BatteryDay) {
    const why = dayReason(day)
    if (!why) {
      return <Badge tone="good">allocated</Badge>
    }

    // A missing test is entered on the battery's test sheet for that day.
    const fixable = canGauge && why.status === allocationStatus.noTest
    return (
      <>
        <Badge tone="warn">not allocated</Badge>
        <span className="ml-2">
          {fixable ? (
            <Link to="/gauging/tests/$batteryId/$date" params={{ batteryId: data.batteryId, date: day.date }} className="text-brand-700 underline">
              {why.text}
            </Link>
          ) : (
            why.text
          )}
        </span>
      </>
    )
  }

  return (
    <section aria-label="Days" className="rounded-xl border border-slate-200 bg-white p-4">
      <h2 className="mb-2 text-base font-semibold">Days</h2>
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <thead>
            <tr className="border-b border-slate-200">
              <th className={th}>Day</th>
              <th className={`${th} text-right`}>Oil (bbl)</th>
              <th className={`${th} text-right`}>Sum of tests</th>
              <th className={`${th} text-right`}>Difference</th>
              <th className={`${th} text-right`}>Water (bbl)</th>
              <th className={`${th} text-right`}>Gas (MCF)</th>
              <th className={th}>Allocation</th>
            </tr>
          </thead>
          <tbody>
            {days.map((day) => {
              const tests = day.oilTestTotal
              const difference = tests === null || tests === 0 ? null : ((day.oil - tests) / tests) * 100
              return (
                <tr key={day.date} className="border-b border-slate-100">
                  <td className={`${td} whitespace-nowrap`}>
                    {canGauge ? (
                      <Link to="/gauging/$batteryId/$date" params={{ batteryId: data.batteryId, date: day.date }} className="text-brand-700 underline-offset-2 hover:underline">
                        {dayText(day.date)}
                      </Link>
                    ) : (
                      dayText(day.date)
                    )}
                  </td>
                  <td className={`${td} ${right}`}>{barrels(day.oil)}</td>
                  <td className={`${td} ${right}`}>{tests === null ? dash : barrels(tests)}</td>
                  <td className={`${td} ${right}`}>
                    {difference === null ? dash : <span className={Math.abs(difference) >= 25 ? 'font-semibold text-amber-700' : undefined}>{`${difference > 0 ? '+' : ''}${difference.toFixed(1)}%`}</span>}
                  </td>
                  <td className={`${td} ${right}`}>{barrels(day.water)}</td>
                  <td className={`${td} ${right}`}>{plain(day.gas)}</td>
                  <td className={td}>{reason(day)}</td>
                </tr>
              )
            })}
            <tr className="border-t-2 border-slate-300 font-semibold">
              <td className={td}>{month === now ? 'Month so far' : 'Month'}</td>
              <td className={`${td} ${right}`}>{barrels(sum(days.map((x) => x.oil)))}</td>
              <td className={td} />
              <td className={td} />
              <td className={`${td} ${right}`}>{barrels(sum(days.map((x) => x.water)))}</td>
              <td className={`${td} ${right}`}>{plain(sum(days.map((x) => x.gas)))}</td>
              <td className={`${td} font-normal text-slate-600`}>
                {allocated} of {days.length} days allocated
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <p className="mt-2 text-xs text-slate-500">
        Sum of tests is what the wells&apos; tests say the battery should have made of oil. A wide difference points at a test that is old or
        wrong, or at a well that was down.
      </p>
    </section>
  )
}

/** Days by wells for one product. A day that was not allocated is left out of the totals. */
function WellGrid({ data, product, onProduct }: { data: BatteryMonth; product: Product; onProduct: (product: Product) => void }) {
  const status = `${product}Status` as const
  const allocatedDays = new Set(data.batteryDays.filter((x) => x[status] === allocationStatus.allocated).map((x) => x.date))
  const byWell = data.wells.map((well) => new Map(well.days.map((x) => [x.date, x[product]])))
  // A well that was down for part of a day shared by less than its test: say so beside what it got.
  const downByWell = data.wells.map((well) => new Map(well.days.filter((x) => x.hoursDown > 0).map((x) => [x.date, x.hoursDown])))
  const totals = byWell.map((days) => sum([...days.entries()].filter(([date]) => allocatedDays.has(date)).map(([, value]) => value ?? 0)))

  return (
    <section aria-label="By well" className="rounded-xl border border-slate-200 bg-white p-4">
      <div className="mb-2 flex flex-wrap items-center gap-3">
        <h2 className="text-base font-semibold">By well</h2>
        <div className="inline-flex overflow-hidden rounded-md border border-slate-300">
          {products.map((x) => (
            <button
              key={x}
              type="button"
              aria-pressed={x === product}
              onClick={() => onProduct(x)}
              className={`px-3 py-1 text-sm ${x === product ? 'bg-slate-900 text-white' : 'bg-white text-slate-600 hover:bg-slate-50'}`}
            >
              {productLabels[x]}
            </button>
          ))}
        </div>
        <span className="ml-auto text-sm text-slate-600">
          {product === 'gas' ? 'MCF of gas' : `barrels of ${product}`} allocated to each well
        </span>
      </div>
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <thead>
            <tr className="border-b border-slate-200">
              <th className={th}>Day</th>
              {data.wells.map((well) => (
                <th key={well.completionId} className={`${th} text-right normal-case`}>
                  {well.name}
                </th>
              ))}
              <th className={`${th} text-right`}>Battery</th>
            </tr>
          </thead>
          <tbody>
            {data.batteryDays.map((day) => (
              <tr key={day.date} className="border-b border-slate-100">
                <td className={`${td} whitespace-nowrap`}>{dayText(day.date)}</td>
                {byWell.map((days, i) => {
                  const value = days.get(day.date)
                  const hoursDown = downByWell[i].get(day.date)
                  return (
                    <td key={data.wells[i].completionId} className={`${td} ${right}`}>
                      {hoursDown !== undefined && (
                        <span className="mr-2 text-xs font-medium text-red-700">{hoursDown >= 24 ? 'down all day' : `${hoursDown.toFixed(1)} h down`}</span>
                      )}
                      {value === undefined ? (
                        <span className="text-xs text-slate-400">not here</span>
                      ) : value === null ? (
                        <span className="font-semibold text-amber-700">—</span>
                      ) : (
                        amount(value, product)
                      )}
                    </td>
                  )
                })}
                <td className={`${td} ${right}`}>{amount(day[product], product)}</td>
              </tr>
            ))}
            <tr className="border-t-2 border-slate-300 font-semibold">
              <td className={td}>Allocated days</td>
              {totals.map((value, i) => (
                <td key={data.wells[i].completionId} className={`${td} ${right}`}>
                  {amount(value, product)}
                </td>
              ))}
              <td className={`${td} ${right}`}>{amount(sum(totals), product)}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>
  )
}

/** The test each well shared by on its last day here, and how old it is today. */
function TestsInUse({ wells }: { wells: BatteryMonthWell[] }) {
  const canOpenWells = usePermission('WellStrap.Wells')
  const today = todayIso()
  return (
    <section aria-label="Tests the wells are running on" className="rounded-xl border border-slate-200 bg-white p-4">
      <h2 className="mb-2 text-base font-semibold">Tests the wells are running on</h2>
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <thead>
            <tr className="border-b border-slate-200">
              <th className={th}>Well</th>
              <th className={th}>Status</th>
              <th className={th}>Test used</th>
              <th className={`${th} text-right`}>Oil</th>
              <th className={`${th} text-right`}>Water</th>
              <th className={`${th} text-right`}>Gas</th>
              <th className={`${th} text-right`}>Share of oil</th>
            </tr>
          </thead>
          <tbody>
            {wells.map((well) => {
              const age = well.testDate === null ? null : daysBetween(well.testDate, today)
              return (
                <tr key={well.completionId} className="border-b border-slate-100">
                  <td className={`${td} font-medium`}>
                    {canOpenWells && well.wellId ? (
                      <Link to="/wells/$wellId/production" params={{ wellId: well.wellId }} className="text-brand-700 underline-offset-2 hover:underline">
                        {well.name}
                      </Link>
                    ) : (
                      well.name
                    )}
                  </td>
                  <td className={td}>{well.statusName}</td>
                  <td className={td}>
                    {well.testDate === null || age === null ? (
                      <span className="font-semibold text-amber-700">never tested</span>
                    ) : (
                      <>
                        {formatDate(well.testDate)} ·{' '}
                        <span className={age > oldTestDays ? 'font-semibold text-amber-700' : undefined}>
                          {age === 0 ? 'today' : `${age} ${age === 1 ? 'day' : 'days'} old`}
                        </span>
                      </>
                    )}
                  </td>
                  <td className={`${td} ${right}`}>{well.testOilRate === null ? dash : barrels(well.testOilRate)}</td>
                  <td className={`${td} ${right}`}>{well.testWaterRate === null ? dash : barrels(well.testWaterRate)}</td>
                  <td className={`${td} ${right}`}>{well.testGasRate === null ? dash : plain(well.testGasRate)}</td>
                  <td className={`${td} ${right}`}>
                    {!well.isProducing ? <span className="text-slate-500">not producing</span> : well.oilShare === null ? dash : `${(well.oilShare * 100).toFixed(1)}%`}
                  </td>
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>
      <p className="mt-2 text-xs text-slate-500">As of each well&apos;s last day on the battery in the month. A test more than {oldTestDays} days old is pointed out.</p>
    </section>
  )
}
