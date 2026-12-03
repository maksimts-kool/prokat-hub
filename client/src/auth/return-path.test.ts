import { describe, expect, test } from 'vitest'
import { authPath, DETAILS_PATH, detailsPath, returnPathFrom } from '@/auth/return-path'

/** Ways to point a "return to" link at another site, or at nothing usable. */
const unsafePaths = [
  '//evil.example',
  '/\\evil.example',
  'https://evil.example',
  'javascript:alert(1)',
  'catalogue/1',
  ' /catalogue',
  '',
]

describe('authPath', () => {
  test('keeps the page to return to in the login link', () => {
    expect(authPath('/catalogue/1?from=2026-12-07&to=2026-12-13')).toBe(
      '/login?redirect=%2Fcatalogue%2F1%3Ffrom%3D2026-12-07%26to%3D2026-12-13',
    )
    expect(authPath('/dashboard', '/register')).toBe('/register?redirect=%2Fdashboard')
  })

  // Counterpart of "keeps the page to return to in the login link".
  test.each([...unsafePaths, undefined, '/'])('leaves out %j', (from) => {
    expect(authPath(from)).toBe('/login')
  })

  test('does not return to the login page itself, but keeps where it was going', () => {
    expect(authPath('/login')).toBe('/login')
    expect(authPath('/register?redirect=%2Fdashboard')).toBe('/login?redirect=%2Fdashboard')
    expect(authPath('/login?redirect=%2F%2Fevil.example')).toBe('/login')
  })
})

describe('returnPathFrom', () => {
  test('reads a page inside the site', () => {
    expect(returnPathFrom('?redirect=%2Fcatalogue%2F1%3Ffrom%3D2026-12-07')).toBe(
      '/catalogue/1?from=2026-12-07',
    )
  })

  // Counterpart of "reads a page inside the site".
  test.each([...unsafePaths, '/login', '/register?x=1'])('refuses %j', (path) => {
    expect(returnPathFrom(`?redirect=${encodeURIComponent(path)}`)).toBeUndefined()
  })

  test('refuses a missing or doubled parameter', () => {
    expect(returnPathFrom('')).toBeUndefined()
    expect(returnPathFrom('?other=%2Fdashboard')).toBeUndefined()
    expect(returnPathFrom('?redirect=%2F%2Fevil.example&redirect=%2Fdashboard')).toBeUndefined()
  })
})

describe('detailsPath', () => {
  test('keeps the page to return to after saving', () => {
    expect(detailsPath('/catalogue/1?from=2026-12-07')).toBe(
      `${DETAILS_PATH}?redirect=%2Fcatalogue%2F1%3Ffrom%3D2026-12-07`,
    )
  })

  // Counterpart of "keeps the page to return to after saving".
  test.each([...unsafePaths, undefined, DETAILS_PATH])('leaves out %j', (from) => {
    expect(detailsPath(from)).toBe(DETAILS_PATH)
  })
})
