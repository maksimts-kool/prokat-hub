import { afterEach, describe, expect, test, vi } from 'vitest'
import { ApiError, apiFetch, parseProblemDetails } from '@/api/http-client'

describe('parseProblemDetails', () => {
  test('reads a ValidationProblemDetails body', () => {
    expect(
      parseProblemDetails({
        type: 'https://tools.ietf.org/html/rfc9110#section-15.5.1',
        title: 'One or more validation errors occurred.',
        status: 400,
        errors: { Name: ['Name is required.'], 'Specifications[0].Key': ['Bad key.', 'Taken.'] },
        traceId: '00-abc-01',
      }),
    ).toEqual({
      type: 'https://tools.ietf.org/html/rfc9110#section-15.5.1',
      title: 'One or more validation errors occurred.',
      status: 400,
      detail: undefined,
      instance: undefined,
      errors: { Name: ['Name is required.'], 'Specifications[0].Key': ['Bad key.', 'Taken.'] },
      traceId: '00-abc-01',
    })
  })

  // Counterpart of "reads a ValidationProblemDetails body".
  test.each([undefined, null, 'Bad Gateway', 502, true, ['error']])(
    'gives nothing for a body that is not an object: %j',
    (body) => {
      expect(parseProblemDetails(body)).toBeUndefined()
    },
  )

  test('drops fields of the wrong type instead of passing them on', () => {
    expect(
      parseProblemDetails({
        title: 42,
        status: '400',
        detail: { text: 'x' },
        traceId: [],
        errors: { Name: [1, null, '', 'Name is required.'], Email: 'Taken.', Phone: [3], Bad: {} },
      }),
    ).toEqual({
      type: undefined,
      title: undefined,
      status: undefined,
      detail: undefined,
      instance: undefined,
      errors: { Name: ['Name is required.'], Email: ['Taken.'] },
      traceId: undefined,
    })
    expect(parseProblemDetails({ errors: ['Name is required.'] })?.errors).toBeUndefined()
  })
})

function respond(status: number, body: string, contentType = 'application/json') {
  vi.stubGlobal(
    'fetch',
    vi.fn(async () => new Response(body, { status, headers: { 'content-type': contentType } })),
  )
}

async function failure(promise: Promise<unknown>): Promise<ApiError> {
  const error = await promise.then(
    () => undefined,
    (reason: unknown) => reason,
  )
  expect(error).toBeInstanceOf(ApiError)
  return error as ApiError
}

describe('apiFetch', () => {
  afterEach(() => vi.unstubAllGlobals())

  test('returns the parsed body of a successful answer', async () => {
    respond(200, '{"id":5,"name":"Drone"}')

    await expect(apiFetch('/api/items/5')).resolves.toEqual({ id: 5, name: 'Drone' })
  })

  // Counterpart of "returns the parsed body of a successful answer".
  test('a successful answer whose JSON is broken is an ApiError, not a crash', async () => {
    respond(200, '{"id":5,')

    const error = await failure(apiFetch('/api/items/5'))

    expect(error.status).toBe(200)
    expect(error.problem).toBeUndefined()
  })

  test('a 400 answer becomes an ApiError with the field messages', async () => {
    respond(
      400,
      JSON.stringify({ title: 'Invalid', status: 400, errors: { Name: ['Too short.'] } }),
    )

    const error = await failure(apiFetch('/api/items', { method: 'POST' }))

    expect(error.status).toBe(400)
    expect(error.problem?.errors).toEqual({ Name: ['Too short.'] })
  })

  test.each([
    [502, '<html>Bad Gateway</html>', 'text/html'],
    [500, '{"title":', 'application/json'],
    [503, '', 'application/json'],
  ])(
    'an error answer %i that is not problem details still becomes an ApiError',
    async (status, body, type) => {
      respond(status, body, type)

      const error = await failure(apiFetch('/api/items'))

      expect(error.status).toBe(status)
      expect(error.message).toBe(`Request failed with status ${status}.`)
    },
  )

  test('a server that cannot be reached is an ApiError with status 0', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => {
        throw new TypeError('Failed to fetch')
      }),
    )

    expect((await failure(apiFetch('/api/items'))).status).toBe(0)
  })
})
