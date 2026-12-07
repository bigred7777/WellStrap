/** Stands in for a screen that a later task builds. */
export function PagePlaceholder({ title }: { title: string }) {
  return (
    <div>
      <h1 className="text-2xl font-semibold">{title}</h1>
      <p className="mt-2 text-slate-600">This screen is not built yet.</p>
    </div>
  )
}
