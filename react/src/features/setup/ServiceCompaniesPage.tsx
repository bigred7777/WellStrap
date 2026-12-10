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
import { useDeleteServiceCompany, useSaveServiceCompany, useServiceCompanies, type ServiceCompany } from './jobCostLists'

/** Who does the work and sells the parts. A line of cost may name one. */
export function ServiceCompaniesPage() {
  const companies = useServiceCompanies(true)
  const remove = useDeleteServiceCompany()
  const [editing, setEditing] = useState<ServiceCompany | 'new' | null>(null)
  const [deleting, setDeleting] = useState<ServiceCompany | null>(null)

  return (
    <div>
      <div className="mb-6 flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Service companies</h1>
          <p className="mt-1 text-sm text-slate-600">Who did the work or sold the part. The vendor number is your own, if you keep one.</p>
        </div>
        <Button onClick={() => setEditing('new')}>New service company</Button>
      </div>

      <ErrorMessage error={companies.error} />
      {companies.isPending && <p role="status" className="text-sm text-slate-500">Loading service companies…</p>}
      {companies.data?.length === 0 && <p className="text-sm text-slate-600">No service companies yet.</p>}

      {companies.data && companies.data.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Name</TableHead>
              <TableHead>Short name</TableHead>
              <TableHead>Vendor number</TableHead>
              <TableHead>Phone</TableHead>
              <TableHead>State</TableHead>
              <TableHead className="text-right">Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {companies.data.map((company) => (
              <TableRow key={company.id} className={cn(!company.isActive && 'text-slate-400')}>
                <TableCell className="font-medium">{company.name}</TableCell>
                <TableCell>{company.shortName}</TableCell>
                <TableCell>{company.vendorNumber}</TableCell>
                <TableCell>{company.phone}</TableCell>
                <TableCell>
                  <Badge variant={company.isActive ? 'success' : 'muted'}>{company.isActive ? 'Active' : 'Inactive'}</Badge>
                </TableCell>
                <TableCell className="space-x-2 text-right">
                  <Button variant="outline" size="sm" onClick={() => setEditing(company)}>
                    Edit
                  </Button>
                  <Button
                    variant="outline"
                    size="sm"
                    aria-label={`Delete ${company.name}`}
                    onClick={() => {
                      remove.reset()
                      setDeleting(company)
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

      {editing !== null && (
        <ServiceCompanyDialog key={editing === 'new' ? 'new' : editing.id} company={editing === 'new' ? undefined : editing} onClose={() => setEditing(null)} />
      )}

      {deleting && (
        <ConfirmDialog
          title={`Delete ${deleting.name}?`}
          description="A company that is named on a cost cannot be deleted. It can be made inactive, which takes it out of the choices for new costs."
          confirmLabel="Delete service company"
          error={remove.error}
          busy={remove.isPending}
          onConfirm={() => remove.mutate(deleting.id, { onSuccess: () => setDeleting(null) })}
          onClose={() => setDeleting(null)}
        />
      )}
    </div>
  )
}

const optional = [
  ['shortName', 'Short name', 30],
  ['vendorNumber', 'Vendor number', 30],
  ['phone', 'Phone', 30],
] as const

function ServiceCompanyDialog({ company, onClose }: { company?: ServiceCompany; onClose: () => void }) {
  const [name, setName] = useState(company?.name ?? '')
  const [values, setValues] = useState({ shortName: company?.shortName ?? '', vendorNumber: company?.vendorNumber ?? '', phone: company?.phone ?? '' })
  const [isActive, setIsActive] = useState(company?.isActive ?? true)
  const save = useSaveServiceCompany()

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate(
      {
        id: company?.id,
        name: name.trim(),
        shortName: values.shortName.trim() || null,
        vendorNumber: values.vendorNumber.trim() || null,
        phone: values.phone.trim() || null,
        isActive,
      },
      { onSuccess: onClose },
    )
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{company ? `Edit ${company.name}` : 'New service company'}</DialogTitle>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <div>
            <Label htmlFor="service-company-name">Name</Label>
            <Input id="service-company-name" required maxLength={80} value={name} onChange={(e) => setName(e.target.value)} />
            <FieldError error={save.error} field="name" />
          </div>
          {optional.map(([key, label, max]) => (
            <div key={key}>
              <Label htmlFor={`service-company-${key}`}>{label}</Label>
              <Input id={`service-company-${key}`} maxLength={max} value={values[key]} onChange={(e) => setValues({ ...values, [key]: e.target.value })} />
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
