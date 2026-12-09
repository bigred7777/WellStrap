import type { InputHTMLAttributes, ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { tankProductLabels, tankProducts, type Sheet } from './api'
import { barrels, dayText, Est, plain } from './format'
import { formatHeight, heightText, parseHeight } from './heights'
import {
  directCells,
  meterCells,
  newTicket,
  savedDirect,
  savedMeter,
  savedTank,
  savedTicket,
  tankCells,
  ticketRows,
  typedMeterCents,
  typedTankCents,
  typedTicketCents,
  withCell,
  type Problem,
  type SheetEdits,
  type TicketCells,
} from './sheetState'

export interface RowsProps {
  sheet: Sheet
  edits: SheetEdits
  problems: Problem[]
  /** False on a closed day or without the permission to enter: every cell is read-only. */
  canChange: boolean
  onChange: (next: SheetEdits) => void
}

const cellClass =
  'block h-9 w-full min-w-0 rounded-md border px-2 text-sm text-slate-900 shadow-sm focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-600/30 read-only:bg-slate-50 read-only:text-slate-700 disabled:bg-slate-50'

interface CellProps extends Omit<InputHTMLAttributes<HTMLInputElement>, 'onChange' | 'value'> {
  label: string
  value: string
  /** True when the cell differs from what is saved. */
  changed: boolean
  problem?: string
  numeric?: boolean
  onChange: (value: string) => void
}

/** One cell of the sheet: blue while it differs from what is saved, red with the reason when it cannot be saved. */
export function Cell({ label, value, changed, problem, numeric, onChange, className, ...rest }: CellProps) {
  const tone = problem ? 'border-red-400 bg-red-50' : changed ? 'border-blue-400 bg-blue-50' : 'border-slate-300 bg-white'
  return (
    <input
      aria-label={label}
      aria-invalid={problem ? true : undefined}
      data-changed={changed || undefined}
      className={`${cellClass} ${tone} ${numeric ? 'text-right tabular-nums' : ''} ${className ?? ''}`}
      inputMode={numeric ? 'decimal' : undefined}
      autoComplete="off"
      value={value}
      onChange={(e) => onChange(e.target.value)}
      {...rest}
    />
  )
}

export function Hint({ children, bad }: { children: ReactNode; bad?: boolean }) {
  return (
    <p role={bad ? 'alert' : undefined} className={`mt-0.5 text-[11px] ${bad ? 'text-red-700' : 'text-slate-500'}`}>
      {children}
    </p>
  )
}

/** What shows under a height cell: the height as understood, what it was, or why it cannot be read. */
function HeightHint({ value, saved, problem }: { value: string; saved: string; problem?: string }) {
  if (problem) {
    return <Hint bad>{problem}</Hint>
  }

  const inches = parseHeight(value)
  const was = saved !== '' && saved !== value ? parseHeight(saved) : null
  if (value.trim() === '') {
    return was === null ? null : <Hint>was {formatHeight(was)} · this entry will be removed</Hint>
  }

  return (
    <Hint>
      {inches === null ? '' : formatHeight(inches)}
      {was !== null && ` · was ${formatHeight(was)}`}
    </Hint>
  )
}

const problemOf = (problems: Problem[], row: string, field: string) => problems.find((x) => x.row === row && x.field === field)?.message

// On a narrow screen a table row becomes a block of labelled cells, so every field stays reachable.
export const rowClass = 'border-b border-slate-100 align-top max-md:block max-md:py-3'
export const tdClass = 'px-2 py-2 max-md:flex max-md:items-start max-md:gap-3 max-md:px-0 max-md:py-1 max-md:before:w-32 max-md:before:shrink-0 max-md:before:pt-2 max-md:before:text-xs max-md:before:text-slate-500 max-md:before:content-[attr(data-label)]'
export const thClass = 'px-2 py-1.5 text-left text-xs font-semibold whitespace-nowrap text-slate-600'

export function TankRows({ sheet, edits, problems, canChange, onChange }: RowsProps) {
  if (sheet.tanks.length === 0) {
    return <p className="text-sm text-slate-600">This battery has no tanks. Its day is typed under Direct entry.</p>
  }

  return (
    <table className="w-full text-sm max-md:block">
      <thead className="max-md:hidden">
        <tr className="border-b border-slate-200">
          <th className={thClass}>Tank</th>
          <th className={thClass}>Last gauge</th>
          <th className={`${thClass} text-right`}>Barrels</th>
          <th className={`${thClass} w-36`}>Today</th>
          <th className={`${thClass} text-right`}>Barrels</th>
          <th className={`${thClass} w-28`}>Water in oil (bbl)</th>
          <th className={`${thClass} w-24`}>Seal off</th>
          <th className={`${thClass} w-24`}>Seal on</th>
          <th className={thClass}>Comment</th>
          <th className={thClass} />
        </tr>
      </thead>
      <tbody className="max-md:block">
        {sheet.tanks.map((tank) => {
          const row = `tank:${tank.tankId}`
          const saved = savedTank(tank)
          const cells = tankCells(sheet, edits, tank)
          const own = edits.tanks[tank.tankId] ?? {}
          const set = (name: keyof typeof cells) => (value: string) =>
            onChange({ ...edits, tanks: { ...edits.tanks, [tank.tankId]: withCell(own, saved, name, value) } })
          const typed = typedTankCents(tank, cells.height)
          const name = `Tank ${tank.name}`
          const lastWasYesterday = tank.previousDate !== null && tank.previousDate === previousDay(sheet.date)
          const canCopy = canChange && tank.previousHeight !== null
          return (
            <tr key={tank.tankId} className={rowClass} aria-label={name}>
              <td className={`${tdClass} whitespace-nowrap`} data-label="Tank">
                <span className="font-semibold">{tank.name}</span>{' '}
                <span className="text-slate-500">
                  {tankProductLabels[tank.product]}
                  {tank.nominalCapacity ? ` · ${tank.nominalCapacity} bbl` : ''}
                  {!tank.isActive && ' · inactive'}
                </span>
              </td>
              <td className={`${tdClass} whitespace-nowrap`} data-label="Last gauge">
                {tank.previousHeight === null ? (
                  <span className="text-slate-400">none</span>
                ) : (
                  <>
                    {formatHeight(tank.previousHeight)}
                    {!lastWasYesterday && tank.previousDate && <span className="text-slate-500"> on {dayText(tank.previousDate)}</span>}
                  </>
                )}
              </td>
              <td className={`${tdClass} text-right tabular-nums max-md:text-left`} data-label="Barrels then">
                {tank.previousVolume === null ? '' : barrels(tank.previousVolume)}
              </td>
              <td className={tdClass} data-label="Today">
                <div className="w-full">
                  <Cell
                    label={`${name} height`}
                    value={cells.height}
                    changed={'height' in own}
                    problem={problemOf(problems, row, 'height')}
                    inputMode="decimal"
                    readOnly={!canChange}
                    onChange={set('height')}
                  />
                  <HeightHint value={cells.height} saved={saved.height} problem={problemOf(problems, row, 'height')} />
                </div>
              </td>
              <td className={`${tdClass} text-right tabular-nums max-md:text-left`} data-label="Barrels">
                {typed !== null ? (
                  barrels(typed / 100)
                ) : tank.volume !== null && cells.height.trim() === '' && tank.height === null ? (
                  <>
                    {barrels(tank.volume)}
                    {tank.isEstimated && <Est />}
                  </>
                ) : (
                  <span className="text-slate-400">—</span>
                )}
              </td>
              <td className={tdClass} data-label="Water in oil (bbl)">
                {tank.product === tankProducts.oil ? (
                  <div className="w-full">
                    <Cell
                      label={`${name} water in oil`}
                      numeric
                      value={cells.waterInOil}
                      changed={'waterInOil' in own}
                      problem={problemOf(problems, row, 'waterInOil')}
                      readOnly={!canChange}
                      onChange={set('waterInOil')}
                    />
                    {problemOf(problems, row, 'waterInOil') && <Hint bad>{problemOf(problems, row, 'waterInOil')}</Hint>}
                  </div>
                ) : (
                  <span className="text-slate-400">—</span>
                )}
              </td>
              <td className={tdClass} data-label="Seal off">
                <Cell label={`${name} seal off`} maxLength={32} value={cells.sealOff} changed={'sealOff' in own} readOnly={!canChange} onChange={set('sealOff')} />
              </td>
              <td className={tdClass} data-label="Seal on">
                <Cell label={`${name} seal on`} maxLength={32} value={cells.sealOn} changed={'sealOn' in own} readOnly={!canChange} onChange={set('sealOn')} />
              </td>
              <td className={tdClass} data-label="Comment">
                <Cell label={`${name} comment`} maxLength={2000} value={cells.comments} changed={'comments' in own} readOnly={!canChange} onChange={set('comments')} />
              </td>
              <td className={`${tdClass} whitespace-nowrap`} data-label="">
                {canCopy && (
                  <Button
                    variant="outline"
                    size="sm"
                    aria-label={`${name}: same as last gauge`}
                    title="Fill in the last gauge: nothing went in or out"
                    onClick={() => {
                      let next = withCell(own, saved, 'height', heightText(tank.previousHeight))
                      next = withCell(next, saved, 'waterInOil', tank.previousWaterInOil ? String(tank.previousWaterInOil) : '')
                      onChange({ ...edits, tanks: { ...edits.tanks, [tank.tankId]: next } })
                    }}
                  >
                    Same as {lastWasYesterday ? 'yesterday' : 'last gauge'}
                  </Button>
                )}
              </td>
            </tr>
          )
        })}
      </tbody>
    </table>
  )
}

function previousDay(isoDate: string): string {
  return new Date(Date.parse(`${isoDate}T00:00:00Z`) - 86400000).toISOString().slice(0, 10)
}

export function MeterRows({ sheet, edits, problems, canChange, onChange }: RowsProps) {
  return (
    <table className="w-full text-sm max-md:block">
      <thead className="max-md:hidden">
        <tr className="border-b border-slate-200">
          <th className={thClass}>Meter</th>
          <th className={thClass}>Last reading</th>
          <th className={`${thClass} w-40`}>Today&apos;s reading</th>
          <th className={`${thClass} w-28`}>Adjustment</th>
          <th className={`${thClass} text-right`}>Volume</th>
          <th className={thClass}>Comment</th>
        </tr>
      </thead>
      <tbody className="max-md:block">
        {sheet.meters.map((meter) => {
          const row = `meter:${meter.meterId}`
          const saved = savedMeter(meter)
          const cells = meterCells(sheet, edits, meter)
          const own = edits.meters[meter.meterId] ?? {}
          const set = (name: keyof typeof cells) => (value: string) =>
            onChange({ ...edits, meters: { ...edits.meters, [meter.meterId]: withCell(own, saved, name, value) } })
          const typed = typedMeterCents(meter, cells, sheet.date)
          const unit = meter.product === 3 ? 'MCF' : meter.product === 4 ? '' : 'bbl'
          const counts = meter.counts === 1 ? 'counted' : meter.counts === 2 ? 'deducted' : 'not counted'
          return (
            <tr key={meter.meterId} className={rowClass} aria-label={meter.name}>
              <td className={`${tdClass} whitespace-nowrap`} data-label="Meter">
                <span className="font-semibold">{meter.name}</span>{' '}
                <span className="text-slate-500">
                  {['', 'Oil', 'Water', 'Gas', 'Other'][meter.product]} · {counts}
                  {!meter.isActive && ' · inactive'}
                </span>
              </td>
              <td className={`${tdClass} whitespace-nowrap tabular-nums`} data-label="Last reading">
                {meter.previousReading === null || meter.previousDate === null ? (
                  <span className="text-slate-400">none</span>
                ) : (
                  <>
                    {plain(meter.previousReading)} <span className="text-slate-500">on {dayText(meter.previousDate)}</span>
                  </>
                )}
              </td>
              <td className={tdClass} data-label="Today's reading">
                <div className="w-full">
                  <Cell
                    label={`${meter.name} reading`}
                    numeric
                    value={cells.reading}
                    changed={'reading' in own}
                    problem={problemOf(problems, row, 'reading')}
                    readOnly={!canChange}
                    onChange={set('reading')}
                  />
                  {problemOf(problems, row, 'reading') && <Hint bad>{problemOf(problems, row, 'reading')}</Hint>}
                  {!problemOf(problems, row, 'reading') && cells.reading.trim() === '' && saved.reading !== '' && (
                    <Hint>was {plain(Number(saved.reading))} · this entry will be removed</Hint>
                  )}
                </div>
              </td>
              <td className={tdClass} data-label="Adjustment">
                <div className="w-full">
                  <Cell
                    label={`${meter.name} adjustment`}
                    numeric
                    value={cells.adjustment}
                    changed={'adjustment' in own}
                    problem={problemOf(problems, row, 'adjustment')}
                    readOnly={!canChange}
                    onChange={set('adjustment')}
                  />
                  {problemOf(problems, row, 'adjustment') && <Hint bad>{problemOf(problems, row, 'adjustment')}</Hint>}
                </div>
              </td>
              <td className={`${tdClass} text-right whitespace-nowrap tabular-nums max-md:text-left`} data-label="Volume">
                {typed !== null ? (
                  `${plain(typed / 100)} ${unit}`
                ) : meter.volume !== null && cells.reading.trim() === '' && meter.reading === null ? (
                  <>
                    {plain(meter.volume)} {unit}
                    {meter.isEstimated && <Est />}
                  </>
                ) : (
                  <span className="text-slate-400">—</span>
                )}
              </td>
              <td className={tdClass} data-label="Comment">
                <Cell label={`${meter.name} comment`} maxLength={2000} value={cells.comments} changed={'comments' in own} readOnly={!canChange} onChange={set('comments')} />
              </td>
            </tr>
          )
        })}
      </tbody>
    </table>
  )
}

const selectClass = 'block h-9 w-full rounded-md border border-slate-300 bg-white px-2 text-sm shadow-sm disabled:bg-slate-50'

function Field({ label, children, className }: { label: string; children: ReactNode; className?: string }) {
  return (
    <div className={className}>
      <span aria-hidden className="mb-0.5 block text-xs font-medium text-slate-600">
        {label}
      </span>
      {children}
    </div>
  )
}

let nextKey = 1

export function TicketRows({ sheet, edits, problems, canChange, onChange }: RowsProps) {
  const rows = ticketRows(sheet, edits)
  const haulable = sheet.tanks.filter((x) => x.isActive || rows.some((r) => r.cells.tankId === x.tankId))

  function setCell(row: (typeof rows)[number], name: keyof TicketCells, value: string) {
    if (row.id) {
      const saved = savedTicket(sheet.tickets.find((x) => x.id === row.id)!)
      onChange({ ...edits, tickets: { ...edits.tickets, [row.id]: withCell(edits.tickets[row.id] ?? {}, saved, name, value) } })
    } else {
      onChange({ ...edits, added: edits.added.map((x) => (x.key === row.key ? { ...x, cells: { ...x.cells, [name]: value } } : x)) })
    }
  }

  function remove(row: (typeof rows)[number]) {
    if (row.id) {
      const { [row.id]: _dropped, ...rest } = edits.tickets
      void _dropped
      onChange({ ...edits, tickets: rest, removed: [...edits.removed, row.id] })
    } else {
      onChange({ ...edits, added: edits.added.filter((x) => x.key !== row.key) })
    }
  }

  return (
    <div>
      {rows.length === 0 && edits.removed.length === 0 && <p className="mb-3 text-sm text-slate-600">No loads hauled this day.</p>}
      <ul className="space-y-3">
        {rows.map((row, index) => {
          const name = `Ticket ${index + 1}`
          const key = `ticket:${row.key}`
          const cells = row.cells
          const own: Partial<TicketCells> = row.id ? (edits.tickets[row.id] ?? {}) : cells
          const changed = (field: keyof TicketCells) => (row.id ? field in own : cells[field] !== '')
          const cell = (field: keyof TicketCells, label: string, extra: Partial<CellProps> = {}) => (
            <>
              <Cell
                label={`${name} ${label}`}
                value={cells[field]}
                changed={changed(field)}
                problem={problemOf(problems, key, field)}
                readOnly={!canChange}
                onChange={(value) => setCell(row, field, value)}
                {...extra}
              />
              {problemOf(problems, key, field) && <Hint bad>{problemOf(problems, key, field)}</Hint>}
            </>
          )
          const total = typedTicketCents(sheet, cells)
          const byBarrels = cells.barrels.trim() !== ''
          const byGauges = cells.opening.trim() !== '' || cells.closing.trim() !== ''
          return (
            <li key={row.key} aria-label={name} className="rounded-lg border border-slate-200 p-3">
              <div className="grid grid-cols-2 gap-x-3 gap-y-2 sm:grid-cols-4 lg:grid-cols-8">
                <Field label="Tank">
                  <select
                    aria-label={`${name} tank`}
                    className={selectClass}
                    disabled={!canChange}
                    value={cells.tankId}
                    onChange={(e) => setCell(row, 'tankId', e.target.value)}
                  >
                    {haulable.map((x) => (
                      <option key={x.tankId} value={x.tankId}>
                        {x.name}
                      </option>
                    ))}
                  </select>
                </Field>
                <Field label="Ticket no.">{cell('ticketNumber', 'number', { maxLength: 32 })}</Field>
                <Field label="Opening">
                  {cell('opening', 'opening', { inputMode: 'decimal', disabled: canChange && byBarrels })}
                  {!problemOf(problems, key, 'opening') && parseHeight(cells.opening) !== null && <Hint>{formatHeight(parseHeight(cells.opening)!)}</Hint>}
                </Field>
                <Field label="Closing">
                  {cell('closing', 'closing', { inputMode: 'decimal', disabled: canChange && byBarrels })}
                  {!problemOf(problems, key, 'closing') && parseHeight(cells.closing) !== null && <Hint>{formatHeight(parseHeight(cells.closing)!)}</Hint>}
                </Field>
                <Field label="or Barrels">{cell('barrels', 'barrels', { numeric: true, disabled: canChange && byGauges })}</Field>
                <Field label="Counts as">
                  <p className="flex h-9 items-center text-sm font-semibold tabular-nums" aria-label={`${name} counts as`}>
                    {total === null ? <span className="font-normal text-slate-400">—</span> : `${barrels(total / 100)} bbl`}
                  </p>
                </Field>
                <Field label="Hauled by">
                  <select
                    aria-label={`${name} hauled by`}
                    className={selectClass}
                    disabled={!canChange}
                    value={cells.purchaserTransporterId}
                    onChange={(e) => setCell(row, 'purchaserTransporterId', e.target.value)}
                  >
                    <option value="">—</option>
                    {sheet.purchasersTransporters.filter((x) => x.isActive || x.id === cells.purchaserTransporterId).map((x) => (
                      <option key={x.id} value={x.id}>
                        {x.name}
                      </option>
                    ))}
                  </select>
                </Field>
                <Field label="Disposition">
                  <select
                    aria-label={`${name} disposition`}
                    className={selectClass}
                    disabled={!canChange}
                    value={cells.dispositionId}
                    onChange={(e) => setCell(row, 'dispositionId', e.target.value)}
                  >
                    <option value="">—</option>
                    {sheet.dispositions.filter((x) => x.isActive || x.id === cells.dispositionId).map((x) => (
                      <option key={x.id} value={x.id}>
                        {x.name}
                      </option>
                    ))}
                  </select>
                </Field>
                <Field label="BS&W %">{cell('bsAndW', 'BS&W', { numeric: true })}</Field>
                <Field label="Gravity">{cell('gravity', 'gravity', { numeric: true })}</Field>
                <Field label="Temp °F">{cell('temperature', 'temperature', { numeric: true })}</Field>
                <Field label="Seal off">{cell('sealOff', 'seal off', { maxLength: 32 })}</Field>
                <Field label="Seal on">{cell('sealOn', 'seal on', { maxLength: 32 })}</Field>
                <Field label="Time">{cell('time', 'time', { type: 'time' })}</Field>
                <Field label="Comment" className="col-span-2">
                  {cell('comments', 'comment', { maxLength: 2000 })}
                </Field>
              </div>
              {canChange && (
                <div className="mt-2 text-right">
                  <Button variant="outline" size="sm" aria-label={`Remove ${name.toLowerCase()}`} onClick={() => remove(row)}>
                    Remove
                  </Button>
                </div>
              )}
            </li>
          )
        })}
      </ul>
      {edits.removed.length > 0 && (
        <p className="mt-3 text-sm text-slate-600">
          {edits.removed.length === 1 ? '1 saved ticket' : `${edits.removed.length} saved tickets`} will be removed when the sheet is saved.{' '}
          {canChange && (
            <button type="button" className="text-brand-700 underline" onClick={() => onChange({ ...edits, removed: [] })}>
              Keep {edits.removed.length === 1 ? 'it' : 'them'}
            </button>
          )}
        </p>
      )}
      {canChange && haulable.length > 0 && (
        <div className="mt-3 flex flex-wrap items-center gap-3">
          <Button
            variant="outline"
            size="sm"
            onClick={() => onChange({ ...edits, added: [...edits.added, { key: `new-${nextKey++}`, cells: newTicket(haulable[0].tankId, sheet) }] })}
          >
            Add a run ticket
          </Button>
          <span className="text-xs text-slate-500">Give opening and closing gauges, or type the barrels.</span>
        </div>
      )}
    </div>
  )
}

export function DirectRow({ sheet, edits, problems, canChange, onChange }: RowsProps) {
  const saved = savedDirect(sheet)
  const cells = directCells(sheet, edits)
  const set = (name: keyof typeof cells) => (value: string) => onChange({ ...edits, direct: withCell(edits.direct, saved, name, value) })
  const field = (name: 'oil' | 'water' | 'gas', label: string) => (
    <Field label={label}>
      <Cell
        label={`Direct ${name}`}
        numeric
        value={cells[name]}
        changed={name in edits.direct}
        problem={problemOf(problems, 'direct', name)}
        readOnly={!canChange}
        onChange={set(name)}
      />
      {problemOf(problems, 'direct', name) && <Hint bad>{problemOf(problems, 'direct', name)}</Hint>}
    </Field>
  )
  return (
    <div>
      <div className="grid grid-cols-3 gap-3 md:grid-cols-[8rem_8rem_8rem_1fr]">
        {field('oil', 'Oil (bbl)')}
        {field('water', 'Water (bbl)')}
        {field('gas', 'Gas (MCF)')}
        <Field label="Comment" className="max-md:col-span-3">
          <Cell label="Direct comment" maxLength={2000} value={cells.comments} changed={'comments' in edits.direct} readOnly={!canChange} onChange={set('comments')} />
        </Field>
      </div>
      <p className="mt-1 text-xs text-slate-500">
        {sheet.tanks.length === 0 && sheet.meters.length === 0
          ? 'The battery has no tanks or meters: type what it made for the day.'
          : 'A correction on top of the tanks and meters. May be negative.'}
      </p>
    </div>
  )
}
