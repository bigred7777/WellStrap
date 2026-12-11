import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FieldError, FormError } from '@/components/ui/field-error'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { numberOrNull } from '@/features/wells/format'
import { listKinds, offered, useListItems, useSaveBattery, type Battery, type Operator } from './api'

/** What the dialog needs of a battery; the list and the equipment page both have it. */
type EditedBattery = Pick<Battery, 'id' | 'operatorId' | 'name' | 'isActive' | 'routeId' | 'latitude' | 'longitude' | 'comminglePermit' | 'comments'>

interface Props {
  battery?: EditedBattery
  operators: Operator[]
  onClose: () => void
}

export function BatteryDialog({ battery, operators, onClose }: Props) {
  const [operatorId, setOperatorId] = useState(battery?.operatorId ?? '')
  const [name, setName] = useState(battery?.name ?? '')
  const [isActive, setIsActive] = useState(battery?.isActive ?? true)
  const [routeId, setRouteId] = useState(battery?.routeId ?? '')
  const [latitude, setLatitude] = useState(battery?.latitude?.toString() ?? '')
  const [longitude, setLongitude] = useState(battery?.longitude?.toString() ?? '')
  const [comminglePermit, setComminglePermit] = useState(battery?.comminglePermit ?? '')
  const [comments, setComments] = useState(battery?.comments ?? '')
  const routes = useListItems(listKinds.route)
  const save = useSaveBattery()

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate(
      {
        id: battery?.id,
        operatorId,
        name: name.trim(),
        isActive,
        routeId: routeId || null,
        latitude: numberOrNull(latitude),
        longitude: numberOrNull(longitude),
        comminglePermit: comminglePermit.trim() || null,
        comments: comments.trim() || null,
      },
      { onSuccess: onClose },
    )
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
          <div>
            <Label htmlFor="battery-route">Route</Label>
            <Select id="battery-route" value={routeId} onChange={(e) => setRouteId(e.target.value)}>
              <option value="">No route</option>
              {offered(routes.data, battery?.routeId).map((x) => (
                <option key={x.id} value={x.id}>
                  {x.name}
                </option>
              ))}
            </Select>
            <p className="mt-1 text-xs text-slate-500">The gauging list groups batteries by route.</p>
          </div>
          <div className="grid grid-cols-2 gap-4">
            <div>
              <Label htmlFor="battery-latitude">Latitude</Label>
              <Input id="battery-latitude" inputMode="decimal" value={latitude} onChange={(e) => setLatitude(e.target.value)} />
              <FieldError error={save.error} field="latitude" />
            </div>
            <div>
              <Label htmlFor="battery-longitude">Longitude</Label>
              <Input id="battery-longitude" inputMode="decimal" value={longitude} onChange={(e) => setLongitude(e.target.value)} />
            </div>
          </div>
          <div>
            <Label htmlFor="battery-permit">Commingle permit</Label>
            <Input id="battery-permit" maxLength={20} className="w-48" value={comminglePermit} onChange={(e) => setComminglePermit(e.target.value)} />
            <p className="mt-1 text-xs text-slate-500">For a battery that takes more than one lease. Shown on the monthly regulatory statement.</p>
          </div>
          <div>
            <Label htmlFor="battery-comments">Comments</Label>
            <textarea
              id="battery-comments"
              rows={2}
              maxLength={2000}
              className="w-full rounded-md border border-slate-300 px-3 py-2 text-sm shadow-sm focus:border-brand-600 focus:outline-none"
              value={comments}
              onChange={(e) => setComments(e.target.value)}
            />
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
          <FormError error={save.error} fields={['name', 'latitude']} />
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
