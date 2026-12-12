import { useParams } from '@tanstack/react-router'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { usePermission } from '@/lib/permissions'
import { terms } from '@/lib/terms'
import { formatDate } from '../format'
import { useWellDetail, type CompletionDetail, type FluidLevel } from './api'
import { FluidLevelChart } from './FluidLevelChart'
import { FluidLevelDialog, fluidLevelLabels } from './FluidLevelDialog'
import { num, ownerTitle } from './format'
import { DeleteRecordDialog, RowActions } from './RecordDialog'
import { Section, TabState } from './Section'

type Open = { kind: 'edit'; completion: CompletionDetail; level?: FluidLevel } | { kind: 'delete'; level: FluidLevel }

const completionTitle = (completion: CompletionDetail) => ownerTitle(terms.completion, completion.number, completion.name)

/** Fluid levels shot on each completion, newest first. */
export function FluidLevelsTab() {
  const { wellId } = useParams({ strict: false }) as { wellId: string }
  // Fluid levels are shot in the field, so entering field readings is enough to keep them.
  const fieldEntry = usePermission('WellStrap.Wells.FieldEntry')
  const canEdit = usePermission('WellStrap.Wells.Edit') || fieldEntry
  const canDelete = usePermission('WellStrap.Wells.Delete') || fieldEntry
  const [open, setOpen] = useState<Open | null>(null)
  const close = () => setOpen(null)
  const query = useWellDetail(wellId)

  if (!query.data) {
    return <TabState isPending={query.isPending} error={query.error} />
  }

  const completions = query.data.wellbores.flatMap((x) => x.completions)
  const actions = canEdit || canDelete

  return (
    <div className="space-y-6">
      <FluidLevelChart completions={completions.map((x) => ({ id: x.id, label: completionTitle(x) }))} levels={completions.flatMap((x) => x.fluidLevels)} />
      {completions.every((x) => x.fluidLevels.length === 0) && (
        <p className="text-sm text-slate-600">No fluid levels are recorded for this well yet.</p>
      )}

      {completions.map((completion) => {
        const levels = [...completion.fluidLevels].sort((a, b) => b.date.localeCompare(a.date))
        return (
          <Section
            key={completion.id}
            title={completionTitle(completion)}
            actions={
              canEdit && (
                <Button size="sm" onClick={() => setOpen({ kind: 'edit', completion })}>
                  Add a fluid level
                </Button>
              )
            }
          >
            {levels.length === 0 ? (
              <p className="text-sm text-slate-600">None recorded.</p>
            ) : (
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Date</TableHead>
                    <TableHead className="text-right">Depth to fluid (ft)</TableHead>
                    <TableHead>Kind</TableHead>
                    <TableHead>Stable</TableHead>
                    <TableHead>Comments</TableHead>
                    {actions && <TableHead className="text-right">Actions</TableHead>}
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {levels.map((level) => (
                    <TableRow key={level.id}>
                      <TableCell className="font-medium">{formatDate(level.date)}</TableCell>
                      <TableCell className="text-right tabular-nums">{num(level.depth)}</TableCell>
                      <TableCell>{fluidLevelLabels[level.kind]}</TableCell>
                      <TableCell>{level.isStable ? 'Yes' : 'No'}</TableCell>
                      <TableCell>{level.comments}</TableCell>
                      {actions && (
                        <TableCell className="text-right">
                          <RowActions
                            what={`fluid level of ${formatDate(level.date)}`}
                            canEdit={canEdit}
                            canDelete={canDelete}
                            onEdit={() => setOpen({ kind: 'edit', completion, level })}
                            onDelete={() => setOpen({ kind: 'delete', level })}
                          />
                        </TableCell>
                      )}
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            )}
          </Section>
        )
      })}

      {open?.kind === 'edit' && (
        <FluidLevelDialog
          wellId={wellId}
          completionId={open.completion.id}
          completionTitle={completionTitle(open.completion)}
          level={open.level}
          onClose={close}
        />
      )}
      {open?.kind === 'delete' && (
        <DeleteRecordDialog
          wellId={wellId}
          record="fluid-level"
          id={open.level.id}
          what={`the fluid level of ${formatDate(open.level.date)}`}
          onClose={close}
        />
      )}
    </div>
  )
}
