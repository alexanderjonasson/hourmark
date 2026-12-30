import { type CSSProperties, type PointerEvent, useRef } from 'react'
import type { Reading } from './api.ts'
import { dayAt, formatDate } from './service.ts'

export type Interval = { from: number; to: number }

type Props = {
  /** The hours at the now line. The stylesheet moves everything on the scale from this one number. */
  hours: number
  latest: Reading | null
  usePerDay: number | null
  /** Where the services fall. */
  dues: { id: number; at: number }[]
  /** The late service that is furthest behind the now line. */
  lateFrom: number | null
  /** The service being pointed at: from when it was done to when it is due. */
  interval: Interval | null
  now: string
}

/** The machine's hours as a measuring tape. Everything on it is also written as text beside it. */
export function Tape({ hours, latest, usePerDay, dues, lateFrom, interval, now }: Props) {
  const tape = useRef<HTMLDivElement>(null)
  const ruler = useRef<HTMLSpanElement>(null)
  const readout = useRef<HTMLSpanElement>(null)
  const lastInterval = useRef<Interval>({ from: 0, to: 0 })
  if (interval) lastInterval.current = interval // Kept while the colour fades out.

  // Written straight to the page: a React render for every pixel the pointer moves would be wasted work.
  function point(event: PointerEvent) {
    const box = tape.current!.getBoundingClientRect()
    const hundred = ruler.current!.getBoundingClientRect()
    const x = event.clientX - box.left
    const at = Math.max(0, Math.round(hours + ((event.clientX - hundred.left) / hundred.width) * 100))
    tape.current!.style.setProperty('--x', `${x}px`)
    readout.current!.classList.toggle('flip', x > box.width - 230)
    readout.current!.textContent =
      latest && usePerDay && at >= latest.hours
        ? `${at} h, about ${formatDate(dayAt(at, latest, usePerDay), now)}`
        : `${at} h`
  }

  const first = Math.max(0, Math.floor(hours / 100) - 4)
  const marks = Array.from({ length: 16 }, (_, index) => (first + index) * 100)
  return (
    <div className="tape" ref={tape} onPointerEnter={point} onPointerMove={point} aria-hidden>
      <span className="hundred" ref={ruler} />
      {lateFrom !== null && <span className="late-part" style={{ '--from': lateFrom } as CSSProperties} />}
      <span
        className={interval ? 'interval on' : 'interval'}
        style={{ '--from': lastInterval.current.from, '--to': lastInterval.current.to } as CSSProperties}
      />
      <span className="ticks" />
      <span className="ticks near" />
      {marks.map((mark) => (
        // The number would be cut in half by the now line.
        <span className={hours - mark > 8 && hours - mark < 36 ? 'mark hidden' : 'mark'} key={mark} style={{ '--at': mark } as CSSProperties}>
          {mark}
        </span>
      ))}
      {dues.map(({ id, at }) => (
        <span className="due" key={id} style={{ '--due': at } as CSSProperties} />
      ))}
      <span className="cursor">
        <span className="readout" ref={readout} />
      </span>
    </div>
  )
}
