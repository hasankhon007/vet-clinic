// Times are shown and entered in the clinic time zone, never in the time zone of the browser.

interface WallTime {
  year: string
  month: string
  day: string
  hour: string
  minute: string
}

function wallTime(moment: Date, timeZone: string): WallTime {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
  }).formatToParts(moment)
  const part = (type: Intl.DateTimeFormatPartTypes) => parts.find((p) => p.type === type)?.value ?? ''

  return { year: part('year'), month: part('month'), day: part('day'), hour: part('hour'), minute: part('minute') }
}

// Fixed names, so that every browser writes a date the same way.
const monthNames = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

/** A moment from the API as "15 Jan 2026, 10:00" in the clinic. */
export function formatDateTime(moment: string, timeZone: string): string {
  const { year, month, day, hour, minute } = wallTime(new Date(moment), timeZone)
  return `${Number(day)} ${monthNames[Number(month) - 1]} ${year}, ${hour}:${minute}`
}

/** The age on the clinic's current date of a pet born on a yyyy-MM-dd date, in whole years or, below one, months. */
export function formatAge(dateOfBirth: string, timeZone: string, now = new Date()): string {
  const [year, month, day] = dateOfBirth.split('-').map(Number)
  const today = wallTime(now, timeZone)
  const months =
    (Number(today.year) - year) * 12 + Number(today.month) - month - (Number(today.day) < day ? 1 : 0)
  const count = (number: number, unit: string) => `${number} ${unit}${number === 1 ? '' : 's'}`

  if (months < 1) {
    return 'Under 1 month'
  }

  return months < 12 ? count(months, 'month') : count(Math.floor(months / 12), 'year')
}

/** A moment from the API as the value of a datetime-local input. */
export function toDateTimeInput(moment: string, timeZone: string): string {
  const { year, month, day, hour, minute } = wallTime(new Date(moment), timeZone)
  return `${year}-${month}-${day}T${hour}:${minute}`
}

// How far the clinic clock is ahead of UTC at this moment, in milliseconds.
function offsetAt(moment: number, timeZone: string): number {
  const { year, month, day, hour, minute } = wallTime(new Date(moment), timeZone)
  return Date.UTC(Number(year), Number(month) - 1, Number(day), Number(hour), Number(minute)) - moment
}

/** The value of a datetime-local input, read as clinic time, as the API takes it. Empty when there is no value. */
export function fromDateTimeInput(value: string, timeZone: string): string {
  const match = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})/.exec(value)
  if (!match) {
    return ''
  }

  const [year, month, day, hour, minute] = match.slice(1).map(Number)
  const asUtc = Date.UTC(year, month - 1, day, hour, minute)
  // The offset at the first guess can differ from the one at the result, when the clocks change in between.
  const guess = asUtc - offsetAt(asUtc, timeZone)
  const moment = asUtc - offsetAt(guess, timeZone)

  return `${new Date(moment).toISOString().slice(0, 16)}Z`
}
