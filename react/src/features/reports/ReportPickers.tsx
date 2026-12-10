import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import { useWell, useWells } from '@/features/wells/api'
import { useWellDetail } from '@/features/wells/detail/api'
import { formatDate, wellName } from '@/features/wells/format'

/**
 * Chooses the one well a report is about. A tenant may have thousands of wells, so the well is
 * found by typing part of its lease or number rather than picked from a list of all of them. Only
 * wells the user can see are ever offered: the search is the well list's own.
 */
export function WellPicker({ wellId, onChange }: { wellId: string | undefined; onChange: (wellId: string | undefined) => void }) {
  const [find, setFind] = useState('')
  const wanted = find.trim()

  if (wellId) {
    return (
      <div>
        <Label>Well</Label>
        <div className="flex h-9 items-center gap-3">
          <ChosenWell wellId={wellId} />
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => {
              setFind('')
              onChange(undefined)
            }}
          >
            Change well
          </Button>
        </div>
      </div>
    )
  }

  return (
    <div className="w-72">
      <Label htmlFor="report-well">Well</Label>
      <Input id="report-well" type="search" placeholder="Type a lease or well number" value={find} onChange={(event) => setFind(event.target.value)} />
      {wanted !== '' && <FoundWells wanted={wanted} onChoose={onChange} />}
    </div>
  )
}

/** The chosen well by name. Asked for only once a well is chosen. */
function ChosenWell({ wellId }: { wellId: string }) {
  const chosen = useWell(wellId)
  return (
    <span className="text-sm font-medium">
      {chosen.data ? wellName(chosen.data.lease.name, chosen.data.wellNumber) : chosen.error ? 'A well you cannot open' : '…'}
    </span>
  )
}

/** Wells matching what was typed. Asked for only once something is typed. */
function FoundWells({ wanted, onChoose }: { wanted: string; onChoose: (wellId: string) => void }) {
  const found = useWells({ filter: wanted })
  return (
    <ul className="mt-1 max-h-56 overflow-auto rounded-md border border-slate-200 bg-white text-sm">
      {(found.data?.items ?? []).slice(0, 10).map((well) => (
        <li key={well.id}>
          <button type="button" className="block w-full px-3 py-1.5 text-left hover:bg-slate-50" onClick={() => onChoose(well.id)}>
            {wellName(well.leaseName, well.wellNumber)}
          </button>
        </li>
      ))}
      {found.data && found.data.items.length === 0 && <li className="px-3 py-1.5 text-slate-600">No well matches.</li>}
      {found.data && found.data.totalCount > 10 && <li className="px-3 py-1.5 text-slate-500">And {found.data.totalCount - 10} more: type more to narrow it.</li>}
    </ul>
  )
}

/** Chooses one of a well's strings, in the hole or pulled, for a report about a single string. */
export function StringPicker({ wellId, stringId, onChange }: { wellId: string; stringId: string | undefined; onChange: (stringId: string | undefined) => void }) {
  const detail = useWellDetail(wellId).data
  const strings = (detail?.wellbores ?? [])
    .flatMap((bore) => [...bore.strings, ...bore.completions.flatMap((completion) => completion.strings)])
    .sort((a, b) => a.kind - b.kind || b.runDate.localeCompare(a.runDate))

  return (
    <div className="w-80">
      <Label htmlFor="report-record">String</Label>
      <Select id="report-record" value={stringId ?? ''} onChange={(event) => onChange(event.target.value || undefined)}>
        <option value="">Choose a string</option>
        {strings.map((item) => (
          <option key={item.id} value={item.id}>
            {item.stringType.name} · run {formatDate(item.runDate)}
            {item.pulledDate ? ` · pulled ${formatDate(item.pulledDate)}` : ''}
          </option>
        ))}
      </Select>
    </div>
  )
}
