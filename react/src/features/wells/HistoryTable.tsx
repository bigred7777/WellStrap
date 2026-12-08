import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import type { Assignment, NamedRef } from './api'
import { formatDate } from './format'
import { StatusBadge } from './StatusBadge'

/** A referenced entry's name, marked when it has been made inactive since it was chosen. */
export function RefName({ value }: { value: NamedRef | null }) {
  if (!value) {
    return null
  }

  return <>{value.isActive ? value.name : `${value.name} (inactive)`}</>
}

interface Props {
  history: Assignment[]
  /** Offered per entry when the user may edit. */
  onCorrect?: (entry: Assignment) => void
  /** Offered per entry when the user may delete and more than one entry exists. */
  onDelete?: (entry: Assignment) => void
}

/** A completion's dated entries, newest first. The first row is its current state. */
export function HistoryTable({ history, onCorrect, onDelete }: Props) {
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Effective</TableHead>
          <TableHead>Status</TableHead>
          <TableHead>Class</TableHead>
          <TableHead>Lift</TableHead>
          <TableHead>Battery</TableHead>
          <TableHead>Route</TableHead>
          <TableHead>Foreman</TableHead>
          <TableHead>Comments</TableHead>
          {(onCorrect || onDelete) && <TableHead className="text-right">Actions</TableHead>}
        </TableRow>
      </TableHeader>
      <TableBody>
        {history.map((entry) => (
          <TableRow key={entry.id}>
            <TableCell className="whitespace-nowrap">{formatDate(entry.effectiveDate)}</TableCell>
            <TableCell>
              <StatusBadge code={entry.status.code} name={entry.status.name} />
            </TableCell>
            <TableCell><RefName value={entry.class} /></TableCell>
            <TableCell><RefName value={entry.liftType} /></TableCell>
            <TableCell><RefName value={entry.battery} /></TableCell>
            <TableCell><RefName value={entry.route} /></TableCell>
            <TableCell><RefName value={entry.foreman} /></TableCell>
            <TableCell className="max-w-xs text-slate-600">{entry.comments}</TableCell>
            {(onCorrect || onDelete) && (
              <TableCell className="space-x-2 text-right whitespace-nowrap">
                {onCorrect && (
                  <Button variant="outline" size="sm" aria-label={`Correct the entry of ${formatDate(entry.effectiveDate)}`} onClick={() => onCorrect(entry)}>
                    Correct
                  </Button>
                )}
                {onDelete && history.length > 1 && (
                  <Button variant="outline" size="sm" aria-label={`Delete the entry of ${formatDate(entry.effectiveDate)}`} onClick={() => onDelete(entry)}>
                    Delete
                  </Button>
                )}
              </TableCell>
            )}
          </TableRow>
        ))}
      </TableBody>
    </Table>
  )
}
