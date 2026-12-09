import { useParams } from '@tanstack/react-router'
import { useState } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { CheckField } from '@/components/ui/form-fields'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { usePermission } from '@/lib/permissions'
import { formatDate } from '../format'
import { useWellDetail, type Plug, type WellboreDetail } from './api'
import { interval, num, ownerTitle } from './format'
import { PlugDialog } from './PlugDialog'
import { DeleteRecordDialog, RowActions } from './RecordDialog'
import { TvdCell, TvdHead } from '../surveys/Tvd'
import { Section, TabState } from './Section'

type Open = { kind: 'edit'; wellbore: WellboreDetail; plug?: Plug } | { kind: 'delete'; plug: Plug }

/** Plugs, fish, fill and anything else left in each wellbore. */
export function PlugsTab() {
  const { wellId } = useParams({ strict: false }) as { wellId: string }
  const canEdit = usePermission('WellStrap.Wells.Edit')
  const canDelete = usePermission('WellStrap.Wells.Delete')
  const [showRemoved, setShowRemoved] = useState(false)
  const [open, setOpen] = useState<Open | null>(null)
  const close = () => setOpen(null)
  const query = useWellDetail(wellId)

  if (!query.data) {
    return <TabState isPending={query.isPending} error={query.error} />
  }

  const wellbores = query.data.wellbores
  const all = wellbores.flatMap((x) => x.plugs)
  const actions = canEdit || canDelete

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <p className="text-sm text-slate-600">
          {all.length === 0 ? 'No plugs or junk are recorded for this well yet.' : 'What is in the hole today, shallowest first.'}
        </p>
        {all.some((x) => !x.isInHole) && <CheckField label="Show removed" checked={showRemoved} onChange={setShowRemoved} />}
      </div>

      {wellbores.map((wellbore) => {
        const title = ownerTitle('Wellbore', wellbore.number, wellbore.name)
        // In the hole first; what has been removed follows when asked for.
        const shown = [...wellbore.plugs.filter((x) => x.isInHole), ...(showRemoved ? wellbore.plugs.filter((x) => !x.isInHole) : [])]
        const hidden = wellbore.plugs.length - shown.length
        return (
          <Section
            key={wellbore.id}
            title={title}
            actions={
              canEdit && (
                <Button size="sm" onClick={() => setOpen({ kind: 'edit', wellbore })}>
                  Add a plug or junk
                </Button>
              )
            }
          >
            {wellbore.plugs.length === 0 && <p className="text-sm text-slate-600">None recorded.</p>}
            {shown.length > 0 && (
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>What</TableHead>
                    <TableHead className="text-right">Top (ft)</TableHead>
                    <TableHead className="text-right">Bottom (ft)</TableHead>
                    {wellbore.path && <TvdHead path={wellbore.path} />}
                    <TableHead className="text-right">Diameter (in)</TableHead>
                    <TableHead>Set</TableHead>
                    <TableHead>Removed</TableHead>
                    <TableHead>Comments</TableHead>
                    {actions && <TableHead className="text-right">Actions</TableHead>}
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {shown.map((plug) => (
                    <TableRow key={plug.id}>
                      <TableCell className="font-medium">
                        {plug.plugType.name}
                        {!plug.blocksWellbore && (
                          <Badge variant="muted" className="ml-2">
                            Does not block
                          </Badge>
                        )}
                      </TableCell>
                      <TableCell className="text-right tabular-nums">{num(plug.top)}</TableCell>
                      <TableCell className="text-right tabular-nums">{num(plug.bottom)}</TableCell>
                      {wellbore.path && <TvdCell top={plug.topTvd} bottom={plug.bottomTvd} projected={plug.tvdIsProjected} />}
                      <TableCell className="text-right tabular-nums">{num(plug.diameter)}</TableCell>
                      <TableCell>{plug.setDate && formatDate(plug.setDate)}</TableCell>
                      <TableCell>{plug.removedDate && formatDate(plug.removedDate)}</TableCell>
                      <TableCell>{plug.comments}</TableCell>
                      {actions && (
                        <TableCell className="text-right">
                          <RowActions
                            what={`${plug.plugType.name.toLowerCase()} at ${interval(plug.top, plug.bottom)}`}
                            canEdit={canEdit}
                            canDelete={canDelete}
                            onEdit={() => setOpen({ kind: 'edit', wellbore, plug })}
                            onDelete={() => setOpen({ kind: 'delete', plug })}
                          />
                        </TableCell>
                      )}
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            )}
            {hidden > 0 && <p className="mt-3 text-sm text-slate-500">{hidden === 1 ? '1 removed item is not shown.' : `${hidden} removed items are not shown.`}</p>}
          </Section>
        )
      })}

      {open?.kind === 'edit' && (
        <PlugDialog
          wellId={wellId}
          wellboreId={open.wellbore.id}
          wellboreTitle={ownerTitle('Wellbore', open.wellbore.number, open.wellbore.name)}
          plug={open.plug}
          onClose={close}
        />
      )}
      {open?.kind === 'delete' && (
        <DeleteRecordDialog
          wellId={wellId}
          record="plug"
          id={open.plug.id}
          what={`the ${open.plug.plugType.name.toLowerCase()} at ${interval(open.plug.top, open.plug.bottom)}`}
          onClose={close}
        />
      )}
    </div>
  )
}
