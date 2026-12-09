import { useState } from 'react'
import { CheckField, SelectField, TextField } from '@/components/ui/form-fields'
import { barrels } from '@/features/gauging/format'
import { completionPart, useSaveWellTest, type EntryCompletion, type WellTest } from '@/features/gauging/testsApi'
import { maxTestHours, testRates } from '@/features/gauging/testRates'
import { numberOrNull, textOrNull, todayIso } from '../format'
import { text } from './format'
import { numeric, RecordDialog } from './RecordDialog'

interface Props {
  completions: EntryCompletion[]
  test?: WellTest
  onClose: () => void
}

/**
 * Adds a well test or changes one. With test hours the three figures are what was measured in that
 * time and the rates are worked out; without, they are the daily rates as given.
 */
export function TestDialog({ completions, test, onClose }: Props) {
  const byVolume = test != null && test.testHours !== null
  const [completionId, setCompletionId] = useState(test?.completionId ?? (completions.find((x) => x.isOffered) ?? completions[0]).completionId)
  const [date, setDate] = useState(test?.date ?? todayIso())
  const [hours, setHours] = useState(text(test?.testHours))
  const [oil, setOil] = useState(text(byVolume ? test.oilVolume : test?.oilRate))
  const [water, setWater] = useState(text(byVolume ? test.waterVolume : test?.waterRate))
  const [gas, setGas] = useState(text(byVolume ? test.gasVolume : test?.gasRate))
  const [gasInjected, setGasInjected] = useState(text(test?.gasInjected))
  const [tubing, setTubing] = useState(text(test?.tubingPressure))
  const [casing, setCasing] = useState(text(test?.casingPressure))
  const [line, setLine] = useState(text(test?.linePressure))
  const [choke, setChoke] = useState(test?.choke ?? '')
  const [strokes, setStrokes] = useState(text(test?.strokesPerMinute))
  const [strokeLength, setStrokeLength] = useState(text(test?.strokeLength))
  const [useForAllocation, setUseForAllocation] = useState(test?.useForAllocation ?? true)
  const [comments, setComments] = useState(test?.comments ?? '')
  const save = useSaveWellTest()

  const hasHours = hours.trim() !== ''
  const rates = testRates(numberOrNull(hours), numberOrNull(oil), numberOrNull(water), numberOrNull(gas), numberOrNull(gasInjected))
  const liquid = hasHours ? 'bbl' : 'bbl/d'
  const rate = (typed: string, value: number | undefined, unit: string) =>
    rates && typed.trim() !== '' && value !== undefined ? `${barrels(value)} ${unit}` : undefined
  const netOfInjected = numberOrNull(gasInjected) ? ' net of gas injected' : ''
  const completion = completions.find((x) => x.completionId === completionId)

  return (
    <RecordDialog
      title={test ? 'Edit test' : 'Add a test'}
      description={completion?.name ?? ''}
      error={save.error}
      fields={['date', 'testHours', 'gasInjected']}
      busy={save.isPending}
      wide
      onClose={onClose}
      onSubmit={() =>
        save.mutate(
          {
            completionId,
            date,
            testHours: numberOrNull(hours),
            oil: numberOrNull(oil),
            water: numberOrNull(water),
            gas: numberOrNull(gas),
            gasInjected: numberOrNull(gasInjected),
            useForAllocation,
            tubingPressure: numberOrNull(tubing),
            casingPressure: numberOrNull(casing),
            linePressure: numberOrNull(line),
            choke: textOrNull(choke),
            strokesPerMinute: numberOrNull(strokes),
            strokeLength: numberOrNull(strokeLength),
            comments: textOrNull(comments),
          },
          { onSuccess: onClose },
        )
      }
    >
      {completions.length > 1 && (
        <SelectField id="test-completion" label="Completion" value={completionId} onChange={setCompletionId} disabled={test != null}>
          {completions.map((x) => (
            <option key={x.completionId} value={x.completionId}>
              {completionPart(x.name)}
            </option>
          ))}
        </SelectField>
      )}
      <div className="grid grid-cols-2 gap-4">
        <TextField
          id="test-date"
          label="Date"
          type="date"
          required
          max={todayIso()}
          disabled={test != null}
          help={test ? 'To move a test to another day, delete it and add it again.' : undefined}
          value={date}
          onChange={setDate}
          error={save.error}
          field="date"
        />
        <TextField
          id="test-hours"
          label="Test hours"
          {...numeric}
          max={maxTestHours}
          help="Empty when the rates are typed as given."
          value={hours}
          onChange={setHours}
          error={save.error}
          field="testHours"
        />
      </div>
      <div className="grid grid-cols-3 gap-4">
        <TextField id="test-oil" label={`Oil (${liquid})`} {...numeric} help={rate(oil, rates?.oil, 'bbl/d')} value={oil} onChange={setOil} />
        <TextField id="test-water" label={`Water (${liquid})`} {...numeric} help={rate(water, rates?.water, 'bbl/d')} value={water} onChange={setWater} />
        <TextField
          id="test-gas"
          label={hasHours ? 'Gas (MCF)' : 'Gas (MCF/d)'}
          {...numeric}
          help={rate(gas, rates?.gas, `MCF/d${netOfInjected}`)}
          value={gas}
          onChange={setGas}
        />
      </div>
      <div className="grid grid-cols-3 gap-4">
        <TextField
          id="test-gas-injected"
          label="Gas injected (MCF)"
          {...numeric}
          help="Lift gas put in during the test. Needs test hours."
          value={gasInjected}
          onChange={setGasInjected}
          error={save.error}
          field="gasInjected"
        />
        <TextField id="test-choke" label="Choke" maxLength={16} value={choke} onChange={setChoke} />
        <TextField id="test-line" label="Line psi" {...numeric} step={1} value={line} onChange={setLine} />
      </div>
      <div className="grid grid-cols-4 gap-4">
        <TextField id="test-tubing" label="Tubing psi" {...numeric} step={1} value={tubing} onChange={setTubing} />
        <TextField id="test-casing" label="Casing psi" {...numeric} step={1} value={casing} onChange={setCasing} />
        <TextField id="test-strokes" label="Strokes per minute" {...numeric} value={strokes} onChange={setStrokes} />
        <TextField id="test-stroke-length" label="Stroke length (in)" {...numeric} value={strokeLength} onChange={setStrokeLength} />
      </div>
      <CheckField label="Use this test for allocation" checked={useForAllocation} onChange={setUseForAllocation} />
      <TextField id="test-comments" label="Comments" maxLength={2000} value={comments} onChange={setComments} />
    </RecordDialog>
  )
}
