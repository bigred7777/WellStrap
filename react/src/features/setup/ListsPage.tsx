import { useState } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import {
  listKinds,
  useClasses,
  useDeleteCodedEntry,
  useDeleteListItem,
  useLiftTypes,
  useListItems,
  useStatuses,
} from './api'
import { ListEntryDialog, type ListEntry } from './ListEntryDialog'
import { listDefinitions } from './lists'

function yesNo(value: boolean | undefined) {
  return value ? 'Yes' : ''
}

/** The lists this tenant chooses from when describing a well. */
export function ListsPage() {
  const [listKey, setListKey] = useState(listDefinitions[0].key)
  const [showInactive, setShowInactive] = useState(false)
  const [editing, setEditing] = useState<ListEntry | 'new' | null>(null)
  const [deleting, setDeleting] = useState<ListEntry | null>(null)

  const list = listDefinitions.find((x) => x.key === listKey)!

  // Only the chosen list is read.
  const statuses = useStatuses(list.coded === 'status')
  const classes = useClasses(list.coded === 'class')
  const liftTypes = useLiftTypes(list.coded === 'lift-type')
  const items = useListItems(list.kind ?? listKinds.field, list.kind !== undefined)
  const query =
    list.coded === 'status' ? statuses : list.coded === 'class' ? classes : list.coded === 'lift-type' ? liftTypes : items

  const removeItem = useDeleteListItem()
  const removeCoded = useDeleteCodedEntry(list.coded ?? 'status')
  const remove = list.coded ? removeCoded : removeItem

  const entries = ((query.data ?? []) as ListEntry[]).filter((x) => showInactive || x.isActive)
  const isStatus = list.coded === 'status'
  const isClass = list.coded === 'class'

  return (
    <div>
      <div className="mb-6 flex items-center justify-between">
        <h1 className="text-2xl font-semibold">Lists</h1>
        <Button onClick={() => setEditing('new')}>New {list.singular}</Button>
      </div>

      <div className="mb-4 flex flex-wrap items-end gap-6">
        <div className="w-64">
          <Label htmlFor="list-choice">List</Label>
          <Select id="list-choice" value={listKey} onChange={(e) => setListKey(e.target.value)}>
            {listDefinitions.map((x) => (
              <option key={x.key} value={x.key}>
                {x.label}
              </option>
            ))}
          </Select>
        </div>
        <label className="flex h-9 items-center gap-2 text-sm text-slate-700">
          <input
            type="checkbox"
            className="size-4 rounded border-slate-300"
            checked={showInactive}
            onChange={(e) => setShowInactive(e.target.checked)}
          />
          Show inactive
        </label>
      </div>

      <ErrorMessage error={query.error} />
      {query.isPending && <p role="status" className="text-sm text-slate-500">Loading {list.label.toLowerCase()}…</p>}
      {query.data && entries.length === 0 && <p className="text-sm text-slate-600">Nothing in this list yet.</p>}

      {entries.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              {list.coded && <TableHead>Code</TableHead>}
              <TableHead>Name</TableHead>
              {(isStatus || isClass) && <TableHead>Producing</TableHead>}
              {isStatus && <TableHead>In allocation</TableHead>}
              {isStatus && <TableHead>Injection reporting</TableHead>}
              {isClass && <TableHead>Injection</TableHead>}
              <TableHead>State</TableHead>
              <TableHead className="text-right">Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {entries.map((entry) => (
              <TableRow key={entry.id}>
                {list.coded && <TableCell className="font-mono text-xs">{entry.code}</TableCell>}
                <TableCell className="font-medium">{entry.name}</TableCell>
                {(isStatus || isClass) && <TableCell>{yesNo(entry.isProducing)}</TableCell>}
                {isStatus && <TableCell>{yesNo(entry.includeInAllocation)}</TableCell>}
                {isStatus && <TableCell>{yesNo(entry.injectionReportingRequired)}</TableCell>}
                {isClass && <TableCell>{yesNo(entry.isInjection)}</TableCell>}
                <TableCell>
                  <Badge variant={entry.isActive ? 'success' : 'muted'}>{entry.isActive ? 'Active' : 'Inactive'}</Badge>
                </TableCell>
                <TableCell className="space-x-2 text-right">
                  <Button variant="outline" size="sm" aria-label={`Edit ${entry.name}`} onClick={() => setEditing(entry)}>
                    Edit
                  </Button>
                  <Button
                    variant="outline"
                    size="sm"
                    aria-label={`Delete ${entry.name}`}
                    onClick={() => {
                      remove.reset()
                      setDeleting(entry)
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
        <ListEntryDialog
          key={`${list.key}-${editing === 'new' ? 'new' : editing.id}`}
          list={list}
          entry={editing === 'new' ? undefined : editing}
          onClose={() => setEditing(null)}
        />
      )}

      {deleting && (
        <ConfirmDialog
          title={`Delete ${deleting.name}?`}
          description="An entry that any well has used cannot be deleted. Make it inactive instead."
          confirmLabel={`Delete ${list.singular}`}
          error={remove.error}
          busy={remove.isPending}
          onConfirm={() => remove.mutate(deleting.id, { onSuccess: () => setDeleting(null) })}
          onClose={() => setDeleting(null)}
        />
      )}
    </div>
  )
}
