import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FieldError, FormError } from '@/components/ui/field-error'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { offered, useSaveLease, type Lease, type Operator } from './api'

interface Props {
  lease?: Lease
  operators: Operator[]
  /** The operator chosen in the page's filter, used as the starting value for a new lease. */
  defaultOperatorId?: string
  onClose: () => void
}

export function LeaseDialog({ lease, operators, defaultOperatorId, onClose }: Props) {
  const [operatorId, setOperatorId] = useState(lease?.operatorId ?? defaultOperatorId ?? '')
  const [name, setName] = useState(lease?.name ?? '')
  const [officialName, setOfficialName] = useState(lease?.officialName ?? '')
  const [regulatoryId, setRegulatoryId] = useState(lease?.regulatoryId ?? '')
  const [regulatoryDistrict, setRegulatoryDistrict] = useState(lease?.regulatoryDistrict ?? '')
  const [companyLeaseId, setCompanyLeaseId] = useState(lease?.companyLeaseId ?? '')
  const [comments, setComments] = useState(lease?.comments ?? '')
  const save = useSaveLease()

  const chosenOperator = operators.find((x) => x.id === operatorId)

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate(
      {
        id: lease?.id,
        operatorId,
        name: name.trim(),
        officialName: officialName.trim() || null,
        regulatoryId: regulatoryId.trim() || null,
        regulatoryDistrict: regulatoryDistrict.trim() || null,
        companyLeaseId: companyLeaseId.trim() || null,
        comments: comments.trim() || null,
      },
      { onSuccess: onClose },
    )
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{lease ? `Edit ${lease.name}` : 'New lease'}</DialogTitle>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <div>
            <Label htmlFor="lease-operator">Operator</Label>
            <Select id="lease-operator" required value={operatorId} onChange={(e) => setOperatorId(e.target.value)}>
              <option value="">Choose an operator</option>
              {offered(operators, lease?.operatorId).map((x) => (
                <option key={x.id} value={x.id}>
                  {x.name}
                </option>
              ))}
            </Select>
          </div>
          <div>
            <Label htmlFor="lease-name">Name</Label>
            <Input id="lease-name" required maxLength={64} value={name} onChange={(e) => setName(e.target.value)} />
            <FieldError error={save.error} field="name" />
          </div>
          <div>
            <Label htmlFor="lease-official">Official name</Label>
            <Input id="lease-official" maxLength={128} value={officialName} onChange={(e) => setOfficialName(e.target.value)} />
          </div>
          <div>
            <Label htmlFor="lease-regulatory">Regulatory ID</Label>
            <Input id="lease-regulatory" maxLength={32} value={regulatoryId} onChange={(e) => setRegulatoryId(e.target.value)} />
          </div>
          <div>
            <Label htmlFor="lease-district">Regulatory district</Label>
            <Input id="lease-district" maxLength={10} className="w-32" value={regulatoryDistrict} onChange={(e) => setRegulatoryDistrict(e.target.value)} />
            <p className="mt-1 text-xs text-slate-500">Shown on the monthly regulatory statement.</p>
          </div>
          <div>
            <Label htmlFor="lease-company-id">{chosenOperator?.leaseIdLabel ?? 'Company lease ID'}</Label>
            <Input id="lease-company-id" maxLength={64} value={companyLeaseId} onChange={(e) => setCompanyLeaseId(e.target.value)} />
          </div>
          <div>
            <Label htmlFor="lease-comments">Comments</Label>
            <Input id="lease-comments" maxLength={2000} value={comments} onChange={(e) => setComments(e.target.value)} />
          </div>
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
