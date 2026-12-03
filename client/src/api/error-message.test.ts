import { describe, expect, test } from 'vitest'
import {
  apiErrorMessage,
  parseProblem,
  serverErrorsByPath,
  serverFieldErrors,
} from '@/api/error-message'
import { ApiError } from '@/api/http-client'
import i18n from '@/i18n'

function apiError(status: number, errors?: Record<string, string[]>, detail?: string) {
  return new ApiError(status, { title: 'Problem', detail, errors, traceId: 'trace-1' }, 'failed')
}

describe('parseProblem', () => {
  test('reads a 400 answer, with field names as form paths', () => {
    const problem = parseProblem(
      apiError(
        400,
        { Name: ['Too short.', 'Second message.'], 'Specifications[1].Key': ['Bad key.'] },
        'Check the form.',
      ),
    )

    expect(problem).toMatchObject({
      status: 400,
      serverMessage: 'Check the form.',
      fieldErrors: { name: 'Too short.', 'specifications.1.key': 'Bad key.' },
      traceId: 'trace-1',
    })
  })

  // Counterpart of "reads a 400 answer, with field names as form paths".
  test.each([undefined, null, 'boom', 42, new Error('boom'), { status: 400, problem: {} }])(
    'anything that is not an ApiError gives an empty problem: %j',
    (error) => {
      expect(parseProblem(error)).toEqual({
        status: 0,
        serverMessage: undefined,
        fieldErrors: {},
        traceId: undefined,
        details: undefined,
      })
    },
  )

  test('field messages are only read from 400 and 409 answers', () => {
    expect(parseProblem(apiError(500, { Name: ['Too short.'] })).fieldErrors).toEqual({})
    expect(parseProblem(apiError(404, { Name: ['Too short.'] })).fieldErrors).toEqual({})
  })

  test('field names that make no path are skipped', () => {
    expect(
      parseProblem(apiError(400, { '': ['x'], '.': ['y'], '[0]': ['z'] })).fieldErrors,
    ).toEqual({ '0': 'z' })
  })
})

describe('serverFieldErrors', () => {
  test('matches the API field names to the form fields, ignoring case', () => {
    const error = apiError(409, { Name: ['Name is taken.'], Slug: ['Slug is taken.'] })

    expect(serverFieldErrors(error, ['name', 'slug'])).toEqual({
      name: 'Name is taken.',
      slug: 'Slug is taken.',
    })
  })

  // Counterpart of "matches the API field names to the form fields, ignoring case".
  test('ignores fields the form does not have, and errors that are not from the API', () => {
    expect(serverFieldErrors(apiError(400, { Password: ['Too weak.'] }), ['email'])).toEqual({})
    expect(serverFieldErrors(new Error('boom'), ['email'])).toEqual({})
    expect(serverErrorsByPath('boom')).toEqual({})
  })
})

describe('apiErrorMessage', () => {
  test.each([
    [0, 'errors.network'],
    [400, 'errors.validation'],
    [401, 'errors.unauthorized'],
    [403, 'errors.forbidden'],
    [404, 'errors.notFound'],
    [409, 'errors.conflict'],
    [429, 'errors.tooManyRequests'],
    [500, 'errors.server'],
    [503, 'errors.server'],
  ] as const)('picks the message for status %i', (status, key) => {
    expect(apiErrorMessage(apiError(status))).toBe(i18n.t(key))
  })

  // Counterpart of "picks the message for status …".
  test.each([undefined, null, 'boom', new Error('boom'), new TypeError('x')])(
    'gives the general message for %j',
    (error) => {
      expect(apiErrorMessage(error)).toBe(i18n.t('errors.unknown'))
    },
  )

  test('gives the general message for a status it has no message for', () => {
    expect(apiErrorMessage(apiError(418))).toBe(i18n.t('errors.unknown'))
  })
})
