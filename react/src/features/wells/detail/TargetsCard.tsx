import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { SelectField, TextField } from '@/components/ui/form-fields'
import { completionPart } from '@/features/gauging/testsApi'
import { usePermission } from '@/lib/permissions'
import { formatDate, numberOrNull, textOrNull } from '../format'
import { RecordDialog } from './RecordDialog'
import { TabState } from './Section'
import { cutBy, dayBefore, useDeleteTarget, useSaveTarget, useWellTargets, type Target } from './targets'

interface Props {
  wellId: string
  wellName: string
  completions: { completionId: string; name: string }[]
}

const th = 'px-2 py-2 text-left text-xs font-semibold text-slate-600'
const td = 'px-2 py-2 align-top'
const rate = (value: number | null) => (value === null ? '' : value.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 }))

/** What each completion of the well is expected to make per day, period by period, newest first. */
export function TargetsCard({ wellId, wellName, completions }: Props) {
  const canEdit = usePermission('WellStrap.Wells.Edit')
  const query = useWellTargets(wellId)
  const [open, setOpen] = useState<Target | 'new' | null>(null)
  const several = completions.length > 1
  const targets = query.data

  return (
    <section aria-label="Targets" className="rounded-xl border border-slate-200 bg-white p-4">
      <div className="mb-2 flex items-center gap-3">
        <h2 className="text-base font-semibold">Targets</h2>
        <span className="text-sm text-slate-500">per day, gross</span>
        {canEdit && targets && (
          <Button className="ml-auto" size="sm" variant="outline" onClick={() => setOpen('new')}>
            Add a target
          </Button>
        )}
      </div>

      {!targets && <TabState isPending={query.isPending} error={query.error} />}
      {targets?.length === 0 && (
        <p className="text-sm text-slate-600">
          No targets have been entered. A target is what the well is expected to make each day; its months are then set against it.
        </p>
      )}
      {targets && targets.length > 0 && (
        <table className="w-full text-sm">
          <thead>
            <tr className="border-b border-slate-200">
              {several && <th className={th}>Completion</th>}
              <th className={th}>From</th>
              <th className={th}>To</th>
              <th className={`${th} text-right`}>Oil (bbl)</th>
              <th className={`${th} text-right`}>Water (bbl)</th>
              <th className={`${th} text-right`}>Gas (MCF)</th>
              <th className={th}>Comment</th>
              {canEdit && <th className={`${th} text-right`}>Actions</th>}
            </tr>
          </thead>
          <tbody>
            {targets.map((x) => (
              <tr key={x.id} className="border-b border-slate-100">
                {several && <td className={td}>{completionPart(x.completionName)}</td>}
                <td className={`${td} whitespace-nowrap`}>{formatDate(x.from)}</td>
                <td className={`${td} whitespace-nowrap`}>{x.to === null ? <span className="text-slate-500">until changed</span> : formatDate(x.to)}</td>
                <td className={`${td} text-right tabular-nums`}>{rate(x.oil)}</td>
                <td className={`${td} text-right tabular-nums`}>{rate(x.water)}</td>
                <td className={`${td} text-right tabular-nums`}>{rate(x.gas)}</td>
                <td className={`${td} whitespace-pre-line`}>{x.comment ?? ''}</td>
                {canEdit && (
                  <td className={`${td} text-right`}>
                    <Button size="sm" variant="outline" aria-label={`Edit the target from ${formatDate(x.from)}`} onClick={() => setOpen(x)}>
                      Edit
                    </Button>
                  </td>
                )}
              </tr>
            ))}
          </tbody>
        </table>
      )}

      {open !== null && targets && (
        <TargetDialog
          key={open === 'new' ? 'new' : open.id}
          wellName={wellName}
          completions={completions}
          targets={targets}
          target={open === 'new' ? undefined : open}
          onClose={() => setOpen(null)}
        />
      )}
    </section>
  )
}

interface DialogProps {
  wellName: string
  completions: Props['completions']
  /** The well's targets as they are, to say which one a new target would end. */
  targets: Target[]
  /** The target being changed; left out to add one. */
  target?: Target
  onClose: () => void
}

function TargetDialog({ wellName, completions, targets, target, onClose }: DialogProps) {
  const text = (value: number | null | undefined) => (value == null ? '' : String(value))
  const [completionId, setCompletionId] = useState(target?.completionId ?? completions[0]?.completionId ?? '')
  const [from, setFrom] = useState(target?.from ?? '')
  const [to, setTo] = useState(target?.to ?? '')
  const [oil, setOil] = useState(text(target?.oil))
  const [water, setWater] = useState(text(target?.water))
  const [gas, setGas] = useState(text(target?.gas))
  const [comment, setComment] = useState(target?.comment ?? '')
  const [confirming, setConfirming] = useState(false)
  const save = useSaveTarget()
  const remove = useDeleteTarget()
  const number = { type: 'number', min: 0, max: 999999.99, step: 'any' } as const
  // Only a new target ends the one before it; an edit that reaches a neighbour is refused instead.
  const cut = target || !/^\d{4}-\d{2}-\d{2}$/.test(from) ? undefined : cutBy(targets, completionId, from)

  return (
    <RecordDialog
      title={`${target ? 'Edit target' : 'Add a target'} · ${wellName}`}
      description="What the well is expected to make each day, before interests. Leave the end empty for a target that runs until changed."
      error={save.error ?? remove.error}
      fields={[]}
      busy={save.isPending || remove.isPending}
      wide
      onClose={onClose}
      onSubmit={() =>
        save.mutate(
          { id: target?.id, completionId, from, to: textOrNull(to), oil: numberOrNull(oil), water: numberOrNull(water), gas: numberOrNull(gas), comment: textOrNull(comment) },
          { onSuccess: onClose },
        )
      }
    >
      {!target && completions.length > 1 && (
        <SelectField id="target-completion" label="Completion" required value={completionId} onChange={setCompletionId}>
          {completions.map((x) => (
            <option key={x.completionId} value={x.completionId}>
              {completionPart(x.name)}
            </option>
          ))}
        </SelectField>
      )}
      <div className="grid grid-cols-2 gap-4">
        <TextField id="target-from" label="From" type="date" required value={from} onChange={setFrom} />
        <TextField id="target-to" label="To (optional)" type="date" min={from || undefined} value={to} onChange={setTo} />
      </div>
      <div className="grid grid-cols-3 gap-4">
        <TextField id="target-oil" label="Oil (bbl/day)" {...number} value={oil} onChange={setOil} />
        <TextField id="target-water" label="Water (bbl/day)" {...number} value={water} onChange={setWater} />
        <TextField id="target-gas" label="Gas (MCF/day)" {...number} value={gas} onChange={setGas} />
      </div>
      <TextField id="target-comment" label="Comment" maxLength={2000} value={comment} onChange={setComment} />
      {cut && (
        <p className="text-sm text-slate-600">
          The target that started {formatDate(cut.from)} will end on {formatDate(dayBefore(from))}.
        </p>
      )}
      {target && (
        <div className="flex items-center gap-3">
          {!confirming ? (
            <Button variant="outline" size="sm" onClick={() => setConfirming(true)}>
              Delete this target
            </Button>
          ) : (
            <>
              <span className="text-sm text-slate-700">Delete this target? The days it covered will have none.</span>
              <Button variant="outline" size="sm" disabled={remove.isPending} onClick={() => remove.mutate(target.id, { onSuccess: onClose })}>
                Yes, delete it
              </Button>
              <Button variant="outline" size="sm" onClick={() => setConfirming(false)}>
                Keep it
              </Button>
            </>
          )}
        </div>
      )}
    </RecordDialog>
  )
}
