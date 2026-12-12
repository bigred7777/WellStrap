import { useState } from 'react'
import { SelectField, TextField } from '@/components/ui/form-fields'
import { useDrillingOperations } from '@/features/setup/drillingOperations'
import { tenantZone, zoneLabel } from '@/lib/tenantTime'
import { numeric, RecordDialog } from '../../detail/RecordDialog'
import { numberOrNull, textOrNull } from '../../format'
import { useSaveDayFigures, useSaveLine, useSaveRun, type BitRun, type DrillingDayPage, type TimeLine } from './api'
import { clock, fromField, lineInWords, logHours, toField, typed } from './format'

const textarea = 'w-full rounded-md border border-slate-300 px-3 py-2 text-sm shadow-sm focus:outline-2 focus:outline-offset-1 focus:outline-brand-600'

/** The day's figures and its mud check. The date, hours and summary are the event day's, changed on the job's page. */
export function DrillingDayDialog({ day, onClose }: { day: DrillingDayPage; onClose: () => void }) {
  const zone = zoneLabel(tenantZone())
  const [startTime, setStartTime] = useState(toField(day.startTime))
  const [depth, setDepth] = useState(typed(day.depth))
  const [tvd, setTvd] = useState(typed(day.trueVerticalDepth))
  const [presentOperations, setPresentOperations] = useState(day.presentOperations ?? '')
  const [mudType, setMudType] = useState(day.mudType ?? '')
  const [mudWeight, setMudWeight] = useState(typed(day.mudWeight))
  const [viscosity, setViscosity] = useState(typed(day.viscosity))
  const [plasticViscosity, setPlasticViscosity] = useState(typed(day.plasticViscosity))
  const [yieldPoint, setYieldPoint] = useState(typed(day.yieldPoint))
  const [waterLoss, setWaterLoss] = useState(typed(day.waterLoss))
  const [chlorides, setChlorides] = useState(typed(day.chlorides))
  const [solids, setSolids] = useState(typed(day.solids))
  const [comments, setComments] = useState(day.comments ?? '')
  const save = useSaveDayFigures(day.eventId, day.dayId)

  return (
    <RecordDialog
      title={`Edit report ${day.number}`}
      description="How deep the hole was at the end of the day, what the rig was doing, and the mud check."
      error={save.error}
      fields={[]}
      busy={save.isPending}
      wide
      onClose={onClose}
      onSubmit={() =>
        save.mutate(
          {
            startTime: fromField(startTime), depth: numberOrNull(depth), trueVerticalDepth: numberOrNull(tvd), presentOperations: textOrNull(presentOperations),
            mudType: textOrNull(mudType), mudWeight: numberOrNull(mudWeight), viscosity: numberOrNull(viscosity), plasticViscosity: numberOrNull(plasticViscosity),
            yieldPoint: numberOrNull(yieldPoint), waterLoss: numberOrNull(waterLoss), chlorides: numberOrNull(chlorides), solids: numberOrNull(solids),
            comments: textOrNull(comments),
          },
          { onSuccess: onClose },
        )
      }
    >
      <div className="grid grid-cols-3 gap-4">
        <TextField
          id="drilling-start" label="Day starts" type="time" step={900} required value={startTime} onChange={setStartTime}
          help={['The time log counts from here. Lines keep their clock times when it moves.', zone && `${zone}.`].filter(Boolean).join(' ')}
        />
        <TextField id="drilling-depth" label="Depth (ft)" {...numeric} value={depth} onChange={setDepth} />
        <TextField id="drilling-tvd" label="True vertical depth (ft)" {...numeric} value={tvd} onChange={setTvd} />
      </div>
      <TextField id="drilling-present" label="Present operations" maxLength={255} value={presentOperations} onChange={setPresentOperations} />
      <div className="grid grid-cols-4 gap-4">
        <TextField id="mud-type" label="Mud type" maxLength={40} value={mudType} onChange={setMudType} />
        <TextField id="mud-weight" label="Mud weight (lb/gal)" {...numeric} value={mudWeight} onChange={setMudWeight} />
        <TextField id="mud-viscosity" label="Viscosity (s/qt)" {...numeric} value={viscosity} onChange={setViscosity} />
        <TextField id="mud-pv" label="Plastic viscosity" {...numeric} value={plasticViscosity} onChange={setPlasticViscosity} />
      </div>
      <div className="grid grid-cols-4 gap-4">
        <TextField id="mud-yp" label="Yield point" {...numeric} value={yieldPoint} onChange={setYieldPoint} />
        <TextField id="mud-loss" label="Water loss (mL)" {...numeric} value={waterLoss} onChange={setWaterLoss} />
        <TextField id="mud-chlorides" label="Chlorides (mg/L)" {...numeric} value={chlorides} onChange={setChlorides} />
        <TextField id="mud-solids" label="Solids (%)" {...numeric} value={solids} onChange={setSolids} />
      </div>
      <div>
        <label htmlFor="drilling-comments" className="mb-1 block text-sm font-medium text-slate-700">
          Comments
        </label>
        <textarea id="drilling-comments" rows={3} maxLength={4000} value={comments} onChange={(e) => setComments(e.target.value)} className={textarea} />
      </div>
    </RecordDialog>
  )
}

/**
 * A line of the time log. Only when it ended is typed: it began when the line before it ended, and
 * the dialog says what the time means, the next day and the hours, before it is saved.
 */
export function TimeLineDialog({ day, line, onClose }: { day: DrillingDayPage; line?: TimeLine; onClose: () => void }) {
  const [to, setTo] = useState(toField(line?.to))
  const [operationId, setOperationId] = useState(line?.operationId ?? '')
  const [description, setDescription] = useState(line?.description ?? '')
  const [depth, setDepth] = useState(typed(line?.depth))
  const operations = useDrillingOperations().data ?? []
  const save = useSaveLine(day.eventId, day.dayId)

  // A new line follows the last; an edited one follows the line before it.
  const others = day.lines.filter((x) => x.id !== line?.id)
  const index = line ? day.lines.findIndex((x) => x.id === line.id) : day.lines.length
  const before = index > 0 ? day.lines[index - 1] : null
  const last = others.length > 0 ? others[others.length - 1] : null
  const meaning = lineInWords(day.startTime, line ? (before?.to ?? null) : (last?.to ?? null), to)

  return (
    <RecordDialog
      title={line ? 'Edit a line of the time log' : 'Add a line to the time log'}
      description={`Report ${day.number} · day starts ${clock(day.startTime)}${last ? ` · last line ends ${clock(last.to)}` : ''}`}
      error={save.error}
      fields={[]}
      busy={save.isPending}
      onClose={onClose}
      onSubmit={() =>
        save.mutate({ id: line?.id, to: fromField(to), operationId, description: textOrNull(description), depth: numberOrNull(depth) }, { onSuccess: onClose })
      }
    >
      <div className="grid grid-cols-2 gap-4">
        <div>
          <TextField id="line-to" label="To" type="time" step={900} required value={to} onChange={setTo} />
          {meaning && <p className="mt-1 text-xs text-slate-500">{`${meaning.nextDay ? 'Next day' : 'Same day'} · ${logHours(meaning.hours)} hours`}</p>}
        </div>
        <SelectField id="line-operation" label="Operation" required value={operationId} onChange={setOperationId} empty="">
          {operations
            .filter((x) => x.isActive || x.id === line?.operationId)
            .map((x) => (
              <option key={x.id} value={x.id}>
                {x.name}
              </option>
            ))}
          {/* The line's own operation, if the list has not answered or no longer holds it. */}
          {line && !operations.some((x) => x.id === line.operationId) && <option value={line.operationId}>{line.operationName}</option>}
        </SelectField>
      </div>
      <TextField id="line-description" label="Description" maxLength={255} value={description} onChange={setDescription} />
      <TextField id="line-depth" label="Depth (ft)" {...numeric} value={depth} onChange={setDepth} />
    </RecordDialog>
  )
}

/** What one bit did on the day. A bit has one line a day, so only bits without one are offered. */
export function BitRunDialog({ day, run, onClose }: { day: DrillingDayPage; run?: BitRun; onClose: () => void }) {
  const [bitId, setBitId] = useState(run?.bitId ?? '')
  const [hours, setHours] = useState(typed(run?.hours))
  const [feet, setFeet] = useState(typed(run?.feet))
  const [weightOnBit, setWeightOnBit] = useState(typed(run?.weightOnBit))
  const [rotaryRpm, setRotaryRpm] = useState(typed(run?.rotaryRpm))
  const [motorRpm, setMotorRpm] = useState(typed(run?.motorRpm))
  const save = useSaveRun(day.eventId, day.dayId)
  const taken = new Set(day.runs.filter((x) => x.id !== run?.id).map((x) => x.bitId))

  return (
    <RecordDialog
      title={run ? `Edit the run of bit ${run.bitNumber}` : 'Add a bit run'}
      description={`Report ${day.number}: what the bit did this day. Its hours and feet to date are added up from every day it ran.`}
      error={save.error}
      fields={[]}
      busy={save.isPending}
      onClose={onClose}
      onSubmit={() =>
        save.mutate(
          {
            id: run?.id, bitId, hours: numberOrNull(hours), feet: numberOrNull(feet), weightOnBit: numberOrNull(weightOnBit),
            rotaryRpm: numberOrNull(rotaryRpm), motorRpm: numberOrNull(motorRpm),
          },
          { onSuccess: onClose },
        )
      }
    >
      <SelectField id="run-bit" label="Bit" required value={bitId} onChange={setBitId} empty="">
        {day.bits
          .filter((x) => !taken.has(x.id))
          .map((x) => (
            <option key={x.id} value={x.id}>
              {x.label}
            </option>
          ))}
      </SelectField>
      <div className="grid grid-cols-2 gap-4">
        <TextField id="run-hours" label="Hours" {...numeric} max={24} value={hours} onChange={setHours} />
        <TextField id="run-feet" label="Feet" {...numeric} value={feet} onChange={setFeet} />
      </div>
      <div className="grid grid-cols-3 gap-4">
        <TextField id="run-wob" label="Weight on bit (klb)" {...numeric} value={weightOnBit} onChange={setWeightOnBit} />
        <TextField id="run-rotary" label="Rotary RPM" {...numeric} value={rotaryRpm} onChange={setRotaryRpm} />
        <TextField id="run-motor" label="Motor RPM" {...numeric} value={motorRpm} onChange={setMotorRpm} />
      </div>
    </RecordDialog>
  )
}
