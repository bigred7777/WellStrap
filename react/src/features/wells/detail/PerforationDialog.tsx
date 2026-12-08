import { useState } from 'react'
import { CheckField, TextField } from '@/components/ui/form-fields'
import { numberOrNull, textOrNull, todayIso } from '../format'
import { useSavePerforation, type Perforation } from './api'
import { text } from './format'
import { numeric, RecordDialog } from './RecordDialog'

interface Props {
  wellId: string
  completionId: string
  completionTitle: string
  perforation?: Perforation
  onClose: () => void
}

export function PerforationDialog({ wellId, completionId, completionTitle, perforation, onClose }: Props) {
  const [form, setForm] = useState({
    top: text(perforation?.top),
    bottom: text(perforation?.bottom),
    openedDate: perforation?.openedDate ?? '',
    closedDate: perforation?.closedDate ?? '',
    shotsPerFoot: text(perforation?.shotsPerFoot),
    totalShots: text(perforation?.totalShots),
    holeDiameter: text(perforation?.holeDiameter),
    gunType: perforation?.gunType ?? '',
    name: perforation?.name ?? '',
    comments: perforation?.comments ?? '',
  })
  const [isOpenHole, setIsOpenHole] = useState(perforation?.isOpenHole ?? false)
  const save = useSavePerforation(wellId)
  const set = (name: keyof typeof form) => (value: string) => setForm((current) => ({ ...current, [name]: value }))

  return (
    <RecordDialog
      title={perforation ? 'Edit perforations' : 'Add perforations'}
      description={completionTitle}
      error={save.error}
      fields={['bottom', 'closedDate']}
      busy={save.isPending}
      wide
      onClose={onClose}
      onSubmit={() =>
        save.mutate(
          {
            id: perforation?.id,
            completionId,
            top: Number(form.top),
            bottom: Number(form.bottom),
            openedDate: form.openedDate || null,
            closedDate: form.closedDate || null,
            isOpenHole,
            shotsPerFoot: numberOrNull(form.shotsPerFoot),
            totalShots: numberOrNull(form.totalShots),
            holeDiameter: numberOrNull(form.holeDiameter),
            gunType: textOrNull(form.gunType),
            name: textOrNull(form.name),
            comments: textOrNull(form.comments),
          },
          { onSuccess: onClose },
        )
      }
    >
      <div className="grid grid-cols-2 gap-4">
        <TextField id="perf-top" label="Top (ft)" {...numeric} required value={form.top} onChange={set('top')} />
        <TextField id="perf-bottom" label="Bottom (ft)" {...numeric} required value={form.bottom} onChange={set('bottom')} error={save.error} field="bottom" />
        <TextField id="perf-opened" label="Date opened" type="date" max={todayIso()} value={form.openedDate} onChange={set('openedDate')} />
        <TextField
          id="perf-closed"
          label="Date closed"
          type="date"
          max={todayIso()}
          value={form.closedDate}
          onChange={set('closedDate')}
          error={save.error}
          field="closedDate"
          help="Squeezed or otherwise shut off. Leave blank while open."
        />
      </div>
      <CheckField label="Open hole (no casing across this interval)" checked={isOpenHole} onChange={setIsOpenHole} />
      <div className="grid grid-cols-3 gap-4">
        <TextField id="perf-spf" label="Shots per foot" type="number" min={0} step={1} value={form.shotsPerFoot} onChange={set('shotsPerFoot')} />
        <TextField id="perf-shots" label="Total shots" type="number" min={0} step={1} value={form.totalShots} onChange={set('totalShots')} />
        <TextField id="perf-hole" label="Hole diameter (in)" {...numeric} value={form.holeDiameter} onChange={set('holeDiameter')} />
      </div>
      <div className="grid grid-cols-2 gap-4">
        <TextField id="perf-name" label="Name" maxLength={64} value={form.name} onChange={set('name')} help="A zone or stage name, if it has one." />
        <TextField id="perf-gun" label="Gun type" maxLength={32} value={form.gunType} onChange={set('gunType')} />
      </div>
      <TextField id="perf-comments" label="Comments" maxLength={2000} value={form.comments} onChange={set('comments')} />
    </RecordDialog>
  )
}
