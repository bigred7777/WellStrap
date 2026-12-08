import { useParams } from '@tanstack/react-router'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { CheckField } from '@/components/ui/form-fields'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { usePermission } from '@/lib/permissions'
import { terms } from '@/lib/terms'
import { useDeleteComponent, useDeleteString, useWellDetail, type TubularString } from './api'
import { ComponentDialog } from './ComponentDialog'
import { ownerTitle } from './format'
import { PullStringDialog } from './PullStringDialog'
import { RunStringDialog, type StringOwner } from './RunStringDialog'
import { Section, TabState } from './Section'
import { StringCard, type StringAction } from './StringCard'

type Open = StringAction | { kind: 'run'; owner: StringOwner }

/** In the hole first, then the most recently run. */
function ordered(strings: TubularString[]): TubularString[] {
  return [...strings].sort((a, b) => Number(b.isInHole) - Number(a.isInHole) || b.runDate.localeCompare(a.runDate))
}

/** Casing and liners under their wellbore; tubing and rods under their completion. */
export function StringsTab() {
  const { wellId } = useParams({ strict: false }) as { wellId: string }
  const canEdit = usePermission('WellStrap.Wells.Edit')
  const canDelete = usePermission('WellStrap.Wells.Delete')
  const [showPulled, setShowPulled] = useState(false)
  const [open, setOpen] = useState<Open | null>(null)
  const close = () => setOpen(null)

  const query = useWellDetail(wellId)
  const removeString = useDeleteString(wellId)
  const removeComponent = useDeleteComponent(wellId)

  if (!query.data) {
    return <TabState isPending={query.isPending} error={query.error} />
  }

  const detail = query.data
  const owners: (StringOwner & { key: string; empty: string })[] = detail.wellbores.flatMap((wellbore) => [
    {
      key: wellbore.id,
      wellboreId: wellbore.id,
      completionId: null,
      title: ownerTitle('Wellbore', wellbore.number, wellbore.name),
      strings: wellbore.strings,
      empty: 'No casing or liner is recorded for this wellbore.',
    },
    ...wellbore.completions.map((completion) => ({
      key: completion.id,
      wellboreId: wellbore.id,
      completionId: completion.id,
      title: ownerTitle(terms.completion, completion.number, completion.name),
      strings: completion.strings,
      empty: `No tubing or rods are recorded for this ${terms.completion.toLowerCase()}.`,
    })),
  ])
  const ownerOf = (string: TubularString) => owners.find((x) => x.key === (string.completionId ?? string.wellboreId))!
  const total = owners.reduce((sum, owner) => sum + owner.strings.length, 0)

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <p className="text-sm text-slate-600">
          {total === 0
            ? 'No strings are recorded for this well yet.'
            : 'Casing and liners belong to a wellbore; tubing and rods to a ' + terms.completion.toLowerCase() + '. Depths are in feet.'}
        </p>
        {total > 0 && <CheckField label="Show pulled strings" checked={showPulled} onChange={setShowPulled} />}
      </div>

      {owners.map((owner) => {
        const shown = ordered(owner.strings).filter((x) => showPulled || x.isInHole)
        const hidden = owner.strings.length - shown.length
        return (
          <Section
            key={owner.key}
            title={owner.title}
            actions={
              canEdit && (
                <Button size="sm" onClick={() => setOpen({ kind: 'run', owner })}>
                  Run a string
                </Button>
              )
            }
          >
            <div className="space-y-3">
              {owner.strings.length === 0 && <p className="text-sm text-slate-600">{owner.empty}</p>}
              {shown.map((string) => (
                <StringCard key={string.id} wellId={wellId} string={string} canEdit={canEdit} canDelete={canDelete} onAction={setOpen} />
              ))}
              {hidden > 0 && (
                <p className="text-sm text-slate-500">
                  {hidden === 1 ? '1 pulled string is not shown.' : `${hidden} pulled strings are not shown.`}
                </p>
              )}
            </div>
          </Section>
        )
      })}

      {open?.kind === 'run' && <RunStringDialog wellId={wellId} owner={open.owner} onClose={close} />}
      {open?.kind === 'edit' && <RunStringDialog wellId={wellId} owner={ownerOf(open.string)} string={open.string} onClose={close} />}
      {open?.kind === 'pull' && <PullStringDialog wellId={wellId} string={open.string} onClose={close} />}
      {open?.kind === 'component' && (
        <ComponentDialog wellId={wellId} string={open.string} component={open.component} onClose={close} />
      )}
      {open?.kind === 'delete-string' && (
        <ConfirmDialog
          title={`Delete this ${open.string.stringType.name.toLowerCase()}?`}
          description="The string and its components are removed from the record. If it came out of the hole, pull it instead, so its history is kept."
          confirmLabel="Delete string"
          error={removeString.error}
          busy={removeString.isPending}
          onConfirm={() => removeString.mutate(open.string.id, { onSuccess: close })}
          onClose={() => {
            removeString.reset()
            close()
          }}
        />
      )}
      {open?.kind === 'delete-component' && (
        <ConfirmDialog
          title={`Delete this ${open.component.componentType.name.toLowerCase()}?`}
          description="The components below it move up by its length."
          confirmLabel="Delete component"
          error={removeComponent.error}
          busy={removeComponent.isPending}
          onConfirm={() =>
            removeComponent.mutate({ stringId: open.string.id, componentId: open.component.id }, { onSuccess: close })
          }
          onClose={() => {
            removeComponent.reset()
            close()
          }}
        />
      )}
    </div>
  )
}
