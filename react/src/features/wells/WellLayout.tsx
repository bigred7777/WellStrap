import { Link, Outlet, useParams } from '@tanstack/react-router'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { useWellInjection } from '@/features/gauging/injectionApi'
import { ApiError } from '@/lib/api/client'
import { usePermission } from '@/lib/permissions'
import { useWell } from './api'
import { useWellDetail, type WarningTab } from './detail/api'
import { formatTime } from './events/format'
import { WarningsBanner } from './detail/WarningsBanner'
import { formatApiNumber, wellName } from './format'
import { StatusBadge } from './StatusBadge'

interface Tab {
  label: string
  to: string
  exact?: boolean
  warnings?: WarningTab
}

const tabs: Tab[] = [
  { label: 'Overview', to: '/wells/$wellId', exact: true },
  { label: 'Schematic', to: '/wells/$wellId/schematic' },
  { label: 'Strings', to: '/wells/$wellId/strings', warnings: 'strings' },
  { label: 'Hole and cement', to: '/wells/$wellId/hole', warnings: 'hole' },
  { label: 'Perforations', to: '/wells/$wellId/perforations', warnings: 'perforations' },
  { label: 'Plugs and junk', to: '/wells/$wellId/plugs', warnings: 'plugs' },
  { label: 'Formations', to: '/wells/$wellId/formations' },
  { label: 'Fluid levels', to: '/wells/$wellId/fluid-levels' },
  { label: 'Pumping unit', to: '/wells/$wellId/pumping-unit' },
  { label: 'Surveys', to: '/wells/$wellId/surveys', warnings: 'surveys' },
  { label: 'Events', to: '/wells/$wellId/events' },
]

/** The frame around a well's pages: its name, what looks wrong with its records, and the tabs. */
export function WellLayout() {
  const { wellId } = useParams({ strict: false }) as { wellId: string }
  const query = useWell(wellId)
  const canGauge = usePermission('WellStrap.Gauging')
  const canSeeProduction = usePermission('WellStrap.Production')
  const injection = useWellInjection(wellId, canGauge).data
  const injects = injection != null && (injection.days.length > 0 || injection.completions.some((x) => x.isOffered))
  // The warnings are an extra; the page still works if they cannot be read.
  const warnings = useWellDetail(wellId).data?.warnings ?? []

  if (query.isPending) {
    return <p role="status" className="text-sm text-slate-500">Loading well…</p>
  }

  if (query.error || !query.data) {
    const notFound = query.error instanceof ApiError && query.error.status === 404
    return (
      <div className="space-y-4">
        {notFound ? <h1 className="text-2xl font-semibold">Well not found</h1> : <ErrorMessage error={query.error} />}
        {notFound && <p className="text-sm text-slate-600">It may have been deleted, the link may be wrong, or it is not in your access.</p>}
        <Button asChild variant="outline">
          <Link to="/wells">Back to wells</Link>
        </Button>
      </div>
    )
  }

  const well = query.data
  // Tests and injection are entries, like gauging: their tabs are there for those who may see gauging,
  // and the Injection tab only on a well that injects or once did. Production has its own permission.
  const shown = [
    ...tabs,
    ...(canGauge ? [{ label: 'Tests', to: '/wells/$wellId/tests' }] : []),
    ...(injects ? [{ label: 'Injection', to: '/wells/$wellId/injection' }] : []),
    ...(canSeeProduction ? [{ label: 'Production', to: '/wells/$wellId/production' }] : []),
  ]
  const first = well.wellbores[0]?.completions[0]

  return (
    <div className="space-y-6">
      <div>
        <Link to="/wells" className="text-sm text-brand-700 hover:underline print:hidden">
          ← Wells
        </Link>
        <div className="mt-2 flex flex-wrap items-center gap-3">
          <h1 className="text-2xl font-semibold">{wellName(well.lease.name, well.wellNumber)}</h1>
          {first && <StatusBadge code={first.current.status.code} name={first.current.status.name} />}
          {well.apiNumber && <span className="text-sm text-slate-600 tabular-nums">API {formatApiNumber(well.apiNumber)}</span>}
          {well.downSince && well.downEventId && (
            <Link
              to="/wells/$wellId/events/$eventId"
              params={{ wellId, eventId: well.downEventId }}
              className="rounded-lg border border-red-200 bg-red-50 px-3 py-1 text-sm font-semibold text-red-800 hover:bg-red-100"
            >
              Down since {formatTime(well.downSince)} · {well.downSummary}
            </Link>
          )}
        </div>
        <p className="mt-1 text-sm text-slate-600">{well.operator.name}</p>
      </div>

      <WarningsBanner wellId={wellId} warnings={warnings} />

      <nav aria-label="Well" className="flex flex-wrap gap-1 border-b border-slate-200 pb-2 print:hidden">
        {shown.map((tab) => {
          const count = tab.warnings ? warnings.filter((x) => x.tab === tab.warnings).length : 0
          return (
            <Link
              key={tab.to}
              to={tab.to as never}
              params={{ wellId } as never}
              activeOptions={{ exact: tab.exact ?? false }}
              className="flex items-center gap-2 rounded-md px-3 py-1.5 text-sm font-medium text-slate-600 hover:bg-slate-100 hover:text-slate-900"
              activeProps={{ className: 'bg-slate-100 text-slate-900' }}
            >
              {tab.label}
              {count > 0 && (
                <span
                  className="rounded-full bg-amber-200 px-1.5 text-xs font-semibold text-amber-900"
                  aria-label={count === 1 ? '1 warning' : `${count} warnings`}
                >
                  {count}
                </span>
              )}
            </Link>
          )
        })}
      </nav>

      <Outlet />
    </div>
  )
}
