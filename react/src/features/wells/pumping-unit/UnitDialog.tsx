import { useId, useState } from 'react'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { SelectField, TextField } from '@/components/ui/form-fields'
import { Input } from '@/components/ui/input'
import { numberOrNull, textOrNull, todayIso } from '../format'
import { RecordDialog } from '../detail/RecordDialog'
import { useDeleteUnit, usePumpingUnitSuggestions, useSaveUnit, type PumpingUnit, type UnitFields } from './api'
import { counterbalanceLabels, expectedSpm, fig, motorKindLabels, parseStrokes, ratings, rotationLabels, weightPositions } from './format'

interface Props {
  wellId: string
  completionId: string
  completionName: string
  /** The unit being changed; none when one is being added. */
  unit?: PumpingUnit
  /** What a new unit starts from: the motor and drive of the one just taken off, and the day after. */
  start?: Partial<UnitFields>
  onClose: () => void
}

const decimal = { inputMode: 'decimal' } as const
const whole = { inputMode: 'numeric' } as const
const plain = (value: number | null | undefined) => (value === null || value === undefined ? '' : String(value))
const fields = ['setOn', 'takenOff', 'strokes', 'strokeInUse', 'yearBuilt']

/** The nameplate, typed once: the unit, its motor and drive, and its counterweights. */
export function UnitDialog({ wellId, completionId, completionName, unit, start, onClose }: Props) {
  const from: Partial<UnitFields> = unit ?? start ?? {}
  const [form, setForm] = useState({
    setOn: from.setOn ?? todayIso(),
    takenOff: from.takenOff ?? '',
    maker: from.maker ?? '',
    type: from.type ?? '',
    designation: from.designation ?? '',
    peakTorque: plain(from.peakTorque),
    structureRating: plain(from.structureRating),
    maxStroke: plain(from.maxStroke),
    strokes: (from.strokes ?? []).join(', '),
    strokeInUse: plain(from.strokeInUse),
    gearRatio: plain(from.gearRatio),
    rotation: plain(from.rotation),
    counterbalance: plain(from.counterbalance),
    serialNumber: from.serialNumber ?? '',
    gearboxSerial: from.gearboxSerial ?? '',
    yearBuilt: plain(from.yearBuilt),
    motorKind: plain(from.motorKind),
    motorMaker: from.motorMaker ?? '',
    horsepower: plain(from.horsepower),
    motorRpm: plain(from.motorRpm),
    motorFrame: from.motorFrame ?? '',
    motorSerial: from.motorSerial ?? '',
    motorSheave: plain(from.motorSheave),
    unitSheave: plain(from.unitSheave),
    beltCount: plain(from.beltCount),
    beltSize: from.beltSize ?? '',
    comments: from.comments ?? '',
  })
  const [weights, setWeights] = useState(
    weightPositions.map((_, index) => {
      const weight = from.counterweights?.[index]
      return { main: weight?.main ?? '', auxiliary: weight?.auxiliary ?? '', fromEnd: plain(weight?.fromEnd) }
    }),
  )
  const [deleting, setDeleting] = useState(false)
  const save = useSaveUnit(wellId)
  const remove = useDeleteUnit(wellId)
  const suggestions = usePumpingUnitSuggestions().data
  const lists = useId()
  const set = (name: keyof typeof form) => (value: string) => setForm((current) => ({ ...current, [name]: value }))
  const setWeight = (index: number, name: 'main' | 'auxiliary' | 'fromEnd', value: string) =>
    setWeights((current) => current.map((x, i) => (i === index ? { ...x, [name]: value } : x)))

  const offered = parseStrokes(form.strokes)
  const expected = expectedSpm(numberOrNull(form.motorRpm), numberOrNull(form.motorSheave), numberOrNull(form.unitSheave), numberOrNull(form.gearRatio))

  /** A designation written the usual way fills the three ratings that are still empty, as saving it would. */
  function fillRatings() {
    const found = ratings(form.designation)
    if (found) {
      setForm((current) => ({
        ...current,
        peakTorque: current.peakTorque || String(found.torque),
        structureRating: current.structureRating || String(found.structure),
        maxStroke: current.maxStroke || String(found.stroke),
      }))
    }
  }

  function submit() {
    save.mutate(
      {
        id: unit?.id,
        completionId,
        setOn: form.setOn,
        takenOff: form.takenOff || null,
        maker: textOrNull(form.maker),
        type: textOrNull(form.type),
        designation: textOrNull(form.designation),
        peakTorque: numberOrNull(form.peakTorque),
        structureRating: numberOrNull(form.structureRating),
        maxStroke: numberOrNull(form.maxStroke),
        strokes: offered,
        strokeInUse: numberOrNull(form.strokeInUse),
        gearRatio: numberOrNull(form.gearRatio),
        rotation: numberOrNull(form.rotation),
        counterbalance: numberOrNull(form.counterbalance),
        serialNumber: textOrNull(form.serialNumber),
        gearboxSerial: textOrNull(form.gearboxSerial),
        yearBuilt: numberOrNull(form.yearBuilt),
        counterweights: weights.map((x) => ({ main: textOrNull(x.main), auxiliary: textOrNull(x.auxiliary), fromEnd: numberOrNull(x.fromEnd) })),
        motorKind: numberOrNull(form.motorKind),
        motorMaker: textOrNull(form.motorMaker),
        horsepower: numberOrNull(form.horsepower),
        motorRpm: numberOrNull(form.motorRpm),
        motorFrame: textOrNull(form.motorFrame),
        motorSerial: textOrNull(form.motorSerial),
        motorSheave: numberOrNull(form.motorSheave),
        unitSheave: numberOrNull(form.unitSheave),
        beltCount: numberOrNull(form.beltCount),
        beltSize: textOrNull(form.beltSize),
        comments: textOrNull(form.comments),
      },
      { onSuccess: onClose },
    )
  }

  if (deleting && unit) {
    const count = unit.inspections.length
    return (
      <ConfirmDialog
        title="Delete this pumping unit?"
        description={
          count === 0
            ? 'The unit is removed from the well. To record that it left the well, take it off instead.'
            : `Its ${count} ${count === 1 ? 'inspection is' : 'inspections are'} deleted with it. To record that it left the well, take it off instead.`
        }
        confirmLabel="Delete unit"
        error={remove.error}
        busy={remove.isPending}
        onConfirm={() => remove.mutate(unit.id, { onSuccess: onClose })}
        onClose={() => setDeleting(false)}
      />
    )
  }

  const options = (labels: Record<number, string>) =>
    Object.entries(labels).map(([value, label]) => (
      <option key={value} value={value}>
        {label}
      </option>
    ))
  const datalist = (name: string, values: string[] | undefined) => (
    <datalist id={`${lists}-${name}`}>
      {(values ?? []).map((x) => (
        <option key={x} value={x} />
      ))}
    </datalist>
  )

  return (
    <RecordDialog
      title={unit ? 'Edit pumping unit' : 'Add a pumping unit'}
      description={completionName}
      error={save.error}
      fields={fields}
      busy={save.isPending}
      wide
      onClose={onClose}
      onSubmit={submit}
    >
      <div className="grid grid-cols-2 gap-4">
        <TextField id="unit-set-on" label="Set on" type="date" required max={todayIso()} value={form.setOn} onChange={set('setOn')} error={save.error} field="setOn" />
        <TextField id="unit-taken-off" label="Taken off" type="date" value={form.takenOff} onChange={set('takenOff')} error={save.error} field="takenOff" help="Empty while it stands." />
      </div>
      <div className="grid grid-cols-3 gap-4">
        <TextField id="unit-maker" label="Maker" maxLength={60} list={`${lists}-makers`} value={form.maker} onChange={set('maker')} />
        <TextField id="unit-type" label="Type" maxLength={60} list={`${lists}-types`} value={form.type} onChange={set('type')} />
        <TextField
          id="unit-designation"
          label="Designation"
          maxLength={40}
          value={form.designation}
          onChange={set('designation')}
          onBlur={fillRatings}
          help="As on the nameplate. Fills the three ratings when they are empty."
        />
      </div>
      {datalist('makers', suggestions?.makers)}
      {datalist('types', suggestions?.types)}
      {datalist('motor-makers', suggestions?.motorMakers)}
      <div className="grid grid-cols-3 gap-4">
        <TextField id="unit-torque" label="Peak torque (thousand in-lb)" {...decimal} value={form.peakTorque} onChange={set('peakTorque')} />
        <TextField id="unit-structure" label="Structure (hundred lb)" {...decimal} value={form.structureRating} onChange={set('structureRating')} />
        <TextField id="unit-max-stroke" label="Maximum stroke (in)" {...decimal} value={form.maxStroke} onChange={set('maxStroke')} />
      </div>
      <div className="grid grid-cols-2 gap-4">
        <TextField
          id="unit-strokes"
          label="Stroke lengths offered (in)"
          value={form.strokes}
          onChange={set('strokes')}
          error={save.error}
          field="strokes"
          help="Up to six, apart by commas."
        />
        {offered.length === 0 ? (
          <TextField id="unit-stroke" label="Stroke in use (in)" {...decimal} value={form.strokeInUse} onChange={set('strokeInUse')} error={save.error} field="strokeInUse" />
        ) : (
          <SelectField id="unit-stroke" label="Stroke in use (in)" value={form.strokeInUse} onChange={set('strokeInUse')} empty="" error={save.error} field="strokeInUse">
            {offered.map((x) => (
              <option key={x} value={x}>
                {fig(x)}
              </option>
            ))}
            {form.strokeInUse !== '' && !offered.includes(Number(form.strokeInUse)) && <option value={form.strokeInUse}>{form.strokeInUse} (not offered)</option>}
          </SelectField>
        )}
      </div>
      <div className="grid grid-cols-3 gap-4">
        <TextField id="unit-ratio" label="Gear ratio" {...decimal} value={form.gearRatio} onChange={set('gearRatio')} />
        <SelectField id="unit-rotation" label="Rotation" value={form.rotation} onChange={set('rotation')} empty="" help="As seen with the wellhead to the right.">
          {options(rotationLabels)}
        </SelectField>
        <SelectField id="unit-balance" label="Counterbalance" value={form.counterbalance} onChange={set('counterbalance')} empty="">
          {options(counterbalanceLabels)}
        </SelectField>
      </div>
      <div className="grid grid-cols-3 gap-4">
        <TextField id="unit-serial" label="Serial no." maxLength={40} value={form.serialNumber} onChange={set('serialNumber')} />
        <TextField id="unit-gearbox" label="Gearbox serial" maxLength={40} value={form.gearboxSerial} onChange={set('gearboxSerial')} />
        <TextField id="unit-year" label="Year built" {...whole} value={form.yearBuilt} onChange={set('yearBuilt')} error={save.error} field="yearBuilt" />
      </div>

      <h3 className="pt-2 text-sm font-semibold text-slate-900">Motor and drive</h3>
      <div className="grid grid-cols-3 gap-4">
        <SelectField id="unit-motor-kind" label="Motor kind" value={form.motorKind} onChange={set('motorKind')} empty="">
          {options(motorKindLabels)}
        </SelectField>
        <TextField id="unit-motor-maker" label="Motor maker" maxLength={60} list={`${lists}-motor-makers`} value={form.motorMaker} onChange={set('motorMaker')} />
        <TextField id="unit-hp" label="Horsepower" {...decimal} value={form.horsepower} onChange={set('horsepower')} />
      </div>
      <div className="grid grid-cols-3 gap-4">
        <TextField id="unit-rpm" label="Speed (rpm)" {...decimal} value={form.motorRpm} onChange={set('motorRpm')} />
        <TextField id="unit-frame" label="Frame" maxLength={40} value={form.motorFrame} onChange={set('motorFrame')} />
        <TextField id="unit-motor-serial" label="Motor serial no." maxLength={40} value={form.motorSerial} onChange={set('motorSerial')} />
      </div>
      <div className="grid grid-cols-3 gap-4">
        <TextField id="unit-motor-sheave" label="Motor sheave (in)" {...decimal} value={form.motorSheave} onChange={set('motorSheave')} />
        <TextField id="unit-unit-sheave" label="Unit sheave (in)" {...decimal} value={form.unitSheave} onChange={set('unitSheave')} />
        <TextField id="unit-belts" label="Belts" {...whole} value={form.beltCount} onChange={set('beltCount')} />
      </div>
      <div className="grid grid-cols-2 gap-4">
        <TextField id="unit-belt-size" label="Belt size" maxLength={40} value={form.beltSize} onChange={set('beltSize')} />
        <div>
          <p className="text-sm font-medium text-slate-700">Expected speed</p>
          {expected === null ? (
            <p className="mt-2 text-sm text-slate-500">Needs the motor speed, both sheaves and the gear ratio.</p>
          ) : (
            <p className="mt-2 text-sm font-semibold tabular-nums">{fig(expected)} spm</p>
          )}
          <p className="mt-1 text-xs text-slate-500">Worked out as you type. Not stored.</p>
        </div>
      </div>

      <h3 className="pt-2 text-sm font-semibold text-slate-900">Counterweights</h3>
      <table className="w-full text-sm">
        <thead>
          <tr className="text-left text-xs text-slate-600">
            <th scope="col" className="py-1 pr-2 font-medium">Position</th>
            <th scope="col" className="py-1 pr-2 font-medium">Main</th>
            <th scope="col" className="py-1 pr-2 font-medium">Auxiliary</th>
            <th scope="col" className="py-1 font-medium">From end (in)</th>
          </tr>
        </thead>
        <tbody>
          {weightPositions.map((position, index) => (
            <tr key={position}>
              <th scope="row" className="whitespace-nowrap py-1 pr-2 text-left font-normal">{position}</th>
              <td className="py-1 pr-2">
                <Input aria-label={`${position}: main`} maxLength={40} value={weights[index].main} onChange={(e) => setWeight(index, 'main', e.target.value)} />
              </td>
              <td className="py-1 pr-2">
                <Input aria-label={`${position}: auxiliary`} maxLength={40} value={weights[index].auxiliary} onChange={(e) => setWeight(index, 'auxiliary', e.target.value)} />
              </td>
              <td className="py-1">
                <Input aria-label={`${position}: from end (in)`} {...decimal} value={weights[index].fromEnd} onChange={(e) => setWeight(index, 'fromEnd', e.target.value)} />
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      <TextField id="unit-comments" label="Comments" maxLength={1000} value={form.comments} onChange={set('comments')} />
      {unit && (
        <div>
          <Button variant="outline" size="sm" onClick={() => setDeleting(true)}>
            Delete this unit
          </Button>
        </div>
      )}
    </RecordDialog>
  )
}
