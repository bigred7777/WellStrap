import type { SelectHTMLAttributes } from 'react'
import { cn } from '@/lib/utils'

/** A native select, styled to match the inputs. Native keeps it accessible and works well on phones. */
export function Select({ className, ...props }: SelectHTMLAttributes<HTMLSelectElement>) {
  return (
    <select
      className={cn(
        'block h-9 w-full rounded-md border border-slate-300 bg-white px-3 text-sm text-slate-900 shadow-sm focus-visible:border-brand-600 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-600/30 disabled:opacity-50',
        className,
      )}
      {...props}
    />
  )
}
