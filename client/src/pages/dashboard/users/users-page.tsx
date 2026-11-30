import { ChevronRight, Search, TriangleAlert, Users } from 'lucide-react'
import { useId } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useSearchParams } from 'react-router'
import { apiErrorMessage } from '@/api/error-message'
import { useGetApiUsers } from '@/api/generated/users/users'
import type { UserSummaryDto } from '@/api/generated/model'
import { Role } from '@/auth/roles'
import { Pagination } from '@/components/pagination'
import { Badge } from '@/components/ui/badge'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import { useDebouncedInput } from '@/hooks/use-debounced-input'
import { useFormat } from '@/i18n/format'
import { initialsOf } from '@/lib/initials'
import { EmptyState, LoadError, PillTabs } from '@/pages/dashboard/dashboard-ui'

const PAGE_SIZE = 20

type RoleTab = 'all' | Role

/**
 * Every account, for staff: search by name, email or phone, filter by role, and open one to see
 * their contact details and rentals. The search, role and page live in the URL.
 */
export function UsersPage() {
  const { t } = useTranslation()
  const [params, setParams] = useSearchParams()
  const search = params.get('search') ?? ''
  const roleParam = params.get('role')
  const role: RoleTab = (Object.values(Role) as string[]).includes(roleParam ?? '')
    ? (roleParam as Role)
    : 'all'
  const page = Math.max(1, Number(params.get('page')) || 1)

  function update(changes: Record<string, string | undefined>, replace = false) {
    const next = new URLSearchParams(params)
    for (const [key, value] of Object.entries(changes)) {
      if (value) next.set(key, value)
      else next.delete(key)
    }
    // A new search or filter starts on the first page.
    if (!('page' in changes)) next.delete('page')
    setParams(next, { replace })
  }

  const list = useGetApiUsers({
    Search: search || undefined,
    Role: role === 'all' ? undefined : role,
    Page: page,
    PageSize: PAGE_SIZE,
  })

  const tabs: { key: RoleTab; label: string }[] = [
    { key: 'all', label: t('users.roles.all') },
    { key: Role.Customer, label: t('users.roles.Customer') },
    { key: Role.Staff, label: t('users.roles.Staff') },
    { key: Role.Admin, label: t('users.roles.Admin') },
  ]

  let content
  if (list.isPending) {
    content = (
      <div className="flex flex-col gap-2">
        {Array.from({ length: 6 }, (_, i) => (
          <Skeleton key={i} className="h-16 rounded-xl" />
        ))}
      </div>
    )
  } else if (list.isError) {
    content = (
      <LoadError message={apiErrorMessage(list.error)} onRetry={() => void list.refetch()} />
    )
  } else if (list.data.items.length === 0) {
    content = (
      <div className="rounded-xl border bg-card">
        <EmptyState
          icon={Users}
          title={t('users.empty')}
          text={search ? t('users.emptySearch') : undefined}
        />
      </div>
    )
  } else {
    const data = list.data
    content = (
      <>
        <ul className="flex flex-col divide-y rounded-xl border bg-card text-card-foreground">
          {data.items.map((user) => (
            <UserRow key={user.id} user={user} />
          ))}
        </ul>
        <Pagination
          className="mt-5"
          page={data.page}
          pageCount={Math.max(1, Math.ceil(data.totalCount / data.pageSize))}
          onPageChange={(next) => update({ page: String(next) })}
          summary={t('users.summary', {
            from: (data.page - 1) * data.pageSize + 1,
            to: (data.page - 1) * data.pageSize + data.items.length,
            count: data.totalCount,
          })}
        />
      </>
    )
  }

  return (
    <div className="flex flex-col gap-5">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <UserSearch search={search} onSearch={(value) => update({ search: value }, true)} />
        <PillTabs
          tabs={tabs}
          active={role}
          onChange={(key) => update({ role: key === 'all' ? undefined : key })}
          label={t('users.roles.label')}
        />
      </div>
      {content}
    </div>
  )
}

function UserSearch({ search, onSearch }: { search: string; onSearch: (value: string) => void }) {
  const { t } = useTranslation()
  const id = useId()
  const { text, onChange, flush } = useDebouncedInput(search, onSearch)

  return (
    <div className="relative w-full sm:max-w-sm">
      <label htmlFor={id} className="sr-only">
        {t('users.search')}
      </label>
      <Input
        id={id}
        type="search"
        value={text}
        maxLength={100}
        placeholder={t('users.searchPlaceholder')}
        onChange={(event) => onChange(event.target.value)}
        onKeyDown={(event) => {
          if (event.key === 'Enter') flush()
        }}
        className="h-9 bg-background pl-9"
      />
      <Search
        className="pointer-events-none absolute top-2.5 left-3 size-4 text-muted-foreground"
        aria-hidden
      />
    </div>
  )
}

function UserRow({ user }: { user: UserSummaryDto }) {
  const { t } = useTranslation()
  const { formatDate } = useFormat()
  const customer = user.roles.includes(Role.Customer)

  return (
    <li>
      <Link
        to={`/dashboard/users/${user.id}`}
        className="flex items-center gap-4 px-4 py-3 outline-none hover:bg-muted/50 focus-visible:bg-muted/50 sm:px-5"
      >
        <span
          className="flex size-10 shrink-0 items-center justify-center rounded-full bg-muted text-sm font-semibold"
          aria-hidden
        >
          {initialsOf(user.fullName)}
        </span>
        <div className="min-w-0 flex-1">
          <p className="flex flex-wrap items-center gap-2 font-medium">
            <span className="truncate">{user.fullName}</span>
            {user.roles
              .filter((r) => r !== Role.Customer)
              .map((r) => (
                <Badge key={r} tone="neutral">
                  {t(`roles.${r as Role}`)}
                </Badge>
              ))}
          </p>
          <p className="truncate text-sm text-muted-foreground">
            {user.email}
            {user.phoneNumber && ` · ${user.phoneNumber}`}
          </p>
        </div>
        <div className="hidden shrink-0 flex-col items-end gap-1 text-sm sm:flex">
          {customer && (
            <span className="tabular-nums">
              {t('users.rentals', { count: user.rentalCount })}
              {user.activeRentalCount > 0 && (
                <span className="text-muted-foreground">
                  {' '}
                  · {t('users.active', { count: user.activeRentalCount })}
                </span>
              )}
            </span>
          )}
          {customer && !user.hasDetails ? (
            <span className="flex items-center gap-1 text-xs text-destructive">
              <TriangleAlert className="size-3.5" aria-hidden />
              {t('users.noDetails')}
            </span>
          ) : (
            <span className="text-xs text-muted-foreground">
              {t('users.joined', { date: formatDate(user.createdAt) })}
            </span>
          )}
        </div>
        <ChevronRight className="size-4 shrink-0 text-muted-foreground" aria-hidden />
      </Link>
    </li>
  )
}
