import type { InputHTMLAttributes, ReactNode, SelectHTMLAttributes } from 'react'
import { FieldError } from './field-error'
import { Input } from './input'
import { Label } from './label'
import { Select } from './select'

interface TextFieldProps extends Omit<InputHTMLAttributes<HTMLInputElement>, 'onChange' | 'value'> {
  id: string
  label: string
  value: string
  onChange: (value: string) => void
  /** A server refusal; shown here when it is about `field`. */
  error?: unknown
  field?: string
  help?: string
}

/** A labelled input with room beneath it for help text and for a refusal about this field. */
export function TextField({ id, label, value, onChange, error, field, help, ...rest }: TextFieldProps) {
  return (
    <div>
      <Label htmlFor={id}>{label}</Label>
      <Input
        id={id}
        value={value}
        onChange={(e) => onChange(e.target.value)}
        aria-describedby={help ? `${id}-help` : undefined}
        {...rest}
      />
      {help && (
        <p id={`${id}-help`} className="mt-1 text-xs text-slate-500">
          {help}
        </p>
      )}
      {field && <FieldError error={error} field={field} />}
    </div>
  )
}

interface SelectFieldProps extends Omit<SelectHTMLAttributes<HTMLSelectElement>, 'onChange' | 'value'> {
  id: string
  label: string
  value: string
  onChange: (value: string) => void
  /** The text of the empty choice. Leave out when a value is always required and preselected. */
  empty?: string
  /** The save's refusal; shown here when it is about `field`. */
  error?: unknown
  field?: string
  help?: string
  children: ReactNode
}

export function SelectField({ id, label, value, onChange, empty, error, field, help, children, ...rest }: SelectFieldProps) {
  return (
    <div>
      <Label htmlFor={id}>{label}</Label>
      <Select id={id} value={value} onChange={(e) => onChange(e.target.value)} {...rest}>
        {empty !== undefined && <option value="">{empty}</option>}
        {children}
      </Select>
      {help && <p className="mt-1 text-xs text-slate-500">{help}</p>}
      {field && <FieldError error={error} field={field} />}
    </div>
  )
}

export function CheckField({ label, checked, onChange }: { label: string; checked: boolean; onChange: (value: boolean) => void }) {
  return (
    <label className="flex items-center gap-2 text-sm text-slate-700">
      <input
        type="checkbox"
        className="size-4 rounded border-slate-300"
        checked={checked}
        onChange={(e) => onChange(e.target.checked)}
      />
      {label}
    </label>
  )
}
