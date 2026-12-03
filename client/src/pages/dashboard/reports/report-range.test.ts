import { describe, expect, test } from 'vitest'
import {
  dateParam,
  isPreset,
  presetRange,
  rangePresets,
} from '@/pages/dashboard/reports/report-range'

describe('dateParam', () => {
  test.each(['2026-12-01', '2028-02-29'])('keeps %j', (value) => {
    expect(dateParam(value)).toBe(value)
  })

  // Counterpart of "keeps …".
  test.each([
    null,
    '',
    '2026-13-45',
    '2026-02-30',
    '2027-02-29',
    '01.12.2026',
    '2026-12-1',
    '2026-12-01T00:00',
    'today',
  ])('drops %j', (value) => {
    expect(dateParam(value)).toBeUndefined()
  })
})

describe('isPreset', () => {
  test.each(rangePresets)('knows %j', (preset) => {
    expect(isPreset(preset)).toBe(true)
  })

  // Counterpart of "knows …".
  test.each([null, '', 'ThisMonth', 'last30', 'all ', 'custom,all'])(
    'does not know %j',
    (value) => {
      expect(isPreset(value)).toBe(false)
    },
  )
})

describe('presetRange', () => {
  test('last month is the whole previous month, also across the new year', () => {
    expect(presetRange('lastMonth', new Date(2027, 0, 15))).toEqual({
      from: '2026-12-01',
      to: '2026-12-31',
    })
  })

  // Counterpart of "last month is the whole previous month, also across the new year".
  test('ranges that reach today stop at today, and "all" has no dates', () => {
    const today = new Date(2026, 11, 3)

    expect(presetRange('thisMonth', today)).toEqual({ from: '2026-12-01', to: '2026-12-03' })
    expect(presetRange('last90', today)).toEqual({ from: '2026-09-05', to: '2026-12-03' })
    expect(presetRange('all', today)).toEqual({})
  })
})
