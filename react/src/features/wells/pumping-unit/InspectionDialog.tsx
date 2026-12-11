import { useId, useState } from 'react'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { CheckField, TextField } from '@/components/ui/form-fields'
import { cn } from '@/lib/utils'
import { formatDate, numberOrNull, textOrNull, todayIso } from '../format'
import { RecordDialog } from '../detail/RecordDialog'
import { useDeleteInspection, usePumpingUnitSuggestions, useSaveInspection, type Inspection, type PumpingUnit } from './api'
import { gradeLabels, partNames, runningLabels, unitName } from './format'

interface Props {
  wellId: string
  unit: PumpingUnit
  completionName: string
  inspection?: Inspection
  canDelete: boolean
  onClose: () => void
}

const decimal = { inputMode: 'decimal' } as const
const plain = (value: number | null | undefined) => (value === null || value === undefined ? '' : String(value))
/** The order the choices are offered in: the usual answer first, "not checked" last. */
const gradeOrder = [1, 2, 3, 0]
const tone: Record<number, string> = { 0: 'bg-slate-700 text-white', 1: 'bg-emerald-700 text-white', 2: 'bg-amber-600 text-white', 3: 'bg-red-700 text-white' }

/** A row of choices of which one is taken, as radio buttons drawn as a strip. */
function Choice({ label, name, value, options, onChange, tones }: {
  label: string
  name: string
  value: string
  options: [string, string][]
  onChange: (value: string) => void
  tones?: Record<string, string>
}) {
  return (
    <div role="radiogroup" aria-label={label} className="inline-flex overflow-hidden rounded-md border border-slate-300">
      {options.map(([key, text]) => (
        <label
          key={key}
          className={cn(
            'cursor-pointer border-r border-slate-300 px-2.5 py-1 text-xs last:border-r-0 has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-brand-500',
            value === key ? (tones?.[key] ?? 'bg-slate-800 text-white') : 'bg-white text-slate-600',
          )}
        >
          <input type="radio" className="sr-only" name={name} value={key} checked={value === key} onChange={() => onChange(key)} />
          {text}
        </label>
      ))}
    </div>
  )
}

/** A visit to a unit: what was measured, how it was running, and a grade for each part someone looked at. */
export function InspectionDialog({ wellId, unit, completionName, inspection, canDelete, onClose }: Props) {
  const [date, setDate] = useState(inspection?.date ?? todayIso())
  const [inspectedBy, setInspectedBy] = useState(inspection?.inspectedBy ?? '')
  const [company, setCompany] = useState(inspection?.company ?? '')
  const [spm, setSpm] = useState(plain(inspection?.strokesPerMinute))
  const [stroke, setStroke] = useState(plain(inspection?.strokeLength))
  const [running, setRunning] = useState(plain(inspection?.running))
  const [runTime, setRunTime] = useState(plain(inspection?.runTimePercent))
  const [grades, setGrades] = useState<number[]>(inspection?.grades ?? partNames.map(() => 0))
  const [oil, setOil] = useState(inspection?.gearOilNeedsChanging ?? false)
  const [comments, setComments] = useState(inspection?.comments ?? '')
  const [deleting, setDeleting] = useState(false)
  const save = useSaveInspection(wellId)
  const remove = useDeleteInspection(wellId)
  const suggestions = usePumpingUnitSuggestions().data
  const id = useId()

  if (deleting && inspection) {
    return (
      <ConfirmDialog
        title={`Delete the inspection of ${formatDate(inspection.date)}?`}
        description="It is removed from the unit's record. This cannot be undone from the screen."
        confirmLabel="Delete"
        error={remove.error}
        busy={remove.isPending}
        onConfirm={() => remove.mutate(inspection.id, { onSuccess: onClose })}
        onClose={() => setDeleting(false)}
      />
    )
  }

  return (
    <RecordDialog
      title={inspection ? 'Edit inspection' : 'Add an inspection'}
      description={`${unitName(unit)}, ${completionName}. A grade is what you saw; a part you did not look at stays Not checked.`}
      error={save.error}
      fields={['date', 'runTimePercent']}
      busy={save.isPending}
      wide
      onClose={onClose}
      onSubmit={() =>
        save.mutate(
          {
            id: inspection?.id,
            unitId: unit.id,
            date,
            inspectedBy: textOrNull(inspectedBy),
            company: textOrNull(company),
            strokesPerMinute: numberOrNull(spm),
            strokeLength: numberOrNull(stroke),
            running: numberOrNull(running),
            runTimePercent: numberOrNull(runTime),
            grades,
            gearOilNeedsChanging: oil,
            comments: textOrNull(comments),
          },
          { onSuccess: onClose },
        )
      }
    >
      <div className="grid grid-cols-3 gap-4">
        <TextField id="insp-date" label="Date" type="date" required min={unit.setOn} max={unit.takenOff ?? todayIso()} value={date} onChange={setDate} error={save.error} field="date" />
        <TextField id="insp-by" label="Inspected by" maxLength={60} list={`${id}-inspectors`} value={inspectedBy} onChange={setInspectedBy} />
        <TextField id="insp-company" label="Company" maxLength={60} list={`${id}-companies`} value={company} onChange={setCompany} />
      </div>
      <datalist id={`${id}-inspectors`}>{(suggestions?.inspectors ?? []).map((x) => <option key={x} value={x} />)}</datalist>
      <datalist id={`${id}-companies`}>{(suggestions?.companies ?? []).map((x) => <option key={x} value={x} />)}</datalist>
      <div className="grid grid-cols-3 gap-4">
        <TextField id="insp-spm" label="Strokes per minute" {...decimal} value={spm} onChange={setSpm} />
        <TextField id="insp-stroke" label="Stroke length (in)" {...decimal} value={stroke} onChange={setStroke} />
        <div>
          <p className="mb-1 text-sm font-medium text-slate-700">Running</p>
          <Choice label="Running" name={`${id}-running`} value={running} options={Object.entries(runningLabels)} onChange={setRunning} />
        </div>
      </div>
      <div className="grid grid-cols-2 items-end gap-4">
        <TextField id="insp-run-time" label="Run time (%)" {...decimal} value={runTime} onChange={setRunTime} error={save.error} field="runTimePercent" help="When on a timer or a controller." />
        <div className="pb-6">
          <CheckField label="Gear oil needs changing" checked={oil} onChange={setOil} />
        </div>
      </div>

      <div className="flex items-center justify-between pt-2">
        <h3 className="text-sm font-semibold text-slate-900">The twelve parts</h3>
        <Button variant="outline" size="sm" onClick={() => setGrades((current) => current.map((x) => (x === 0 ? 1 : x)))}>
          Mark the rest Good
        </Button>
      </div>
      <div className="grid grid-cols-[1fr_auto] items-center gap-x-4 gap-y-1.5 text-sm">
        {partNames.map((part, index) => (
          <div key={part} className="contents">
            <span>{part}</span>
            <Choice
              label={part}
              name={`${id}-part-${index}`}
              value={String(grades[index])}
              options={gradeOrder.map((x) => [String(x), gradeLabels[x]])}
              tones={Object.fromEntries(Object.entries(tone))}
              onChange={(value) => setGrades((current) => current.map((x, i) => (i === index ? Number(value) : x)))}
            />
          </div>
        ))}
      </div>
      <TextField id="insp-comments" label="Comments" maxLength={1000} value={comments} onChange={setComments} />
      {inspection && canDelete && (
        <div>
          <Button variant="outline" size="sm" onClick={() => setDeleting(true)}>
            Delete this inspection
          </Button>
        </div>
      )}
    </RecordDialog>
  )
}
