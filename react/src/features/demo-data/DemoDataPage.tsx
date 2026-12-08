import { Link } from '@tanstack/react-router'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { useDemoDataStatus, useLoadDemoData } from './api'

/** Fills an empty tenant with a fictional operator's wells, for showing and trying the product. */
export function DemoDataPage() {
  const status = useDemoDataStatus()
  const load = useLoadDemoData()

  return (
    <div className="max-w-2xl">
      <h1 className="mb-2 text-2xl font-semibold">Demo data</h1>
      <p className="mb-6 text-sm text-slate-600">
        Demo data is a fictional operator, Caprock Ridge Energy, with about 40 leases, 12 batteries and 300 wells. Every well&rsquo;s
        comments begin &ldquo;Demo data.&rdquo; Nothing in it describes a real well.
      </p>

      <ErrorMessage error={status.error ?? load.error} />
      {status.isPending && <p role="status" className="text-sm text-slate-500">Checking…</p>}

      {load.isSuccess && (
        <div className="rounded-md border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
          <p role="status">Demo data is loaded.</p>
          <Link to="/wells" className="font-medium underline">
            Open the well list
          </Link>
        </div>
      )}

      {!load.isSuccess && status.data?.canLoad && (
        <div className="space-y-3">
          <Button onClick={() => load.mutate()} disabled={load.isPending}>
            {load.isPending ? 'Loading demo data…' : 'Load demo data'}
          </Button>
          {load.isPending && (
            <p role="status" className="text-sm text-slate-600">
              Creating 300 wells. This can take up to a minute; stay on this page.
            </p>
          )}
        </div>
      )}

      {!load.isSuccess && status.data && !status.data.canLoad && (
        <p className="rounded-md border border-slate-200 bg-white px-4 py-3 text-sm text-slate-700">
          This tenant already has {status.data.wellCount.toLocaleString('en-US')} {status.data.wellCount === 1 ? 'well' : 'wells'}. Demo
          data can only be loaded while there are none, so that it never mixes with real records.
        </p>
      )}
    </div>
  )
}
