import { Link } from '@tanstack/react-router'
import type { WarningTab, WellWarning } from './api'

export const warningTabs: Record<WarningTab, { label: string; to: string }> = {
  strings: { label: 'Strings', to: '/wells/$wellId/strings' },
  hole: { label: 'Hole and cement', to: '/wells/$wellId/hole' },
  perforations: { label: 'Perforations', to: '/wells/$wellId/perforations' },
  plugs: { label: 'Plugs and junk', to: '/wells/$wellId/plugs' },
  surveys: { label: 'Surveys', to: '/wells/$wellId/surveys' },
}

/** Things about the well's downhole records that look wrong. They never stop a save. */
export function WarningsBanner({ wellId, warnings }: { wellId: string; warnings: WellWarning[] }) {
  if (warnings.length === 0) {
    return null
  }

  return (
    <section aria-label="Warnings" className="rounded-xl border border-amber-300 bg-amber-50 p-4 print:hidden">
      <h2 className="text-sm font-semibold text-amber-900">
        {warnings.length === 1 ? '1 thing to check' : `${warnings.length} things to check`}
      </h2>
      <ul className="mt-2 space-y-1 text-sm text-amber-900">
        {warnings.map((warning) => (
          <li key={`${warning.kind}-${warning.recordId}`}>
            {warning.message}{' '}
            <Link to={warningTabs[warning.tab].to as never} params={{ wellId } as never} className="font-medium underline">
              {warningTabs[warning.tab].label}
            </Link>
          </li>
        ))}
      </ul>
    </section>
  )
}
