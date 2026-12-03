import { describe, expect, test } from 'vitest'
import { bookingDatesError, bookingSchema } from '@/lib/booking-schema'
import { messagesByPath, t } from '@/test/fake-t'

const today = '2030-06-10'

describe('bookingSchema', () => {
  test('accepts a range from today on', () => {
    const result = bookingSchema(t, today).safeParse({ from: '2030-06-10', to: '2030-06-12' })

    expect(result.success).toBe(true)
  })

  // Counterpart of "accepts a range from today on".
  test.each([
    ['', '2030-06-12'],
    ['2030-06-10', ''],
    ['10.06.2030', '12.06.2030'],
    ['2030/06/10', '2030/06/12'],
    ['2030-6-10', '2030-6-12'],
    ['2030-02-30', '2030-03-01'],
    ['2030-13-01', '2030-13-02'],
    ['2030-06-10T10:00', '2030-06-12'],
    ['tomorrow', 'next week'],
  ])('rejects days that are missing or not yyyy-MM-dd: %s – %s', (from, to) => {
    const result = bookingSchema(t, today).safeParse({ from, to })

    expect(result.success).toBe(false)
    expect(result.error?.issues[0].message).toBe('item.booking.validation.required')
  })

  test('rejects values that are not text at all', () => {
    for (const dates of [{}, { from: 20300610, to: 20300612 }, { from: null, to: null }, null]) {
      expect(bookingSchema(t, today).safeParse(dates).success).toBe(false)
    }
  })

  test('accepts the longest allowed rental, 366 days', () => {
    const result = bookingSchema(t, today).safeParse({ from: '2030-06-10', to: '2031-06-10' })

    expect(result.success).toBe(true)
  })

  // Counterpart of "accepts the longest allowed rental, 366 days".
  test('rejects a rental one day longer than allowed', () => {
    const result = bookingSchema(t, today).safeParse({ from: '2030-06-10', to: '2031-06-11' })

    expect(messagesByPath(result.error!.issues)).toEqual({
      to: ['item.booking.validation.tooLong'],
    })
  })

  test('accepts a one-day rental', () => {
    expect(bookingSchema(t, today).safeParse({ from: today, to: today }).success).toBe(true)
  })

  // Counterpart of "accepts a one-day rental".
  test('rejects an end day before the start day', () => {
    const result = bookingSchema(t, today).safeParse({ from: '2030-06-12', to: '2030-06-11' })

    expect(messagesByPath(result.error!.issues)).toEqual({
      to: ['item.booking.validation.endBeforeStart'],
    })
  })

  test('rejects a start day in the past', () => {
    const result = bookingSchema(t, today).safeParse({ from: '2030-06-09', to: '2030-06-12' })

    expect(messagesByPath(result.error!.issues)).toEqual({
      from: ['item.booking.validation.past'],
    })
  })
})

describe('bookingDatesError', () => {
  test('is undefined for dates that can be booked', () => {
    expect(bookingDatesError(t, { from: '2030-06-11', to: '2030-06-20' }, today)).toBeUndefined()
  })

  // Counterpart of "is undefined for dates that can be booked".
  test.each([
    [{}, 'item.booking.validation.required'],
    [{ from: '2030-06-11' }, 'item.booking.validation.required'],
    [{ from: 'x', to: 'y' }, 'item.booking.validation.required'],
    [{ from: '2030-06-01', to: '2030-06-02' }, 'item.booking.validation.past'],
    [{ from: '2030-06-20', to: '2030-06-11' }, 'item.booking.validation.endBeforeStart'],
  ])('names the first problem with %j', (dates, message) => {
    expect(bookingDatesError(t, dates, today)).toBe(message)
  })
})
