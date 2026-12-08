import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FormError } from '@/components/ui/field-error'
import { SelectField, TextField } from '@/components/ui/form-fields'
import { offered, stringKinds, useStringTypes } from '@/features/setup/api'
import { formatDate, textOrNull, todayIso } from '../format'
import { useRunString, useUpdateString, type TubularString } from './api'
import { text } from './format'

/** What a string belongs to: a wellbore for casing and liners, a completion for tubing and rods. */
export interface StringOwner {
  wellboreId: string
  completionId: string | null
  title: string
  strings: TubularString[]
}

interface Props {
  wellId: string
  owner: StringOwner
  /** The string to edit. Leave out to run a new one. */
  string?: TubularString
  onClose: () => void
}

export function RunStringDialog({ wellId, owner, string, onClose }: Props) {
  const types = useStringTypes()
  const [typeId, setTypeId] = useState(string?.stringType.id ?? '')
  const [runDate, setRunDate] = useState(string?.runDate ?? todayIso())
  const [pulledDate, setPulledDate] = useState(string?.pulledDate ?? '')
  const [topDepth, setTopDepth] = useState(text(string?.topDepth ?? 0))
  const [copyFrom, setCopyFrom] = useState('')
  const [comments, setComments] = useState(string?.comments ?? '')

  const run = useRunString(wellId)
  const update = useUpdateString(wellId)
  const save = string ? update : run

  // Casing and liners go in a wellbore; tubing and rods belong to a completion.
  const onCompletion = owner.completionId !== null
  const options = offered(types.data, string?.stringType.id).filter(
    (x) => (x.kind === stringKinds.tubing || x.kind === stringKinds.rods) === onCompletion,
  )
  const chosenId = typeId || options[0]?.id || ''
  const chosen = options.find((x) => x.id === chosenId)

  // The string just pulled is the usual starting point after a workover, so pulled strings come
  // first, the latest pull at the top.
  const sources = owner.strings
    .filter((x) => x.stringType.id === chosenId && x.components.length > 0)
    .sort(
      (a, b) =>
        Number(b.pulledDate !== null) - Number(a.pulledDate !== null) ||
        (b.pulledDate ?? b.runDate).localeCompare(a.pulledDate ?? a.runDate),
    )

  function submit(event: FormEvent) {
    event.preventDefault()
    const common = { stringTypeId: chosenId, runDate, topDepth: Number(topDepth) || 0, comments: textOrNull(comments) }
    if (string) {
      update.mutate({ ...common, stringId: string.id, pulledDate: pulledDate || null }, { onSuccess: onClose })
    } else {
      run.mutate(
        {
          ...common,
          wellboreId: owner.wellboreId,
          completionId: owner.completionId,
          copyComponentsFromStringId: sources.some((x) => x.id === copyFrom) ? copyFrom : null,
        },
        { onSuccess: onClose },
      )
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{string ? `Edit ${string.stringType.name.toLowerCase()}` : 'Run a string'}</DialogTitle>
          <DialogDescription>{owner.title}</DialogDescription>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4">
          <SelectField id="string-type" label="String type" required value={chosenId} onChange={setTypeId}>
            {options.map((x) => (
              <option key={x.id} value={x.id}>
                {x.name}
              </option>
            ))}
          </SelectField>
          <div className="grid grid-cols-2 gap-4">
            <TextField id="string-run" label="Date run" type="date" required max={todayIso()} value={runDate} onChange={setRunDate} />
            {string && (
              <TextField
                id="string-pulled"
                label="Date pulled"
                type="date"
                max={todayIso()}
                value={pulledDate}
                onChange={setPulledDate}
                error={save.error}
                field="pulledDate"
                help="Leave blank while it is in the hole."
              />
            )}
          </div>
          <TextField
            id="string-top"
            label="Top depth (ft)"
            type="number"
            min={0}
            step="any"
            required
            value={topDepth}
            onChange={setTopDepth}
            help={
              chosen?.kind === stringKinds.liner
                ? 'Where the liner hangs. Component depths are worked out from here.'
                : '0 for a string hung at surface. Component depths are worked out from here.'
            }
          />
          {!string && (
            <SelectField id="string-copy" label="Copy components from" value={copyFrom} onChange={setCopyFrom} empty="Start with no components">
              {sources.map((x) => (
                <option key={x.id} value={x.id}>
                  {x.stringType.name} run {formatDate(x.runDate)}
                  {x.pulledDate ? `, pulled ${formatDate(x.pulledDate)}` : ''}
                </option>
              ))}
            </SelectField>
          )}
          <TextField id="string-comments" label="Comments" value={comments} onChange={setComments} maxLength={2000} />
          <FormError error={save.error} fields={['pulledDate']} />
          <DialogFooter>
            <Button variant="outline" onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={save.isPending || !chosenId}>
              {string ? 'Save' : 'Run string'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
