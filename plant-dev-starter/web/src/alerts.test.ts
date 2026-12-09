import { describe, expect, it } from 'vitest'
import { HOT_THRESHOLD_C, countHotMachines, isHot } from './alerts'

describe('isHot', () => {
  it('is false at or below the threshold', () => {
    expect(isHot(20)).toBe(false)
    expect(isHot(HOT_THRESHOLD_C)).toBe(false)
  })

  it('is true above the threshold', () => {
    expect(isHot(HOT_THRESHOLD_C + 0.1)).toBe(true)
    expect(isHot(95)).toBe(true)
  })
})

describe('countHotMachines', () => {
  const at = (s: number) => new Date(Date.UTC(2026, 0, 1, 0, 0, s)).toISOString()

  it('counts each machine once, using its latest reading', () => {
    const readings = [
      { machineId: 'A', temperatureC: 85, timestamp: at(2) },
      { machineId: 'A', temperatureC: 90, timestamp: at(1) },
      { machineId: 'B', temperatureC: 70, timestamp: at(2) },
      { machineId: 'B', temperatureC: 95, timestamp: at(1) }, // cooled down since
      { machineId: 'C', temperatureC: 81, timestamp: at(1) },
    ]
    expect(countHotMachines(readings)).toBe(2)
  })

  it('is zero with no readings', () => {
    expect(countHotMachines([])).toBe(0)
  })
})
