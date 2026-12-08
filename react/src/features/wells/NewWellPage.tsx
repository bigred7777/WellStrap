import { Link, useNavigate } from '@tanstack/react-router'
import { useState, type FormEvent, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { FormError } from '@/components/ui/field-error'
import { terms } from '@/lib/terms'
import { useCreateWell } from './api'
import { AssignmentFields, emptyAssignment, formToAssignment } from './AssignmentFields'
import {
  CompletionFormFields,
  completionToForm,
  formToCompletion,
  formToWell,
  formToWellbore,
  WellboreFormFields,
  wellboreToForm,
  WellFormFields,
  wellToForm,
} from './WellFormFields'

function Section({ title, hint, children }: { title: string; hint?: string; children: ReactNode }) {
  return (
    <fieldset className="rounded-xl border border-slate-200 bg-white p-6">
      <legend className="px-1 text-base font-semibold text-slate-900">{title}</legend>
      {hint && <p className="mb-4 text-sm text-slate-600">{hint}</p>}
      {children}
    </fieldset>
  )
}

/** One form that creates a well with its first wellbore, first completion and first status together. */
export function NewWellPage() {
  const navigate = useNavigate()
  const [well, setWell] = useState(wellToForm())
  const [wellbore, setWellbore] = useState(wellboreToForm())
  const [completion, setCompletion] = useState(completionToForm())
  const [assignment, setAssignment] = useState(emptyAssignment)
  const create = useCreateWell()

  function submit(event: FormEvent) {
    event.preventDefault()
    create.mutate(
      {
        ...formToWell(well),
        wellbore: formToWellbore(wellbore),
        completion: formToCompletion(completion),
        assignment: formToAssignment(assignment),
      },
      { onSuccess: (created) => void navigate({ to: '/wells/$wellId', params: { wellId: created.id } }) },
    )
  }

  return (
    <form onSubmit={submit} className="space-y-6">
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-semibold">New well</h1>
        <Button asChild variant="outline">
          <Link to="/wells">Cancel</Link>
        </Button>
      </div>

      <Section title="Identification">
        <WellFormFields idPrefix="well" value={well} onChange={setWell} error={create.error} />
      </Section>

      <Section title="Status and assignment" hint="The well's state on the day this record starts. Later changes are added to its history.">
        <AssignmentFields idPrefix="assignment" value={assignment} onChange={setAssignment} error={create.error} />
      </Section>

      <Section title="Wellbore" hint="The original hole. Depths are in feet. Everything here can be filled in later.">
        <WellboreFormFields idPrefix="wellbore" value={wellbore} onChange={setWellbore} error={create.error} />
      </Section>

      <Section title={terms.completion} hint="Everything here can be filled in later.">
        <CompletionFormFields idPrefix="completion" value={completion} onChange={setCompletion} error={create.error} />
      </Section>

      <FormError
        error={create.error}
        fields={['wellNumber', 'apiNumber', 'state', 'latitude', 'plugBackDepth', 'workingInterest', 'effectiveDate']}
      />

      <div className="flex justify-end gap-2">
        <Button asChild variant="outline">
          <Link to="/wells">Cancel</Link>
        </Button>
        <Button type="submit" disabled={create.isPending}>
          Create well
        </Button>
      </div>
    </form>
  )
}
