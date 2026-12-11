import { useState } from 'react'
import { CheckField, TextField } from '@/components/ui/form-fields'
import { todayIso } from '../format'
import { RecordDialog } from '../detail/RecordDialog'
import { useTakeOffUnit, type PumpingUnit, type UnitFields } from './api'
import { unitName } from './format'

interface Props {
  wellId: string
  unit: PumpingUnit
  /** Called once the unit is off; with a start when a new unit is to be begun from this one's motor and drive. */
  onDone: (start?: Partial<UnitFields>) => void
  onClose: () => void
}

/** The day after a date, as YYYY-MM-DD. */
const nextDay = (isoDate: string) => new Date(Date.parse(`${isoDate}T00:00:00Z`) + 86_400_000).toISOString().slice(0, 10)

/** Records the day a unit left the well. It and its inspections are kept under Earlier units. */
export function TakeOffDialog({ wellId, unit, onDone, onClose }: Props) {
  const [takenOff, setTakenOff] = useState(todayIso())
  const [carry, setCarry] = useState(false)
  const takeOff = useTakeOffUnit(wellId)

  return (
    <RecordDialog
      title="Take off the pumping unit"
      description={`${unitName(unit)}. It and its inspections are kept under Earlier units.`}
      error={takeOff.error}
      fields={['takenOff']}
      busy={takeOff.isPending}
      submitLabel="Take off"
      onClose={onClose}
      onSubmit={() =>
        takeOff.mutate(
          { id: unit.id, takenOff },
          {
            onSuccess: () =>
              onDone(
                carry
                  ? {
                      setOn: nextDay(takenOff), motorKind: unit.motorKind, motorMaker: unit.motorMaker, horsepower: unit.horsepower, motorRpm: unit.motorRpm,
                      motorFrame: unit.motorFrame, motorSerial: unit.motorSerial, motorSheave: unit.motorSheave, beltCount: unit.beltCount, beltSize: unit.beltSize,
                    }
                  : undefined,
              ),
          },
        )
      }
    >
      <TextField id="take-off-date" label="Taken off" type="date" required min={unit.setOn} max={todayIso()} value={takenOff} onChange={setTakenOff} error={takeOff.error} field="takenOff" />
      <div>
        <CheckField label="Start a new unit from this one's motor and drive" checked={carry} onChange={setCarry} />
        <p className="mt-1 text-xs text-slate-500">For when only the unit was changed. The unit sheave belongs to the unit, so it is not carried.</p>
      </div>
    </RecordDialog>
  )
}
