import { Link } from '@tanstack/react-router'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { usePermission } from '@/lib/permissions'
import { RowActions } from '../../detail/RecordDialog'
import { Section, TabState } from '../../detail/Section'
import { formatDate } from '../../format'
import type { EventDay } from '../api'
import { amount } from '../costs/format'
import { formatHours } from '../format'
import { useDeleteBit, useDrillingJob, type DrillBit } from './api'
import { BitDialog } from './BitDialog'
import { DepthChart } from './DepthChart'
import { feet, tenths } from './format'

interface Props {
  wellId: string
  eventId: string
  summary: string
  /** The event's days, for the buttons that change or remove a day of the log. */
  days: EventDay[]
  canEdit: boolean
  canDelete: boolean
  onAddDay: () => void
  onEditDay: (day: EventDay) => void
  onDeleteDay: (day: EventDay) => void
}

/**
 * What a drilling job has in place of a plain daily log: its daily reports, each opening the day's own
 * page, the depth it reached against days, and its bit record. The cost columns are there only when
 * the server sent them, which it does for a holder of Job costs.
 */
export function DrillingJobCards({ wellId, eventId, summary, days, canEdit, canDelete, onAddDay, onEditDay, onDeleteDay }: Props) {
  const query = useDrillingJob(eventId)
  const job = query.data
  const withCosts = job?.days.some((x) => x.cost !== null) ?? false
  const byId = new Map(days.map((x) => [x.id, x]))

  return (
    <>
      <Section
        title="Daily reports"
        actions={
          canEdit && (
            <Button size="sm" variant="outline" onClick={onAddDay}>
              Add a day
            </Button>
          )
        }
      >
        {!job ? (
          <TabState isPending={query.isPending} error={query.error} />
        ) : job.days.length === 0 ? (
          <p className="text-sm text-slate-600">No days yet. Each day added to the job is a daily drilling report.</p>
        ) : (
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>No.</TableHead>
                <TableHead>Date</TableHead>
                <TableHead className="text-right">Depth, ft</TableHead>
                <TableHead className="text-right">Made today</TableHead>
                <TableHead>Present operations</TableHead>
                <TableHead className="text-right">Mud wt</TableHead>
                <TableHead className="text-right">Hours</TableHead>
                {withCosts && <TableHead className="text-right">Cost</TableHead>}
                {withCosts && <TableHead className="text-right">Cost to date</TableHead>}
                {(canEdit || canDelete) && <TableHead className="text-right">Actions</TableHead>}
              </TableRow>
            </TableHeader>
            <TableBody>
              {job.days.map((day) => {
                const date = formatDate(day.date)
                const own = byId.get(day.dayId)
                return (
                  <TableRow key={day.dayId}>
                    <TableCell>
                      <Link
                        to="/wells/$wellId/events/$eventId/days/$dayId"
                        params={{ wellId, eventId, dayId: day.dayId }}
                        aria-label={`Report ${day.number}, ${date}`}
                        className="font-medium text-brand-700 hover:underline"
                      >
                        {day.number}
                      </Link>
                    </TableCell>
                    <TableCell className="whitespace-nowrap">{date}</TableCell>
                    <TableCell className="text-right tabular-nums">{feet(day.depth)}</TableCell>
                    <TableCell className="text-right tabular-nums">{feet(day.made)}</TableCell>
                    <TableCell>{day.presentOperations ?? ''}</TableCell>
                    <TableCell className="text-right tabular-nums">{day.mudWeight == null ? '' : tenths(day.mudWeight)}</TableCell>
                    <TableCell className="text-right tabular-nums">{formatHours(day.hours)}</TableCell>
                    {withCosts && <TableCell className="text-right tabular-nums">{day.cost == null ? '' : amount(day.cost)}</TableCell>}
                    {withCosts && <TableCell className="text-right tabular-nums">{day.costToDate == null ? '' : amount(day.costToDate)}</TableCell>}
                    {(canEdit || canDelete) && (
                      <TableCell className="text-right">
                        {own && (
                          <RowActions what={date} canEdit={canEdit} canDelete={canEdit && canDelete} onEdit={() => onEditDay(own)} onDelete={() => onDeleteDay(own)} />
                        )}
                      </TableCell>
                    )}
                  </TableRow>
                )
              })}
            </TableBody>
          </Table>
        )}
      </Section>

      {job && (
        <div className="grid gap-6 xl:grid-cols-[2fr_3fr]">
          <Section title="Depth against days">
            <DepthChart days={job.days} proposedDepth={job.proposedDepth} />
          </Section>
          <BitsCard eventId={eventId} summary={summary} bits={job.bits} />
        </div>
      )}
    </>
  )
}

/** The job's bits with what each has done, summed from its daily runs. */
function BitsCard({ eventId, summary, bits }: { eventId: string; summary: string; bits: DrillBit[] }) {
  const canEdit = usePermission('WellStrap.Wells.Edit')
  const [open, setOpen] = useState<{ kind: 'bit'; bit?: DrillBit } | { kind: 'delete'; bit: DrillBit } | null>(null)
  const close = () => setOpen(null)
  const remove = useDeleteBit(eventId)
  const mismatched = bits.filter((x) => x.mismatch != null && x.depthIn != null && x.depthOut != null)

  return (
    <Section
      title="Bits"
      actions={
        canEdit && (
          <Button size="sm" variant="outline" onClick={() => setOpen({ kind: 'bit' })}>
            Add a bit
          </Button>
        )
      }
    >
      {bits.length === 0 ? (
        <p className="text-sm text-slate-600">No bits have been entered.</p>
      ) : (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>No.</TableHead>
              <TableHead className="text-right">Size, in</TableHead>
              <TableHead>Make and type</TableHead>
              <TableHead className="text-right">In</TableHead>
              <TableHead className="text-right">Out</TableHead>
              <TableHead className="text-right">Feet</TableHead>
              <TableHead className="text-right">Hours</TableHead>
              <TableHead className="text-right">ft/h</TableHead>
              {canEdit && <TableHead className="text-right">Actions</TableHead>}
            </TableRow>
          </TableHeader>
          <TableBody>
            {bits.map((bit) => (
              <TableRow key={bit.id}>
                <TableCell>{bit.number}</TableCell>
                <TableCell className="text-right tabular-nums">{bit.size ?? ''}</TableCell>
                <TableCell>{[bit.make, bit.type].filter(Boolean).join(' · ')}</TableCell>
                <TableCell className="text-right tabular-nums">{feet(bit.depthIn)}</TableCell>
                <TableCell className="text-right tabular-nums">{feet(bit.depthOut)}</TableCell>
                <TableCell className="text-right tabular-nums">{feet(bit.feet)}</TableCell>
                <TableCell className="text-right tabular-nums">{tenths(bit.hours)}</TableCell>
                <TableCell className="text-right tabular-nums">{tenths(bit.feetPerHour)}</TableCell>
                {canEdit && (
                  <TableCell className="text-right">
                    <RowActions
                      what={`bit ${bit.number}`}
                      canEdit
                      canDelete
                      onEdit={() => setOpen({ kind: 'bit', bit })}
                      onDelete={() => {
                        remove.reset()
                        setOpen({ kind: 'delete', bit })
                      }}
                    />
                  </TableCell>
                )}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
      {mismatched.map((bit) => (
        <p key={bit.id} role="note" className="mt-2 text-xs text-amber-800">
          {`Bit ${bit.number}: its runs add up to ${feet(bit.feet)} ft, and depth in to depth out is ${feet(bit.depthOut! - bit.depthIn!)} ft.`}
        </p>
      ))}

      {open?.kind === 'bit' && (
        <BitDialog eventId={eventId} summary={summary} bit={open.bit} nextNumber={Math.max(0, ...bits.map((x) => x.number)) + 1} onClose={close} />
      )}
      {open?.kind === 'delete' && (
        <ConfirmDialog
          title={`Delete bit ${open.bit.number}?`}
          description={
            open.bit.runCount === 0
              ? 'The bit is removed from the job. This cannot be undone from the screen.'
              : `The bit and what it did on ${open.bit.runCount} ${open.bit.runCount === 1 ? 'day' : 'days'} are removed from the job. This cannot be undone from the screen.`
          }
          confirmLabel="Delete"
          error={remove.error}
          busy={remove.isPending}
          onConfirm={() => remove.mutate(open.bit.id, { onSuccess: close })}
          onClose={close}
        />
      )}
    </Section>
  )
}
