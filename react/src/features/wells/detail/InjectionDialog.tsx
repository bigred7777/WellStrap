import { useState } from 'react'
import { SelectField, TextField } from '@/components/ui/form-fields'
import { barrels, dayText, plain } from '@/features/gauging/format'
import {
  injectionProductLabels, injectionProducts, injectionUnit, useSaveInjectionReading, type InjectionDay, type InjectionProduct,
} from '@/features/gauging/injectionApi'
import { round2 } from '@/features/gauging/math'
import { completionPart, type EntryCompletion } from '@/features/gauging/testsApi'
import { numberOrNull, textOrNull, todayIso } from '../format'
import { text } from './format'
import { numeric, RecordDialog } from './RecordDialog'

interface Props {
  completions: EntryCompletion[]
  /** The well's days, newest first: where a meter's last reading is looked up. */
  days: InjectionDay[]
  day?: InjectionDay
  onClose: () => void
}

/** A volume with its unit: barrels to the cent, MCF as it comes. */
export function injectionVolume(value: number, product: InjectionProduct): string {
  return `${injectionUnit(product) === 'MCF' ? plain(value) : barrels(value)} ${injectionUnit(product)}`
}

/** Adds the day's reading of one injection meter, or changes it. */
export function InjectionDialog({ completions, days, day, onClose }: Props) {
  const firstCompletion = (completions.find((x) => x.isOffered) ?? completions[0]).completionId
  const [completionId, setCompletionId] = useState(day?.completionId ?? firstCompletion)
  const [product, setProduct] = useState(
    String(day?.product ?? days.find((x) => x.completionId === firstCompletion && x.reading !== null)?.product ?? injectionProducts.water),
  )
  const [date, setDate] = useState(day?.date ?? todayIso())
  const [reading, setReading] = useState(text(day?.reading))
  const [adjustment, setAdjustment] = useState(day?.adjustment ? text(day.adjustment) : '')
  const [tubing, setTubing] = useState(text(day?.tubingPressure))
  const [casing, setCasing] = useState(text(day?.casingPressure))
  const [comments, setComments] = useState(day?.comments ?? '')
  const save = useSaveInjectionReading()

  // What this reading would add: the meter's reading less its last one before the day, plus any adjustment.
  const meter = Number(product) as InjectionProduct
  const last = days.find((x) => x.completionId === completionId && x.product === meter && x.reading !== null && x.date < date)
  const typed = numberOrNull(reading)
  const since =
    typed === null
      ? undefined
      : last
        ? `${injectionVolume(round2(typed - last.reading! + (numberOrNull(adjustment) ?? 0)), meter)} since ${dayText(last.date)}`
        : 'The first reading of this meter. Volumes are counted from the next one.'
  const completion = completions.find((x) => x.completionId === completionId)

  return (
    <RecordDialog
      title={day ? 'Edit reading' : 'Add a reading'}
      description={completion?.name ?? ''}
      error={save.error}
      fields={['date']}
      busy={save.isPending}
      onClose={onClose}
      onSubmit={() =>
        save.mutate(
          {
            completionId,
            product: meter,
            date,
            reading: typed,
            adjustment: numberOrNull(adjustment) ?? 0,
            tubingPressure: numberOrNull(tubing),
            casingPressure: numberOrNull(casing),
            comments: textOrNull(comments),
          },
          { onSuccess: onClose },
        )
      }
    >
      {completions.length > 1 && (
        <SelectField id="injection-completion" label="Completion" value={completionId} onChange={setCompletionId} disabled={day != null}>
          {completions.map((x) => (
            <option key={x.completionId} value={x.completionId}>
              {completionPart(x.name)}
            </option>
          ))}
        </SelectField>
      )}
      <div className="grid grid-cols-2 gap-4">
        <TextField
          id="injection-date"
          label="Date"
          type="date"
          required
          max={todayIso()}
          disabled={day != null}
          value={date}
          onChange={setDate}
          error={save.error}
          field="date"
        />
        <SelectField id="injection-product" label="Product" value={product} onChange={setProduct} disabled={day != null}>
          {(Object.values(injectionProducts) as InjectionProduct[]).map((x) => (
            <option key={x} value={x}>
              {injectionProductLabels[x]}
            </option>
          ))}
        </SelectField>
      </div>
      <div className="grid grid-cols-2 gap-4">
        <TextField id="injection-reading" label="Meter reading" {...numeric} required help={since} value={reading} onChange={setReading} />
        <TextField
          id="injection-adjustment"
          label="Adjustment"
          type="number"
          step="any"
          help="Added to what the reading shows, as when a meter is replaced."
          value={adjustment}
          onChange={setAdjustment}
        />
      </div>
      <div className="grid grid-cols-2 gap-4">
        <TextField id="injection-tubing" label="Tubing psi" {...numeric} step={1} value={tubing} onChange={setTubing} />
        <TextField id="injection-casing" label="Casing psi" {...numeric} step={1} value={casing} onChange={setCasing} />
      </div>
      <TextField id="injection-comments" label="Comments" maxLength={2000} value={comments} onChange={setComments} />
    </RecordDialog>
  )
}
