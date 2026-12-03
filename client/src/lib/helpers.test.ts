import { describe, expect, test } from 'vitest'
import { hasAnyRole, homePathFor, pageRoles, primaryRole, Role } from '@/auth/roles'
import { formatDate, formatPrice } from '@/i18n/format'
import { discountFor, discountRows, rowIncludes } from '@/lib/discount-tiers'
import { initialsOf } from '@/lib/initials'
import { byDate, daysLate, isLate } from '@/lib/rentals'

describe('discount tiers', () => {
  test.each([
    [1, 0],
    [2, 0],
    [3, 10],
    [6, 10],
    [7, 20],
    [13, 20],
    [14, 30],
    [366, 30],
  ])('%i days get %i%%', (days, percent) => {
    expect(discountFor(days)).toBe(percent)
  })

  // Counterpart of "… days get …%".
  test.each([0, -5, 2.5, Number.NaN])('%s days get no discount', (days) => {
    expect(discountFor(days)).toBe(0)
  })

  test('a row includes the days between its ends', () => {
    expect(rowIncludes(discountRows[1], 3)).toBe(true)
    expect(rowIncludes(discountRows[1], 6)).toBe(true)
    expect(rowIncludes(discountRows[3], 1000)).toBe(true)
  })

  // Counterpart of "a row includes the days between its ends".
  test('a row does not include days outside its ends', () => {
    expect(rowIncludes(discountRows[1], 2)).toBe(false)
    expect(rowIncludes(discountRows[1], 7)).toBe(false)
    expect(rowIncludes(discountRows[1], Number.NaN)).toBe(false)
  })
})

describe('late rentals', () => {
  const today = '2030-06-10'

  test('an issued or overdue rental past its end day is late', () => {
    expect(isLate({ status: 'Issued', endDate: '2030-06-09' }, today)).toBe(true)
    expect(daysLate({ status: 'Overdue', endDate: '2030-06-07' }, today)).toBe(3)
  })

  // Counterpart of "an issued or overdue rental past its end day is late".
  test.each([
    ['Booked', '2030-06-01'],
    ['Returned', '2030-06-01'],
    ['Cancelled', '2030-06-01'],
    ['Issued', '2030-06-10'],
    ['Issued', '2030-06-11'],
  ] as const)('a %s rental ending %s is not late', (status, endDate) => {
    expect(isLate({ status, endDate }, today)).toBe(false)
    expect(daysLate({ status, endDate }, today)).toBe(0)
  })

  test('sorts by date without changing the input', () => {
    const rows = [{ day: '2030-06-12' }, { day: '2030-06-10' }]

    expect(byDate(rows, (row) => row.day).map((row) => row.day)).toEqual([
      '2030-06-10',
      '2030-06-12',
    ])
    expect(rows[0].day).toBe('2030-06-12')
  })

  // Counterpart of "sorts by date without changing the input".
  test('sorting an empty list gives an empty list', () => {
    expect(byDate([], (row: { day: string }) => row.day)).toEqual([])
  })
})

describe('initialsOf', () => {
  test.each([
    ['Kristi Customer', 'KC'],
    ['  anna   maria  tamm ', 'AM'],
    ['Ülle', 'Ü'],
  ])('%j gives %j', (name, initials) => {
    expect(initialsOf(name)).toBe(initials)
  })

  // Counterpart of "… gives …".
  test.each(['', '   ', '\t\n'])('a blank name %j gives no initials', (name) => {
    expect(initialsOf(name)).toBe('')
  })
})

describe('roles', () => {
  test('finds the allowed role and the one to show', () => {
    expect(hasAnyRole([Role.Staff], pageRoles.desk)).toBe(true)
    expect(primaryRole([Role.Staff, Role.Admin])).toBe(Role.Admin)
    expect(homePathFor([Role.Staff])).toBe('/dashboard')
  })

  // Counterpart of "finds the allowed role and the one to show".
  test.each([[[]], [['admin']], [['ADMIN']], [['Owner']], [[' Admin']]])(
    'roles %j give no access and no role to show',
    (roles) => {
      expect(hasAnyRole(roles, pageRoles.catalogue)).toBe(false)
      expect(primaryRole(roles)).toBeUndefined()
      expect(homePathFor(roles)).toBe('/')
    },
  )

  test('a customer cannot open staff pages', () => {
    expect(hasAnyRole([Role.Customer], pageRoles.desk)).toBe(false)
    expect(hasAnyRole([Role.Service], pageRoles.dashboard)).toBe(false)
  })
})

describe('formatting', () => {
  test('formats prices and dates in the chosen language', () => {
    expect(formatPrice(1234.5, 'en')).toBe('€1,234.50')
    expect(formatDate(new Date(2026, 10, 14), 'en')).toBe('14 Nov 2026')
    expect(formatDate(new Date(2026, 10, 14), 'et', 'd.MM.yyyy')).toBe('14.11.2026')
  })

  // Counterpart of "formats prices and dates in the chosen language".
  test('an unknown language falls back to English', () => {
    expect(formatPrice(5, 'xx')).toBe(formatPrice(5, 'en'))
    expect(formatDate(new Date(2026, 10, 14), undefined)).toBe('14 Nov 2026')
  })

  test.each(['', 'not a date', '2026-13-45', Number.NaN, new Date('x')])(
    'a value that is not a date gives an empty text instead of an error: %j',
    (value) => {
      expect(formatDate(value, 'en')).toBe('')
    },
  )
})
