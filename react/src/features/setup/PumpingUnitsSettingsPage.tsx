import { useEffect, useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { usePumpingUnitSettings, useSavePumpingUnitSettings } from '@/features/wells/pumping-unit/api'

/** How long a pumping unit may go between inspections before it is due. */
export function PumpingUnitsSettingsPage() {
  const settings = usePumpingUnitSettings()
  const save = useSavePumpingUnitSettings()
  const [months, setMonths] = useState('')
  useEffect(() => {
    if (settings.data) {
      setMonths(String(settings.data.intervalMonths))
    }
  }, [settings.data])

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate(Number(months))
  }

  return (
    <div>
      <h1 className="text-2xl font-semibold">Pumping units</h1>
      <p className="mt-1 text-sm text-slate-600">How long a pumping unit may go between inspections before it is due.</p>
      <ErrorMessage error={settings.error} />
      <form onSubmit={submit} className="mt-6 max-w-md space-y-4 rounded-xl border border-slate-200 bg-white p-5">
        <div>
          <Label htmlFor="unit-interval">Inspection interval (months)</Label>
          <Input id="unit-interval" inputMode="numeric" required className="w-28" value={months} onChange={(e) => setMonths(e.target.value)} />
          <p className="mt-1 text-xs text-slate-500">1 to 60. A unit never inspected is due this long after it was set on the well.</p>
        </div>
        <ErrorMessage error={save.error} />
        {save.isSuccess && (
          <p role="status" className="text-sm text-emerald-800">
            Saved. A unit is now due {save.data.intervalMonths} {save.data.intervalMonths === 1 ? 'month' : 'months'} after its last inspection.
          </p>
        )}
        <Button type="submit" disabled={save.isPending || !settings.data}>
          Save
        </Button>
      </form>
    </div>
  )
}
