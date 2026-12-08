import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { num } from '../detail/format'
import type { SchematicItem, SchematicLayout } from './layout'

const kinds: Record<SchematicItem['kind'], string> = {
  hole: 'Hole',
  cement: 'Cement',
  casing: 'Casing',
  tubing: 'Tubing',
  rods: 'Rods',
  component: 'Component',
  perforation: 'Perforations',
  plug: 'Plug or junk',
  formation: 'Formation top',
  'fluid-level': 'Fluid level',
  'depth-mark': 'Depth',
}

/** One row for each record on the drawing, shallowest first. A record drawn in pieces appears once. */
export function listed(layout: SchematicLayout): SchematicItem[] {
  return layout.items.filter((x) => x.part === 0).sort((a, b) => a.top - b.top || a.bottom - b.bottom)
}

/** Everything on the drawing as a table, for reading without the picture and for checking it. */
export function ItemList({ layout, selectedKey, onSelect }: { layout: SchematicLayout; selectedKey: string | null; onSelect: (key: string) => void }) {
  return (
    <Table aria-label="Everything on the schematic">
      <TableHeader>
        <TableRow>
          <TableHead className="text-right">Top (ft)</TableHead>
          <TableHead className="text-right">Bottom (ft)</TableHead>
          <TableHead>Kind</TableHead>
          <TableHead>What</TableHead>
          <TableHead>Notes</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {listed(layout).map((item) => (
          <TableRow key={item.key} aria-selected={item.key === selectedKey} className={item.key === selectedKey ? 'bg-brand-50' : undefined}>
            <TableCell className="text-right tabular-nums">{num(item.top)}</TableCell>
            <TableCell className="text-right tabular-nums">{item.bottom === item.top ? '' : num(item.bottom)}</TableCell>
            <TableCell>{kinds[item.kind]}</TableCell>
            <TableCell>
              <button type="button" className="text-left text-brand-700 underline" onClick={() => onSelect(item.key)}>
                {item.name}
              </button>
            </TableCell>
            <TableCell>
              {[item.warning, item.assumed ? 'Size assumed' : null, item.muted ? (item.kind === 'perforation' ? 'Closed' : 'Parent wellbore') : null]
                .filter(Boolean)
                .join(' · ')}
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  )
}
