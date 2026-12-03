import { afterEach, describe, expect, test } from 'vitest'
import {
  ACCESS_TOKEN_STORAGE_KEY,
  getAccessToken,
  getTokenExpiry,
  isTokenExpired,
  onAccessTokenChange,
  setAccessToken,
} from '@/lib/auth-token'

/** A JWT with the given payload; the signature is not checked here. */
function jwt(payload: unknown): string {
  const encode = (value: unknown) =>
    btoa(JSON.stringify(value)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '')
  return `${encode({ alg: 'HS256', typ: 'JWT' })}.${encode(payload)}.signature`
}

const now = Date.UTC(2030, 5, 10, 12)
const inOneHour = now / 1000 + 3600

describe('getTokenExpiry', () => {
  test('reads the exp claim in milliseconds', () => {
    expect(getTokenExpiry(jwt({ sub: '1', exp: inOneHour }))).toBe(inOneHour * 1000)
  })

  // Counterpart of "reads the exp claim in milliseconds".
  test.each([
    ['empty', ''],
    ['not a JWT', 'not-a-token'],
    ['payload not base64', 'a.%%%.c'],
    ['payload not JSON', `a.${btoa('not json')}.c`],
    ['no exp', jwt({ sub: '1' })],
    ['exp as text', jwt({ exp: String(inOneHour) })],
    ['exp null', jwt({ exp: null })],
    ['payload is an array', jwt([inOneHour])],
    ['payload is null', jwt(null)],
  ])('is null for a token that cannot be read (%s)', (_, token) => {
    expect(getTokenExpiry(token)).toBeNull()
  })
})

describe('isTokenExpired', () => {
  test('is false before exp', () => {
    expect(isTokenExpired(jwt({ exp: inOneHour }), now)).toBe(false)
  })

  // Counterpart of "is false before exp".
  test('is true at or after exp, and for a token that cannot be read', () => {
    expect(isTokenExpired(jwt({ exp: now / 1000 }), now)).toBe(true)
    expect(isTokenExpired(jwt({ exp: now / 1000 - 1 }), now)).toBe(true)
    expect(isTokenExpired('garbage', now)).toBe(true)
    expect(isTokenExpired(jwt({ sub: '1' }), now)).toBe(true)
  })
})

describe('access token storage', () => {
  afterEach(() => localStorage.clear())

  test('keeps a token and tells listeners', () => {
    const seen: (string | null)[] = []
    const stop = onAccessTokenChange((token) => seen.push(token))

    setAccessToken('abc')
    stop()

    expect(getAccessToken()).toBe('abc')
    expect(localStorage.getItem(ACCESS_TOKEN_STORAGE_KEY)).toBe('abc')
    expect(seen).toEqual(['abc'])
  })

  // Counterpart of "keeps a token and tells listeners".
  test('an empty token signs out instead of being stored', () => {
    setAccessToken('abc')
    setAccessToken('')

    expect(getAccessToken()).toBeNull()
    expect(localStorage.getItem(ACCESS_TOKEN_STORAGE_KEY)).toBeNull()
  })
})
