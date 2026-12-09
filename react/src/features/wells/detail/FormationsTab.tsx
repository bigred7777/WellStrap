import { useParams } from '@tanstack/react-router'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { usePermission } from '@/lib/permissions'
import { useWellDetail, type FormationTop, type WellboreDetail } from './api'
import { num, ownerTitle } from './format'
import { FormationTopDialog } from './FormationTopDialog'
import { DeleteRecordDialog, RowActions } from './RecordDialog'
import { TvdCell, TvdHead } from '../surveys/Tvd'
import { Section, TabState } from './Section'

type Open = { kind: 'edit'; wellbore: WellboreDetail; formationTop?: FormationTop } | { kind: 'delete'; formationTop: FormationTop }

/** Where each wellbore crosses the top of each formation. */
export function FormationsTab() {
  const { wellId } = useParams({ strict: false }) as { wellId: string }
  const canEdit = usePermission('WellStrap.Wells.Edit')
  const canDelete = usePermission('WellStrap.Wells.Delete')
  const [open, setOpen] = useState<Open | null>(null)
  const close = () => setOpen(null)
  const query = useWellDetail(wellId)

  if (!query.data) {
    return <TabState isPending={query.isPending} error={query.error} />
  }

  const wellbores = query.data.wellbores
  const actions = canEdit || canDelete

  return (
    <div className="space-y-6">
      {wellbores.every((x) => x.formationTops.length === 0) && (
        <p className="text-sm text-slate-600">No formation tops are recorded for this well yet.</p>
      )}

      {wellbores.map((wellbore) => (
        <Section
          key={wellbore.id}
          title={ownerTitle('Wellbore', wellbore.number, wellbore.name)}
          actions={
            canEdit && (
              <Button size="sm" onClick={() => setOpen({ kind: 'edit', wellbore })}>
                Add a formation top
              </Button>
            )
          }
        >
          {wellbore.formationTops.length === 0 ? (
            <p className="text-sm text-slate-600">None recorded.</p>
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Formation</TableHead>
                  <TableHead className="text-right">Top (ft)</TableHead>
                  <TableHead className="text-right">Bottom (ft)</TableHead>
                  {wellbore.path && <TvdHead path={wellbore.path} />}
                  <TableHead>Comments</TableHead>
                  {actions && <TableHead className="text-right">Actions</TableHead>}
                </TableRow>
              </TableHeader>
              <TableBody>
                {wellbore.formationTops.map((formationTop) => (
                  <TableRow key={formationTop.id}>
                    <TableCell className="font-medium">{formationTop.formation.name}</TableCell>
                    <TableCell className="text-right tabular-nums">{num(formationTop.top)}</TableCell>
                    <TableCell className="text-right tabular-nums">{num(formationTop.bottom)}</TableCell>
                    {wellbore.path && <TvdCell top={formationTop.topTvd} bottom={formationTop.bottomTvd} projected={formationTop.tvdIsProjected} />}
                    <TableCell>{formationTop.comments}</TableCell>
                    {actions && (
                      <TableCell className="text-right">
                        <RowActions
                          what={`${formationTop.formation.name} top`}
                          canEdit={canEdit}
                          canDelete={canDelete}
                          onEdit={() => setOpen({ kind: 'edit', wellbore, formationTop })}
                          onDelete={() => setOpen({ kind: 'delete', formationTop })}
                        />
                      </TableCell>
                    )}
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}
        </Section>
      ))}

      {open?.kind === 'edit' && (
        <FormationTopDialog
          wellId={wellId}
          wellboreId={open.wellbore.id}
          wellboreTitle={ownerTitle('Wellbore', open.wellbore.number, open.wellbore.name)}
          formationTop={open.formationTop}
          onClose={close}
        />
      )}
      {open?.kind === 'delete' && (
        <DeleteRecordDialog
          wellId={wellId}
          record="formation-top"
          id={open.formationTop.id}
          what={`the ${open.formationTop.formation.name} top`}
          onClose={close}
        />
      )}
    </div>
  )
}
