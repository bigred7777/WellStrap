import { Link } from '@tanstack/react-router'
import type { DetailTab, SchematicItem } from './layout'

const tabs: Record<DetailTab, { label: string; to: string }> = {
  overview: { label: 'Overview', to: '/wells/$wellId' },
  strings: { label: 'Strings', to: '/wells/$wellId/strings' },
  hole: { label: 'Hole and cement', to: '/wells/$wellId/hole' },
  perforations: { label: 'Perforations', to: '/wells/$wellId/perforations' },
  plugs: { label: 'Plugs and junk', to: '/wells/$wellId/plugs' },
  formations: { label: 'Formations', to: '/wells/$wellId/formations' },
  'fluid-levels': { label: 'Fluid levels', to: '/wells/$wellId/fluid-levels' },
}

/** What is known about the thing picked on the drawing, and where to go to change it. */
export function DetailsPanel({ wellId, item }: { wellId: string; item: SchematicItem | null }) {
  return (
    <section aria-label="Details" className="rounded-xl border border-slate-200 bg-white p-4 print:hidden">
      {!item ? (
        <p className="text-sm text-slate-600">Choose anything on the drawing to see what is recorded about it.</p>
      ) : (
        <div className="space-y-3">
          <h2 className="text-sm font-semibold text-slate-900">{item.name}</h2>
          {item.warning && (
            <p role="note" className="rounded-md border border-amber-300 bg-amber-50 px-3 py-2 text-sm text-amber-900">
              {item.warning}
            </p>
          )}
          {item.assumed && <p className="text-sm text-slate-600">Its size is not recorded, so it is drawn at an assumed size.</p>}
          {item.muted && item.kind !== 'perforation' && (
            <p className="text-sm text-slate-600">It belongs to the wellbore this one was sidetracked from.</p>
          )}
          <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
            {item.facts.map((fact) => (
              <div key={fact.label} className="contents">
                <dt className="text-slate-500">{fact.label}</dt>
                <dd className="text-slate-900">{fact.value}</dd>
              </div>
            ))}
          </dl>
          <Link to={tabs[item.tab].to as never} params={{ wellId } as never} className="inline-block text-sm font-medium text-brand-700 underline">
            Open on the {tabs[item.tab].label} tab
          </Link>
        </div>
      )}
    </section>
  )
}
