import { useId, useState, type KeyboardEvent } from 'react'
import { Label } from '@/components/ui/label'

export interface PickerOption {
  id: string
  name: string
}

interface Props {
  label: string
  /** The placeholder in the box, like "Add a route". */
  addLabel: string
  options: PickerOption[]
  value: string[]
  onChange: (value: string[]) => void
}

/**
 * Chooses several of a list: what is chosen shows as chips that can be removed, and typing in the
 * box narrows what is left to choose. Arrow keys move through the list, Enter adds, Backspace in an
 * empty box removes the last chip, Escape closes the list.
 */
export function MultiPicker({ label, addLabel, options, value, onChange }: Props) {
  const id = useId()
  const [text, setText] = useState('')
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(0)

  const names = new Map(options.map((x) => [x.id, x.name]))
  const wanted = text.trim().toLowerCase()
  const left = options.filter((x) => !value.includes(x.id) && x.name.toLowerCase().includes(wanted))
  const highlighted = Math.min(active, Math.max(left.length - 1, 0))

  function add(option: PickerOption) {
    onChange([...value, option.id])
    setText('')
    setActive(0)
  }

  function onKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'ArrowDown') {
      event.preventDefault()
      setOpen(true)
      setActive(Math.min(highlighted + 1, left.length - 1))
    } else if (event.key === 'ArrowUp') {
      event.preventDefault()
      setActive(Math.max(highlighted - 1, 0))
    } else if (event.key === 'Enter') {
      // Never submits the form around it: Enter here chooses.
      event.preventDefault()
      if (open && left[highlighted]) {
        add(left[highlighted])
      }
    } else if (event.key === 'Escape' && open) {
      event.stopPropagation()
      setOpen(false)
    } else if (event.key === 'Backspace' && text === '' && value.length > 0) {
      onChange(value.slice(0, -1))
    }
  }

  return (
    <div>
      <Label htmlFor={id}>{label}</Label>
      <div className="relative rounded-md border border-slate-300 bg-white p-1 shadow-sm focus-within:border-brand-600 focus-within:ring-2 focus-within:ring-brand-600/30">
        <div className="flex flex-wrap items-center gap-1">
          {value.length > 0 && (
            <ul aria-label={`${label} chosen`} className="contents">
              {value.map((chosen) => {
                const name = names.get(chosen) ?? '(no longer exists)'
                return (
                  <li key={chosen} className="inline-flex items-center gap-1 rounded-full bg-indigo-100 py-0.5 pr-1 pl-2 text-xs text-indigo-900">
                    <span>{name}</span>
                    <button
                      type="button"
                      aria-label={`Remove ${name}`}
                      onClick={() => onChange(value.filter((x) => x !== chosen))}
                      className="rounded-full px-1 leading-none before:content-['×'] hover:bg-indigo-200"
                    />
                  </li>
                )
              })}
            </ul>
          )}
          <input
            id={id}
            role="combobox"
            aria-label={label}
            aria-expanded={open}
            aria-controls={`${id}-list`}
            aria-autocomplete="list"
            aria-activedescendant={open && left[highlighted] ? `${id}-${left[highlighted].id}` : undefined}
            autoComplete="off"
            placeholder={`${addLabel}…`}
            value={text}
            onChange={(e) => {
              setText(e.target.value)
              setOpen(true)
              setActive(0)
            }}
            onFocus={() => setOpen(true)}
            onClick={() => setOpen(true)}
            onBlur={() => setOpen(false)}
            onKeyDown={onKeyDown}
            className="h-7 min-w-32 flex-1 bg-transparent px-2 text-sm placeholder:text-slate-400 focus:outline-none"
          />
        </div>
        {open && (
          <ul
            id={`${id}-list`}
            role="listbox"
            aria-label={label}
            className="absolute top-full right-0 left-0 z-10 mt-1 max-h-48 overflow-auto rounded-md border border-slate-200 bg-white py-1 text-sm shadow-lg"
          >
            {left.length === 0 && <li className="px-3 py-1.5 text-slate-500">{options.length === value.length ? 'Nothing left to add.' : 'Nothing matches.'}</li>}
            {left.map((option, index) => (
              <li
                key={option.id}
                id={`${id}-${option.id}`}
                role="option"
                aria-selected={index === highlighted}
                // Chosen on mouse down, before the box loses focus and the list closes.
                onMouseDown={(e) => {
                  e.preventDefault()
                  add(option)
                }}
                onMouseEnter={() => setActive(index)}
                className={`cursor-pointer px-3 py-1.5 ${index === highlighted ? 'bg-slate-100' : ''}`}
              >
                {option.name}
              </li>
            ))}
          </ul>
        )}
      </div>
    </div>
  )
}
