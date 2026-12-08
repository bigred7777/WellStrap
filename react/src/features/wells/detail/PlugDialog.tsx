import { useState } from 'react'
import { CheckField, SelectField, TextField } from '@/components/ui/form-fields'
import { offered, usePlugTypes } from '@/features/setup/api'
import { numberOrNull, textOrNull, todayIso } from '../format'
import { useSavePlug, type Plug } from './api'
import { text } from './format'
import { numeric, RecordDialog } from './RecordDialog'

interface Props {
  wellId: string
  wellboreId: string
  wellboreTitle: string
  plug?: Plug
  onClose: () => void
}

export function PlugDialog({ wellId, wellboreId, wellboreTitle, plug, onClose }: Props) {
  const types = usePlugTypes()
  const [typeId, setTypeId] = useState(plug?.plugTypeId ?? '')
  const [form, setForm] = useState({
    top: text(plug?.top),
    bottom: text(plug?.bottom),
    diameter: text(plug?.diameter),
    setDate: plug?.setDate ?? '',
    removedDate: plug?.removedDate ?? '',
    comments: plug?.comments ?? '',
  })
  const [blocksWellbore, setBlocksWellbore] = useState(plug?.blocksWellbore ?? true)
  const save = useSavePlug(wellId)
  const set = (name: keyof typeof form) => (value: string) => setForm((current) => ({ ...current, [name]: value }))

  const options = offered(types.data, plug?.plugTypeId)
  const chosenId = typeId || options[0]?.id || ''

  return (
    <RecordDialog
      title={plug ? `Edit ${plug.plugType.name.toLowerCase()}` : 'Add a plug or junk'}
      description={wellboreTitle}
      error={save.error}
      fields={['bottom', 'removedDate']}
      busy={save.isPending || !chosenId}
      onClose={onClose}
      onSubmit={() =>
        save.mutate(
          {
            id: plug?.id,
            wellboreId,
            plugTypeId: chosenId,
            top: Number(form.top),
            bottom: numberOrNull(form.bottom),
            diameter: numberOrNull(form.diameter),
            blocksWellbore,
            setDate: form.setDate || null,
            removedDate: form.removedDate || null,
            comments: textOrNull(form.comments),
          },
          { onSuccess: onClose },
        )
      }
    >
      <SelectField id="plug-type" label="What it is" required value={chosenId} onChange={setTypeId}>
        {options.map((x) => (
          <option key={x.id} value={x.id}>
            {x.name}
          </option>
        ))}
      </SelectField>
      <div className="grid grid-cols-2 gap-4">
        <TextField id="plug-top" label="Top (ft)" {...numeric} required value={form.top} onChange={set('top')} />
        <TextField id="plug-bottom" label="Bottom (ft)" {...numeric} value={form.bottom} onChange={set('bottom')} error={save.error} field="bottom" />
        <TextField id="plug-diameter" label="Diameter (in)" {...numeric} value={form.diameter} onChange={set('diameter')} />
      </div>
      <CheckField label="Blocks the wellbore" checked={blocksWellbore} onChange={setBlocksWellbore} />
      <div className="grid grid-cols-2 gap-4">
        <TextField id="plug-set" label="Date set" type="date" max={todayIso()} value={form.setDate} onChange={set('setDate')} />
        <TextField
          id="plug-removed"
          label="Date removed"
          type="date"
          max={todayIso()}
          value={form.removedDate}
          onChange={set('removedDate')}
          error={save.error}
          field="removedDate"
          help="Drilled out or fished. Leave blank while it is in the hole."
        />
      </div>
      <TextField id="plug-comments" label="Comments" maxLength={2000} value={form.comments} onChange={set('comments')} />
    </RecordDialog>
  )
}
