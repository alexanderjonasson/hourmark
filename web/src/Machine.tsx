import { type CSSProperties, type ReactNode, useEffect, useRef, useState } from 'react'
import { api, type Machine, type Reading, type Service } from './api.ts'
import type { Change } from './App.tsx'
import { Field, Form, HoursField, toHours } from './Form.tsx'
import { describe, dueAt, formatDate, isNewest, today } from './service.ts'
import { type Interval, Tape } from './Tape.tsx'

const SHOWN_READINGS = 8
/** The tape follows what is typed, but not to a number that is still half written or a slip of the finger. */
const MAX_PREVIEW = 500

/** Hours to the right of the now line where a label no longer fits on the right of its mark. Goes with the 1220px in style.css. */
const FLIP_AFTER = 312

type Note = { text: string; undo?: () => Promise<unknown> }
type RowProps = {
  machine: Machine
  services: Service[]
  open: boolean
  turn: number
  /** Null in the demo, where nothing can be saved. */
  change: Change | null
}

/** Saving removes the form that had the focus. Without this a keyboard would start over from the top of the page. */
export const takeLostFocus = (note: HTMLElement | null) => {
  if (document.activeElement === document.body) note?.focus()
}

export function MachineRow({ machine, services, open, turn, change }: RowProps) {
  const demo = change === null
  // A driver only enters hours. The API refuses the rest too.
  const manages = !demo && machine.isOwner
  const now = today()
  const latest = machine.latestReading
  const meter = latest?.hours ?? services[0]?.lastDone?.hours ?? 0
  const usePerDay = services[0]?.forecast.usePerDay ?? null
  const [preview, setPreview] = useState<number | null>(null)
  const [pointed, setPointed] = useState<number | null>(null)
  const [marking, setMarking] = useState<number | null>(null)
  const [note, setNote] = useState<Note | null>(null)

  const flags = services
    .map((service) => ({ service, shown: describe(service, now), due: dueAt(service, meter, now) }))
    .sort((a, b) => (a.due ?? Infinity) - (b.due ?? Infinity))
  const chosen = flags.find(({ service }) => service.planId === (pointed ?? marking))
  const interval: Interval | null =
    chosen && chosen.due !== null
      ? { from: Math.min(chosen.service.lastDone?.hours ?? meter, chosen.due), to: chosen.due }
      : null
  const lateFrom = Math.min(...flags.flatMap(({ shown, due }) => (shown.late && due !== null ? [due] : [])), meter)
  const toMark = services.find(({ planId }) => planId === marking)

  /** Saves and tells what happened in this row. */
  async function save(action: () => Promise<unknown>, text: string, undo?: () => Promise<unknown>) {
    setNote(null)
    await change?.(action)
    setNote({ text, undo })
    setMarking(null)
  }

  return (
    <section
      className={open ? 'machine open' : 'machine'}
      aria-labelledby={`machine-${machine.id}`}
      style={
        { '--hours': preview ?? meter, '--start': meter - 300, '--turn': turn, '--rows': flags.length } as CSSProperties
      }
    >
      <Tape
        hours={preview ?? meter}
        dues={flags.flatMap(({ service, due }) => (due === null ? [] : [{ id: service.planId, at: due }]))}
        latest={latest}
        usePerDay={usePerDay}
        lateFrom={lateFrom < meter ? lateFrom : null}
        interval={interval}
        now={now}
      />
      <div className="under">
        <div className="side">
          <h2 id={`machine-${machine.id}`}>
            <a
              className="name"
              href={open ? (demo ? '#/demo' : '#/') : `${demo ? '#/demo' : '#/machines'}/${machine.id}`}
              aria-expanded={open}
            >
              {machine.name}
            </a>
          </h2>
          <ReadingForm
            key={latest ? `${latest.date} ${latest.hours}` : ''}
            machine={machine}
            now={now}
            demo={demo}
            onPreview={(typed) =>
              setPreview(typed !== null && typed >= meter && typed <= meter + MAX_PREVIEW ? typed : null)
            }
            save={async (reading) => {
              await save(
                () => api.addReading(machine.id, reading),
                `${reading.hours} h is saved.`,
                latest === null || reading.date > latest.date ? () => api.removeLatestReading(machine.id) : undefined,
              )
              setPreview(null)
            }}
          />
        </div>

        <ul className="flags" aria-label={`Services on ${machine.name}`}>
          {flags.map(({ service, shown, due }, index) => {
            const label = (
              <>
                <b>{service.planName}</b>
                <small>
                  {service.forecast.dueDate === null
                    ? shown.why
                    : `${shown.late ? 'was due ' : service.forecast.reason === 'Hours' ? 'about ' : ''}${shown.date}, ${shown.value} ${shown.unit}`}
                </small>
              </>
            )
            const point = {
              className: 'label',
              onPointerEnter: () => setPointed(service.planId),
              onPointerLeave: () => setPointed(null),
            }
            return (
              <li
                key={service.planId}
                className={`flag${shown.late ? ' late' : ''}${due === null ? ' unplaced' : ''}${due !== null && due - meter > FLIP_AFTER ? ' flip' : ''}${due !== null && due < meter ? ' behind' : ''}`}
                style={{ '--due': due ?? meter, '--row': flags.length - 1 - index, '--order': index } as CSSProperties}
              >
                <span className="stem" />
                {!manages ? (
                  <div {...point}>{label}</div>
                ) : (
                  <button
                    {...point}
                    type="button"
                    id={`plan-${service.planId}`}
                    aria-expanded={marking === service.planId}
                    onFocus={() => setPointed(service.planId)}
                    onBlur={() => setPointed(null)}
                    onClick={() => {
                      setNote(null)
                      setMarking(marking === service.planId ? null : service.planId)
                    }}
                  >
                    {label}
                    <span className="do">Mark as done</span>
                  </button>
                )}
              </li>
            )
          })}
          {flags.length === 0 && !open && manages && (
            <li className="no-plans">
              <a className="link" href={`#/machines/${machine.id}`}>
                Add the first service plan
              </a>
            </li>
          )}
        </ul>

        <div className="rest" role="status">
          {note && (
            <p className="note" key={note.text} ref={takeLostFocus} tabIndex={-1}>
              {note.text}{' '}
              {note.undo && (
                <button
                  type="button"
                  className="link"
                  onClick={() => {
                    save(note.undo!, 'Undone.').catch((problem: Error) => setNote({ text: problem.message }))
                  }}
                >
                  Undo
                </button>
              )}
            </p>
          )}
        </div>
        {toMark && (
          <div className="rest">
            <Form
              key={toMark.planId}
              submit="Mark as done"
              onCancel={() => {
                document.getElementById(`plan-${toMark.planId}`)?.focus()
                setMarking(null)
              }}
              onSubmit={async ({ date = '', hours = '' }) => {
                const done = { date, hours: toHours(hours) }
                await save(
                  () => api.markAsDone(toMark, done),
                  `${toMark.planName} is marked as done.`,
                  isNewest(done, toMark.lastDone) ? () => api.removeLatestDone(toMark) : undefined,
                )
              }}
            >
              <HoursField label={`${toMark.planName} was done at (hours)`} defaultValue={latest?.hours} autoFocus />
              <Field label="On" name="date" type="date" required max={now} defaultValue={now} />
            </Form>
          </div>
        )}
      </div>
      <Unfold open={open}>
        <Details machine={machine} services={services} manages={manages} save={demo ? null : save} />
      </Unfold>
    </section>
  )
}

/** Always there, so hours can be written down for one machine after the other. The rest shows when something is typed. */
function ReadingForm(props: {
  machine: Machine
  now: string
  demo: boolean
  onPreview: (typed: number | null) => void
  save: (reading: Reading) => Promise<void>
}) {
  const { machine, now, demo } = props
  const latest = machine.latestReading
  const saved = latest ? String(latest.hours) : ''
  const [typed, setTyped] = useState(saved)
  const [error, setError] = useState('')
  const saving = useRef(false)
  const changed = typed !== saved

  function type(value: string) {
    setTyped(value)
    setError('')
    const hours = toHours(value)
    props.onPreview(value !== saved && value !== '' && Number.isFinite(hours) ? hours : null)
  }

  return (
    <form
      className="reading"
      onSubmit={async (event) => {
        event.preventDefault()
        if (!changed || demo || saving.current) return
        const date = String(new FormData(event.currentTarget).get('date'))
        saving.current = true
        try {
          await props.save({ date, hours: toHours(typed) })
        } catch (problem) {
          setError((problem as Error).message)
          props.onPreview(null)
        } finally {
          saving.current = false
        }
      }}
    >
      <label className={error ? 'hours refused' : 'hours'}>
        <input
          aria-label={`Hours on ${machine.name}`}
          value={typed}
          style={{ width: `${Math.max(typed.length, 3)}ch` }}
          placeholder="0"
          inputMode="decimal"
          autoComplete="off"
          required
          maxLength={10}
          pattern="[0-9]+([.,][0-9]{1,2})?"
          title="A number with at most two decimals, for example 1250 or 1250.5"
          onChange={(event) => type(event.target.value)}
          onFocus={(event) => event.target.select()}
          onKeyDown={(event) => event.key === 'Escape' && type(saved)}
        />
        <span>h</span>
      </label>
      {changed && !demo ? (
        <div className="save">
          <input type="date" name="date" aria-label="Date of the reading" required max={now} defaultValue={now} />
          <button type="submit" className="button">
            Save
          </button>
        </div>
      ) : (
        <p className="when">
          {changed
            ? 'Not saved in the demo'
            : latest
              ? `on ${formatDate(latest.date, now)}`
              : 'Write what the meter shows'}
        </p>
      )}
      <div role="alert">{error && <p className="error">{error}</p>}</div>
    </form>
  )
}

/** Slides open. Closed content is inert, so the keyboard does not walk into it. */
export function Unfold({ open, children }: { open: boolean; children: ReactNode }) {
  const [used, setUsed] = useState(open)
  if (open && !used) setUsed(true)
  return (
    <div className={open ? 'unfold open' : 'unfold'} inert={!open}>
      <div>{used && children}</div>
    </div>
  )
}

type Save = (action: () => Promise<unknown>, text: string) => Promise<void>

function Details(props: { machine: Machine; services: Service[]; manages: boolean; save: Save | null }) {
  const { machine, services, manages, save } = props
  return (
    <div className="under details">
      <p className="side about">
        {[machine.model, machine.serialNumber && `Serial number ${machine.serialNumber}`]
          .filter(Boolean)
          .map((line) => (
            <span key={line}>{line}</span>
          ))}
        {!machine.isOwner && <span>You enter the hours. The owner takes care of the services.</span>}
      </p>
      <div className="rest columns">
        <section>
          {services.length > 0 && (
            <>
              <h3>Service plans</h3>
              <ul className="lines">
                {services.map((service) => (
                  <PlanLine key={service.planId} service={service} save={manages ? save : null} />
                ))}
              </ul>
            </>
          )}
          {manages && save && (
            <>
              <h3>Add a service plan</h3>
              <Form
                key={services.length}
                submit="Add plan"
                onSubmit={({ name = '', hours, months }) =>
                  save(
                    () =>
                      api.addPlan(machine.id, {
                        name,
                        intervalHours: hours ? Number(hours) : null,
                        intervalMonths: months ? Number(months) : null,
                      }),
                    `${name.trim()} is added.`,
                  )
                }
              >
                <Field
                  label="Service"
                  name="name"
                  required
                  maxLength={100}
                  autoComplete="off"
                  hint="For example Engine oil"
                />
                <Field label="Every (hours)" name="hours" type="number" min={1} max={20000} step={1} />
                <Field label="Every (months)" name="months" type="number" min={1} max={120} step={1} />
              </Form>
              <p className="hint">Fill in hours, months or both. The one that comes first counts.</p>
            </>
          )}
        </section>
        <Readings machine={machine} save={save} />
      </div>
    </div>
  )
}

function PlanLine({ service, save }: { service: Service; save: Save | null }) {
  const { planName, lastDone, intervalHours, intervalMonths } = service
  const every = [intervalHours && `${intervalHours} h`, intervalMonths && `${intervalMonths} months`].filter(Boolean)
  return (
    <li>
      <span>
        <b>{planName}</b>, every {every.join(' or ')}
        <br />
        {lastDone ? `Last done ${formatDate(lastDone.date, today())} at ${lastDone.hours} h` : 'Never marked as done'}
      </span>
      {save && (
        <span className="remove">
          {lastDone && (
            <RemoveButton
              label="Remove last service"
              question={`Remove ${planName} done on ${lastDone.date} at ${lastDone.hours} h?`}
              remove={() => save(() => api.removeLatestDone(service), `The last ${planName} is removed.`)}
            />
          )}
          <RemoveButton
            label="Remove plan"
            question={`Remove ${planName} and everything saved about when it was done? This cannot be undone.`}
            remove={() => save(() => api.removePlan(service), `${planName} is removed.`)}
          />
        </span>
      )}
    </li>
  )
}

function Readings({ machine, save }: { machine: Machine; save: Save | null }) {
  const [readings, setReadings] = useState<Reading[] | null>(null)
  const [error, setError] = useState('')
  const now = today()
  const demo = save === null

  // A new machine object means that something was saved and everything was fetched again.
  useEffect(() => {
    let current = true
    api.readings(machine.id, demo).then(
      (found) => current && (setReadings(found), setError('')),
      (problem: Error) => current && setError(problem.message),
    )
    return () => {
      current = false
    }
  }, [machine, demo])

  const latest = readings?.[0]
  return (
    <section>
      <h3>Readings</h3>
      <div role="alert">{error && <p className="error">{error}</p>}</div>
      {readings?.length === 0 && <p>No readings yet.</p>}
      {latest && (
        <>
          <ol className="lines">
            {readings.slice(0, SHOWN_READINGS).map(({ date, hours }) => (
              <li key={date}>
                <span>{formatDate(date, now)}</span>
                <b>{hours} h</b>
              </li>
            ))}
          </ol>
          {readings.length > SHOWN_READINGS && <p>And {readings.length - SHOWN_READINGS} older.</p>}
          {save && (
            <RemoveButton
              label="Remove latest reading"
              question={`Remove ${latest.hours} h from ${latest.date}?`}
              remove={() => save(() => api.removeLatestReading(machine.id), `${latest.hours} h is removed.`)}
            />
          )}
        </>
      )}
    </section>
  )
}

export function RemoveButton(props: { label: string; question: string; remove: () => Promise<void> }) {
  const [error, setError] = useState('')
  return (
    <>
      <button
        type="button"
        className="link"
        onClick={() => {
          if (confirm(props.question)) {
            setError('')
            props.remove().catch((problem: Error) => setError(problem.message))
          }
        }}
      >
        {props.label}
      </button>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
    </>
  )
}

/** The last tape on the page is blank, and becomes a machine. */
export function AddMachine({ open, change }: { open: boolean; change: Change }) {
  return (
    <section className={open ? 'blank open' : 'blank'}>
      <a className="blank-tape" href={open ? '#/' : '#/new-machine'} aria-expanded={open}>
        <span>Add machine</span>
      </a>
      <Unfold open={open}>
        <div className="under details">
          <div className="rest">
            <Form
              submit="Add machine"
              onSubmit={async ({ name = '', model, serialNumber }) => {
                await change(async () => {
                  const added = await api.addMachine({ name, model: model || null, serialNumber: serialNumber || null })
                  location.hash = `#/machines/${added.id}`
                })
              }}
            >
              <Field
                label="Name"
                name="name"
                required
                maxLength={100}
                autoComplete="off"
                hint="For example Excavator"
              />
              <Field label="Model (optional)" name="model" maxLength={100} autoComplete="off" />
              <Field label="Serial number (optional)" name="serialNumber" maxLength={100} autoComplete="off" />
            </Form>
          </div>
        </div>
      </Unfold>
    </section>
  )
}
