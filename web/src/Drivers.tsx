import { useEffect, useRef, useState } from 'react'
import { api, type Driver } from './api.ts'
import type { Change } from './App.tsx'
import { Form } from './Form.tsx'
import { RemoveButton, takeLostFocus } from './Machine.tsx'

/** For the owner: who may enter hours, and links that let more people do it. */
export function Drivers() {
  const [drivers, setDrivers] = useState<Driver[] | null>(null)
  const [error, setError] = useState('')
  const [removed, setRemoved] = useState('')
  const [link, setLink] = useState('')
  const [copied, setCopied] = useState(false)
  const field = useRef<HTMLInputElement>(null)

  const load = () =>
    api.drivers().then(
      (found) => (setDrivers(found), setError('')),
      (problem: Error) => setError(problem.message),
    )
  useEffect(() => void load(), [])
  useEffect(() => field.current?.focus(), [link])

  return (
    <div className="drivers">
      <p>Drivers see all your machines and enter hours. Only you can change service plans and mark services as done.</p>
      <div role="alert">{error && <p className="error">{error}</p>}</div>
      {drivers && drivers.length > 0 && (
        <ul className="lines">
          {drivers.map(({ id, email }) => (
            <li key={id}>
              <b>{email}</b>
              <RemoveButton
                label="Remove driver"
                question={`Remove ${email}? They no longer see your machines. The hours they entered are kept.`}
                remove={async () => {
                  await api.removeDriver(id)
                  await load()
                  setRemoved(email)
                }}
              />
            </li>
          ))}
        </ul>
      )}
      <div role="status">
        {removed && (
          <p className="note" key={removed} ref={takeLostFocus} tabIndex={-1}>
            {removed} is removed.
          </p>
        )}
      </div>
      <Form
        submit={link ? 'Make another link' : 'Invite a driver'}
        onSubmit={async () => {
          const { token } = await api.inviteDriver()
          setCopied(false)
          setLink(`${location.origin}/#/join/${token}`)
        }}
      >
        {link && (
          <label className="field link-field" key={link}>
            Link to send to the driver
            <input ref={field} readOnly value={link} onFocus={(event) => event.target.select()} />
            <small>It lets one person in, within 7 days. It is not shown again.</small>
          </label>
        )}
      </Form>
      {link && (
        <button
          type="button"
          className="link"
          onClick={() =>
            navigator.clipboard.writeText(link).then(
              () => setCopied(true),
              () => field.current?.focus(),
            )
          }
        >
          <span role="status">{copied ? 'Copied' : 'Copy the link'}</span>
        </button>
      )}
    </div>
  )
}

/** For the driver: the page behind the link. It asks first, so opening a link never gives anything by itself. */
export function Join({ token, change }: { token: string; change: Change }) {
  return (
    <div className="top">
      <p className="word">Hourmark</p>
      <div>
        <h1>You are invited to enter hours on somebody&rsquo;s machines.</h1>
        <p className="about-demo">They see the hours you enter and your email address.</p>
        <Form
          submit="Accept"
          onSubmit={async () => {
            await change(() => api.join(token))
            // Replaced, so the back button does not lead to a link that is used up.
            location.replace('#/')
          }}
        >
          {null}
        </Form>
        <a className="link" href="#/">
          Not now
        </a>
      </div>
    </div>
  )
}
