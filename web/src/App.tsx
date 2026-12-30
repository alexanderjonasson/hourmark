import { type CSSProperties, useCallback, useEffect, useRef, useState } from 'react'
import { api, type Machine, type Service, SIGNED_OUT } from './api.ts'
import { Waiting } from './Form.tsx'
import { AddMachine, MachineRow } from './Machine.tsx'
import { summarize, today } from './service.ts'
import { SignIn } from './SignIn.tsx'

type Data = { services: Service[]; machines: Machine[] }

/** Saves something and fetches the new dates. Throws when it was not saved. */
export type Change = (save: () => Promise<unknown>) => Promise<void>

/** Which machine is open, and if it is the demo, is a plain #/ link. So back and bookmarks work without a router. */
export function App() {
  const [hash, setHash] = useState(location.hash)
  useEffect(() => {
    const follow = () => setHash(location.hash)
    window.addEventListener('hashchange', follow)
    return () => window.removeEventListener('hashchange', follow)
  }, [])
  const demo = /^#\/demo(\/|$)/.test(hash)
  // The key starts over between the demo and the visitor's own machines, so nothing is carried from one to the other.
  return <Page key={String(demo)} demo={demo} hash={hash} />
}

function Page({ demo, hash }: { demo: boolean; hash: string }) {
  const [data, setData] = useState<Data | null>(null)
  const [signedOut, setSignedOut] = useState(false)
  const [failure, setFailure] = useState('')
  // Most urgent first when the page opens. After that a machine keeps its place, so nothing jumps away while you work.
  const order = useRef<number[]>([])

  const load = useCallback(async () => {
    setFailure('')
    try {
      const [services, machines] = await Promise.all([api.services(demo), api.machines(demo)])
      const ids = [...order.current, ...services.map(({ machineId }) => machineId), ...machines.map(({ id }) => id)]
      order.current = [...new Set(ids)]
      setData({ services, machines })
      setSignedOut(false)
    } catch (problem) {
      setFailure((problem as Error).message)
    }
  }, [demo])

  useEffect(() => {
    const signOut = () => {
      order.current = []
      setSignedOut(true)
      setData(null)
    }
    window.addEventListener(SIGNED_OUT, signOut)
    void load()
    return () => window.removeEventListener(SIGNED_OUT, signOut)
  }, [load])

  const change: Change = async (save) => {
    await save()
    await load()
  }

  async function signOut() {
    try {
      await api.logout()
    } catch (problem) {
      setFailure((problem as Error).message)
      return
    }
    location.hash = '#/'
    window.dispatchEvent(new Event(SIGNED_OUT))
  }

  function content() {
    if (signedOut) return <SignIn onSignedIn={load} />
    if (failure) {
      return (
        <div className="top">
          <p className="word">Hourmark</p>
          <div>
            <h1>No answer from the server</h1>
            <p role="alert">{failure}</p>
            <button type="button" className="button" onClick={() => void load()}>
              Try again
            </button>
          </div>
        </div>
      )
    }
    if (!data) {
      return (
        <div className="top" role="status">
          <p className="word">Hourmark</p>
          <div>
            <h1>Fetching your machines</h1>
            <Waiting />
          </div>
        </div>
      )
    }

    const { late, next } = summarize(data.services, today())
    const machines = order.current.flatMap((id) => data.machines.find((machine) => machine.id === id) ?? [])
    return (
      <>
        <div className="top">
          <p className="word">Hourmark</p>
          <div>
            <h1>
              {late && <strong>{late} </strong>}
              {next || (!late && (machines.length ? 'No service has a date yet.' : 'Start with your first machine.'))}
            </h1>
            {demo && (
              <p className="about-demo">
                A demo with made-up machines. Change the hours on one of them and its tape moves, but nothing is saved.{' '}
                <a className="link" href="#/">
                  Use it with your own machines
                </a>
              </p>
            )}
          </div>
        </div>
        {machines.map((machine, index) => (
          <MachineRow
            key={machine.id}
            machine={machine}
            services={data.services.filter(({ machineId }) => machineId === machine.id)}
            open={hash === `${demo ? '#/demo' : '#/machines'}/${machine.id}`}
            turn={index}
            change={demo ? null : change}
          />
        ))}
        {!demo && (
          <>
            <AddMachine open={machines.length === 0 || hash === '#/new-machine'} change={change} />
            <div className="under foot" style={{ '--turn': machines.length } as CSSProperties}>
              <button type="button" className="link side" onClick={() => void signOut()}>
                Sign out
              </button>
            </div>
          </>
        )}
      </>
    )
  }

  return <main className="page">{content()}</main>
}
