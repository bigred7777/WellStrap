import { Label } from '@/components/ui/label'
import { Select } from '@/components/ui/select'
import type { ZoneChoices } from './timeZone'

const other = '__other__'

/**
 * A choice of time zone: the usual ones by name, and "Other…" for every zone the server knows.
 * A value that is not a usual zone opens on "Other…".
 */
export function ZoneField({
  id,
  value,
  onChange,
  choices,
  hint,
  error,
}: {
  id: string
  value: string
  onChange(zone: string): void
  choices: ZoneChoices | undefined
  hint?: string
  error?: string
}) {
  const usual = choices?.usual ?? []
  const isUsual = usual.some((x) => x.name === value)
  const all = choices?.all ?? []
  // A value the lists do not have yet is still shown, so the field never loses what it was given.
  const listed = !isUsual && value !== '' && !all.includes(value) ? [value, ...all] : all

  return (
    <div className="space-y-3">
      <div>
        <Label htmlFor={id}>Time zone</Label>
        <Select
          id={id}
          required
          aria-describedby={hint ? `${id}-hint` : undefined}
          value={isUsual ? value : other}
          onChange={(e) => onChange(e.target.value === other ? (all.find((x) => !usual.some((u) => u.name === x)) ?? '') : e.target.value)}
        >
          {usual.map((x) => (
            <option key={x.name} value={x.name}>
              {x.display}
            </option>
          ))}
          <option value={other}>Other…</option>
        </Select>
        {hint && (
          <p id={`${id}-hint`} className="mt-1 text-xs text-slate-500">
            {hint}
          </p>
        )}
      </div>
      {!isUsual && (
        <div>
          <Label htmlFor={`${id}-other`}>Zone</Label>
          <Select id={`${id}-other`} required value={value} onChange={(e) => onChange(e.target.value)}>
            {listed.map((x) => (
              <option key={x} value={x}>
                {x}
              </option>
            ))}
          </Select>
        </div>
      )}
      {error && (
        <p role="alert" className="text-sm text-red-700">
          {error}
        </p>
      )}
    </div>
  )
}
