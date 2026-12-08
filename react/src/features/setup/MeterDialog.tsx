import { useState } from 'react'
import { CheckField, SelectField, TextField } from '@/components/ui/form-fields'
import { Label } from '@/components/ui/label'
import {
  meterCounts,
  meterProductLabels,
  meterProducts,
  useDeleteMeter,
  useSaveMeter,
  type Meter,
  type MeterCounts,
  type MeterProduct,
} from '@/features/gauging/api'
import { listKinds, offered, useListItems } from './api'
import { EquipmentDialog, textAreaClass } from './EquipmentDialog'

interface Props {
  batteryId: string
  batteryName: string
  meter?: Meter
  nextOrder: number
  onClose: () => void
}

export function MeterDialog({ batteryId, batteryName, meter, nextOrder, onClose }: Props) {
  const [name, setName] = useState(meter?.name ?? '')
  const [product, setProduct] = useState<MeterProduct>(meter?.product ?? meterProducts.gas)
  const [counts, setCounts] = useState<MeterCounts>(meter?.counts ?? meterCounts.counted)
  const [meterTypeId, setMeterTypeId] = useState(meter?.meterTypeId ?? '')
  const [sortOrder, setSortOrder] = useState((meter?.sortOrder ?? nextOrder).toString())
  const [comments, setComments] = useState(meter?.comments ?? '')
  const [isActive, setIsActive] = useState(meter?.isActive ?? true)
  const types = useListItems(listKinds.meterType)
  const save = useSaveMeter(batteryId)
  const remove = useDeleteMeter(batteryId)

  return (
    <EquipmentDialog
      title={meter ? `Edit ${meter.name}` : 'Add a meter'}
      description={batteryName}
      error={save.error}
      fields={['name']}
      busy={save.isPending}
      onClose={onClose}
      remove={
        meter && {
          what: meter.name,
          run: () => remove.mutate(meter.id, { onSuccess: onClose }),
          error: remove.error,
          busy: remove.isPending,
        }
      }
      onSubmit={() =>
        save.mutate(
          {
            id: meter?.id,
            name: name.trim(),
            product,
            counts,
            meterTypeId: meterTypeId || null,
            isActive,
            sortOrder: Number(sortOrder) || 0,
            comments: comments.trim() || null,
          },
          { onSuccess: onClose },
        )
      }
    >
      <TextField id="meter-name" label="Name" required maxLength={64} value={name} onChange={setName} error={save.error} field="name" />
      <div className="grid grid-cols-2 gap-4">
        <SelectField id="meter-product" label="Measures" value={String(product)} onChange={(x) => setProduct(Number(x) as MeterProduct)}>
          {([3, 1, 2, 4] as MeterProduct[]).map((x) => (
            <option key={x} value={x}>
              {meterProductLabels[x]}
            </option>
          ))}
        </SelectField>
        <SelectField id="meter-type" label="Type" value={meterTypeId} onChange={setMeterTypeId} empty="No type">
          {offered(types.data, meter?.meterTypeId).map((x) => (
            <option key={x.id} value={x.id}>
              {x.name}
            </option>
          ))}
        </SelectField>
      </div>
      <SelectField
        id="meter-counts"
        label="Toward the battery's production"
        value={String(counts)}
        onChange={(x) => setCounts(Number(x) as MeterCounts)}
        help="A sales meter is counted. A meter on fuel or water brought in from elsewhere is deducted. A check meter is not counted."
      >
        <option value={meterCounts.counted}>Counted (added)</option>
        <option value={meterCounts.deducted}>Deducted (taken away)</option>
        <option value={meterCounts.notCounted}>Not counted</option>
      </SelectField>
      <div className="grid grid-cols-2 gap-4">
        <TextField id="meter-order" label="Order on the sheet" inputMode="numeric" value={sortOrder} onChange={setSortOrder} />
      </div>
      <div>
        <Label htmlFor="meter-comments">Comments</Label>
        <textarea id="meter-comments" rows={2} maxLength={2000} className={textAreaClass} value={comments} onChange={(e) => setComments(e.target.value)} />
      </div>
      <CheckField label="Active (an inactive meter is left off new sheets)" checked={isActive} onChange={setIsActive} />
    </EquipmentDialog>
  )
}
