import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { SelectField, TextField } from '@/components/ui/form-fields'
import { offered, useCementTopMethods } from '@/features/setup/api'
import { formatDate, numberOrNull, textOrNull, todayIso } from '../format'
import { cementStageKinds, useSaveCementJob, type CementJob, type CementStageKind, type TubularString } from './api'
import { text } from './format'
import { numeric, RecordDialog } from './RecordDialog'

interface Props {
  wellId: string
  wellboreId: string
  wellboreTitle: string
  /** The wellbore's casing and liner strings, any of which the job may have cemented. */
  strings: TubularString[]
  job?: CementJob
  onClose: () => void
}

interface StageForm {
  key: number
  kind: string
  sacks: string
  cementClass: string
  slurryWeight: string
  yield: string
}

export const stageLabels: Record<CementStageKind, string> = { 1: 'Lead', 2: 'Tail' }

export function CementJobDialog({ wellId, wellboreId, wellboreTitle, strings, job, onClose }: Props) {
  const methods = useCementTopMethods()
  const [stringId, setStringId] = useState(job?.stringId ?? '')
  const [top, setTop] = useState(text(job?.top))
  const [bottom, setBottom] = useState(text(job?.bottom))
  const [topMethodId, setTopMethodId] = useState(job?.topMethodId ?? '')
  const [jobDate, setJobDate] = useState(job?.jobDate ?? '')
  const [comments, setComments] = useState(job?.comments ?? '')
  const [stages, setStages] = useState<StageForm[]>(
    (job?.stages ?? []).map((x, index) => ({
      key: index,
      kind: String(x.kind),
      sacks: text(x.sacks),
      cementClass: x.cementClass ?? '',
      slurryWeight: text(x.slurryWeight),
      yield: text(x.yield),
    })),
  )
  const save = useSaveCementJob(wellId)

  const setStage = (key: number, name: keyof StageForm, value: string) =>
    setStages((current) => current.map((x) => (x.key === key ? { ...x, [name]: value } : x)))
  const addStage = () =>
    setStages((current) => [
      ...current,
      {
        key: Math.max(-1, ...current.map((x) => x.key)) + 1,
        // A job's first stage is usually the lead and its last the tail.
        kind: String(current.length === 0 ? cementStageKinds.lead : cementStageKinds.tail),
        sacks: '',
        cementClass: '',
        slurryWeight: '',
        yield: '',
      },
    ])

  return (
    <RecordDialog
      title={job ? 'Edit cement job' : 'Add a cement job'}
      description={wellboreTitle}
      error={save.error}
      fields={['bottom']}
      busy={save.isPending}
      wide
      onClose={onClose}
      onSubmit={() =>
        save.mutate(
          {
            id: job?.id,
            wellboreId,
            stringId: stringId || null,
            top: Number(top),
            bottom: Number(bottom),
            topMethodId: topMethodId || null,
            jobDate: jobDate || null,
            comments: textOrNull(comments),
            stages: stages.map((x) => ({
              kind: Number(x.kind) as CementStageKind,
              sacks: numberOrNull(x.sacks),
              cementClass: textOrNull(x.cementClass),
              slurryWeight: numberOrNull(x.slurryWeight),
              yield: numberOrNull(x.yield),
              comments: null,
            })),
          },
          { onSuccess: onClose },
        )
      }
    >
      <SelectField id="cement-string" label="String cemented" value={stringId} onChange={setStringId} empty="Not tied to a string">
        {strings.map((x) => (
          <option key={x.id} value={x.id}>
            {x.stringType.name}, run {formatDate(x.runDate)}
          </option>
        ))}
      </SelectField>
      <div className="grid grid-cols-2 gap-4">
        <TextField id="cement-top" label="Top of cement (ft)" {...numeric} required value={top} onChange={setTop} />
        <TextField id="cement-bottom" label="Bottom of cement (ft)" {...numeric} required value={bottom} onChange={setBottom} error={save.error} field="bottom" />
        <SelectField id="cement-method" label="How the top was found" value={topMethodId} onChange={setTopMethodId} empty="Not recorded">
          {offered(methods.data, job?.topMethodId).map((x) => (
            <option key={x.id} value={x.id}>
              {x.name}
            </option>
          ))}
        </SelectField>
        <TextField id="cement-date" label="Job date" type="date" max={todayIso()} value={jobDate} onChange={setJobDate} />
      </div>

      <fieldset className="space-y-3">
        <legend className="text-sm font-medium text-slate-700">Stages</legend>
        {stages.length === 0 && <p className="text-sm text-slate-600">No stages recorded.</p>}
        {stages.map((stage, index) => {
          const n = index + 1
          return (
            <div key={stage.key} role="group" aria-label={`Stage ${n}`} className="grid grid-cols-6 items-end gap-2">
              <SelectField id={`stage-${stage.key}-kind`} label="Stage" value={stage.kind} onChange={(v) => setStage(stage.key, 'kind', v)}>
                <option value={cementStageKinds.lead}>Lead</option>
                <option value={cementStageKinds.tail}>Tail</option>
              </SelectField>
              <TextField id={`stage-${stage.key}-sacks`} label="Sacks" type="number" min={0} step={1} value={stage.sacks} onChange={(v) => setStage(stage.key, 'sacks', v)} />
              <TextField id={`stage-${stage.key}-class`} label="Class" maxLength={16} value={stage.cementClass} onChange={(v) => setStage(stage.key, 'cementClass', v)} />
              <TextField id={`stage-${stage.key}-weight`} label="Weight (ppg)" {...numeric} value={stage.slurryWeight} onChange={(v) => setStage(stage.key, 'slurryWeight', v)} />
              <TextField id={`stage-${stage.key}-yield`} label="Yield (cu ft/sk)" {...numeric} value={stage.yield} onChange={(v) => setStage(stage.key, 'yield', v)} />
              <Button
                variant="outline"
                size="sm"
                className="mb-0.5"
                aria-label={`Remove stage ${n}`}
                onClick={() => setStages((current) => current.filter((x) => x.key !== stage.key))}
              >
                Remove
              </Button>
            </div>
          )
        })}
        <Button variant="outline" size="sm" onClick={addStage}>
          Add a stage
        </Button>
      </fieldset>

      <TextField id="cement-comments" label="Comments" maxLength={2000} value={comments} onChange={setComments} />
    </RecordDialog>
  )
}
