import { type ReactNode, type SubmitEvent, useEffect, useState } from 'react'

/** Says that the server is starting when the answer takes more than two seconds. */
export function Waiting() {
  const [slow, setSlow] = useState(false)
  useEffect(() => {
    const timer = setTimeout(() => setSlow(true), 2000)
    return () => clearTimeout(timer)
  }, [])
  return slow ? <p className="waiting">The server is starting. It can take up to a minute.</p> : null
}

type Props = {
  submit: string
  className?: string
  onSubmit: (values: Record<string, string>) => Promise<void>
  onCancel?: () => void
  children: ReactNode
}

export function Form({ submit, className = 'form', onSubmit, onCancel, children }: Props) {
  const [error, setError] = useState('')
  const [saving, setSaving] = useState(false)

  async function save(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    if (saving) return
    const values = Object.fromEntries(new FormData(event.currentTarget)) as Record<string, string>
    setError('')
    setSaving(true)
    try {
      await onSubmit(values)
    } catch (problem) {
      setError((problem as Error).message)
    } finally {
      setSaving(false)
    }
  }

  return (
    <form className={className} onSubmit={save}>
      <div className="fields">{children}</div>
      <div className="actions">
        {/* Not disabled while saving: that would throw the keyboard focus away. */}
        <button type="submit" className="button" aria-disabled={saving}>
          {submit}
        </button>
        {onCancel && (
          <button type="button" className="link" onClick={onCancel}>
            Cancel
          </button>
        )}
      </div>
      <div role="alert">
        {error && <p className="error">{error}</p>}
      </div>
      <div role="status">{saving && <Waiting />}</div>
    </form>
  )
}

type FieldProps = React.ComponentProps<'input'> & { label: string; hint?: string }

export function Field({ label, hint, ...input }: FieldProps) {
  return (
    <label className="field">
      <span>{label}</span>
      <input {...input} />
      {hint && <small>{hint}</small>}
    </label>
  )
}

/** Hours as people type them, with a comma or a point. The API checks them against the other readings. */
export function HoursField(props: { label: string; defaultValue: number | undefined; autoFocus?: boolean }) {
  return (
    <Field
      name="hours"
      inputMode="decimal"
      autoComplete="off"
      required
      maxLength={10}
      pattern="[0-9]+([.,][0-9]{1,2})?"
      title="A number with at most two decimals, for example 1250 or 1250.5"
      {...props}
      onFocus={(event) => event.currentTarget.select()}
    />
  )
}

export const toHours = (typed: string) => Number(typed.replace(',', '.'))
