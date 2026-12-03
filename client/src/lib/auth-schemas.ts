import { format, subYears } from 'date-fns'
import type { TFunction } from 'i18next'
import { z } from 'zod'

// The form rules for signing in, registering and personal details. They repeat the server's
// validators, so most mistakes show before a request is sent.

/** Same age as AuthService.MinimumAge on the server. */
export const MINIMUM_AGE = 18

/** The latest allowed birth date: `today` minus {@link MINIMUM_AGE} years, as `yyyy-MM-dd`. */
export function latestBirthDateFor(today = new Date()): string {
  return format(subYears(today, MINIMUM_AGE), 'yyyy-MM-dd')
}

/** Same rules as LoginRequestValidator on the server. */
export function loginSchema(t: TFunction) {
  return z.object({
    email: z
      .string()
      .trim()
      .min(1, t('auth.validation.emailRequired'))
      .pipe(z.email(t('auth.validation.emailInvalid'))),
    password: z.string().min(1, t('auth.validation.passwordRequired')),
  })
}

/** Same rules as RegisterRequestValidator and the Identity password options on the server. */
export function registerSchema(t: TFunction) {
  const passwordRule = t('register.passwordRule')
  return z.object({
    fullName: fullName(t),
    email: z
      .string()
      .trim()
      .min(1, t('auth.validation.emailRequired'))
      .max(256, t('auth.validation.emailInvalid'))
      .pipe(z.email(t('auth.validation.emailInvalid'))),
    password: z
      .string()
      .min(8, passwordRule)
      .max(100, t('register.validation.passwordLong'))
      .regex(/[A-Z]/, passwordRule)
      .regex(/[a-z]/, passwordRule)
      .regex(/[0-9]/, passwordRule),
  })
}

/** Same rules as UpdateUserDetailsRequestValidator and the age check in AuthService. */
export function userDetailsSchema(t: TFunction, latestBirthDate = latestBirthDateFor()) {
  return z.object({
    fullName: fullName(t),
    phoneNumber: z
      .string()
      .trim()
      .min(1, t('details.validation.phoneRequired'))
      .max(30, t('details.validation.phoneInvalid'))
      .regex(/^\+?[0-9][0-9 ()-]{5,}$/, t('details.validation.phoneInvalid')),
    dateOfBirth: z
      .string()
      .min(1, t('details.validation.birthRequired'))
      // A real calendar day as `yyyy-MM-dd`: "1999-02-31" or "31.12.1999" would fail on the server.
      // `abort` stops there, so such a value gets one message, not also "too young".
      .pipe(z.iso.date({ error: t('details.validation.birthInvalid'), abort: true }))
      .refine((value) => value >= '1900-01-01', t('details.validation.birthInvalid'))
      .refine(
        (value) => value <= latestBirthDate,
        t('details.validation.tooYoung', { age: MINIMUM_AGE }),
      ),
    addressLine: z
      .string()
      .trim()
      .min(1, t('details.validation.addressRequired'))
      .max(200, t('details.validation.tooLong')),
    city: z
      .string()
      .trim()
      .min(1, t('details.validation.cityRequired'))
      .max(100, t('details.validation.tooLong')),
    postalCode: z
      .string()
      .trim()
      .min(1, t('details.validation.postalRequired'))
      .max(20, t('details.validation.postalInvalid'))
      .regex(/^[A-Za-z0-9][A-Za-z0-9 -]*$/, t('details.validation.postalInvalid')),
  })
}

function fullName(t: TFunction) {
  return z
    .string()
    .trim()
    .min(1, t('register.validation.nameRequired'))
    .min(2, t('register.validation.nameShort'))
    .max(120, t('register.validation.nameLong'))
}
