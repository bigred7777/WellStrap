import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { TextField } from '@/components/ui/form-fields'
import { RecordDialog } from '../../detail/RecordDialog'
import { useSetAfe, type EventCosts } from './api'
import { amountForInput, readAmount } from './format'

/** The approved budget for the job: its number, and its amount when that is known. */
export function AfeDialog({ costs, summary, onClose }: { costs: EventCosts; summary: string; onClose: () => void }) {
  const [number, setNumber] = useState(costs.afeNumber ?? '')
  const [amountText, setAmountText] = useState(amountForInput(costs.afeAmount))
  const [problem, setProblem] = useState<string | null>(null)
  const save = useSetAfe(costs.eventId)

  function submit() {
    let afeAmount: number | null = null
    if (amountText.trim() !== '') {
      const read = readAmount(amountText, 'AFE amount')
      if ('problem' in read) {
        setProblem(read.problem)
        return
      }

      afeAmount = read.value
    }

    setProblem(null)
    save.mutate({ afeNumber: number.trim(), afeAmount }, { onSuccess: onClose })
  }

  return (
    <RecordDialog
      title={`AFE · ${summary}`}
      description="The approved budget for this job. Give the same number on every event the AFE covers."
      error={problem ? undefined : save.error}
      fields={[]}
      busy={save.isPending}
      onClose={onClose}
      onSubmit={submit}
    >
      <TextField id="afe-number" label="AFE number" required maxLength={30} value={number} onChange={setNumber} />
      <div>
        <TextField id="afe-amount" label="AFE amount" inputMode="decimal" className="text-right tabular-nums" value={amountText} onChange={setAmountText} />
        {problem && (
          <p role="alert" className="mt-1 text-sm text-red-700">
            {problem}
          </p>
        )}
      </div>
      {costs.afeNumber && (
        <div>
          <Button variant="outline" size="sm" disabled={save.isPending} onClick={() => save.mutate({ afeNumber: null, afeAmount: null }, { onSuccess: onClose })}>
            Remove AFE
          </Button>
          <p className="mt-1 text-xs text-slate-500">Takes the number and the amount off this event. Its costs stay.</p>
        </div>
      )}
    </RecordDialog>
  )
}
