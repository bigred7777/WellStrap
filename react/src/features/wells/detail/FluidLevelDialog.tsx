import { useState } from 'react'
import { CheckField, SelectField, TextField } from '@/components/ui/form-fields'
import { textOrNull, todayIso } from '../format'
import { fluidLevelKinds, useSaveFluidLevel, type FluidLevel, type FluidLevelKind } from './api'
import { text } from './format'
import { numeric, RecordDialog } from './RecordDialog'

interface Props {
  wellId: string
  completionId: string
  completionTitle: string
  level?: FluidLevel
  onClose: () => void
}

export const fluidLevelLabels: Record<FluidLevelKind, string> = { 1: 'Producing', 2: 'Static' }

export function FluidLevelDialog({ wellId, completionId, completionTitle, level, onClose }: Props) {
  const [date, setDate] = useState(level?.date ?? todayIso())
  const [depth, setDepth] = useState(text(level?.depth))
  const [kind, setKind] = useState(String(level?.kind ?? fluidLevelKinds.producing))
  const [isStable, setIsStable] = useState(level?.isStable ?? true)
  const [comments, setComments] = useState(level?.comments ?? '')
  const save = useSaveFluidLevel(wellId)

  return (
    <RecordDialog
      title={level ? 'Edit fluid level' : 'Add a fluid level'}
      description={completionTitle}
      error={save.error}
      fields={['date']}
      busy={save.isPending}
      onClose={onClose}
      onSubmit={() =>
        save.mutate(
          {
            id: level?.id,
            completionId,
            date,
            depth: Number(depth),
            kind: Number(kind) as FluidLevelKind,
            isStable,
            comments: textOrNull(comments),
          },
          { onSuccess: onClose },
        )
      }
    >
      <div className="grid grid-cols-2 gap-4">
        <TextField id="level-date" label="Date" type="date" required max={todayIso()} value={date} onChange={setDate} error={save.error} field="date" />
        <TextField id="level-depth" label="Depth to fluid (ft)" {...numeric} required value={depth} onChange={setDepth} />
      </div>
      <SelectField id="level-kind" label="Kind" value={kind} onChange={setKind}>
        <option value={fluidLevelKinds.producing}>Producing (well pumping)</option>
        <option value={fluidLevelKinds.static}>Static (well shut in)</option>
      </SelectField>
      <CheckField label="The level was stable when shot" checked={isStable} onChange={setIsStable} />
      <TextField id="level-comments" label="Comments" maxLength={2000} value={comments} onChange={setComments} />
    </RecordDialog>
  )
}
