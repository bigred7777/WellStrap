import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { appConfigQueryKey } from '@/lib/api/appConfig'
import { apiFetch } from '@/lib/api/client'

/*
 * A tenant's time zone:
 *   GET /api/app/time-zone
 *   GET /api/app/time-zone/choices
 *   PUT /api/app/time-zone
 */
const base = '/api/app/time-zone'

/** A tenant's time zone and what its clock says. For a tenant with none set, the server's. */
export interface TimeZone {
  /** The IANA name, such as America/Chicago. */
  zone: string
  /** "Central (Chicago)" for a usual zone; otherwise the name. */
  display: string
  isSet: boolean
  /** The wall-clock time there now, with no zone: 2026-12-11T21:12:00. */
  now: string
  today: string
  /** "CST" */
  shortName: string
}

export interface ZoneChoices {
  usual: { name: string; display: string }[]
  /** Every zone the server knows, by IANA name. */
  all: string[]
  server: string
}

export const timeZoneKey = ['time-zone'] as const

export function useTimeZone() {
  return useQuery({ queryKey: timeZoneKey, queryFn: () => apiFetch<TimeZone>(base) })
}

export function useTimeZoneChoices() {
  return useQuery({ queryKey: [...timeZoneKey, 'choices'], queryFn: () => apiFetch<ZoneChoices>(`${base}/choices`), staleTime: Infinity })
}

export function useSetTimeZone() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (zone: string) => apiFetch<TimeZone>(base, { method: 'PUT', body: { zone } }),
    onSuccess: (saved) => {
      queryClient.setQueryData(timeZoneKey, saved)
      // Today and now are worked out in the zone the configuration names, so it is read again.
      return queryClient.invalidateQueries({ queryKey: appConfigQueryKey })
    },
  })
}

const wallText = new Intl.DateTimeFormat('en-US', { weekday: 'long', year: 'numeric', month: 'long', day: 'numeric', hour: 'numeric', minute: '2-digit', timeZone: 'UTC' })
const dayText = new Intl.DateTimeFormat('en-US', { year: 'numeric', month: 'long', day: 'numeric', timeZone: 'UTC' })

/** "Friday, December 11, 2026, 9:12 PM" from a wall-clock time. The value is read as written, in no zone. */
export function wallClockText(wall: string): string {
  return wallText.format(new Date(`${wall.slice(0, 16)}:00Z`)).replace(' at ', ', ')
}

/** "December 11, 2026" */
export function longDay(date: string): string {
  return dayText.format(new Date(`${date}T00:00:00Z`))
}
