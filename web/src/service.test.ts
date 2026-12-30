import assert from 'node:assert/strict'
import test from 'node:test'
import type { Service } from './api.ts'
import { dayAt, describe, dueAt, formatDate, isNewest, summarize } from './service.ts'

const NOW = '2026-12-30'

function service(forecast: Partial<Service['forecast']>, intervalMonths: number | null = null): Service {
  return {
    machineId: 1,
    machineName: 'Excavator',
    planId: 1,
    planName: 'Engine oil',
    intervalHours: 250,
    intervalMonths,
    lastDone: null,
    forecast: { status: 'Later', dueDate: null, reason: null, hoursLeft: null, usePerDay: null, ...forecast },
  }
}

function show(...from: Parameters<typeof service>) {
  const { value, unit, date, why } = describe(service(...from), NOW)
  return [value, unit, date.replaceAll('\u00a0', ' '), why]
}

test('hours left', () =>
  assert.deepEqual(show({ status: 'DueSoon', dueDate: '2027-01-08', reason: 'Hours', hoursLeft: 50.75, usePerDay: 5 }), [
    50, 'hours left', '8 January', '50.8 h left, about 5 h a day',
  ]))

test('hours overdue, without a known use', () =>
  assert.deepEqual(show({ status: 'Overdue', dueDate: '2026-12-29', reason: 'Hours', hoursLeft: -0.5 }), [
    1, 'hour overdue', '29 December', '0.5 h overdue',
  ]))

test('overdue at the usual pace is shown in days, not as hours left', () =>
  assert.deepEqual(show({ status: 'Overdue', dueDate: '2026-12-28', reason: 'Hours', hoursLeft: 10, usePerDay: 5 }), [
    2, 'days overdue', '28 December', '2 days overdue, about 5 h a day',
  ]))

test('months left, one day', () =>
  assert.deepEqual(show({ status: 'DueSoon', dueDate: '2026-12-31', reason: 'Months', hoursLeft: 90 }, 12), [
    1, 'day left', '31 December', '1 day left, every 12 months',
  ]))

test('months overdue', () =>
  assert.deepEqual(show({ status: 'Overdue', dueDate: '2026-12-18', reason: 'Months' }, 1), [
    12, 'days overdue', '18 December', '12 days overdue, every 1 month',
  ]))

test('no date', () => {
  assert.deepEqual(show({ status: 'Unknown', hoursLeft: 210 }), [
    210, 'hours left', 'No date yet', 'A new reading with more hours gives a date',
  ])
  assert.deepEqual(show({ status: 'Unknown' }), [
    null, 'no reading yet', 'No date yet', 'Enter a reading to start the count',
  ])
})

test('year is shown when the date is far away', () => {
  assert.equal(formatDate('2027-12-30', NOW), '30\u00a0December\u00a02027')
  assert.equal(formatDate('2027-01-08', NOW), '8\u00a0January')
})

test('undo is only offered for the newest', () => {
  const latest = { date: '2026-12-01', hours: 100 }
  assert.equal(isNewest({ date: '2026-12-02', hours: 100 }, latest), true)
  assert.equal(isNewest({ date: '2026-11-30', hours: 90 }, latest), false)
  assert.equal(isNewest(latest, latest), false)
  assert.equal(isNewest(latest, null), true)
})

test('place on the hour scale', () => {
  const byHours = service({ dueDate: '2027-01-08', reason: 'Hours', hoursLeft: 50, usePerDay: 5 })
  assert.equal(dueAt(byHours, 1200, NOW), 1250)
  // 12 days late at 3 h a day is 36 h back.
  const byMonths = service({ status: 'Overdue', dueDate: '2026-12-18', reason: 'Months', usePerDay: 3 }, 12)
  assert.equal(dueAt(byMonths, 2210, NOW), 2174)
  assert.equal(dueAt(service({ dueDate: '2027-05-14', reason: 'Months' }, 12), 640, NOW), null)
  assert.equal(dayAt(1250, { date: '2026-12-29', hours: 1200 }, 5), '2027-01-08')
})

test('summary', () => {
  const late = service({ status: 'Overdue', dueDate: '2026-12-18', reason: 'Months' }, 12)
  const next = service({ status: 'DueSoon', dueDate: '2027-01-08', reason: 'Hours', hoursLeft: 50, usePerDay: 5 })
  const plain = (services: Service[]) => Object.values(summarize(services, NOW)).join(' ').replaceAll('\u00a0', ' ')
  assert.equal(
    plain([late, late, next]),
    'Engine oil on Excavator is 12 days overdue. 1 more service is late. Next is Engine oil on Excavator, about 8 January.',
  )
  assert.equal(plain([service({})]), ' ')
})
