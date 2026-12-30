export type Reading = { date: string; hours: number }

export type Machine = {
  id: number
  name: string
  model: string | null
  serialNumber: string | null
  latestReading: Reading | null
  /** False when the user drives the machine for somebody else. */
  isOwner: boolean
}

export type TestRole = 'Owner' | 'Driver'

export type Driver = { id: string; email: string }

export type Service = {
  machineId: number
  machineName: string
  planId: number
  planName: string
  intervalHours: number | null
  intervalMonths: number | null
  lastDone: Reading | null
  forecast: {
    status: 'Unknown' | 'Later' | 'DueSoon' | 'Overdue'
    dueDate: string | null
    reason: 'Hours' | 'Months' | null
    hoursLeft: number | null
    usePerDay: number | null
  }
}

export const SIGNED_OUT = 'hourmark-signed-out'

async function call<T>(method: string, path: string, body?: object): Promise<T> {
  let response: Response
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: body && { 'Content-Type': 'application/json' },
      body: body && JSON.stringify(body),
    })
  } catch {
    throw new Error('Could not reach the server. Check your connection and try again.')
  }

  if (response.ok) {
    return (response.status === 204 ? undefined : await response.json()) as T
  }

  if (response.status === 401 && path !== '/account/login') {
    window.dispatchEvent(new Event(SIGNED_OUT))
  }
  // Refusals come as { detail }, checks of single fields as { errors: { Name: [...] } }.
  const problem = await response.json().catch(() => ({}))
  throw new Error(
    problem.detail ?? (problem.errors && Object.values(problem.errors).flat().join(' ')) ?? explain(response.status),
  )
}

function explain(status: number) {
  switch (status) {
    case 401:
      return 'You are signed out. Sign in and try again.'
    case 404:
      return 'This is no longer saved. Reload the page.'
    case 429:
      return 'Too many tries. Wait a minute and try again.'
    default:
      return 'The server could not answer. Try again in a minute.'
  }
}

const plan = (service: Service) => `/machines/${service.machineId}/plans/${service.planId}`

/** The demo answers in the same way as the real machines, but only to questions. */
const from = (demo: boolean) => (demo ? '/demo' : '')

export const api = {
  register: (email: string, password: string) => call('POST', '/account/register', { email, password }),
  login: (email: string, password: string) => call('POST', '/account/login', { email, password }),
  startTest: (role: TestRole) => call('POST', '/account/test', { role }),
  account: () => call<{ isTest: boolean }>('GET', '/account'),
  logout: () => call('POST', '/account/logout'),

  services: (demo: boolean) => call<Service[]>('GET', `${from(demo)}/services`),
  machines: (demo: boolean) => call<Machine[]>('GET', `${from(demo)}/machines`),
  addMachine: (machine: { name: string; model: string | null; serialNumber: string | null }) =>
    call<Machine>('POST', '/machines', machine),

  readings: (machineId: number, demo: boolean) =>
    call<Reading[]>('GET', `${from(demo)}/machines/${machineId}/readings`),
  addReading: (machineId: number, reading: Reading) => call('POST', `/machines/${machineId}/readings`, reading),
  removeLatestReading: (machineId: number) => call('DELETE', `/machines/${machineId}/readings/latest`),

  addPlan: (machineId: number, plan: { name: string; intervalHours: number | null; intervalMonths: number | null }) =>
    call('POST', `/machines/${machineId}/plans`, plan),
  removePlan: (service: Service) => call('DELETE', plan(service)),
  markAsDone: (service: Service, done: Reading) => call('POST', `${plan(service)}/done`, done),
  removeLatestDone: (service: Service) => call('DELETE', `${plan(service)}/done/latest`),

  drivers: () => call<Driver[]>('GET', '/drivers'),
  removeDriver: (id: string) => call('DELETE', `/drivers/${id}`),
  inviteDriver: () => call<{ token: string }>('POST', '/drivers/invites'),
  join: (token: string) => call('POST', '/drivers/join', { token }),
}
