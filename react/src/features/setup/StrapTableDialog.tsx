import { useMemo, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { useDeleteStrapTable, useSaveStrapTable, type Tank } from '@/features/gauging/api'
import { formatHeight } from '@/features/gauging/heights'
import { readStrapRows, writeStrapRows } from '@/features/gauging/strapRows'
import { formatDate } from '@/features/wells/format'
import { textAreaClass } from './EquipmentDialog'

interface Props {
  batteryId: string
  batteryName: string
  tank: Tank
  onClose: () => void
}

/**
 * A tank's strap tables. Rows are pasted or typed as text, read as they are typed and shown back,
 * and saved only when every row is good. A tank strapped again gets a new table from a new date.
 */
export function StrapTableDialog({ batteryId, batteryName, tank, onClose }: Props) {
  const tables = tank.strapTables
  const latest = tables[tables.length - 1]
  // The table being looked at, by its date; '' while a new one is being made.
  const [selected, setSelected] = useState(latest?.effectiveDate ?? '')
  const [effectiveDate, setEffectiveDate] = useState(latest?.effectiveDate ?? '')
  const [text, setText] = useState(latest ? writeStrapRows(latest.rows) : '')
  const save = useSaveStrapTable(batteryId, tank.id)
  const remove = useDeleteStrapTable(batteryId)

  const read = useMemo(() => readStrapRows(text), [text])
  const problems = read.filter((x) => x.problem !== null)
  const canSave = effectiveDate !== '' && read.length > 0 && problems.length === 0 && !save.isPending
  const shown = tables.find((x) => x.effectiveDate === selected)

  function choose(date: string) {
    const table = tables.find((x) => x.effectiveDate === date)
    setSelected(date)
    setEffectiveDate(date)
    setText(table ? writeStrapRows(table.rows) : '')
    save.reset()
    remove.reset()
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="max-w-5xl">
        <DialogHeader>
          <DialogTitle>Strap tables for tank {tank.name}</DialogTitle>
          <DialogDescription>
            {batteryName} · a tank strapped again gets a new table, and earlier days keep the old one
          </DialogDescription>
        </DialogHeader>
        {!tank.usesStrapTable && (
          <p className="mb-4 rounded-md border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-900">
            This tank is set to use its barrels per inch. Tick &quot;Use the strap table when one is in force&quot; on the tank for
            a table to count.
          </p>
        )}
        <div className="grid gap-6 md:grid-cols-[14rem_1fr_1fr]">
          <div>
            <Label>Tables</Label>
            {tables.length === 0 && <p className="text-sm text-slate-600">None yet.</p>}
            <ul className="space-y-1">
              {tables.map((table) => (
                <li key={table.id}>
                  <button
                    type="button"
                    aria-pressed={table.effectiveDate === selected}
                    className={`w-full rounded-md px-2 py-1.5 text-left text-sm ${table.effectiveDate === selected ? 'bg-brand-50 font-semibold text-brand-700' : 'hover:bg-slate-50'}`}
                    onClick={() => choose(table.effectiveDate)}
                  >
                    From {formatDate(table.effectiveDate)}
                    <span className="float-right font-normal text-slate-500">{table.rows.length === 1 ? '1 row' : `${table.rows.length} rows`}</span>
                  </button>
                </li>
              ))}
            </ul>
            <Button variant="outline" size="sm" className="mt-3" onClick={() => choose('')}>
              New table from a date
            </Button>
            <div className="mt-4">
              <Label htmlFor="strap-date">In force from</Label>
              <Input id="strap-date" type="date" required value={effectiveDate} onChange={(e) => setEffectiveDate(e.target.value)} />
              <p className="mt-1 text-xs text-slate-500">Saving recalculates this tank from that date, leaving closed days alone.</p>
            </div>
          </div>
          <div>
            <Label htmlFor="strap-rows">Paste rows from a spreadsheet, or type them</Label>
            <textarea
              id="strap-rows"
              rows={10}
              className={`${textAreaClass} font-mono text-xs`}
              value={text}
              onChange={(e) => setText(e.target.value)}
            />
            <p className="mt-1 text-xs text-slate-500">
              Three columns: height (feet-inches such as 12-6, or inches), barrels, barrels per inch. Tabs, commas or spaces.
            </p>
          </div>
          <div>
            <Label>As understood</Label>
            {read.length === 0 ? (
              <p className="text-sm text-slate-600">No rows yet.</p>
            ) : (
              <table className="w-full text-sm" aria-label="Rows as understood">
                <thead>
                  <tr className="border-b border-slate-200 text-left text-xs text-slate-600">
                    <th className="py-1 font-semibold">Height</th>
                    <th className="py-1 text-right font-semibold">Barrels</th>
                    <th className="py-1 text-right font-semibold">Barrels per inch</th>
                  </tr>
                </thead>
                <tbody>
                  {read.map((x) => (
                    <tr key={x.line} className={`border-b border-slate-100 ${x.problem ? 'bg-red-50 text-red-800' : ''}`}>
                      <td className="py-1">{x.row ? formatHeight(x.row.height) : '?'}</td>
                      <td className="py-1 text-right tabular-nums">{x.row ? x.row.barrels.toFixed(2) : ''}</td>
                      <td className="py-1 text-right tabular-nums">{x.row ? x.row.barrelsPerInch : ''}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
            {problems.map((x) => (
              <p key={x.line} role="alert" className="mt-1 text-sm text-red-700">
                {x.problem}
              </p>
            ))}
          </div>
        </div>
        <div className="mt-4">
          <ErrorMessage error={save.error ?? remove.error} />
        </div>
        <DialogFooter>
          {shown && (
            <Button
              variant="outline"
              className="mr-auto text-red-700"
              disabled={remove.isPending}
              onClick={() =>
                remove.mutate(shown.id, {
                  onSuccess: () => {
                    const left = tables.filter((x) => x.id !== shown.id)
                    const next = left[left.length - 1]
                    setSelected(next?.effectiveDate ?? '')
                    setEffectiveDate(next?.effectiveDate ?? '')
                    setText(next ? writeStrapRows(next.rows) : '')
                  },
                })
              }
            >
              Delete this table
            </Button>
          )}
          <Button variant="outline" onClick={onClose}>
            Close
          </Button>
          <Button
            disabled={!canSave}
            onClick={() =>
              save.mutate(
                { effectiveDate, rows: read.map((x) => x.row!) },
                { onSuccess: () => setSelected(effectiveDate) },
              )
            }
          >
            Save table
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
