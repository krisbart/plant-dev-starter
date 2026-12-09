import { useEffect, useState } from 'react'
import { HOT_THRESHOLD_C, countHotMachines, isHot } from './alerts'

type Machine = {
  machineId: string
  readings: number
  lastSeen: string
}

type Reading = {
  id: number
  machineId: string
  temperatureC: number
  spindleRpm: number
  partsProduced: number
  timestamp: string
}

const POLL_MS = 3000

async function getJson<T>(url: string, signal: AbortSignal): Promise<T> {
  const res = await fetch(url, { signal })
  if (!res.ok) throw new Error(`${url} returned ${res.status}`)
  return (await res.json()) as T
}

export default function App() {
  const [machines, setMachines] = useState<Machine[]>([])
  const [readings, setReadings] = useState<Reading[]>([])
  const [error, setError] = useState<string | null>(null)
  const [updatedAt, setUpdatedAt] = useState<Date | null>(null)

  useEffect(() => {
    const controller = new AbortController()

    const load = async () => {
      try {
        const [m, r] = await Promise.all([
          getJson<Machine[]>('/api/machines', controller.signal),
          getJson<Reading[]>('/api/telemetry/latest?take=25', controller.signal),
        ])
        setMachines(m)
        setReadings(r)
        setError(null)
        setUpdatedAt(new Date())
      } catch (e) {
        if (!controller.signal.aborted) setError((e as Error).message)
      }
    }

    load()
    const timer = setInterval(load, POLL_MS)
    return () => {
      clearInterval(timer)
      controller.abort()
    }
  }, [])

  const hotMachines = countHotMachines(readings)

  return (
    <main>
      <header>
        <div className="title-row">
          <h1>Plant telemetry</h1>
          <span
            className={hotMachines > 0 ? 'badge badge-hot' : 'badge'}
            title={`Machines whose latest reading is above ${HOT_THRESHOLD_C} °C`}
          >
            {hotMachines} hot {hotMachines === 1 ? 'machine' : 'machines'}
          </span>
        </div>
        <p className="muted">
          Simulated machines → MQTT → .NET API → SQL Server → this page
          {updatedAt && <> · updated {updatedAt.toLocaleTimeString()}</>}
        </p>
      </header>

      {error && (
        <p className="error">
          Can't reach the API: {error}. Is the <code>api</code> container running?
        </p>
      )}

      <section>
        <h2>Machines</h2>
        {machines.length === 0 ? (
          <p className="muted">No data yet. The simulator publishes every few seconds.</p>
        ) : (
          <div className="cards">
            {machines.map((m) => (
              <article key={m.machineId} className="card">
                <h3>{m.machineId}</h3>
                <p>{m.readings.toLocaleString()} readings</p>
                <p className="muted">last seen {new Date(m.lastSeen).toLocaleTimeString()}</p>
              </article>
            ))}
          </div>
        )}
      </section>

      <section>
        <h2>Latest readings</h2>
        <table>
          <thead>
            <tr>
              <th>Time</th>
              <th>Machine</th>
              <th className="num">Temp (°C)</th>
              <th className="num">Spindle (rpm)</th>
              <th className="num">Parts</th>
            </tr>
          </thead>
          <tbody>
            {readings.map((r) => (
              <tr key={r.id} className={isHot(r.temperatureC) ? 'hot' : undefined}>
                <td>{new Date(r.timestamp).toLocaleTimeString()}</td>
                <td>{r.machineId}</td>
                <td className="num">{r.temperatureC.toFixed(1)}</td>
                <td className="num">{r.spindleRpm.toLocaleString()}</td>
                <td className="num">{r.partsProduced}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>
    </main>
  )
}
