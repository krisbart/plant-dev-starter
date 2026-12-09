/** Readings strictly above this temperature (°C) raise an alert. */
export const HOT_THRESHOLD_C = 80

export function isHot(temperatureC: number): boolean {
  return temperatureC > HOT_THRESHOLD_C
}

type TimedReading = {
  machineId: string
  temperatureC: number
  timestamp: string
}

/**
 * Counts machines whose most recent reading is hot. A machine that ran hot
 * earlier but has since cooled down is not counted.
 */
export function countHotMachines(readings: readonly TimedReading[]): number {
  const latest = new Map<string, TimedReading>()
  for (const r of readings) {
    const prev = latest.get(r.machineId)
    if (!prev || Date.parse(r.timestamp) > Date.parse(prev.timestamp)) {
      latest.set(r.machineId, r)
    }
  }
  let count = 0
  for (const r of latest.values()) if (isHot(r.temperatureC)) count++
  return count
}
