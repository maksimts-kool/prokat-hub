import { CircleCheck, Info } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { useLocation, useNavigate } from 'react-router'
import { toast } from 'sonner'
import { useAuth } from '@/auth/auth-context'
import { returnPathFrom } from '@/auth/return-path'
import { pageRoles } from '@/auth/roles'
import { UserDetailsForm } from '@/components/account/user-details-form'
import { Panel } from '@/pages/dashboard/dashboard-ui'

/**
 * The signed-in user's personal details. Booking sends customers here (with `?redirect=`) when
 * details are missing; after saving they go back to what they were booking.
 */
export function ProfilePage() {
  const { t } = useTranslation()
  const { user, hasRole } = useAuth()
  const location = useLocation()
  const navigate = useNavigate()
  const returnTo = returnPathFrom(location.search)
  const customer = hasRole(...pageRoles.rentals)

  if (!user) return null

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      {customer && !user.hasDetails && (
        <div
          role="status"
          className="flex items-start gap-3 rounded-xl border border-primary/30 bg-primary/5 p-4 text-sm"
        >
          <Info
            className="mt-0.5 size-5 shrink-0 text-primary dark:text-accent-foreground"
            aria-hidden
          />
          <div>
            <p className="font-semibold">{t('details.missingTitle')}</p>
            <p className="text-muted-foreground">{t('details.missingText')}</p>
          </div>
        </div>
      )}
      {customer && user.hasDetails && (
        <p className="flex items-center gap-2 text-sm text-success-strong dark:text-success">
          <CircleCheck className="size-4" aria-hidden />
          {t('details.complete')}
        </p>
      )}

      <Panel title={t('details.title')}>
        <p className="-mt-2 mb-5 text-sm text-muted-foreground">{t('details.privacy')}</p>
        <UserDetailsForm
          submitLabel={returnTo ? t('details.saveAndContinue') : t('details.save')}
          onSaved={() => {
            toast.success(t('details.saved'))
            if (returnTo) void navigate(returnTo)
          }}
        />
      </Panel>
    </div>
  )
}
