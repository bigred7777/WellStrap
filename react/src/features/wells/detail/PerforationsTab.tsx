import { useParams } from '@tanstack/react-router'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { usePermission } from '@/lib/permissions'
import { terms } from '@/lib/terms'
import { formatDate } from '../format'
import { useWellDetail, type CompletionDetail, type Perforation } from './api'
import { interval, num, ownerTitle } from './format'
import { PerforationDialog } from './PerforationDialog'
import { DeleteRecordDialog, RowActions } from './RecordDialog'
import { TvdCell, TvdHead } from '../surveys/Tvd'
import { Section, TabState } from './Section'

type Open =
  | { kind: 'edit'; completion: CompletionDetail; perforation?: Perforation }
  | { kind: 'delete'; perforation: Perforation }

const completionTitle = (completion: CompletionDetail) => ownerTitle(terms.completion, completion.number, completion.name)

/** The intervals open to each completion, with the closed ones kept apart. */
export function PerforationsTab() {
  const { wellId } = useParams({ strict: false }) as { wellId: string }
  const canEdit = usePermission('WellStrap.Wells.Edit')
  const canDelete = usePermission('WellStrap.Wells.Delete')
  const [open, setOpen] = useState<Open | null>(null)
  const close = () => setOpen(null)
  const query = useWellDetail(wellId)

  if (!query.data) {
    return <TabState isPending={query.isPending} error={query.error} />
  }

  const completions = query.data.wellbores.flatMap((x) => x.completions)
  const actions = canEdit || canDelete

  function table(completion: CompletionDetail, rows: Perforation[], label: string) {
    // True vertical depth is shown when the completion's wellbore has a path.
    const path = query.data?.wellbores.find((x) => x.completions.some((c) => c.id === completion.id))?.path ?? null
    return (
      <div>
        <h3 className="mb-2 text-sm font-semibold text-slate-900">{label}</h3>
        <Table aria-label={`${label} perforations of ${completionTitle(completion)}`}>
          <TableHeader>
            <TableRow>
              <TableHead className="text-right">Top (ft)</TableHead>
              <TableHead className="text-right">Bottom (ft)</TableHead>
              {path && <TvdHead path={path} />}
              <TableHead>Name</TableHead>
              <TableHead>Opened</TableHead>
              <TableHead>Closed</TableHead>
              <TableHead className="text-right">Shots per foot</TableHead>
              <TableHead className="text-right">Shots</TableHead>
              <TableHead>Comments</TableHead>
              {actions && <TableHead className="text-right">Actions</TableHead>}
            </TableRow>
          </TableHeader>
          <TableBody>
            {rows.map((perforation) => (
              <TableRow key={perforation.id}>
                <TableCell className="text-right tabular-nums">{num(perforation.top)}</TableCell>
                <TableCell className="text-right tabular-nums">{num(perforation.bottom)}</TableCell>
                {path && <TvdCell top={perforation.topTvd} bottom={perforation.bottomTvd} projected={perforation.tvdIsProjected} />}
                <TableCell>{[perforation.name, perforation.isOpenHole ? 'Open hole' : null].filter(Boolean).join(' · ')}</TableCell>
                <TableCell>{perforation.openedDate && formatDate(perforation.openedDate)}</TableCell>
                <TableCell>{perforation.closedDate && formatDate(perforation.closedDate)}</TableCell>
                <TableCell className="text-right tabular-nums">{num(perforation.shotsPerFoot)}</TableCell>
                <TableCell className="text-right tabular-nums">{num(perforation.totalShots)}</TableCell>
                <TableCell>{perforation.comments}</TableCell>
                {actions && (
                  <TableCell className="text-right">
                    <RowActions
                      what={`perforations ${interval(perforation.top, perforation.bottom)}`}
                      canEdit={canEdit}
                      canDelete={canDelete}
                      onEdit={() => setOpen({ kind: 'edit', completion, perforation })}
                      onDelete={() => setOpen({ kind: 'delete', perforation })}
                    />
                  </TableCell>
                )}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </div>
    )
  }

  return (
    <div className="space-y-6">
      {completions.every((x) => x.perforations.length === 0) && (
        <p className="text-sm text-slate-600">No perforations are recorded for this well yet.</p>
      )}

      {completions.map((completion) => {
        const opened = completion.perforations.filter((x) => x.isOpen)
        const closed = completion.perforations.filter((x) => !x.isOpen)
        return (
          <Section
            key={completion.id}
            title={completionTitle(completion)}
            actions={
              canEdit && (
                <Button size="sm" onClick={() => setOpen({ kind: 'edit', completion })}>
                  Add perforations
                </Button>
              )
            }
          >
            <div className="space-y-6">
              {completion.perforations.length === 0 && <p className="text-sm text-slate-600">None recorded.</p>}
              {opened.length > 0 && table(completion, opened, 'Open')}
              {closed.length > 0 && table(completion, closed, 'Closed')}
            </div>
          </Section>
        )
      })}

      {open?.kind === 'edit' && (
        <PerforationDialog
          wellId={wellId}
          completionId={open.completion.id}
          completionTitle={completionTitle(open.completion)}
          perforation={open.perforation}
          onClose={close}
        />
      )}
      {open?.kind === 'delete' && (
        <DeleteRecordDialog
          wellId={wellId}
          record="perforation"
          id={open.perforation.id}
          what={`the perforations from ${interval(open.perforation.top, open.perforation.bottom)}`}
          onClose={close}
        />
      )}
    </div>
  )
}
