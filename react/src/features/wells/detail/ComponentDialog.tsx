import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FormError } from '@/components/ui/field-error'
import { SelectField, TextField } from '@/components/ui/form-fields'
import { componentKindFor, offered, useComponentTypes } from '@/features/setup/api'
import { numberOrNull, textOrNull } from '../format'
import { useSaveComponent, type StringComponent, type TubularString } from './api'
import { text } from './format'

interface Props {
  wellId: string
  string: TubularString
  /** The component to edit. Leave out to add one at the bottom of the string. */
  component?: StringComponent
  onClose: () => void
}

const refusable = ['quantity', 'length', 'insideDiameter', 'weight']

/** One row of a string: so many of a part, their total length, and what is known of their size. */
export function ComponentDialog({ wellId, string, component, onClose }: Props) {
  const types = useComponentTypes(componentKindFor(string.kind))
  const [typeId, setTypeId] = useState(component?.componentTypeId ?? '')
  const [form, setForm] = useState({
    quantity: text(component?.quantity ?? 1),
    length: text(component?.length),
    outsideDiameter: text(component?.outsideDiameter),
    insideDiameter: text(component?.insideDiameter),
    weight: text(component?.weight),
    grade: component?.grade ?? '',
    connection: component?.connection ?? '',
    coating: component?.coating ?? '',
    manufacturer: component?.manufacturer ?? '',
    model: component?.model ?? '',
    serialNumber: component?.serialNumber ?? '',
    comments: component?.comments ?? '',
  })
  const save = useSaveComponent(wellId)

  const options = offered(types.data, component?.componentTypeId)
  const chosenId = typeId || options[0]?.id || ''
  const set = (name: keyof typeof form) => (value: string) => setForm((current) => ({ ...current, [name]: value }))

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate(
      {
        stringId: string.id,
        componentId: component?.id,
        componentTypeId: chosenId,
        quantity: Number(form.quantity),
        length: Number(form.length),
        outsideDiameter: numberOrNull(form.outsideDiameter),
        insideDiameter: numberOrNull(form.insideDiameter),
        weight: numberOrNull(form.weight),
        grade: textOrNull(form.grade),
        connection: textOrNull(form.connection),
        coating: textOrNull(form.coating),
        manufacturer: textOrNull(form.manufacturer),
        model: textOrNull(form.model),
        serialNumber: textOrNull(form.serialNumber),
        comments: textOrNull(form.comments),
      },
      { onSuccess: onClose },
    )
  }

  const number = { type: 'number', step: 'any', min: 0 } as const

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="max-w-2xl">
        <DialogHeader>
          <DialogTitle>{component ? `Edit ${component.componentType.name.toLowerCase()}` : 'Add a component'}</DialogTitle>
          <DialogDescription>
            {string.stringType.name}. {component ? 'Its depths follow from its place in the string.' : 'It goes at the bottom of the string; move it up afterwards if needed.'}
          </DialogDescription>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <SelectField id="component-type" label="Component" required value={chosenId} onChange={setTypeId}>
            {options.map((x) => (
              <option key={x.id} value={x.id}>
                {x.name}
              </option>
            ))}
          </SelectField>
          <div className="grid grid-cols-2 gap-4">
            <TextField
              id="component-quantity"
              label="Quantity"
              type="number"
              min={1}
              step={1}
              required
              value={form.quantity}
              onChange={set('quantity')}
              error={save.error}
              field="quantity"
              help="Joints, rods or pieces."
            />
            <TextField
              id="component-length"
              label="Total length (ft)"
              {...number}
              required
              value={form.length}
              onChange={set('length')}
              error={save.error}
              field="length"
              help="For the whole row, not each joint."
            />
            <TextField id="component-od" label="Outside diameter (in)" {...number} value={form.outsideDiameter} onChange={set('outsideDiameter')} />
            <TextField
              id="component-id"
              label="Inside diameter (in)"
              {...number}
              value={form.insideDiameter}
              onChange={set('insideDiameter')}
              error={save.error}
              field="insideDiameter"
            />
            <TextField
              id="component-weight"
              label="Weight (lb/ft)"
              {...number}
              value={form.weight}
              onChange={set('weight')}
              error={save.error}
              field="weight"
            />
            <TextField id="component-grade" label="Grade" maxLength={32} value={form.grade} onChange={set('grade')} />
            <TextField id="component-connection" label="Connection" maxLength={32} value={form.connection} onChange={set('connection')} />
            <TextField id="component-coating" label="Coating" maxLength={32} value={form.coating} onChange={set('coating')} />
            <TextField id="component-manufacturer" label="Manufacturer" maxLength={64} value={form.manufacturer} onChange={set('manufacturer')} />
            <TextField id="component-model" label="Model" maxLength={64} value={form.model} onChange={set('model')} />
            <TextField id="component-serial" label="Serial number" maxLength={64} value={form.serialNumber} onChange={set('serialNumber')} />
          </div>
          <TextField id="component-comments" label="Comments" maxLength={2000} value={form.comments} onChange={set('comments')} />
          <FormError error={save.error} fields={refusable} />
          <DialogFooter>
            <Button variant="outline" onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={save.isPending || !chosenId}>
              Save
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
