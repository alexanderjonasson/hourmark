import { type CSSProperties, useState } from 'react'
import { api } from './api.ts'
import { Field, Form } from './Form.tsx'
import { today } from './service.ts'
import { Tape } from './Tape.tsx'

const EXAMPLE = { hours: 1200, due: 1250, usePerDay: 5 }

export function SignIn({ invited, onSignedIn }: { invited: boolean; onSignedIn: () => Promise<void> }) {
  const [isNew, setIsNew] = useState(invited)
  const now = today()

  return (
    <>
      <div className="top">
        <p className="word">Hourmark</p>
        <div>
          {invited ? (
            <h1>
              You are invited to enter hours on somebody&rsquo;s machines. Create an account or sign in to continue.
            </h1>
          ) : (
            <>
              <h1>Write down the hours. See which service comes next, and about when.</h1>
              <a className="button" href="#/demo">
                Try the demo
              </a>
              <p className="hint">No account needed</p>
            </>
          )}
        </div>
      </div>
      <section
        className="machine"
        style={{ '--hours': EXAMPLE.hours, '--start': EXAMPLE.hours - 300, '--turn': 0 } as CSSProperties}
      >
        <Tape
          hours={EXAMPLE.hours}
          latest={{ date: now, hours: EXAMPLE.hours }}
          usePerDay={EXAMPLE.usePerDay}
          dues={[{ id: 0, at: EXAMPLE.due }]}
          lateFrom={null}
          interval={{ from: 1000, to: EXAMPLE.due }}
          now={now}
        />
        <div className="under">
          <p className="side example">An excavator that needs new engine oil every 250 hours</p>
          <div className="rest">
            <h2>{isNew ? 'Create an account' : 'Sign in'}</h2>
            <Form
              key={String(isNew)}
              submit={isNew ? 'Create account' : 'Sign in'}
              onSubmit={async ({ email = '', password = '' }) => {
                await (isNew ? api.register(email, password) : api.login(email, password))
                await onSignedIn()
              }}
            >
              <Field label="Email" name="email" type="email" autoComplete="username" required maxLength={256} />
              <Field
                label="Password"
                name="password"
                type="password"
                autoComplete={isNew ? 'new-password' : 'current-password'}
                required
                minLength={isNew ? 10 : undefined}
                maxLength={128}
                hint={isNew ? 'At least 10 characters. A forgotten password cannot be reset.' : undefined}
              />
            </Form>
            <button type="button" className="link" onClick={() => setIsNew(!isNew)}>
              {isNew ? 'I already have an account' : 'I need an account'}
            </button>
          </div>
        </div>
      </section>
    </>
  )
}
