import { useState } from 'react'
import { SelectField, TextField } from '@/components/ui/form-fields'
import { useExpenseItems, useServiceCompanies } from '@/features/setup/jobCostLists'
import { RecordDialog } from '../../detail/RecordDialog'
import { formatDate, textOrNull } from '../../format'
import { useSaveCost, type CostDay, type CostLine } from './api'
import { amountForInput, readAmount } from './format'

interface Props {
  eventId: string
  /** What the dialog says it is for: the event and its well. */
  description: string
  day: CostDay
  /** The line being changed; left out to add one. */
  line?: CostLine
  onClose: () => void
}

/** One line of cost on a day of an event: what it was for, how much, who was paid, and a note. */
export function CostDialog({ eventId, description, day, line, onClose }: Props) {
  const [expenseItemId, setExpenseItemId] = useState(line?.expenseItemId ?? '')
  const [amountText, setAmountText] = useState(amountForInput(line?.amount))
  const [serviceCompanyId, setServiceCompanyId] = useState(line?.serviceCompanyId ?? '')
  const [comment, setComment] = useState(line?.comment ?? '')
  const [problem, setProblem] = useState<string | null>(null)
  const items = useExpenseItems().data ?? []
  const companies = useServiceCompanies().data ?? []
  const save = useSaveCost(eventId, day.dayId)

  function submit() {
    const read = readAmount(amountText)
    if ('problem' in read) {
      setProblem(read.problem)
      return
    }

    setProblem(null)
    save.mutate({ id: line?.id, expenseItemId, amount: read.value, serviceCompanyId: textOrNull(serviceCompanyId), comment: textOrNull(comment) }, { onSuccess: onClose })
  }

  return (
    <RecordDialog
      title={`${line ? 'Edit cost' : 'Add a cost'} · ${formatDate(day.workDate)}`}
      description={description}
      error={problem ? undefined : save.error}
      fields={[]}
      busy={save.isPending}
      onClose={onClose}
      onSubmit={submit}
    >
      <SelectField id="cost-item" label="Expense item" required empty="Choose…" value={expenseItemId} onChange={setExpenseItemId}>
        {/* What the line already has stays a choice even if it has since been made inactive. */}
        {line && !items.some((x) => x.id === line.expenseItemId) && <option value={line.expenseItemId}>{line.expenseItemName}</option>}
        {items.map((x) => (
          <option key={x.id} value={x.id}>
            {x.name}
          </option>
        ))}
      </SelectField>
      <div>
        <TextField
          id="cost-amount"
          label="Amount"
          required
          inputMode="decimal"
          className="text-right tabular-nums"
          value={amountText}
          onChange={setAmountText}
          help="Dollars and cents. A negative amount is a credit."
        />
        {problem && (
          <p role="alert" className="mt-1 text-sm text-red-700">
            {problem}
          </p>
        )}
      </div>
      <SelectField id="cost-company" label="Service company" empty="None" value={serviceCompanyId} onChange={setServiceCompanyId}>
        {line?.serviceCompanyId && !companies.some((x) => x.id === line.serviceCompanyId) && (
          <option value={line.serviceCompanyId}>{line.serviceCompanyName}</option>
        )}
        {companies.map((x) => (
          <option key={x.id} value={x.id}>
            {x.name}
          </option>
        ))}
      </SelectField>
      <TextField id="cost-comment" label="Comment" maxLength={2000} value={comment} onChange={setComment} />
    </RecordDialog>
  )
}
