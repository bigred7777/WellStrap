/*
 * The organization's clock in the browser. The server names the tenant's time zone in the application
 * configuration; "today" and "now" are worked out in that zone, not from the device's own clock setting,
 * so a phone set to another zone still opens on the organization's day.
 */

let zone: string | null = null
let clock: Intl.DateTimeFormat | null = null

/** Sets the zone today and now are read in. A name the browser does not know counts as none. */
export function setTenantZone(name: string | null | undefined): void {
  zone = null
  clock = null
  if (!name) {
    return
  }

  try {
    clock = new Intl.DateTimeFormat('en-CA', {
      timeZone: name,
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
      hour: '2-digit',
      minute: '2-digit',
      hourCycle: 'h23',
    })
    zone = name
  } catch {
    // The browser has no such zone: the device's clock is used, as before there were zones.
  }
}

/** The tenant's zone by IANA name, or null when none is known. */
export function tenantZone(): string | null {
  return zone
}

const two = (n: number) => String(n).padStart(2, '0')

/** The date (YYYY-MM-DD) and time (HH:mm) it is now in the tenant's zone; the device's when there is none. */
export function tenantNow(): { date: string; time: string } {
  const now = new Date()
  if (!clock) {
    return { date: `${now.getFullYear()}-${two(now.getMonth() + 1)}-${two(now.getDate())}`, time: `${two(now.getHours())}:${two(now.getMinutes())}` }
  }

  const part = Object.fromEntries(clock.formatToParts(now).map((x) => [x.type, x.value]))
  return { date: `${part.year}-${part.month}-${part.day}`, time: `${part.hour}:${part.minute}` }
}

const usual: Record<string, string> = {
  'America/New_York': 'Eastern time (New York)',
  'America/Chicago': 'Central time (Chicago)',
  'America/Denver': 'Mountain time (Denver)',
  'America/Phoenix': 'Mountain time, no daylight saving (Phoenix)',
  'America/Los_Angeles': 'Pacific time (Los Angeles)',
  'America/Anchorage': 'Alaska time (Anchorage)',
  'Pacific/Honolulu': 'Hawaii time (Honolulu)',
}

/** "Central time (Chicago)" for a usual zone, the zone's name otherwise, and nothing for none. */
export function zoneLabel(name: string | null): string {
  return name ? (usual[name] ?? name) : ''
}
