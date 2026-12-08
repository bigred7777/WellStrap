import { useState } from 'react'
import { SelectField, TextField } from '@/components/ui/form-fields'
import { FieldError } from '@/components/ui/field-error'
import { listKinds, offered, useListItems } from '@/features/setup/api'
import { numberOrNull, textOrNull } from '../format'
import { useSaveFormationTop, type FormationTop } from './api'
import { text } from './format'
import { numeric, RecordDialog } from './RecordDialog'

interface Props {
  wellId: string
  wellboreId: string
  wellboreTitle: string
  formationTop?: FormationTop
  onClose: () => void
}

export function FormationTopDialog({ wellId, wellboreId, wellboreTitle, formationTop, onClose }: Props) {
  const formations = useListItems(listKinds.formation)
  const [formationId, setFormationId] = useState(formationTop?.formationId ?? '')
  const [top, setTop] = useState(text(formationTop?.top))
  const [bottom, setBottom] = useState(text(formationTop?.bottom))
  const [comments, setComments] = useState(formationTop?.comments ?? '')
  const save = useSaveFormationTop(wellId)

  const options = offered(formations.data, formationTop?.formationId)
  const chosenId = formationId || options[0]?.id || ''

  return (
    <RecordDialog
      title={formationTop ? `Edit ${formationTop.formation.name} top` : 'Add a formation top'}
      description={wellboreTitle}
      error={save.error}
      fields={['formationId', 'bottom']}
      busy={save.isPending || !chosenId}
      onClose={onClose}
      onSubmit={() =>
        save.mutate(
          { id: formationTop?.id, wellboreId, formationId: chosenId, top: Number(top), bottom: numberOrNull(bottom), comments: textOrNull(comments) },
          { onSuccess: onClose },
        )
      }
    >
      <div>
        <SelectField id="formation" label="Formation" required value={chosenId} onChange={setFormationId}>
          {options.map((x) => (
            <option key={x.id} value={x.id}>
              {x.name}
            </option>
          ))}
        </SelectField>
        <FieldError error={save.error} field="formationId" />
        {formations.data && options.length === 0 && (
          <p className="mt-1 text-sm text-slate-600">There are no formations yet. Add them under Setup, Lists.</p>
        )}
      </div>
      <div className="grid grid-cols-2 gap-4">
        <TextField id="formation-top" label="Top (ft)" {...numeric} required value={top} onChange={setTop} />
        <TextField id="formation-bottom" label="Bottom (ft)" {...numeric} value={bottom} onChange={setBottom} error={save.error} field="bottom" help="Optional." />
      </div>
      <TextField id="formation-comments" label="Comments" maxLength={2000} value={comments} onChange={setComments} />
    </RecordDialog>
  )
}
