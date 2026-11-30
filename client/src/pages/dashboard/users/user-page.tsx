import { differenceInYears, parseISO } from 'date-fns'
import {
  ArrowLeft,
  Cake,
  CalendarCheck,
  CalendarDays,
  Home,
  Mail,
  Phone,
  TriangleAlert,
  type LucideIcon,
} from 'lucide-react'
import { type ReactNode, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useParams } from 'react-router'
import { apiErrorMessage } from '@/api/error-message'
import { useGetApiUsersId } from '@/api/generated/users/users'
import type { RentalDto, UserProfileDto } from '@/api/generated/model'
import { isApiError } from '@/api/http-client'
import { Role } from '@/auth/roles'
import { StatusBadge } from '@/components/status-badge'
import { Badge } from '@/components/ui/badge'
import { Skeleton } from '@/components/ui/skeleton'
import { useFormat } from '@/i18n/format'
import { initialsOf } from '@/lib/initials'
import { inGroup } from '@/lib/rentals'
import { EmptyState, LoadError, Panel, RentalThumb } from '@/pages/dashboard/dashboard-ui'

/** One account for staff: contact details, address and every rental, opened from the desk or the user list. */
export function UserPage() {
  const { t } = useTranslation()
  const { id = '' } = useParams()
  const user = useGetApiUsersId(id)

  let content
  if (user.isPending) {
    content = (
      <div className="grid gap-6 xl:grid-cols-[minmax(0,360px)_minmax(0,1fr)]">
        <Skeleton className="h-80 rounded-xl" />
        <Skeleton className="h-80 rounded-xl" />
      </div>
    )
  } else if (user.isError) {
    content =
      isApiError(user.error) && user.error.status === 404 ? (
        <div className="rounded-xl border bg-card">
          <EmptyState icon={TriangleAlert} title={t('users.notFound')} />
        </div>
      ) : (
        <LoadError message={apiErrorMessage(user.error)} onRetry={() => void user.refetch()} />
      )
  } else {
    content = (
      <div className="grid items-start gap-6 xl:grid-cols-[minmax(0,360px)_minmax(0,1fr)]">
        <ContactCard user={user.data} />
        <RentalHistory rentals={user.data.rentals} />
      </div>
    )
  }

  return (
    <div className="flex flex-col gap-5">
      <Link
        to="/dashboard/users"
        className="flex items-center gap-1.5 self-start rounded-sm text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-3 focus-visible:ring-ring/50 dark:text-accent-foreground"
      >
        <ArrowLeft className="size-4" aria-hidden />
        {t('users.back')}
      </Link>
      {content}
    </div>
  )
}

function ContactCard({ user }: { user: UserProfileDto }) {
  const { t } = useTranslation()
  const { formatDate } = useFormat()
  const customer = user.roles.includes(Role.Customer)
  const [today] = useState(() => new Date())
  const age = user.dateOfBirth ? differenceInYears(today, parseISO(user.dateOfBirth)) : undefined
  const address = [user.addressLine, [user.postalCode, user.city].filter(Boolean).join(' ')]
    .filter(Boolean)
    .join(', ')

  return (
    <section className="rounded-xl border bg-card p-5 text-card-foreground sm:p-6">
      <div className="flex items-center gap-4">
        <span
          className="flex size-14 shrink-0 items-center justify-center rounded-full bg-primary text-lg font-semibold text-primary-foreground"
          aria-hidden
        >
          {initialsOf(user.fullName)}
        </span>
        <div className="min-w-0">
          <h2 className="truncate text-xl leading-7 font-bold">{user.fullName}</h2>
          <div className="mt-1 flex flex-wrap gap-1.5">
            {user.roles.map((role) => (
              <Badge key={role} tone={role === Role.Customer ? 'neutral' : 'accent'}>
                {t(`roles.${role as Role}`)}
              </Badge>
            ))}
          </div>
        </div>
      </div>

      {customer && !user.hasDetails && (
        <p className="mt-5 flex items-start gap-2 rounded-lg border border-destructive/40 p-3 text-sm">
          <TriangleAlert className="mt-0.5 size-4 shrink-0 text-destructive" aria-hidden />
          {t('users.noDetailsText')}
        </p>
      )}

      <dl className="mt-5 flex flex-col gap-4 text-sm">
        <Detail icon={Mail} label={t('auth.email')}>
          <a href={`mailto:${user.email}`} className="break-all hover:underline">
            {user.email}
          </a>
        </Detail>
        <Detail icon={Phone} label={t('details.phone')}>
          {user.phoneNumber ? (
            <a href={`tel:${user.phoneNumber.replace(/[^+0-9]/g, '')}`} className="hover:underline">
              {user.phoneNumber}
            </a>
          ) : undefined}
        </Detail>
        <Detail icon={Cake} label={t('details.dateOfBirth')}>
          {user.dateOfBirth && age !== undefined
            ? t('users.birth', { date: formatDate(user.dateOfBirth), age })
            : undefined}
        </Detail>
        <Detail icon={Home} label={t('users.address')}>
          {address || undefined}
        </Detail>
        <Detail icon={CalendarDays} label={t('users.memberSince')}>
          {formatDate(user.createdAt)}
        </Detail>
      </dl>
    </section>
  )
}

function Detail({
  icon: Icon,
  label,
  children,
}: {
  icon: LucideIcon
  label: string
  children: ReactNode
}) {
  const { t } = useTranslation()
  return (
    <div className="flex gap-3">
      <Icon className="mt-0.5 size-4 shrink-0 text-muted-foreground" aria-hidden />
      <div className="min-w-0">
        <dt className="text-xs text-muted-foreground">{label}</dt>
        <dd className="font-medium">
          {children ?? (
            <span className="font-normal text-muted-foreground">{t('users.notGiven')}</span>
          )}
        </dd>
      </div>
    </div>
  )
}

function RentalHistory({ rentals }: { rentals: RentalDto[] }) {
  const { t } = useTranslation()
  const { formatDate, formatPrice } = useFormat()
  const active = rentals.filter((r) => inGroup(r.status, 'active') || inGroup(r.status, 'upcoming'))
  const spent = rentals
    .filter((r) => r.status !== 'Cancelled')
    .reduce((sum, r) => sum + r.totalPrice + r.lateFeeTotal, 0)

  return (
    <Panel title={t('users.rentalsTitle')}>
      <dl className="mb-5 grid grid-cols-3 gap-3 text-center">
        <Stat label={t('users.stats.total')} value={String(rentals.length)} />
        <Stat label={t('users.stats.active')} value={String(active.length)} />
        <Stat label={t('users.stats.spent')} value={formatPrice(spent)} />
      </dl>
      {rentals.length === 0 ? (
        <EmptyState icon={CalendarCheck} title={t('users.noRentals')} className="py-6" />
      ) : (
        <ul className="flex flex-col divide-y">
          {rentals.map((rental) => (
            <li key={rental.id} className="flex items-center gap-3 py-3">
              <RentalThumb src={rental.itemImageUrl} className="size-12" />
              <div className="min-w-0 flex-1">
                <Link
                  to={`/catalogue/${rental.itemId}`}
                  className="block truncate font-medium hover:underline"
                >
                  {rental.itemName}
                </Link>
                <p className="text-xs text-muted-foreground">
                  #{rental.id} ·{' '}
                  {t('catalogue.dateRange', {
                    from: formatDate(rental.startDate),
                    to: formatDate(rental.endDate),
                  })}
                </p>
              </div>
              <div className="flex shrink-0 flex-col items-end gap-1">
                <StatusBadge status={rental.status} />
                <span className="text-sm tabular-nums">
                  {formatPrice(rental.totalPrice + rental.lateFeeTotal)}
                </span>
              </div>
            </li>
          ))}
        </ul>
      )}
    </Panel>
  )
}

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-lg bg-muted px-2 py-3">
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className="mt-0.5 text-lg font-bold tabular-nums">{value}</dd>
    </div>
  )
}
