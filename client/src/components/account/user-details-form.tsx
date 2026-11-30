import { zodResolver } from '@hookform/resolvers/zod'
import { format, subYears } from 'date-fns'
import { Cake, Home, Loader2, MapPin, Phone, User } from 'lucide-react'
import { type ReactNode, useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'
import { apiErrorMessage, serverFieldErrors } from '@/api/error-message'
import { usePutApiAuthMeDetails } from '@/api/generated/auth/auth'
import type { UserDto } from '@/api/generated/model'
import { errorsShownInline } from '@/api/query-client'
import { useAuth } from '@/auth/auth-context'
import { FormAlert } from '@/components/form-alert'
import { FormField } from '@/components/form-field'
import { Button } from '@/components/ui/button'
import { cn } from '@/lib/utils'

const fields = [
  'fullName',
  'phoneNumber',
  'dateOfBirth',
  'addressLine',
  'city',
  'postalCode',
] as const

/** Same age as AuthService.MinimumAge on the server. */
export const MINIMUM_AGE = 18

interface UserDetailsFormProps {
  /** Called with the saved user, after the auth context has it. */
  onSaved: (user: UserDto) => void
  submitLabel: string
  /** `lg` for the roomy welcome page. */
  inputSize?: 'default' | 'lg'
  /** A second action beside the submit button, e.g. "Skip for now". */
  secondary?: ReactNode
  className?: string
}

/**
 * The personal details needed for booking (`PUT /api/auth/me/details`): name, phone, date of birth
 * and address. Filled with what the user already saved.
 */
export function UserDetailsForm({
  onSaved,
  submitLabel,
  inputSize = 'default',
  secondary,
  className,
}: UserDetailsFormProps) {
  const { t } = useTranslation()
  const { user, updateUser } = useAuth()
  const save = usePutApiAuthMeDetails({ mutation: { meta: errorsShownInline } })
  // The latest allowed birth date: today, minus the minimum age. Fixed for the life of the form.
  const [latestBirthDate] = useState(() => format(subYears(new Date(), MINIMUM_AGE), 'yyyy-MM-dd'))

  // Same rules as UpdateUserDetailsRequestValidator and the age check in AuthService.
  const schema = useMemo(
    () =>
      z.object({
        fullName: z
          .string()
          .trim()
          .min(1, t('register.validation.nameRequired'))
          .min(2, t('register.validation.nameShort'))
          .max(120, t('register.validation.nameLong')),
        phoneNumber: z
          .string()
          .trim()
          .min(1, t('details.validation.phoneRequired'))
          .max(30, t('details.validation.phoneInvalid'))
          .regex(/^\+?[0-9][0-9 ()-]{5,}$/, t('details.validation.phoneInvalid')),
        dateOfBirth: z
          .string()
          .min(1, t('details.validation.birthRequired'))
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
      }),
    [t, latestBirthDate],
  )

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm({
    resolver: zodResolver(schema),
    defaultValues: {
      fullName: user?.fullName ?? '',
      phoneNumber: user?.phoneNumber ?? '',
      dateOfBirth: user?.dateOfBirth ?? '',
      addressLine: user?.addressLine ?? '',
      city: user?.city ?? '',
      postalCode: user?.postalCode ?? '',
    },
  })

  const onSubmit = handleSubmit((values) => {
    save.mutate(
      { data: values },
      {
        onSuccess: (saved) => {
          updateUser(saved)
          onSaved(saved)
        },
        onError: (error) => {
          for (const [field, message] of Object.entries(serverFieldErrors(error, fields))) {
            setError(field as (typeof fields)[number], { message })
          }
        },
      },
    )
  })

  const shownOnFields = Object.keys(serverFieldErrors(save.error, fields)).length > 0
  const formError = save.error && !shownOnFields ? apiErrorMessage(save.error) : undefined

  return (
    <form noValidate onSubmit={onSubmit} className={cn('flex flex-col gap-6', className)}>
      {formError && <FormAlert>{formError}</FormAlert>}

      <div className="grid gap-5 sm:grid-cols-2">
        <FormField
          label={t('register.fullName')}
          icon={User}
          inputSize={inputSize}
          autoComplete="name"
          error={errors.fullName?.message}
          {...register('fullName')}
        />
        <FormField
          label={t('details.phone')}
          type="tel"
          icon={Phone}
          inputSize={inputSize}
          autoComplete="tel"
          placeholder="+372 5123 4567"
          error={errors.phoneNumber?.message}
          {...register('phoneNumber')}
        />
        <FormField
          label={t('details.dateOfBirth')}
          type="date"
          icon={Cake}
          inputSize={inputSize}
          autoComplete="bday"
          min="1900-01-01"
          max={latestBirthDate}
          hint={t('details.ageHint', { age: MINIMUM_AGE })}
          error={errors.dateOfBirth?.message}
          {...register('dateOfBirth')}
        />
        <FormField
          label={t('details.address')}
          icon={Home}
          inputSize={inputSize}
          autoComplete="street-address"
          placeholder={t('details.addressPlaceholder')}
          error={errors.addressLine?.message}
          {...register('addressLine')}
        />
        <FormField
          label={t('details.city')}
          icon={MapPin}
          inputSize={inputSize}
          autoComplete="address-level2"
          error={errors.city?.message}
          {...register('city')}
        />
        <FormField
          label={t('details.postalCode')}
          inputSize={inputSize}
          autoComplete="postal-code"
          error={errors.postalCode?.message}
          {...register('postalCode')}
        />
      </div>

      <div className="flex flex-col-reverse gap-3 sm:flex-row sm:items-center sm:justify-end">
        {secondary}
        <Button
          type="submit"
          size={inputSize === 'lg' ? 'lg' : 'default'}
          className={cn(inputSize === 'lg' && 'h-12 rounded-xl px-6 text-base')}
          disabled={save.isPending}
        >
          {save.isPending && <Loader2 className="animate-spin" aria-hidden />}
          {submitLabel}
        </Button>
      </div>
    </form>
  )
}
