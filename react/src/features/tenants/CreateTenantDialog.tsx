import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { useTimeZoneChoices } from '@/features/setup/timeZone'
import { ZoneField } from '@/features/setup/ZoneField'
import { TenantTier, tierLabel, useCreateTenant } from './api'
import { ConnectionTest } from './ConnectionTest'

interface Props {
  open: boolean
  onOpenChange: (open: boolean) => void
}

const emptyForm = { name: '', tier: TenantTier.Shared as TenantTier, email: '', password: '', connectionString: '', timeZone: '' }

export function CreateTenantDialog({ open, onOpenChange }: Props) {
  const [form, setForm] = useState(emptyForm)
  const create = useCreateTenant()
  const zones = useTimeZoneChoices()
  // Until one is chosen the field stands on the server's zone.
  const timeZone = form.timeZone || zones.data?.server || ''
  const isDedicated = form.tier === TenantTier.Dedicated

  function close() {
    setForm(emptyForm)
    create.reset()
    onOpenChange(false)
  }

  function submit(event: FormEvent) {
    event.preventDefault()
    create.mutate(
      {
        name: form.name.trim(),
        tier: form.tier,
        adminEmailAddress: form.email.trim(),
        adminPassword: form.password,
        connectionString: isDedicated ? form.connectionString.trim() : null,
        timeZone,
      },
      { onSuccess: close },
    )
  }

  return (
    <Dialog open={open} onOpenChange={(next) => (next ? onOpenChange(true) : close())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>New tenant</DialogTitle>
          <DialogDescription>
            Creates the tenant and its administrator. The tier cannot be changed afterwards.
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={submit} className="space-y-4">
          <div>
            <Label htmlFor="tenant-name">Name</Label>
            <Input
              id="tenant-name"
              required
              maxLength={63}
              pattern="[a-z0-9]([a-z0-9-]*[a-z0-9])?"
              aria-describedby="tenant-name-help"
              value={form.name}
              onChange={(e) => setForm({ ...form, name: e.target.value })}
            />
            <p id="tenant-name-help" className="mt-1 text-xs text-slate-500">
              This is also the tenant's web address, so use only lowercase letters, digits and hyphens.
            </p>
          </div>

          <div>
            <Label htmlFor="tenant-tier">Tier</Label>
            <Select
              id="tenant-tier"
              value={form.tier}
              onChange={(e) => setForm({ ...form, tier: Number(e.target.value) as TenantTier })}
            >
              <option value={TenantTier.Shared}>{tierLabel[TenantTier.Shared]}</option>
              <option value={TenantTier.Dedicated}>{tierLabel[TenantTier.Dedicated]}</option>
            </Select>
            <p className="mt-1 text-xs text-slate-500">
              {isDedicated
                ? 'The tenant gets its own database, created from the connection string below.'
                : 'The tenant’s data is kept in the central database.'}
            </p>
          </div>

          {isDedicated && (
            <div>
              <Label htmlFor="tenant-connection-string">Connection string</Label>
              <Input
                id="tenant-connection-string"
                required
                maxLength={1024}
                autoComplete="off"
                value={form.connectionString}
                onChange={(e) => setForm({ ...form, connectionString: e.target.value })}
              />
              <ConnectionTest connectionString={form.connectionString} />
            </div>
          )}

          <ZoneField
            id="tenant-time-zone"
            value={timeZone}
            onChange={(zone) => setForm({ ...form, timeZone: zone })}
            choices={zones.data}
            hint="This zone's clock decides what counts as today and now for everyone in the tenant. It can be changed later in Setup."
          />

          <div>
            <Label htmlFor="tenant-admin-email">Administrator email</Label>
            <Input
              id="tenant-admin-email"
              type="email"
              required
              maxLength={256}
              value={form.email}
              onChange={(e) => setForm({ ...form, email: e.target.value })}
            />
          </div>

          <div>
            <Label htmlFor="tenant-admin-password">Administrator password</Label>
            <Input
              id="tenant-admin-password"
              type="password"
              required
              maxLength={128}
              autoComplete="new-password"
              value={form.password}
              onChange={(e) => setForm({ ...form, password: e.target.value })}
            />
          </div>

          <ErrorMessage error={create.error} />

          <DialogFooter>
            <Button variant="outline" onClick={close}>
              Cancel
            </Button>
            <Button type="submit" disabled={create.isPending || !zones.data}>
              {create.isPending ? 'Creating…' : 'Create tenant'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
