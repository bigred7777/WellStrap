import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FieldError, FormError } from '@/components/ui/field-error'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { offered, useSaveBattery, type Battery, type Operator } from './api'

interface Props {
  battery?: Battery
  operators: Operator[]
  onClose: () => void
}

export function BatteryDialog({ battery, operators, onClose }: Props) {
  const [operatorId, setOperatorId] = useState(battery?.operatorId ?? '')
  const [name, setName] = useState(battery?.name ?? '')
  const [isActive, setIsActive] = useState(battery?.isActive ?? true)
  const save = useSaveBattery()

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate({ id: battery?.id, operatorId, name: name.trim(), isActive }, { onSuccess: onClose })
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{battery ? `Edit ${battery.name}` : 'New battery'}</DialogTitle>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <div>
            <Label htmlFor="battery-operator">Operator</Label>
            <Select id="battery-operator" required value={operatorId} onChange={(e) => setOperatorId(e.target.value)}>
              <option value="">Choose an operator</option>
              {offered(operators, battery?.operatorId).map((x) => (
                <option key={x.id} value={x.id}>
                  {x.name}
                </option>
              ))}
            </Select>
          </div>
          <div>
            <Label htmlFor="battery-name">Name</Label>
            <Input id="battery-name" required maxLength={64} value={name} onChange={(e) => setName(e.target.value)} />
            <FieldError error={save.error} field="name" />
          </div>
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
