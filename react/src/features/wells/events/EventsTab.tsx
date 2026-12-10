import { Link, useParams } from '@tanstack/react-router'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { usePermission } from '@/lib/permissions'
import { useWell } from '../api'
import { Section, TabState } from '../detail/Section'
import { formatDate, wellName } from '../format'
import { categoryLabels, useWellEvents } from './api'
import { useWellCostTotals } from './costs/api'
import { money } from './costs/format'
import { EventDialog } from './EventDialog'
import { formatHours, formatTime } from './format'
import { BackOnDialog, MarkDownDialog } from './MarkDialogs'

/** What has happened to the well, newest first, and the button that marks it down or back on. */
export function EventsTab() {
  const { wellId } = useParams({ strict: false }) as { wellId: string }
  const canEdit = usePermission('WellStrap.Wells.Edit')
  // Marking a well down and back on is done in the field, so entering field readings is enough.
  const canMark = usePermission('WellStrap.Wells.FieldEntry') || canEdit
  const [open, setOpen] = useState<'down' | 'back' | 'add' | null>(null)
  const close = () => setOpen(null)
  const well = useWell(wellId).data
  const query = useWellEvents(wellId)
  // What each event has cost, for someone who holds Job costs; nobody else asks.
  const canSeeCosts = usePermission('WellStrap.JobCosts')
  const totals = new Map((useWellCostTotals(wellId, canSeeCosts).data ?? []).map((x) => [x.eventId, x.total]))

  if (!query.data) {
    return <TabState isPending={query.isPending} error={query.error} />
  }

  const events = query.data
  const down = events.find((x) => x.isDown)
  const name = well ? wellName(well.lease.name, well.wellNumber) : (events[0]?.wellName ?? '')

  return (
    <Section
      title="Events"
      actions={
        <>
          {canEdit && (
            <Button size="sm" variant="outline" onClick={() => setOpen('add')}>
              Add an event
            </Button>
          )}
          {canMark && (
            <Button size="sm" onClick={() => setOpen(down ? 'back' : 'down')}>
              {down ? 'Back on' : 'Mark down'}
            </Button>
          )}
        </>
      }
    >
      {events.length === 0 ? (
        <p className="text-sm text-slate-600">No events are recorded for this well yet.</p>
      ) : (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Date</TableHead>
              <TableHead>Summary</TableHead>
              <TableHead>Category</TableHead>
              <TableHead>Reason</TableHead>
              <TableHead>Status</TableHead>
              <TableHead>Down from</TableHead>
              <TableHead>Back on</TableHead>
              <TableHead className="text-right">Hours down</TableHead>
              {canSeeCosts && <TableHead className="text-right">Cost</TableHead>}
            </TableRow>
          </TableHeader>
          <TableBody>
            {events.map((x) => (
              <TableRow key={x.id}>
                <TableCell className="whitespace-nowrap">{formatDate(x.date)}</TableCell>
                <TableCell>
                  <Link to="/wells/$wellId/events/$eventId" params={{ wellId, eventId: x.id }} className="text-brand-700 hover:underline">
                    {x.summary}
                  </Link>
                </TableCell>
                <TableCell>{categoryLabels[x.category]}</TableCell>
                <TableCell>{x.reasonName ?? ''}</TableCell>
                <TableCell>{x.statusName ?? ''}</TableCell>
                <TableCell className="whitespace-nowrap">{x.downFrom ? formatTime(x.downFrom) : <span className="text-slate-500">Not down</span>}</TableCell>
                <TableCell className="whitespace-nowrap">
                  {x.isDown ? <span className="rounded-full bg-red-100 px-2 py-0.5 text-xs font-semibold text-red-800">Down</span> : formatTime(x.backOn)}
                </TableCell>
                <TableCell className="text-right tabular-nums">{formatHours(x.hoursDown)}</TableCell>
                {canSeeCosts && <TableCell className="text-right tabular-nums">{totals.has(x.id) ? money(totals.get(x.id)!) : ''}</TableCell>}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}

      {open === 'down' && <MarkDownDialog wellId={wellId} wellName={name} onClose={close} />}
      {open === 'back' && down && <BackOnDialog event={down} onClose={close} />}
      {open === 'add' && <EventDialog wellId={wellId} onClose={close} />}
    </Section>
  )
}
