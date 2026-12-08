import { useState } from 'react'
import { TextField } from '@/components/ui/form-fields'
import { textOrNull } from '../format'
import { useSaveHoleSection, type HoleSection } from './api'
import { text } from './format'
import { numeric, RecordDialog } from './RecordDialog'

interface Props {
  wellId: string
  wellboreId: string
  wellboreTitle: string
  section?: HoleSection
  onClose: () => void
}

export function HoleSectionDialog({ wellId, wellboreId, wellboreTitle, section, onClose }: Props) {
  const [top, setTop] = useState(text(section?.top))
  const [bottom, setBottom] = useState(text(section?.bottom))
  const [diameter, setDiameter] = useState(text(section?.diameter))
  const [comments, setComments] = useState(section?.comments ?? '')
  const save = useSaveHoleSection(wellId)

  return (
    <RecordDialog
      title={section ? 'Edit hole section' : 'Add a hole section'}
      description={wellboreTitle}
      error={save.error}
      fields={['top', 'bottom']}
      busy={save.isPending}
      onClose={onClose}
      onSubmit={() =>
        save.mutate(
          { id: section?.id, wellboreId, top: Number(top), bottom: Number(bottom), diameter: Number(diameter), comments: textOrNull(comments) },
          { onSuccess: onClose },
        )
      }
    >
      <div className="grid grid-cols-2 gap-4">
        <TextField id="hole-top" label="Top (ft)" {...numeric} required value={top} onChange={setTop} error={save.error} field="top" />
        <TextField id="hole-bottom" label="Bottom (ft)" {...numeric} required value={bottom} onChange={setBottom} error={save.error} field="bottom" />
      </div>
      <TextField id="hole-diameter" label="Hole diameter (in)" {...numeric} required value={diameter} onChange={setDiameter} help="The bit size." />
      <TextField id="hole-comments" label="Comments" maxLength={2000} value={comments} onChange={setComments} />
    </RecordDialog>
  )
}
