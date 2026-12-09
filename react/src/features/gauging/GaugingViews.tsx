import { Link } from '@tanstack/react-router'

const views = [
  { label: 'Batteries', to: '/gauging', exact: true },
  { label: 'Well tests', to: '/gauging/tests', exact: false },
  { label: 'Injection', to: '/gauging/injection', exact: false },
] as const

/** The three kinds of daily entry: battery gauging, well tests and injection readings. */
export function GaugingViews() {
  return (
    <nav aria-label="Gauging views" className="mt-3 flex flex-wrap gap-1 border-b border-slate-200 pb-2">
      {views.map((view) => (
        <Link
          key={view.to}
          to={view.to as never}
          activeOptions={{ exact: view.exact, includeSearch: false }}
          className="rounded-md px-3 py-1.5 text-sm font-medium text-slate-600 hover:bg-slate-100 hover:text-slate-900"
          activeProps={{ className: 'bg-slate-100 text-slate-900' }}
        >
          {view.label}
        </Link>
      ))}
    </nav>
  )
}
