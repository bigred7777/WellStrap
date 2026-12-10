import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { SelectField, TextField } from '@/components/ui/form-fields'
import { percent, usePartners, useRemoveWellPartner, useSaveWellPartner, useWellPartners, type WellPartner } from '@/features/setup/partners'
import { usePermission } from '@/lib/permissions'
import { RecordDialog } from './detail/RecordDialog'
import { TabState } from './detail/Section'
import { numberOrNull, textOrNull } from './format'

type Open = { kind: 'add' } | { kind: 'edit'; row: WellPartner } | { kind: 'remove'; row: WellPartner }

const th = 'px-2 py-2 text-left text-xs font-semibold text-slate-600'
const td = 'px-2 py-2 align-top'

/**
 * Who is in the well, with each one's working interest when it is known. For knowing whom to call:
 * net volumes come from the interests on the completion, not from this list.
 */
export function PartnersCard({ wellId, wellName }: { wellId: string; wellName: string }) {
  const canEdit = usePermission('WellStrap.Wells.Edit')
  const query = useWellPartners(wellId)
  const remove = useRemoveWellPartner(wellId)
  const [open, setOpen] = useState<Open | null>(null)
  const close = () => setOpen(null)
  const partners = query.data

  return (
    <section aria-label="Partners" className="rounded-xl border border-slate-200 bg-white p-6">
      <div className="mb-3 flex items-center gap-3">
        <h2 className="text-base font-semibold text-slate-900">Partners</h2>
        {canEdit && partners && (
          <Button className="ml-auto" size="sm" variant="outline" onClick={() => setOpen({ kind: 'add' })}>
            Add a partner
          </Button>
        )}
      </div>

      {!partners && <TabState isPending={query.isPending} error={query.error} />}
      {partners?.items.length === 0 && <p className="text-sm text-slate-600">No partners have been entered for this well.</p>}
      {partners && partners.items.length > 0 && (
        <table className="w-full text-sm">
          <thead>
            <tr className="border-b border-slate-200">
              <th className={th}>Partner</th>
              <th className={`${th} text-right`}>Working interest</th>
              <th className={th}>Comment</th>
              {canEdit && <th className={`${th} text-right`}>Actions</th>}
            </tr>
          </thead>
          <tbody>
            {partners.items.map((row) => (
              <tr key={row.id} className="border-b border-slate-100">
                <td className={td}>
                  {row.partnerName}
                  {!row.partnerIsActive && <span className="text-slate-500"> (inactive)</span>}
                </td>
                <td className={`${td} text-right tabular-nums`}>{row.workingInterest == null ? '' : percent(row.workingInterest)}</td>
                <td className={`${td} whitespace-pre-line`}>{row.comment ?? ''}</td>
                {canEdit && (
                  <td className={`${td} space-x-2 text-right whitespace-nowrap`}>
                    <Button size="sm" variant="outline" aria-label={`Edit ${row.partnerName}`} onClick={() => setOpen({ kind: 'edit', row })}>
                      Edit
                    </Button>
                    <Button
                      size="sm"
                      variant="outline"
                      aria-label={`Remove ${row.partnerName}`}
                      onClick={() => {
                        remove.reset()
                        setOpen({ kind: 'remove', row })
                      }}
                    >
                      Remove
                    </Button>
                  </td>
                )}
              </tr>
            ))}
            <tr className="font-semibold">
              <td className={td}>Total</td>
              <td className={`${td} text-right tabular-nums`}>{partners.totalWorkingInterest == null ? '' : percent(partners.totalWorkingInterest)}</td>
              <td className={td} />
              {canEdit && <td />}
            </tr>
          </tbody>
        </table>
      )}
      {partners?.isOver && partners.totalWorkingInterest != null && (
        <p role="alert" className="mt-3 rounded-md border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-900">
          These working interests add up to {percent(partners.totalWorkingInterest)}, which is more than the whole well. Check them.
        </p>
      )}
      <p className="mt-3 text-xs text-slate-500">
        A partner&rsquo;s interest is optional. Net volumes use the interests on the completion, not this list.
      </p>

      {partners && (open?.kind === 'add' || open?.kind === 'edit') && (
        <WellPartnerDialog
          wellId={wellId}
          wellName={wellName}
          row={open.kind === 'edit' ? open.row : undefined}
          inWell={partners.items.map((x) => x.partnerId)}
          onClose={close}
        />
      )}
      {open?.kind === 'remove' && (
        <ConfirmDialog
          title={`Remove ${open.row.partnerName} from this well?`}
          description="The line is removed from this well. The partner stays in your list of partners."
          confirmLabel="Remove"
          error={remove.error}
          busy={remove.isPending}
          onConfirm={() => remove.mutate(open.row.id, { onSuccess: close })}
          onClose={close}
        />
      )}
    </section>
  )
}

interface DialogProps {
  wellId: string
  wellName: string
  /** The line being changed; left out to add a partner. */
  row?: WellPartner
  /** The partners already in the well, which are not offered again. */
  inWell: string[]
  onClose: () => void
}

function WellPartnerDialog({ wellId, wellName, row, inWell, onClose }: DialogProps) {
  const [partnerId, setPartnerId] = useState(row?.partnerId ?? '')
  const [interest, setInterest] = useState(row?.workingInterest == null ? '' : String(row.workingInterest))
  const [comment, setComment] = useState(row?.comment ?? '')
  const offered = (usePartners().data ?? []).filter((x) => !inWell.includes(x.id))
  const save = useSaveWellPartner(wellId)

  return (
    <RecordDialog
      title={`${row ? row.partnerName : 'Add a partner'} · ${wellName}`}
      description={row ? 'This partner’s interest in the well, and a note.' : 'A partner from your list. Keep the list under Setup, Partners.'}
      error={save.error}
      fields={[]}
      busy={save.isPending}
      onClose={onClose}
      onSubmit={() => save.mutate({ id: row?.id, partnerId, workingInterest: numberOrNull(interest), comment: textOrNull(comment) }, { onSuccess: onClose })}
    >
      {!row && (
        <SelectField id="well-partner" label="Partner" required empty="Choose…" value={partnerId} onChange={setPartnerId}>
          {offered.map((x) => (
            <option key={x.id} value={x.id}>
              {x.name}
            </option>
          ))}
        </SelectField>
      )}
      <TextField
        id="well-partner-interest"
        label="Working interest (0 to 1)"
        type="number"
        min={0}
        max={1}
        step="any"
        value={interest}
        onChange={setInterest}
        help="Optional. 0.125 is 12.5%."
      />
      <TextField id="well-partner-comment" label="Comment" maxLength={255} value={comment} onChange={setComment} />
    </RecordDialog>
  )
}
