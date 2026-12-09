import { TableCell, TableHead } from '@/components/ui/table'
import type { WellPath } from './api'
import { footed } from './labels'

/** A true vertical depth to the foot; an interval as two, unless they come to the same foot. */
export function tvdText(top: number | null | undefined, bottom: number | null | undefined): string {
  if (top === null || top === undefined) {
    return ''
  }

  const first = footed(top)
  const second = bottom === null || bottom === undefined ? first : footed(bottom)
  return first === second ? first : `${first} to ${second}`
}

/** The mark on a depth that lies below the last survey station. */
export function Projected() {
  return (
    <span title="Below the last survey station: projected along its direction." className="ml-1 rounded bg-amber-100 px-1.5 py-0.5 text-xs font-medium text-amber-800">
      projected
    </span>
  )
}

/** The heading of a TVD column, saying where the depths come from. */
export function TvdHead({ path }: { path: WellPath }) {
  return (
    <TableHead
      className="text-right"
      title={path.fromInclinationOnly ? 'True vertical depth, worked out from inclination only.' : 'True vertical depth, from the definitive survey.'}
    >
      TVD (ft)
    </TableHead>
  )
}

export function TvdCell({ top, bottom, projected }: { top: number | null | undefined; bottom?: number | null; projected?: boolean }) {
  return (
    <TableCell className="text-right tabular-nums whitespace-nowrap">
      {tvdText(top, bottom)}
      {projected && top !== null && top !== undefined && (
        <>
          {' '}
          <Projected />
        </>
      )}
    </TableCell>
  )
}
