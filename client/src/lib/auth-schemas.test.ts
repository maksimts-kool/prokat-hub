import { describe, expect, test } from 'vitest'
import {
  latestBirthDateFor,
  loginSchema,
  registerSchema,
  userDetailsSchema,
} from '@/lib/auth-schemas'
import { messagesByPath, t } from '@/test/fake-t'

function errorsOf(result: {
  success: boolean
  error?: { issues: { path: PropertyKey[]; message: string }[] }
}) {
  expect(result.success).toBe(false)
  return messagesByPath(result.error!.issues)
}

describe('loginSchema', () => {
  test('accepts an email and a password, trimming the email', () => {
    const result = loginSchema(t).safeParse({ email: ' kristi@example.test ', password: 'x' })

    expect(result.data).toEqual({ email: 'kristi@example.test', password: 'x' })
  })

  // Counterpart of "accepts an email and a password, trimming the email".
  test.each([
    ['', 'auth.validation.emailRequired'],
    ['   ', 'auth.validation.emailRequired'],
    ['kristi', 'auth.validation.emailInvalid'],
    ['kristi@', 'auth.validation.emailInvalid'],
    ['@example.test', 'auth.validation.emailInvalid'],
    ['kristi@@example.test', 'auth.validation.emailInvalid'],
    ['kristi example@test.ee', 'auth.validation.emailInvalid'],
  ])('rejects email %j', (email, message) => {
    expect(errorsOf(loginSchema(t).safeParse({ email, password: 'x' })).email).toEqual([message])
  })

  test('rejects an empty password and missing or wrong-typed fields', () => {
    expect(
      errorsOf(loginSchema(t).safeParse({ email: 'a@example.test', password: '' })).password,
    ).toEqual(['auth.validation.passwordRequired'])
    expect(loginSchema(t).safeParse({}).success).toBe(false)
    expect(loginSchema(t).safeParse({ email: 1, password: true }).success).toBe(false)
  })
})

const validAccount = {
  fullName: 'Kristi Customer',
  email: 'kristi@example.test',
  password: 'Secret123',
}

describe('registerSchema', () => {
  test('accepts a new account', () => {
    expect(registerSchema(t).safeParse(validAccount).success).toBe(true)
  })

  // Counterpart of "accepts a new account".
  test.each([
    ['', 'register.validation.nameRequired'],
    ['  ', 'register.validation.nameRequired'],
    ['K', 'register.validation.nameShort'],
    ['K'.repeat(121), 'register.validation.nameLong'],
  ])('rejects name %j', (fullName, message) => {
    const errors = errorsOf(registerSchema(t).safeParse({ ...validAccount, fullName }))
    expect(errors.fullName[0]).toBe(message)
  })

  test('rejects a malformed or too long email', () => {
    const tooLong = `${'m'.repeat(244)}@example.test`

    expect(
      errorsOf(registerSchema(t).safeParse({ ...validAccount, email: 'no-at-sign' })).email,
    ).toEqual(['auth.validation.emailInvalid'])
    expect(
      errorsOf(registerSchema(t).safeParse({ ...validAccount, email: tooLong })).email,
    ).toBeDefined()
  })

  test.each([
    ['Short1A', 'register.passwordRule'],
    ['alllowercase1', 'register.passwordRule'],
    ['ALLUPPERCASE1', 'register.passwordRule'],
    ['NoDigitsHere', 'register.passwordRule'],
    ['', 'register.passwordRule'],
    [`Aa1${'x'.repeat(98)}`, 'register.validation.passwordLong'],
  ])('rejects password %j', (password, message) => {
    expect(errorsOf(registerSchema(t).safeParse({ ...validAccount, password })).password).toContain(
      message,
    )
  })
})

const latestBirthDate = '2008-06-10'
const validDetails = {
  fullName: 'Kristi Customer',
  phoneNumber: '+372 5555 1234',
  dateOfBirth: '1995-04-20',
  addressLine: 'Narva mnt 1',
  city: 'Tallinn',
  postalCode: '10117',
}

function detailsErrors(changes: Partial<Record<keyof typeof validDetails, unknown>>) {
  return errorsOf(userDetailsSchema(t, latestBirthDate).safeParse({ ...validDetails, ...changes }))
}

describe('userDetailsSchema', () => {
  test('accepts filled-in details, including someone who just turned 18', () => {
    const schema = userDetailsSchema(t, latestBirthDate)

    expect(schema.safeParse(validDetails).success).toBe(true)
    expect(schema.safeParse({ ...validDetails, dateOfBirth: latestBirthDate }).success).toBe(true)
    expect(schema.safeParse({ ...validDetails, phoneNumber: '5555-1234 (2)' }).success).toBe(true)
  })

  // Counterpart of "accepts filled-in details, including someone who just turned 18".
  test.each([
    ['', 'details.validation.birthRequired'],
    ['1999-02-31', 'details.validation.birthInvalid'],
    ['1999-13-01', 'details.validation.birthInvalid'],
    ['20.04.1995', 'details.validation.birthInvalid'],
    ['1995/04/20', 'details.validation.birthInvalid'],
    ['1995-4-20', 'details.validation.birthInvalid'],
    ['yesterday', 'details.validation.birthInvalid'],
    ['1899-12-31', 'details.validation.birthInvalid'],
    ['2008-06-11', 'details.validation.tooYoung'],
  ])('rejects date of birth %j', (dateOfBirth, message) => {
    expect(detailsErrors({ dateOfBirth }).dateOfBirth).toEqual([message])
  })

  test.each([
    ['', 'details.validation.phoneRequired'],
    ['abc', 'details.validation.phoneInvalid'],
    ['12', 'details.validation.phoneInvalid'],
    ['++372 5555', 'details.validation.phoneInvalid'],
    ['5555 1234 ext. 5', 'details.validation.phoneInvalid'],
    ['(5) 555-1234', 'details.validation.phoneInvalid'],
    [`+${'1'.repeat(30)}`, 'details.validation.phoneInvalid'],
  ])('rejects phone number %j', (phoneNumber, message) => {
    expect(detailsErrors({ phoneNumber }).phoneNumber).toContain(message)
  })

  test.each([
    ['', 'details.validation.postalRequired'],
    ['-10117', 'details.validation.postalInvalid'],
    ['10117!', 'details.validation.postalInvalid'],
    ['1'.repeat(21), 'details.validation.postalInvalid'],
  ])('rejects postal code %j', (postalCode, message) => {
    expect(detailsErrors({ postalCode }).postalCode).toContain(message)
  })

  test('rejects an empty or too long address and city', () => {
    expect(detailsErrors({ addressLine: ' ' }).addressLine).toEqual([
      'details.validation.addressRequired',
    ])
    expect(detailsErrors({ addressLine: 'x'.repeat(201) }).addressLine).toEqual([
      'details.validation.tooLong',
    ])
    expect(detailsErrors({ city: '' }).city).toEqual(['details.validation.cityRequired'])
    expect(detailsErrors({ city: 'x'.repeat(101) }).city).toEqual(['details.validation.tooLong'])
  })

  test('rejects missing fields and wrong types', () => {
    expect(userDetailsSchema(t, latestBirthDate).safeParse({}).success).toBe(false)
    expect(detailsErrors({ dateOfBirth: new Date(1995, 3, 20) }).dateOfBirth).toBeDefined()
    expect(detailsErrors({ postalCode: 10117 }).postalCode).toBeDefined()
  })
})

describe('latestBirthDateFor', () => {
  test('is 18 years before today', () => {
    expect(latestBirthDateFor(new Date(2030, 5, 10))).toBe('2012-06-10')
  })

  // Counterpart of "is 18 years before today".
  test('a 29 February birthday turns 18 on 28 February', () => {
    expect(latestBirthDateFor(new Date(2030, 1, 28))).toBe('2012-02-28')
  })
})
