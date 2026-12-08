import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FieldError, FormError } from '@/components/ui/field-error'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { useSaveOperator, type Operator } from './api'

interface Props {
  /** The operator to edit. Leave out to add one. */
  operator?: Operator
  onClose: () => void
}

const labels = [
  ['leaseIdLabel', 'Label for its own lease ID'],
  ['wellIdLabel', 'Label for its own well ID'],
  ['auxId1Label', 'Label for auxiliary ID 1'],
  ['auxId2Label', 'Label for auxiliary ID 2'],
] as const

export function OperatorDialog({ operator, onClose }: Props) {
  const [name, setName] = useState(operator?.name ?? '')
  const [isActive, setIsActive] = useState(operator?.isActive ?? true)
  const [values, setValues] = useState({
    leaseIdLabel: operator?.leaseIdLabel ?? '',
    wellIdLabel: operator?.wellIdLabel ?? '',
    auxId1Label: operator?.auxId1Label ?? '',
    auxId2Label: operator?.auxId2Label ?? '',
  })
  const save = useSaveOperator()

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate(
      {
        id: operator?.id,
        name: name.trim(),
        isActive,
        leaseIdLabel: values.leaseIdLabel.trim() || null,
        wellIdLabel: values.wellIdLabel.trim() || null,
        auxId1Label: values.auxId1Label.trim() || null,
        auxId2Label: values.auxId2Label.trim() || null,
      },
      { onSuccess: onClose },
    )
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{operator ? `Edit ${operator.name}` : 'New operator'}</DialogTitle>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <div>
            <Label htmlFor="operator-name">Name</Label>
            <Input id="operator-name" required maxLength={64} value={name} onChange={(e) => setName(e.target.value)} />
            <FieldError error={save.error} field="name" />
          </div>
          {labels.map(([key, label]) => (
            <div key={key}>
              <Label htmlFor={`operator-${key}`}>{label}</Label>
              <Input
                id={`operator-${key}`}
                maxLength={32}
                value={values[key]}
                onChange={(e) => setValues({ ...values, [key]: e.target.value })}
              />
            </div>
          ))}
          <label className="flex items-center gap-2 text-sm text-slate-700">
            <input
              type="checkbox"
              className="size-4 rounded border-slate-300"
              checked={isActive}
              onChange={(e) => setIsActive(e.target.checked)}
            />
            Active
          </label>
          <FormError error={save.error} fields={['name']} />
          <DialogFooter>
            <Button variant="outline" onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={save.isPending}>
              Save
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
