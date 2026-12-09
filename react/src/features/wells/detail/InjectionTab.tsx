import { useParams } from '@tanstack/react-router'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { Est, plain } from '@/features/gauging/format'
import { injectionProductLabels, useDeleteInjectionReading, useWellInjection, type InjectionDay } from '@/features/gauging/injectionApi'
import { completionPart } from '@/features/gauging/testsApi'
import { formatDate } from '../format'
import { num } from './format'
import { InjectionDialog, injectionVolume } from './InjectionDialog'
import { RowActions } from './RecordDialog'
import { Section, TabState } from './Section'

type Open = { kind: 'edit'; day?: InjectionDay } | { kind: 'delete'; day: InjectionDay }

const what = (day: InjectionDay) => `${injectionProductLabels[day.product]} reading of ${formatDate(day.date)}`

/**
 * What went into a well day by day, newest first. A day nobody read the meter still shows, with its
 * share of what the next reading found.
 */
export function InjectionTab() {
  const { wellId } = useParams({ strict: false }) as { wellId: string }
  const [open, setOpen] = useState<Open | null>(null)
  const close = () => setOpen(null)
  const query = useWellInjection(wellId)

  if (!query.data) {
    return <TabState isPending={query.isPending} error={query.error} />
  }

  const { completions, days, canEnter } = query.data
  const several = completions.length > 1
  const actions = days.some((x) => x.canChange && x.reading !== null)

  return (
    <div className="space-y-6">
      <Section
        title="Injection"
        actions={
          canEnter &&
          completions.length > 0 && (
            <Button size="sm" onClick={() => setOpen({ kind: 'edit' })}>
              Add a reading
            </Button>
          )
        }
      >
        {days.length === 0 ? (
          <p className="text-sm text-slate-600">No injection readings are recorded for this well yet.</p>
        ) : (
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Date</TableHead>
                {several && <TableHead>Completion</TableHead>}
                <TableHead>Product</TableHead>
                <TableHead className="text-right">Reading</TableHead>
                <TableHead className="text-right">Adj.</TableHead>
                <TableHead className="text-right">Volume</TableHead>
                <TableHead className="text-right">Tbg</TableHead>
                <TableHead className="text-right">Csg</TableHead>
                <TableHead>Comments</TableHead>
                {actions && <TableHead className="text-right">Actions</TableHead>}
              </TableRow>
            </TableHeader>
            <TableBody>
              {days.map((day) => (
                <TableRow key={`${day.completionId}-${day.product}-${day.date}`}>
                  <TableCell className="font-medium whitespace-nowrap">{formatDate(day.date)}</TableCell>
                  {several && <TableCell>{completionPart(day.completionName)}</TableCell>}
                  <TableCell>{injectionProductLabels[day.product]}</TableCell>
                  <TableCell className="text-right tabular-nums">
                    {day.reading === null ? <span className="text-slate-400">not read</span> : plain(day.reading)}
                  </TableCell>
                  <TableCell className="text-right tabular-nums">{day.adjustment ? plain(day.adjustment) : ''}</TableCell>
                  <TableCell className="text-right tabular-nums whitespace-nowrap">
                    {day.volume !== null && (
                      <>
                        <span className={day.volume < 0 ? 'font-semibold text-red-700' : undefined}>{injectionVolume(day.volume, day.product)}</span>
                        {day.isEstimated && <Est />}
                      </>
                    )}
                  </TableCell>
                  <TableCell className="text-right tabular-nums">{num(day.tubingPressure)}</TableCell>
                  <TableCell className="text-right tabular-nums">{num(day.casingPressure)}</TableCell>
                  <TableCell>{day.comments}</TableCell>
                  {actions && (
                    <TableCell className="text-right">
                      {day.reading !== null && (
                        <RowActions
                          what={what(day)}
                          canEdit={day.canChange}
                          canDelete={day.canChange}
                          onEdit={() => setOpen({ kind: 'edit', day })}
                          onDelete={() => setOpen({ kind: 'delete', day })}
                        />
                      )}
                    </TableCell>
                  )}
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
      </Section>

      {open?.kind === 'edit' && <InjectionDialog completions={completions} days={days} day={open.day} onClose={close} />}
      {open?.kind === 'delete' && <DeleteReadingDialog day={open.day} onClose={close} />}
    </div>
  )
}

function DeleteReadingDialog({ day, onClose }: { day: InjectionDay; onClose: () => void }) {
  const remove = useDeleteInjectionReading()
  return (
    <ConfirmDialog
      title={`Delete the ${what(day)}?`}
      description="The days around it are worked out again from the readings that remain. This cannot be undone from the screen."
      confirmLabel="Delete"
      error={remove.error}
      busy={remove.isPending}
      onConfirm={() => remove.mutate({ completionId: day.completionId, product: day.product, date: day.date }, { onSuccess: onClose })}
      onClose={onClose}
    />
  )
}
