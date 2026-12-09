import { useState } from 'react'
import { CheckField, SelectField, TextField } from '@/components/ui/form-fields'
import { Label } from '@/components/ui/label'
import { tankProductLabels, tankProducts, useDeleteTank, useSaveTank, type Tank, type TankProduct } from '@/features/gauging/api'
import { numberOrNull } from '@/features/wells/format'
import { EquipmentDialog, textAreaClass } from './EquipmentDialog'

interface Props {
  batteryId: string
  batteryName: string
  tank?: Tank
  /** The sort order a new tank gets, so it lands after the others. */
  nextOrder: number
  onClose: () => void
}

const numeric = { inputMode: 'decimal' } as const

export function TankDialog({ batteryId, batteryName, tank, nextOrder, onClose }: Props) {
  const [form, setForm] = useState({
    name: tank?.name ?? '',
    capacity: tank?.nominalCapacity?.toString() ?? '',
    barrelsPerInch: tank?.barrelsPerInch.toString() ?? '',
    sortOrder: (tank?.sortOrder ?? nextOrder).toString(),
    comments: tank?.comments ?? '',
  })
  const [product, setProduct] = useState<TankProduct>(tank?.product ?? tankProducts.oil)
  const [usesStrapTable, setUsesStrapTable] = useState(tank?.usesStrapTable ?? false)
  const [isActive, setIsActive] = useState(tank?.isActive ?? true)
  const save = useSaveTank(batteryId)
  const remove = useDeleteTank(batteryId)
  const set = (name: keyof typeof form) => (value: string) => setForm((current) => ({ ...current, [name]: value }))

  return (
    <EquipmentDialog
      title={tank ? `Edit tank ${tank.name}` : 'Add a tank'}
      description={batteryName}
      error={save.error}
      fields={['name', 'barrelsPerInch']}
      busy={save.isPending}
      onClose={onClose}
      remove={
        tank && {
          what: `tank ${tank.name}`,
          run: () => remove.mutate(tank.id, { onSuccess: onClose }),
          error: remove.error,
          busy: remove.isPending,
        }
      }
      onSubmit={() =>
        save.mutate(
          {
            id: tank?.id,
            name: form.name.trim(),
            product,
            nominalCapacity: numberOrNull(form.capacity),
            barrelsPerInch: Number(form.barrelsPerInch),
            usesStrapTable,
            isActive,
            sortOrder: Number(form.sortOrder) || 0,
            comments: form.comments.trim() || null,
          },
          { onSuccess: onClose },
        )
      }
    >
      <div className="grid grid-cols-2 gap-4">
        <TextField id="tank-name" label="Name" required maxLength={64} value={form.name} onChange={set('name')} error={save.error} field="name" />
        <SelectField id="tank-product" label="Holds" value={String(product)} onChange={(x) => setProduct(Number(x) as TankProduct)}>
          <option value={tankProducts.oil}>{tankProductLabels[1]}</option>
          <option value={tankProducts.water}>{tankProductLabels[2]}</option>
          <option value={tankProducts.other}>Other (counts toward nothing)</option>
        </SelectField>
      </div>
      <div className="grid grid-cols-2 gap-4">
        <TextField id="tank-capacity" label="Capacity (bbl)" {...numeric} value={form.capacity} onChange={set('capacity')} />
        <TextField
          id="tank-factor"
          label="Barrels per inch"
          {...numeric}
          required
          value={form.barrelsPerInch}
          onChange={set('barrelsPerInch')}
          error={save.error}
          field="barrelsPerInch"
        />
      </div>
      <CheckField label="Use the strap table when one is in force" checked={usesStrapTable} onChange={setUsesStrapTable} />
      <div className="grid grid-cols-2 gap-4">
        <TextField id="tank-order" label="Order on the sheet" inputMode="numeric" value={form.sortOrder} onChange={set('sortOrder')} />
      </div>
      <div>
        <Label htmlFor="tank-comments">Comments</Label>
        <textarea id="tank-comments" rows={2} maxLength={2000} className={textAreaClass} value={form.comments} onChange={(e) => set('comments')(e.target.value)} />
      </div>
      <CheckField label="Active (an inactive tank is left off new sheets)" checked={isActive} onChange={setIsActive} />
      {tank && <p className="text-xs text-slate-500">Changing barrels per inch recalculates this tank&apos;s days that are not closed.</p>}
    </EquipmentDialog>
  )
}
