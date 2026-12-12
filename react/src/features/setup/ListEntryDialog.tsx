import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FieldError, FormError } from '@/components/ui/field-error'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import {
  componentKinds,
  componentSymbolLabels,
  plugSymbolLabels,
  stringKindLabels,
  stringKinds,
  useSaveCodedEntry,
  useSaveListItem,
  type CompletionClass,
  type CompletionStatus,
  type ListItem,
  type ComponentSymbol,
  type PlugSymbol,
  type StringKind,
} from './api'
import { codeLabel, dispositionProducts, useDispositionCodes, type DispositionCode, type DispositionProduct } from './dispositionCodes'
import { listKinds } from './api'
import type { ListDefinition } from './lists'

export type ListEntry = Partial<CompletionStatus & CompletionClass> &
  Pick<ListItem, 'id' | 'name' | 'isActive' | 'sortOrder' | 'oilDispositionCodeId' | 'gasDispositionCodeId'> & { kind?: StringKind; isMainPipe?: boolean; symbol?: number }

const allStringKinds: StringKind[] = [stringKinds.casing, stringKinds.liner, stringKinds.tubing, stringKinds.rods]

interface Props {
  list: ListDefinition
  entry?: ListEntry
  onClose: () => void
}

function Flag({ label, checked, onChange }: { label: string; checked: boolean; onChange: (value: boolean) => void }) {
  return (
    <label className="flex items-center gap-2 text-sm text-slate-700">
      <input
        type="checkbox"
        className="size-4 rounded border-slate-300"
        checked={checked}
        onChange={(e) => onChange(e.target.checked)}
      />
      {label}
    </label>
  )
}

/** Picks one of a product's disposition codes: the active ones, and the one already chosen even if it no longer is. */
function CodePicker({
  id, label, hint, product, codes, value, onChange,
}: {
  id: string
  label: string
  hint: string
  product: DispositionProduct
  codes: DispositionCode[]
  value: string
  onChange: (value: string) => void
}) {
  return (
    <div>
      <Label htmlFor={id}>{label}</Label>
      <Select id={id} value={value} onChange={(e) => onChange(e.target.value)}>
        <option value="">None</option>
        {codes
          .filter((x) => x.product === product && (x.isActive || x.id === value))
          .map((x) => (
            <option key={x.id} value={x.id}>
              {codeLabel(x)}
              {x.isActive ? '' : ' (inactive)'}
            </option>
          ))}
      </Select>
      <p className="mt-1 text-xs text-slate-500">{hint}</p>
    </div>
  )
}

export function ListEntryDialog({ list, entry, onClose }: Props) {
  const [code, setCode] = useState(entry?.code ?? '')
  const [name, setName] = useState(entry?.name ?? '')
  const [sortOrder, setSortOrder] = useState(String(entry?.sortOrder ?? 0))
  const [isActive, setIsActive] = useState(entry?.isActive ?? true)
  const [isProducing, setIsProducing] = useState(entry?.isProducing ?? false)
  const [includeInAllocation, setIncludeInAllocation] = useState(entry?.includeInAllocation ?? false)
  const [injectionReportingRequired, setInjectionReportingRequired] = useState(entry?.injectionReportingRequired ?? false)
  const [statusOnlyMaySet, setStatusOnlyMaySet] = useState(entry?.statusOnlyMaySet ?? true)
  const [isInjection, setIsInjection] = useState(entry?.isInjection ?? false)
  const [kind, setKind] = useState(String(entry?.kind ?? stringKinds.casing))
  const [isMainPipe, setIsMainPipe] = useState(entry?.isMainPipe ?? false)
  const [symbol, setSymbol] = useState(String(entry?.symbol ?? 0))
  const [oilCode, setOilCode] = useState(entry?.oilDispositionCodeId ?? '')
  const [gasCode, setGasCode] = useState(entry?.gasDispositionCodeId ?? '')
  const isMeterType = list.kind === listKinds.meterType
  const isDisposition = list.kind === listKinds.runTicketDisposition
  const codes = useDispositionCodes(isMeterType || isDisposition).data ?? []
  const symbolLabels: Record<number, string> | null =
    list.detail === 'component-type' ? componentSymbolLabels : list.detail === 'plug-type' ? plugSymbolLabels : null

  const endpoint = list.coded ?? list.detail
  const hasCode = list.coded !== undefined || list.detail === 'string-type'
  const hasKind = list.detail === 'string-type' || list.detail === 'component-type'
  const saveItem = useSaveListItem()
  const saveCoded = useSaveCodedEntry(endpoint ?? 'status')
  const save = endpoint ? saveCoded : saveItem

  function submit(event: FormEvent) {
    event.preventDefault()
    const common = { id: entry?.id, name: name.trim(), isActive, sortOrder: Number(sortOrder) || 0 }
    const options = { onSuccess: onClose }

    if (list.kind !== undefined) {
      // What is sent is what is kept, so the codes go with every save of a list that has them.
      const coded = isMeterType
        ? { oilDispositionCodeId: oilCode || null, gasDispositionCodeId: gasCode || null }
        : isDisposition
          ? { oilDispositionCodeId: oilCode || null }
          : {}
      saveItem.mutate({ ...common, kind: list.kind, ...coded }, options)
    } else if (list.coded === 'status') {
      saveCoded.mutate({ ...common, code: code.trim(), isProducing, includeInAllocation, injectionReportingRequired, statusOnlyMaySet }, options)
    } else if (list.coded === 'class') {
      saveCoded.mutate({ ...common, code: code.trim(), isProducing, isInjection }, options)
    } else if (list.detail === 'string-type') {
      saveCoded.mutate({ ...common, code: code.trim(), kind: Number(kind) as StringKind }, options)
    } else if (list.detail === 'component-type') {
      saveCoded.mutate({ ...common, kind: Number(kind) as StringKind, isMainPipe, symbol: Number(symbol) as ComponentSymbol }, options)
    } else if (list.detail === 'plug-type') {
      saveCoded.mutate({ ...common, symbol: Number(symbol) as PlugSymbol }, options)
    } else if (list.detail) {
      saveCoded.mutate(common, options)
    } else {
      saveCoded.mutate({ ...common, code: code.trim() }, options)
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{entry ? `Edit ${entry.name}` : `New ${list.singular}`}</DialogTitle>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          {hasCode && (
            <div>
              <Label htmlFor="entry-code">Code</Label>
              <Input id="entry-code" required maxLength={8} value={code} onChange={(e) => setCode(e.target.value)} />
              <FieldError error={save.error} field="code" />
            </div>
          )}
          <div>
            <Label htmlFor="entry-name">Name</Label>
            <Input id="entry-name" required maxLength={64} value={name} onChange={(e) => setName(e.target.value)} />
            <FieldError error={save.error} field="name" />
          </div>
          {hasKind && (
            <div>
              <Label htmlFor="entry-kind">Kind</Label>
              <Select id="entry-kind" value={kind} onChange={(e) => setKind(e.target.value)}>
                {(list.detail === 'string-type' ? allStringKinds : componentKinds).map((x) => (
                  <option key={x} value={x}>
                    {stringKindLabels[x]}
                  </option>
                ))}
              </Select>
              <FieldError error={save.error} field="kind" />
            </div>
          )}
          {symbolLabels && (
            <div>
              <Label htmlFor="entry-symbol">Drawn as</Label>
              <Select id="entry-symbol" value={symbol} onChange={(e) => setSymbol(e.target.value)}>
                {Object.entries(symbolLabels).map(([value, label]) => (
                  <option key={value} value={value}>
                    {label}
                  </option>
                ))}
              </Select>
              <p className="mt-1 text-xs text-slate-500">How the schematic draws it.</p>
            </div>
          )}
          {isMeterType && (
            <>
              <CodePicker
                id="entry-oil-code"
                label="Oil disposition code"
                hint="What oil through a meter of this type is reported as."
                product={dispositionProducts.oil}
                codes={codes}
                value={oilCode}
                onChange={setOilCode}
              />
              <CodePicker
                id="entry-gas-code"
                label="Gas disposition code"
                hint="A type can be on oil meters and on gas meters, so it has a code for each."
                product={dispositionProducts.gas}
                codes={codes}
                value={gasCode}
                onChange={setGasCode}
              />
            </>
          )}
          {isDisposition && (
            <CodePicker
              id="entry-oil-code"
              label="Disposition code"
              hint="What a run ticket with this disposition is reported as. With none, its barrels are under No code."
              product={dispositionProducts.oil}
              codes={codes}
              value={oilCode}
              onChange={setOilCode}
            />
          )}
          <div>
            <Label htmlFor="entry-sort">Sort order</Label>
            <Input id="entry-sort" type="number" value={sortOrder} onChange={(e) => setSortOrder(e.target.value)} />
          </div>
          {(list.coded === 'status' || list.coded === 'class') && (
            <Flag label="Producing" checked={isProducing} onChange={setIsProducing} />
          )}
          {list.coded === 'status' && (
            <>
              <Flag label="Include in allocation" checked={includeInAllocation} onChange={setIncludeInAllocation} />
              <Flag
                label="Injection reporting required"
                checked={injectionReportingRequired}
                onChange={setInjectionReportingRequired}
              />
              <Flag label="May be set by someone who can only change status" checked={statusOnlyMaySet} onChange={setStatusOnlyMaySet} />
            </>
          )}
          {list.coded === 'class' && <Flag label="Injection" checked={isInjection} onChange={setIsInjection} />}
          {list.detail === 'component-type' && (
            <Flag label="Main pipe or rod" checked={isMainPipe} onChange={setIsMainPipe} />
          )}
          <Flag label="Active" checked={isActive} onChange={setIsActive} />
          <FormError error={save.error} fields={['name', 'code', 'kind']} />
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
