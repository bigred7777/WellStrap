import type { Production } from './api'
import { barrels, Est, plain } from './format'

interface PartLine {
  label: string
  value: number
}

function Panel({ title, unit, total, estimated, lines, gas }: { title: string; unit: string; total: number; estimated: boolean; lines: PartLine[]; gas?: boolean }) {
  const show = gas ? plain : barrels
  return (
    <section aria-label={`${title} for the day`} className="rounded-lg border border-slate-200 p-4">
      <h3 className="text-xs font-medium text-slate-600">{title}</h3>
      <p className={`text-2xl font-bold tabular-nums ${total < 0 ? 'text-red-700' : ''}`}>
        {show(total)} <span className="text-xs font-medium text-slate-500">{unit}</span>
        {estimated && <Est />}
      </p>
      {total < 0 && <p className="text-xs font-medium text-red-700">Negative: check the gauges and tickets.</p>}
      <dl className="mt-2 text-xs text-slate-600 tabular-nums">
        {lines.map((line) => (
          <div key={line.label} className="flex justify-between">
            <dt>{line.label}</dt>
            <dd>{barrels(line.value)}</dd>
          </div>
        ))}
        <div className="mt-1 flex justify-between border-t border-slate-300 pt-1 font-semibold text-slate-900">
          <dt>{title}</dt>
          <dd>{barrels(total)}</dd>
        </div>
      </dl>
    </section>
  )
}

interface Props {
  /** The day's figures: as typed while there are unsaved changes, otherwise the server's. */
  day: Production | null
  /** True when `day` is worked out from what is typed and not yet saved. */
  isLive: boolean
  previous: Production | null
}

/** The day's oil, water and gas, each laid out as the sum it is. */
export function DaySummary({ day, isLive, previous }: Props) {
  return (
    <section aria-label="The day" className="rounded-xl border border-slate-200 bg-white p-6">
      <h2 className="mb-4 text-base font-semibold text-slate-900">
        The day{' '}
        <span className="text-sm font-normal text-slate-600">
          · {isLive ? 'as typed, not saved yet' : day ? 'as saved' : 'nothing entered yet'}
        </span>
      </h2>
      {day && (
        <div className="grid gap-4 md:grid-cols-3">
          <Panel
            title="Oil"
            unit="bbl"
            total={day.oil}
            estimated={day.isOilEstimated}
            lines={[
              { label: 'Stock today', value: day.oilStock },
              { label: '− Stock the day before', value: day.oilPreviousStock },
              { label: '+ Run tickets', value: day.oilTickets },
              { label: '+ Meters', value: day.oilMeters },
              { label: '+ Direct entry', value: day.oilDirect },
            ]}
          />
          <Panel
            title="Water"
            unit="bbl"
            total={day.water}
            estimated={day.isWaterEstimated}
            lines={[
              { label: 'Stock today', value: day.waterStock },
              { label: '− Stock the day before', value: day.waterPreviousStock },
              { label: '+ Run tickets', value: day.waterTickets },
              { label: '+ Meters', value: day.waterMeters },
              { label: '+ Direct entry', value: day.waterDirect },
            ]}
          />
          <Panel
            title="Gas"
            unit="MCF"
            gas
            total={day.gas}
            estimated={day.isGasEstimated}
            lines={[
              { label: 'Meters', value: day.gasMeters },
              { label: '+ Direct entry', value: day.gasDirect },
            ]}
          />
        </div>
      )}
      {previous && (
        <p className="mt-4 text-sm text-slate-600">
          The day before: oil {barrels(previous.oil)} · water {barrels(previous.water)} · gas {plain(previous.gas)}
        </p>
      )}
    </section>
  )
}
