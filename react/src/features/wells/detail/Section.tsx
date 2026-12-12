import type { ReactNode } from 'react'

/** A titled card on a well tab. Its title is also its accessible name, so tests and screen readers can find it. */
export function Section({ title, actions, children }: { title: string; actions?: ReactNode; children: ReactNode }) {
  return (
    <section className="rounded-xl border border-slate-200 bg-white p-6" aria-label={title}>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-4 break-after-avoid">
        <h2 className="text-base font-semibold text-slate-900">{title}</h2>
        <div className="flex flex-wrap gap-2">{actions}</div>
      </div>
      {children}
    </section>
  )
}

/** What a tab shows while its records load or when they cannot be read. Returns null once there is data. */
export function TabState({ isPending, error }: { isPending: boolean; error: unknown }) {
  if (isPending) {
    return <p role="status" className="text-sm text-slate-500">Loading…</p>
  }

  if (error) {
    return (
      <p role="alert" className="text-sm text-red-700">
        {error instanceof Error ? error.message : 'Something went wrong.'}
      </p>
    )
  }

  return null
}
