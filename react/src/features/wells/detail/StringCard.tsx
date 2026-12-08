import { useState } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatDate } from '../format'
import { useMoveComponent, type StringComponent, type TubularString } from './api'
import { interval, num } from './format'

export type StringAction =
  | { kind: 'edit'; string: TubularString }
  | { kind: 'pull'; string: TubularString }
  | { kind: 'delete-string'; string: TubularString }
  | { kind: 'component'; string: TubularString; component?: StringComponent }
  | { kind: 'delete-component'; string: TubularString; component: StringComponent }

interface Props {
  wellId: string
  string: TubularString
  canEdit: boolean
  canDelete: boolean
  onAction: (action: StringAction) => void
}

/** A component's description for a button: "Packer at 8,100 ft". Several rows can share a type, so the depth tells them apart. */
const describe = (component: StringComponent) => `${component.componentType.name} at ${num(component.top)} ft`

/** One string: when it was run, where it sits, and its components from the top down. */
export function StringCard({ wellId, string, canEdit, canDelete, onAction }: Props) {
  // A string in the hole opens with its tally showing; a pulled one starts closed.
  const [open, setOpen] = useState(string.isInHole)
  const move = useMoveComponent(wellId)
  const title = `${string.stringType.name}, run ${formatDate(string.runDate)}`
  const count = string.components.length

  return (
    <article aria-label={title} className="rounded-lg border border-slate-200">
      <div className="flex flex-wrap items-center justify-between gap-3 px-4 py-3">
        <div className="flex flex-wrap items-center gap-3">
          <h3 className="text-sm font-semibold text-slate-900">{string.stringType.name}</h3>
          <span className="text-sm text-slate-600">Run {formatDate(string.runDate)}</span>
          {string.pulledDate ? (
            <Badge variant="muted">Pulled {formatDate(string.pulledDate)}</Badge>
          ) : (
            !string.isInHole && <Badge variant="muted">Not in the hole</Badge>
          )}
          <span className="text-sm text-slate-600 tabular-nums">
            {count === 0 ? `Top at ${num(string.topDepth)} ft` : interval(string.topDepth, string.bottomDepth)}
          </span>
        </div>
        <div className="flex flex-wrap gap-2">
          <Button variant="outline" size="sm" aria-expanded={open} onClick={() => setOpen(!open)}>
            {open ? 'Hide components' : `Show components (${count})`}
          </Button>
          {canEdit && (
            <>
              <Button variant="outline" size="sm" onClick={() => onAction({ kind: 'edit', string })}>
                Edit
              </Button>
              {!string.pulledDate && (
                <Button variant="outline" size="sm" onClick={() => onAction({ kind: 'pull', string })}>
                  Pull string
                </Button>
              )}
            </>
          )}
          {canDelete && (
            <Button variant="outline" size="sm" onClick={() => onAction({ kind: 'delete-string', string })}>
              Delete
            </Button>
          )}
        </div>
      </div>
      {string.comments && <p className="px-4 pb-3 text-sm text-slate-600">{string.comments}</p>}

      {open && (
        <div className="space-y-3 border-t border-slate-200 p-4">
          {count === 0 && <p className="text-sm text-slate-600">No components recorded for this string.</p>}
          {count > 0 && (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Component</TableHead>
                  <TableHead className="text-right">Qty</TableHead>
                  <TableHead className="text-right">Length (ft)</TableHead>
                  <TableHead className="text-right">OD (in)</TableHead>
                  <TableHead className="text-right">ID (in)</TableHead>
                  <TableHead className="text-right">Weight (lb/ft)</TableHead>
                  <TableHead>Grade</TableHead>
                  <TableHead className="text-right">Top (ft)</TableHead>
                  <TableHead className="text-right">Bottom (ft)</TableHead>
                  {(canEdit || canDelete) && <TableHead className="text-right">Actions</TableHead>}
                </TableRow>
              </TableHeader>
              <TableBody>
                {string.components.map((component, index) => (
                  <TableRow key={component.id}>
                    <TableCell className="font-medium">
                      {component.componentType.name}
                      {[component.manufacturer, component.model].some(Boolean) && (
                        <span className="ml-2 font-normal text-slate-500">
                          {[component.manufacturer, component.model].filter(Boolean).join(' ')}
                        </span>
                      )}
                    </TableCell>
                    <TableCell className="text-right tabular-nums">{component.quantity}</TableCell>
                    <TableCell className="text-right tabular-nums">{num(component.length)}</TableCell>
                    <TableCell className="text-right tabular-nums">{num(component.outsideDiameter)}</TableCell>
                    <TableCell className="text-right tabular-nums">{num(component.insideDiameter)}</TableCell>
                    <TableCell className="text-right tabular-nums">{num(component.weight)}</TableCell>
                    <TableCell>{component.grade}</TableCell>
                    <TableCell className="text-right tabular-nums">{num(component.top)}</TableCell>
                    <TableCell className="text-right tabular-nums">{num(component.bottom)}</TableCell>
                    {(canEdit || canDelete) && (
                      <TableCell className="space-x-1 text-right whitespace-nowrap">
                        {canEdit && (
                          <>
                            <Button
                              variant="outline"
                              size="sm"
                              aria-label={`Move ${describe(component)} up`}
                              disabled={index === 0 || move.isPending}
                              onClick={() => move.mutate({ stringId: string.id, componentId: component.id, toSequence: component.sequence - 1 })}
                            >
                              ↑
                            </Button>
                            <Button
                              variant="outline"
                              size="sm"
                              aria-label={`Move ${describe(component)} down`}
                              disabled={index === count - 1 || move.isPending}
                              onClick={() => move.mutate({ stringId: string.id, componentId: component.id, toSequence: component.sequence + 1 })}
                            >
                              ↓
                            </Button>
                            <Button
                              variant="outline"
                              size="sm"
                              aria-label={`Edit ${describe(component)}`}
                              onClick={() => onAction({ kind: 'component', string, component })}
                            >
                              Edit
                            </Button>
                          </>
                        )}
                        {canDelete && (
                          <Button
                            variant="outline"
                            size="sm"
                            aria-label={`Delete ${describe(component)}`}
                            onClick={() => onAction({ kind: 'delete-component', string, component })}
                          >
                            Delete
                          </Button>
                        )}
                      </TableCell>
                    )}
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}
          <ErrorMessage error={move.error} />
          {canEdit && (
            <Button variant="outline" size="sm" onClick={() => onAction({ kind: 'component', string })}>
              Add a component
            </Button>
          )}
        </div>
      )}
    </article>
  )
}
