import { useState } from 'react'
import { TextField } from '@/components/ui/form-fields'
import { numeric, RecordDialog } from '../../detail/RecordDialog'
import { numberOrNull, textOrNull } from '../../format'
import { useSaveBit, type DrillBit } from './api'
import { typed } from './format'

/** A bit of the job: its number, what it is, and where it went in and came out. */
export function BitDialog({ eventId, summary, bit, nextNumber, onClose }: { eventId: string; summary: string; bit?: DrillBit; nextNumber: number; onClose: () => void }) {
  const [number, setNumber] = useState(String(bit?.number ?? nextNumber))
  const [size, setSize] = useState(typed(bit?.size))
  const [make, setMake] = useState(bit?.make ?? '')
  const [type, setType] = useState(bit?.type ?? '')
  const [serialNumber, setSerialNumber] = useState(bit?.serialNumber ?? '')
  const [depthIn, setDepthIn] = useState(typed(bit?.depthIn))
  const [depthOut, setDepthOut] = useState(typed(bit?.depthOut))
  const [comments, setComments] = useState(bit?.comments ?? '')
  const save = useSaveBit(eventId)

  return (
    <RecordDialog
      title={bit ? `Edit bit ${bit.number}` : 'Add a bit'}
      description={summary}
      error={save.error}
      fields={[]}
      busy={save.isPending}
      wide
      onClose={onClose}
      onSubmit={() =>
        save.mutate(
          {
            id: bit?.id, number: Number(number), size: numberOrNull(size), make: textOrNull(make), type: textOrNull(type), serialNumber: textOrNull(serialNumber),
            depthIn: numberOrNull(depthIn), depthOut: numberOrNull(depthOut), comments: textOrNull(comments),
          },
          { onSuccess: onClose },
        )
      }
    >
      <div className="grid grid-cols-3 gap-4">
        <TextField id="bit-number" label="Number" type="number" required min={1} max={99} step={1} value={number} onChange={setNumber} />
        <TextField id="bit-size" label="Size (in)" {...numeric} value={size} onChange={setSize} />
        <TextField id="bit-serial" label="Serial number" maxLength={40} value={serialNumber} onChange={setSerialNumber} />
      </div>
      <div className="grid grid-cols-2 gap-4">
        <TextField id="bit-make" label="Make" maxLength={40} value={make} onChange={setMake} />
        <TextField id="bit-type" label="Type" maxLength={40} value={type} onChange={setType} />
      </div>
      <div className="grid grid-cols-2 gap-4">
        <TextField id="bit-in" label="Depth in (ft)" {...numeric} value={depthIn} onChange={setDepthIn} />
        <TextField id="bit-out" label="Depth out (ft)" {...numeric} value={depthOut} onChange={setDepthOut} />
      </div>
      <TextField id="bit-comments" label="Comments" maxLength={255} value={comments} onChange={setComments} />
    </RecordDialog>
  )
}
