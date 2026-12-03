import { describe, expect, test } from 'vitest'
import {
  categorySchema,
  itemSchema,
  MAX_IMAGES,
  MAX_SPECIFICATIONS,
  toItemRequest,
  toSlug,
  type ItemFormInput,
} from '@/pages/dashboard/catalogue/catalogue-schemas'
import { messagesByPath, t } from '@/test/fake-t'

describe('toSlug', () => {
  test.each([
    ['Gaming consoles', 'gaming-consoles'],
    ['  Drones & Cameras!! ', 'drones-cameras'],
    ['VR 2', 'vr-2'],
  ])('makes a slug from %j', (name, slug) => {
    expect(toSlug(name)).toBe(slug)
  })

  // Counterpart of "makes a slug from …".
  test.each(['', '   ', '++', '—', 'ÄÖÜ'])('makes no slug from %j', (name) => {
    expect(toSlug(name)).toBe('')
  })
})

describe('categorySchema', () => {
  test('accepts a category, with or without a slug', () => {
    const schema = categorySchema(t)

    expect(schema.safeParse({ name: 'Drones', slug: '', description: '' }).success).toBe(true)
    expect(
      schema.safeParse({ name: ' Drones ', slug: 'drones-2', description: 'Flying cameras' }).data,
    ).toEqual({ name: 'Drones', slug: 'drones-2', description: 'Flying cameras' })
  })

  // Counterpart of "accepts a category, with or without a slug".
  test.each([
    [{ name: '', slug: '', description: '' }, 'name', 'admin.validation.required'],
    [{ name: '   ', slug: 'x', description: '' }, 'name', 'admin.validation.required'],
    [{ name: 'A', slug: 'a', description: '' }, 'name', 'admin.validation.min'],
    [{ name: 'A'.repeat(101), slug: 'a', description: '' }, 'name', 'admin.validation.max'],
    [{ name: 'Drones', slug: 'Drones', description: '' }, 'slug', 'admin.categories.slugRule'],
    [{ name: 'Drones', slug: 'drones_2', description: '' }, 'slug', 'admin.categories.slugRule'],
    [{ name: 'Drones', slug: '-drones', description: '' }, 'slug', 'admin.categories.slugRule'],
    [{ name: 'Drones', slug: 'dro--nes', description: '' }, 'slug', 'admin.categories.slugRule'],
    [{ name: 'Drones', slug: 'drones-', description: '' }, 'slug', 'admin.categories.slugRule'],
    [{ name: 'Drones', slug: 'õhk', description: '' }, 'slug', 'admin.categories.slugRule'],
    [{ name: 'Drones', slug: 'a'.repeat(101), description: '' }, 'slug', 'admin.validation.max'],
    [{ name: '++', slug: '', description: '' }, 'slug', 'admin.categories.slugNeeded'],
    [
      { name: 'Drones', slug: '', description: 'x'.repeat(501) },
      'description',
      'admin.validation.max',
    ],
  ])('rejects %j', (values, field, message) => {
    const result = categorySchema(t).safeParse(values)

    expect(result.success).toBe(false)
    expect(messagesByPath(result.error!.issues)[field]).toContain(message)
  })

  test('rejects values of the wrong type', () => {
    const schema = categorySchema(t)

    expect(schema.safeParse({ name: 42, slug: '', description: '' }).success).toBe(false)
    expect(schema.safeParse({ name: 'Drones' }).success).toBe(false)
    expect(schema.safeParse(null).success).toBe(false)
  })
})

const validItem: ItemFormInput = {
  categoryId: '3',
  name: 'DJI Mini 4 Pro',
  brand: 'DJI',
  description: 'A small drone.',
  images: [{ url: 'https://example.test/drone.jpg' }],
  dailyPrice: '25,50',
  deposit: '300',
  lateFeePerDay: '0',
  specifications: [
    { key: 'flightTime', value: '34 min' },
    { key: 'weight', value: '249 g' },
  ],
}

function itemErrors(changes: Partial<Record<keyof ItemFormInput, unknown>>) {
  const result = itemSchema(t).safeParse({ ...validItem, ...changes })
  expect(result.success).toBe(false)
  return messagesByPath(result.error!.issues)
}

describe('itemSchema', () => {
  test('accepts a filled-in item and turns the amounts into numbers', () => {
    const result = itemSchema(t).safeParse(validItem)

    expect(result.success).toBe(true)
    expect(result.data).toMatchObject({
      categoryId: 3,
      dailyPrice: 25.5,
      deposit: 300,
      lateFeePerDay: 0,
    })
  })

  // Counterpart of "accepts a filled-in item and turns the amounts into numbers".
  test.each(['', 'abc', '0', '-1', '1.5', '03', ' 3', '1e2', 'NaN'])(
    'rejects category id %j',
    (categoryId) => {
      expect(itemErrors({ categoryId }).categoryId).toEqual(['admin.items.chooseCategory'])
    },
  )

  test.each([
    ['', 'admin.validation.required'],
    ['   ', 'admin.validation.required'],
    ['abc', 'admin.validation.money'],
    ['12.345', 'admin.validation.money'],
    ['-5', 'admin.validation.money'],
    ['1e3', 'admin.validation.money'],
    ['12,50,1', 'admin.validation.money'],
    ['€12', 'admin.validation.money'],
    ['0', 'admin.validation.between'],
    ['100000.01', 'admin.validation.between'],
  ])('rejects daily price %j', (dailyPrice, message) => {
    expect(itemErrors({ dailyPrice }).dailyPrice).toEqual([message])
  })

  test('rejects a deposit or late fee out of range', () => {
    expect(itemErrors({ deposit: '1000000.01' }).deposit).toEqual(['admin.validation.between'])
    expect(itemErrors({ lateFeePerDay: '100001' }).lateFeePerDay).toEqual([
      'admin.validation.between',
    ])
  })

  test.each([
    ['', 'admin.validation.required'],
    ['not a url', 'admin.items.photoUrlRule'],
    ['javascript:alert(1)', 'admin.items.photoUrlRule'],
    ['ftp://example.test/drone.jpg', 'admin.items.photoUrlRule'],
    ['data:image/png;base64,AAAA', 'admin.items.photoUrlRule'],
    [`https://example.test/${'a'.repeat(500)}`, 'admin.validation.max'],
  ])('rejects photo address %j', (url, message) => {
    expect(itemErrors({ images: [{ url }] })['images.0.url']).toContain(message)
  })

  test('rejects more photos than allowed', () => {
    const images = Array.from({ length: MAX_IMAGES + 1 }, (_, i) => ({
      url: `https://example.test/${i}.jpg`,
    }))

    expect(itemErrors({ images }).images).toEqual(['admin.items.photosMax'])
  })

  test.each(['CPU', '1cpu', 'flight time', 'flight-time', 'ä', 'a'.repeat(41)])(
    'rejects specification key %j',
    (key) => {
      const errors = itemErrors({ specifications: [{ key, value: 'x' }] })
      expect(errors['specifications.0.key']).toEqual(['admin.items.specKeyRule'])
    },
  )

  test('rejects an empty or too long specification value', () => {
    expect(
      itemErrors({ specifications: [{ key: 'cpu', value: ' ' }] })['specifications.0.value'],
    ).toEqual(['admin.validation.required'])
    expect(
      itemErrors({ specifications: [{ key: 'cpu', value: 'x'.repeat(201) }] })[
        'specifications.0.value'
      ],
    ).toEqual(['admin.validation.max'])
  })

  test('marks a repeated specification key on the repeat', () => {
    const errors = itemErrors({
      specifications: [
        { key: 'cpu', value: 'A' },
        { key: 'ram', value: 'B' },
        { key: 'cpu', value: 'C' },
      ],
    })

    expect(errors).toEqual({ 'specifications.2.key': ['admin.items.specKeyTaken'] })
  })

  test('rejects more specifications than allowed', () => {
    const specifications = Array.from({ length: MAX_SPECIFICATIONS + 1 }, (_, i) => ({
      key: `key${i}`,
      value: 'x',
    }))

    expect(itemErrors({ specifications }).specifications).toEqual(['admin.items.specsMax'])
  })

  test('rejects missing fields and wrong types', () => {
    expect(itemSchema(t).safeParse({}).success).toBe(false)
    expect(itemErrors({ dailyPrice: 25 }).dailyPrice).toBeDefined()
    expect(itemErrors({ images: 'https://example.test/a.jpg' }).images).toBeDefined()
    expect(itemErrors({ specifications: null }).specifications).toBeDefined()
  })
})

describe('toItemRequest', () => {
  test('sends the photo rows as a list of addresses, cover first', () => {
    const values = itemSchema(t).parse({
      ...validItem,
      images: [{ url: 'https://example.test/1.jpg' }, { url: 'https://example.test/2.jpg' }],
    })

    expect(toItemRequest(values).imageUrls).toEqual([
      'https://example.test/1.jpg',
      'https://example.test/2.jpg',
    ])
  })

  // Counterpart of "sends the photo rows as a list of addresses, cover first".
  test('sends an empty list when the item has no photos', () => {
    const request = toItemRequest(itemSchema(t).parse({ ...validItem, images: [] }))

    expect(request.imageUrls).toEqual([])
    expect(request).not.toHaveProperty('images')
  })
})
