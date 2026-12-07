import { Button } from '@/components/ui/button'
import { useTestConnection } from './api'

/** A "Test connection" button with its result shown beside it. */
export function ConnectionTest({ connectionString }: { connectionString: string }) {
  const test = useTestConnection()
  const value = connectionString.trim()

  return (
    <div className="mt-2 flex items-center gap-3">
      <Button
        variant="outline"
        size="sm"
        disabled={!value || test.isPending}
        onClick={() => test.mutate(value)}
      >
        {test.isPending ? 'Testing…' : 'Test connection'}
      </Button>
      <span role="status" className="text-sm">
        {test.data?.succeeded && <span className="text-emerald-700">Connection succeeded.</span>}
        {test.data && !test.data.succeeded && (
          <span className="text-red-700">{test.data.error ?? 'The connection failed.'}</span>
        )}
        {test.error && <span className="text-red-700">{test.error.message}</span>}
      </span>
    </div>
  )
}
