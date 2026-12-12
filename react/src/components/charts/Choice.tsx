/** A short row of buttons of which one is pressed. Left off paper. */
export function Choice<T extends string>({
  label,
  options,
  value,
  onChange,
}: {
  label: string
  options: { value: T; label: string }[]
  value: T
  onChange(value: T): void
}) {
  return (
    <div role="group" aria-label={label} className="inline-flex overflow-hidden rounded-md border border-slate-300 print:hidden">
      {options.map((x) => (
        <button
          key={x.value}
          type="button"
          aria-pressed={x.value === value}
          onClick={() => onChange(x.value)}
          className={`px-3 py-1 text-sm ${x.value === value ? 'bg-slate-900 text-white' : 'bg-white text-slate-600 hover:bg-slate-50'}`}
        >
          {x.label}
        </button>
      ))}
    </div>
  )
}
