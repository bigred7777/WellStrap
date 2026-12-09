import { useState } from 'react'
import { SelectField, TextField } from '@/components/ui/form-fields'
import { numeric, RecordDialog } from '../detail/RecordDialog'
import { text } from '../detail/format'
import { numberOrNull, textOrNull, todayIso } from '../format'
import { azimuthReferences, useAddSurvey, useUpdateSurvey, type Survey, type SurveyFields } from './api'
import { azimuthReferenceLabels, surveyTypeLabels } from './labels'
import { surveyTypes, type SurveyType } from './parseStations'

interface Props {
  wellId: string
  wellbores: { id: string; title: string }[]
  /** The wellbore a new survey starts on. */
  wellboreId: string
  /** The well's surveys before this one is added, so the new one can be picked out of the answer. */
  existingIds: string[]
  /** Present when changing a survey's header. */
  survey?: Survey
  /** Called with a newly added survey, so that its stations can be entered next. */
  onAdded: (survey: Survey) => void
  onClose: () => void
}

const typeOrder: SurveyType[] = [surveyTypes.mwd, surveyTypes.gyro, surveyTypes.inclinationOnly, surveyTypes.plan, surveyTypes.other]
const referenceOrder = [azimuthReferences.trueNorth, azimuthReferences.gridNorth, azimuthReferences.magneticNorth, azimuthReferences.unknown]

/** A survey's header: who ran it and when, what kind it is, and how its section view looks. Stations are entered separately. */
export function SurveyDialog({ wellId, wellbores, wellboreId, existingIds, survey, onAdded, onClose }: Props) {
  const [form, setForm] = useState({
    wellboreId: survey?.wellboreId ?? wellboreId,
    surveyDate: survey?.surveyDate ?? '',
    type: String(survey?.type ?? surveyTypes.mwd),
    company: survey?.company ?? '',
    azimuthReference: String(survey?.azimuthReference ?? azimuthReferences.trueNorth),
    verticalSectionAzimuth: text(survey?.verticalSectionAzimuth),
    comments: survey?.comments ?? '',
  })
  const [definitive, setDefinitive] = useState(false)
  const add = useAddSurvey(wellId)
  const update = useUpdateSurvey(wellId, survey?.id ?? '')
  const set = (name: keyof typeof form) => (value: string) => setForm((current) => ({ ...current, [name]: value }))

  const isPlan = Number(form.type) === surveyTypes.plan
  const error = add.error ?? update.error

  function submit() {
    const fields: SurveyFields = {
      wellboreId: form.wellboreId,
      surveyDate: form.surveyDate,
      type: Number(form.type) as SurveyType,
      company: textOrNull(form.company),
      azimuthReference: Number(form.azimuthReference),
      verticalSectionAzimuth: numberOrNull(form.verticalSectionAzimuth),
      comments: textOrNull(form.comments),
    }
    if (survey) {
      update.mutate(fields, { onSuccess: onClose })
      return
    }

    add.mutate(
      { ...fields, isDefinitive: definitive && !isPlan },
      {
        onSuccess: (detail) => {
          const added = detail.wellbores.flatMap((x) => x.surveys ?? []).find((x) => !existingIds.includes(x.id))
          if (added) {
            onAdded(added)
          } else {
            onClose()
          }
        },
      },
    )
  }

  return (
    <RecordDialog
      title={survey ? 'Edit survey' : 'Add a survey'}
      description={survey ? 'The header. Stations are changed with the Stations button.' : 'The header first; the stations are entered next.'}
      error={error}
      fields={[]}
      busy={add.isPending || update.isPending}
      onClose={onClose}
      onSubmit={submit}
    >
      <div className="grid grid-cols-2 gap-4">
        {!survey && (
          <SelectField id="survey-wellbore" label="Wellbore" required value={form.wellboreId} onChange={set('wellboreId')}>
            {wellbores.map((x) => (
              <option key={x.id} value={x.id}>
                {x.title}
              </option>
            ))}
          </SelectField>
        )}
        <TextField id="survey-date" label="Survey date" type="date" required max={todayIso()} value={form.surveyDate} onChange={set('surveyDate')} />
        <SelectField
          id="survey-type"
          label="Type"
          required
          value={form.type}
          onChange={(value) => {
            set('type')(value)
            if (Number(value) === surveyTypes.plan) {
              setDefinitive(false)
            }
          }}
        >
          {typeOrder.map((x) => (
            <option key={x} value={x}>
              {surveyTypeLabels[x]}
            </option>
          ))}
        </SelectField>
        <TextField id="survey-company" label="Company" maxLength={100} value={form.company} onChange={set('company')} />
        <SelectField id="survey-reference" label="Azimuths are from" value={form.azimuthReference} onChange={set('azimuthReference')}>
          {referenceOrder.map((x) => (
            <option key={x} value={x}>
              {azimuthReferenceLabels[x]}
            </option>
          ))}
        </SelectField>
        <TextField
          id="survey-section"
          label="Vertical section azimuth (°)"
          {...numeric}
          value={form.verticalSectionAzimuth}
          onChange={set('verticalSectionAzimuth')}
          help="Left empty, it is worked out from where the path ends."
        />
      </div>
      {!survey && (
        <div>
          <label className={`flex items-center gap-2 text-sm ${isPlan ? 'text-slate-400' : ''}`}>
            <input type="checkbox" checked={definitive && !isPlan} disabled={isPlan} onChange={(e) => setDefinitive(e.target.checked)} />
            This is the wellbore&apos;s definitive survey
          </label>
          {isPlan && <p className="mt-1 text-xs text-slate-500">A plan is kept for comparison and is never the path.</p>}
        </div>
      )}
      <TextField id="survey-comments" label="Comments" maxLength={2000} value={form.comments} onChange={set('comments')} />
    </RecordDialog>
  )
}
