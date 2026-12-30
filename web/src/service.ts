import type { Reading, Service } from './api.ts'

const DAY = 24 * 60 * 60 * 1000

/** Today in Sweden as 2026-12-30, the same day the API uses. */
export const today = () => new Intl.DateTimeFormat('sv-SE', { timeZone: 'Europe/Stockholm' }).format(new Date())

const daysBetween = (from: string, to: string) => Math.round((Date.parse(to) - Date.parse(from)) / DAY)

/** "8 January", with the year only when it could be misunderstood. */
export function formatDate(date: string, now: string) {
  const year = Math.abs(daysBetween(now, date)) > 300 ? 'numeric' : undefined
  return new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'long', year, timeZone: 'UTC' })
    .format(new Date(date))
    .replaceAll(' ', '\u00a0')
}

const round = (value: number) => Number(value.toFixed(1))
const count = (value: number, unit: string) => `${value} ${unit}${value === 1 ? '' : 's'}`

/** What the meter and the list say about a service. */
export function describe({ forecast, intervalMonths }: Service, now: string) {
  const { status, dueDate, reason, hoursLeft, usePerDay } = forecast
  const late = status === 'Overdue'

  if (dueDate === null) {
    return {
      late,
      // Always a rounding that shows too little time rather than too much.
      value: hoursLeft === null ? null : Math.floor(hoursLeft),
      unit: hoursLeft === null ? 'no reading yet' : 'hours left',
      date: 'No date yet',
      why:
        hoursLeft === null
          ? 'Enter a reading to start the count'
          : 'A new reading with more hours gives a date',
    }
  }

  const date = formatDate(dueDate, now)
  const use = usePerDay ? `, about ${round(usePerDay)} h a day` : ''
  // The hours have not run out on the last reading, but at the usual pace they have by now.
  const probablyLate = late && hoursLeft !== null && hoursLeft >= 0
  if (reason === 'Hours' && hoursLeft !== null && !probablyLate) {
    const hours = Math.abs(hoursLeft)
    const value = late ? Math.ceil(hours) : Math.floor(hours)
    const side = late ? 'overdue' : 'left'
    return {
      late,
      value,
      unit: `${value === 1 ? 'hour' : 'hours'} ${side}`,
      date,
      why: `${round(hours)} h ${side}${use}`,
    }
  }

  const value = Math.abs(daysBetween(now, dueDate))
  const side = late ? 'overdue' : 'left'
  return {
    late,
    value,
    unit: `${value === 1 ? 'day' : 'days'} ${side}`,
    date,
    why: `${count(value, 'day')} ${side}${reason === 'Months' ? `, every ${count(intervalMonths!, 'month')}` : use}`,
  }
}

/**
 * Where on the machine's own hour scale the service falls. A service that goes by months is placed by the usual pace,
 * so its place is about right while its date is exact. Null when there is nothing to place it by.
 */
export function dueAt({ forecast, lastDone, intervalHours }: Service, meter: number, now: string) {
  const { reason, dueDate, hoursLeft, usePerDay } = forecast
  if (reason === 'Months' && dueDate !== null) {
    return usePerDay ? meter + daysBetween(now, dueDate) * usePerDay : null
  }
  return hoursLeft === null || intervalHours === null ? null : (lastDone ? lastDone.hours + intervalHours : meter + hoursLeft)
}

/** The day the machine reaches an hour at its usual pace. */
export const dayAt = (hours: number, latest: Reading, usePerDay: number) =>
  new Date(Date.parse(latest.date) + Math.floor((hours - latest.hours) / usePerDay) * DAY).toISOString().slice(0, 10)

/** The state of everything in one or two sentences. The services come most urgent first. */
export function summarize(services: Service[], now: string) {
  const late = services.filter(({ forecast }) => forecast.status === 'Overdue')
  const next = services.find(({ forecast }) => forecast.status !== 'Overdue' && forecast.dueDate !== null)
  const first = late[0]
  const others = late.length - 1
  return {
    late: first
      ? `${first.planName} on ${first.machineName} is ${describe(first, now).value}\u00a0${describe(first, now).unit}.` +
        (others > 0 ? ` ${count(others, 'more service')} ${others === 1 ? 'is' : 'are'} late.` : '')
      : '',
    next: next
      ? `Next is ${next.planName} on ${next.machineName}, ${next.forecast.reason === 'Hours' ? 'about ' : ''}${formatDate(next.forecast.dueDate!, now)}.`
      : '',
  }
}

/** The API's undo removes the latest one, so it is only offered when the new one is the latest. */
export const isNewest = (added: Reading, latest: Reading | null) =>
  latest === null || added.date > latest.date || (added.date === latest.date && added.hours > latest.hours)
