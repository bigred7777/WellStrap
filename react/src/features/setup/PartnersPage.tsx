import { useState, type FormEvent } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { FieldError, FormError } from '@/components/ui/field-error'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { cn } from '@/lib/utils'
import { useDeletePartner, usePartners, useSavePartner, type Partner } from './partners'

/** The companies and people who own a share of the tenant's wells. A well lists the ones that are in it. */
export function PartnersPage() {
  const partners = usePartners(true)
  const remove = useDeletePartner()
  const [editing, setEditing] = useState<Partner | 'new' | null>(null)
  const [deleting, setDeleting] = useState<Partner | null>(null)

  return (
    <div>
      <div className="mb-6 flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Partners</h1>
          <p className="mt-1 text-sm text-slate-600">The companies and people who own a share of your wells. A well&rsquo;s Overview lists the ones in it.</p>
        </div>
        <Button onClick={() => setEditing('new')}>New partner</Button>
      </div>

      <ErrorMessage error={partners.error} />
      {partners.isPending && <p role="status" className="text-sm text-slate-500">Loading partners…</p>}
      {partners.data?.length === 0 && <p className="text-sm text-slate-600">No partners yet.</p>}

      {partners.data && partners.data.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Name</TableHead>
              <TableHead>Contact</TableHead>
              <TableHead>Phone</TableHead>
              <TableHead>Email</TableHead>
              <TableHead className="text-right">Wells</TableHead>
              <TableHead>State</TableHead>
              <TableHead className="text-right">Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {partners.data.map((partner) => (
              <TableRow key={partner.id} className={cn(!partner.isActive && 'text-slate-400')}>
                <TableCell className="font-medium">{partner.name}</TableCell>
                <TableCell>{partner.contact}</TableCell>
                <TableCell>{partner.phone}</TableCell>
                <TableCell>{partner.email}</TableCell>
                <TableCell className="text-right tabular-nums">{partner.wellCount}</TableCell>
                <TableCell>
                  <Badge variant={partner.isActive ? 'success' : 'muted'}>{partner.isActive ? 'Active' : 'Inactive'}</Badge>
                </TableCell>
                <TableCell className="space-x-2 text-right whitespace-nowrap">
                  <Button variant="outline" size="sm" onClick={() => setEditing(partner)}>
                    Edit
                  </Button>
                  <Button
                    variant="outline"
                    size="sm"
                    aria-label={`Delete ${partner.name}`}
                    onClick={() => {
                      remove.reset()
                      setDeleting(partner)
                    }}
                  >
                    Delete
                  </Button>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}

      {editing !== null && <PartnerDialog key={editing === 'new' ? 'new' : editing.id} partner={editing === 'new' ? undefined : editing} onClose={() => setEditing(null)} />}

      {deleting && (
        <ConfirmDialog
          title={`Delete ${deleting.name}?`}
          description="A partner that is in a well cannot be deleted. It can be made inactive, which keeps it where it is and stops offering it for other wells."
          confirmLabel="Delete partner"
          error={remove.error}
          busy={remove.isPending}
          onConfirm={() => remove.mutate(deleting.id, { onSuccess: () => setDeleting(null) })}
          onClose={() => setDeleting(null)}
        />
      )}
    </div>
  )
}

const short = [
  ['contact', 'Contact', 80],
  ['phone', 'Phone', 30],
  ['email', 'Email', 120],
] as const
const long = [
  ['address', 'Address', 400, 3],
  ['notes', 'Notes', 2000, 2],
] as const

function PartnerDialog({ partner, onClose }: { partner?: Partner; onClose: () => void }) {
  const [name, setName] = useState(partner?.name ?? '')
  const [values, setValues] = useState({
    contact: partner?.contact ?? '', phone: partner?.phone ?? '', email: partner?.email ?? '', address: partner?.address ?? '', notes: partner?.notes ?? '',
  })
  const [isActive, setIsActive] = useState(partner?.isActive ?? true)
  const save = useSavePartner()
  const text = (value: string) => value.trim() || null

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate(
      {
        id: partner?.id, name: name.trim(), contact: text(values.contact), phone: text(values.phone), email: text(values.email),
        address: text(values.address), notes: text(values.notes), isActive,
      },
      { onSuccess: onClose },
    )
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{partner ? `Edit ${partner.name}` : 'New partner'}</DialogTitle>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <div>
            <Label htmlFor="partner-name">Name</Label>
            <Input id="partner-name" required maxLength={80} value={name} onChange={(e) => setName(e.target.value)} />
            <FieldError error={save.error} field="name" />
          </div>
          {short.map(([key, label, max]) => (
            <div key={key}>
              <Label htmlFor={`partner-${key}`}>{label}</Label>
              <Input id={`partner-${key}`} maxLength={max} value={values[key]} onChange={(e) => setValues({ ...values, [key]: e.target.value })} />
            </div>
          ))}
          {long.map(([key, label, max, rows]) => (
            <div key={key}>
              <Label htmlFor={`partner-${key}`}>{label}</Label>
              <textarea
                id={`partner-${key}`}
                rows={rows}
                maxLength={max}
                className="w-full rounded-md border border-slate-300 px-3 py-2 text-sm"
                value={values[key]}
                onChange={(e) => setValues({ ...values, [key]: e.target.value })}
              />
            </div>
          ))}
          <label className="flex items-center gap-2 text-sm text-slate-700">
            <input type="checkbox" className="size-4 rounded border-slate-300" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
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
