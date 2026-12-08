import { useParams } from '@tanstack/react-router'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { usePermission } from '@/lib/permissions'
import { formatDate } from '../format'
import { useWellDetail, type CementJob, type HoleSection, type WellboreDetail } from './api'
import { CementJobDialog, stageLabels } from './CementJobDialog'
import { interval, num, ownerTitle } from './format'
import { HoleSectionDialog } from './HoleSectionDialog'
import { DeleteRecordDialog, RowActions } from './RecordDialog'
import { Section, TabState } from './Section'

type Open =
  | { kind: 'hole'; wellbore: WellboreDetail; section?: HoleSection }
  | { kind: 'cement'; wellbore: WellboreDetail; job?: CementJob }
  | { kind: 'delete-hole'; section: HoleSection }
  | { kind: 'delete-cement'; job: CementJob }

/** The hole that was drilled and the cement that was pumped, wellbore by wellbore. */
export function HoleCementTab() {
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
  const nothing = wellbores.every((x) => x.holeSections.length === 0 && x.cementJobs.length === 0)
  const actions = canEdit || canDelete

  return (
    <div className="space-y-6">
      {nothing && <p className="text-sm text-slate-600">No hole sections or cement jobs are recorded for this well yet.</p>}

      {wellbores.map((wellbore) => {
        const title = ownerTitle('Wellbore', wellbore.number, wellbore.name)
        return (
          <Section
            key={wellbore.id}
            title={title}
            actions={
              canEdit && (
                <>
                  <Button size="sm" onClick={() => setOpen({ kind: 'hole', wellbore })}>
                    Add a hole section
                  </Button>
                  <Button size="sm" variant="outline" onClick={() => setOpen({ kind: 'cement', wellbore })}>
                    Add a cement job
                  </Button>
                </>
              )
            }
          >
            <div className="space-y-6">
              <div>
                <h3 className="mb-2 text-sm font-semibold text-slate-900">Hole sections</h3>
                {wellbore.holeSections.length === 0 ? (
                  <p className="text-sm text-slate-600">None recorded.</p>
                ) : (
                  <Table aria-label={`Hole sections of ${title}`}>
                    <TableHeader>
                      <TableRow>
                        <TableHead className="text-right">Top (ft)</TableHead>
                        <TableHead className="text-right">Bottom (ft)</TableHead>
                        <TableHead className="text-right">Diameter (in)</TableHead>
                        <TableHead>Comments</TableHead>
                        {actions && <TableHead className="text-right">Actions</TableHead>}
                      </TableRow>
                    </TableHeader>
                    <TableBody>
                      {wellbore.holeSections.map((section) => (
                        <TableRow key={section.id}>
                          <TableCell className="text-right tabular-nums">{num(section.top)}</TableCell>
                          <TableCell className="text-right tabular-nums">{num(section.bottom)}</TableCell>
                          <TableCell className="text-right tabular-nums">{num(section.diameter)}</TableCell>
                          <TableCell>{section.comments}</TableCell>
                          {actions && (
                            <TableCell className="text-right">
                              <RowActions
                                what={`hole section ${interval(section.top, section.bottom)}`}
                                canEdit={canEdit}
                                canDelete={canDelete}
                                onEdit={() => setOpen({ kind: 'hole', wellbore, section })}
                                onDelete={() => setOpen({ kind: 'delete-hole', section })}
                              />
                            </TableCell>
                          )}
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                )}
              </div>

              <div>
                <h3 className="mb-2 text-sm font-semibold text-slate-900">Cement jobs</h3>
                {wellbore.cementJobs.length === 0 && <p className="text-sm text-slate-600">None recorded.</p>}
                <div className="space-y-3">
                  {wellbore.cementJobs.map((job) => {
                    const what = `cement ${interval(job.top, job.bottom)}`
                    return (
                      <article key={job.id} aria-label={`Cement ${interval(job.top, job.bottom)}`} className="rounded-lg border border-slate-200 p-4">
                        <div className="flex flex-wrap items-center justify-between gap-3">
                          <div className="flex flex-wrap items-center gap-3 text-sm">
                            <span className="font-semibold text-slate-900 tabular-nums">{interval(job.top, job.bottom)}</span>
                            <span className="text-slate-600">{job.string ? job.string.name : 'Not tied to a string'}</span>
                            {job.topMethod && <span className="text-slate-600">Top by {job.topMethod.name.toLowerCase()}</span>}
                            {job.jobDate && <span className="text-slate-600">{formatDate(job.jobDate)}</span>}
                          </div>
                          <RowActions
                            what={what}
                            canEdit={canEdit}
                            canDelete={canDelete}
                            onEdit={() => setOpen({ kind: 'cement', wellbore, job })}
                            onDelete={() => setOpen({ kind: 'delete-cement', job })}
                          />
                        </div>
                        {job.comments && <p className="mt-2 text-sm text-slate-600">{job.comments}</p>}
                        {job.stages.length > 0 && (
                          <div className="mt-3">
                            <Table>
                              <TableHeader>
                                <TableRow>
                                  <TableHead>Stage</TableHead>
                                  <TableHead className="text-right">Sacks</TableHead>
                                  <TableHead>Class</TableHead>
                                  <TableHead className="text-right">Weight (ppg)</TableHead>
                                  <TableHead className="text-right">Yield (cu ft/sk)</TableHead>
                                </TableRow>
                              </TableHeader>
                              <TableBody>
                                {job.stages.map((stage, index) => (
                                  <TableRow key={index}>
                                    <TableCell>{stageLabels[stage.kind]}</TableCell>
                                    <TableCell className="text-right tabular-nums">{num(stage.sacks)}</TableCell>
                                    <TableCell>{stage.cementClass}</TableCell>
                                    <TableCell className="text-right tabular-nums">{num(stage.slurryWeight)}</TableCell>
                                    <TableCell className="text-right tabular-nums">{num(stage.yield)}</TableCell>
                                  </TableRow>
                                ))}
                              </TableBody>
                            </Table>
                          </div>
                        )}
                      </article>
                    )
                  })}
                </div>
              </div>
            </div>
          </Section>
        )
      })}

      {open?.kind === 'hole' && (
        <HoleSectionDialog
          wellId={wellId}
          wellboreId={open.wellbore.id}
          wellboreTitle={ownerTitle('Wellbore', open.wellbore.number, open.wellbore.name)}
          section={open.section}
          onClose={close}
        />
      )}
      {open?.kind === 'cement' && (
        <CementJobDialog
          wellId={wellId}
          wellboreId={open.wellbore.id}
          wellboreTitle={ownerTitle('Wellbore', open.wellbore.number, open.wellbore.name)}
          strings={open.wellbore.strings}
          job={open.job}
          onClose={close}
        />
      )}
      {open?.kind === 'delete-hole' && (
        <DeleteRecordDialog
          wellId={wellId}
          record="hole-section"
          id={open.section.id}
          what={`the hole section from ${interval(open.section.top, open.section.bottom)}`}
          onClose={close}
        />
      )}
      {open?.kind === 'delete-cement' && (
        <DeleteRecordDialog
          wellId={wellId}
          record="cement-job"
          id={open.job.id}
          what={`the cement job from ${interval(open.job.top, open.job.bottom)}`}
          onClose={close}
        />
      )}
    </div>
  )
}
