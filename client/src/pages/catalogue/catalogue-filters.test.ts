import { describe, expect, test } from 'vitest'
import {
  CATALOGUE_PAGE_SIZE,
  dateRangeState,
  isoDate,
  isPriceRangeInvalid,
  parseCatalogueFilters,
  toItemsParams,
  type CatalogueFilters,
} from '@/pages/catalogue/catalogue-filters'

const today = '2030-06-10'
const defaults: CatalogueFilters = { search: '', sort: 'name', page: 1 }

function parse(query: string) {
  return parseCatalogueFilters(new URLSearchParams(query))
}

describe('parseCatalogueFilters', () => {
  test('reads every filter from the query string', () => {
    expect(
      parse('q=sony&category=1&min=10&max=50.5&from=2030-06-11&to=2030-06-13&sort=price&page=2'),
    ).toEqual({
      search: 'sony',
      categoryId: 1,
      minPrice: 10,
      maxPrice: 50.5,
      from: '2030-06-11',
      to: '2030-06-13',
      sort: 'price',
      page: 2,
    })
  })

  // Counterpart of "reads every filter from the query string".
  test('drops every value that is wrong or in the wrong format', () => {
    expect(
      parse('category=abc&min=-1&max=abc&from=2030-13-45&to=11.06.2030&sort=DROP%20TABLE&page=0'),
    ).toEqual({ ...defaults, categoryId: undefined, minPrice: undefined, maxPrice: undefined })
  })

  test.each(['abc', '0', '-3', '1.5', '0x10', '1e1', ' 5', '', '99999999999999999999'])(
    'drops category %j',
    (category) => {
      expect(parse(`category=${encodeURIComponent(category)}`).categoryId).toBeUndefined()
    },
  )

  test.each(['-1', 'abc', '1e3', '0x10', '1,5', 'Infinity', '1000001', ' 5', '.5', '5.'])(
    'drops price %j',
    (price) => {
      const filters = parse(`min=${encodeURIComponent(price)}&max=${encodeURIComponent(price)}`)
      expect(filters.minPrice).toBeUndefined()
      expect(filters.maxPrice).toBeUndefined()
    },
  )

  test.each(['0', '-1', '1.5', 'two', '0x2'])('falls back to page 1 for page %j', (page) => {
    expect(parse(`page=${page}`).page).toBe(1)
  })

  test('falls back to sorting by name for an unknown sort', () => {
    expect(parse('sort=price_asc').sort).toBe('name')
    expect(parse('sort=PRICE').sort).toBe('name')
  })
})

describe('isoDate', () => {
  test.each(['2030-06-10', '2028-02-29'])('keeps %j', (value) => {
    expect(isoDate(value)).toBe(value)
  })

  // Counterpart of "keeps …".
  test.each([null, '', '2030-6-10', '10.06.2030', '2030-02-30', '2029-02-29', '2030-06-10T00:00'])(
    'drops %j',
    (value) => {
      expect(isoDate(value)).toBeUndefined()
    },
  )
})

describe('dateRangeState', () => {
  test('a range from today on is valid and counts its days', () => {
    expect(dateRangeState({ from: '2030-06-10', to: '2030-06-12' }, today)).toEqual({
      kind: 'valid',
      from: '2030-06-10',
      to: '2030-06-12',
      days: 3,
    })
    expect(dateRangeState({ from: '2030-06-10', to: '2031-06-10' }, today).kind).toBe('valid')
  })

  // Counterpart of "a range from today on is valid and counts its days".
  test.each([
    [{}, 'none'],
    [{ from: '2030-06-11' }, 'incomplete'],
    [{ to: '2030-06-11' }, 'incomplete'],
    [{ from: '2030-06-12', to: '2030-06-11' }, 'reversed'],
    [{ from: '2030-06-09', to: '2030-06-11' }, 'past'],
    [{ from: '2030-06-10', to: '2031-06-11' }, 'tooLong'],
  ])('%j is %s', (dates, kind) => {
    expect(dateRangeState(dates, today).kind).toBe(kind)
  })

  test('a day that is not a real date counts as not chosen', () => {
    expect(dateRangeState({ from: '2099-99-99', to: '2099-99-99' }, today).kind).toBe('none')
    expect(dateRangeState({ from: '2030-06-11', to: 'soon' }, today).kind).toBe('incomplete')
  })
})

describe('isPriceRangeInvalid', () => {
  test('is false for a range in order or with one end open', () => {
    expect(isPriceRangeInvalid({ ...defaults, minPrice: 10, maxPrice: 10 })).toBe(false)
    expect(isPriceRangeInvalid({ ...defaults, minPrice: 10 })).toBe(false)
  })

  // Counterpart of "is false for a range in order or with one end open".
  test('is true when the minimum is above the maximum', () => {
    expect(isPriceRangeInvalid({ ...defaults, minPrice: 50, maxPrice: 10 })).toBe(true)
  })
})

describe('toItemsParams', () => {
  test('passes valid filters to the API', () => {
    expect(
      toItemsParams({
        search: ' sony ',
        categoryId: 2,
        minPrice: 5,
        maxPrice: 50,
        from: '2099-06-11',
        to: '2099-06-13',
        sort: 'price',
        page: 3,
      }),
    ).toEqual({
      Search: 'sony',
      CategoryId: 2,
      MinPrice: 5,
      MaxPrice: 50,
      From: '2099-06-11',
      To: '2099-06-13',
      Sort: 'price',
      Page: 3,
      PageSize: CATALOGUE_PAGE_SIZE,
    })
  })

  // Counterpart of "passes valid filters to the API".
  test('leaves out what the API would reject: a reversed price range, bad dates, blank search', () => {
    const params = toItemsParams({
      ...defaults,
      search: '   ',
      minPrice: 50,
      maxPrice: 10,
      from: '2099-06-13',
      to: '2099-06-11',
    })

    expect(params).toMatchObject({
      Search: undefined,
      MinPrice: undefined,
      MaxPrice: undefined,
      From: undefined,
      To: undefined,
      Sort: undefined,
    })
  })
})
