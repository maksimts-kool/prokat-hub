import { CalendarCheck, ShieldCheck, UserPen } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { Link, Navigate, useLocation, useNavigate } from 'react-router'
import { toast } from 'sonner'
import { useAuth } from '@/auth/auth-context'
import { returnPathFrom } from '@/auth/return-path'
import { homePathFor } from '@/auth/roles'
import { UserDetailsForm } from '@/components/account/user-details-form'
import { AuthCard } from '@/components/auth-card'

/**
 * Shown once, right after signing up: the new customer can fill in their personal details now or
 * skip. Skipping is fine; booking asks for the details later. Both go on to `?redirect=` or home.
 */
export function WelcomePage() {
  const { t } = useTranslation()
  const { user } = useAuth()
  const location = useLocation()
  const navigate = useNavigate()

  if (!user) return null
  const next = returnPathFrom(location.search) ?? homePathFor(user.roles)
  // Nothing to ask (e.g. the page was opened again later).
  if (user.hasDetails) return <Navigate to={next} replace />

  return (
    <AuthCard
      title={t('welcome.title', { name: user.fullName.split(' ')[0] })}
      description={t('welcome.description')}
      formTitle={t('welcome.formTitle')}
      formText={t('welcome.formText')}
      footer={t('welcome.later')}
      aside={{
        title: t('welcome.aside.title'),
        perks: [
          {
            icon: CalendarCheck,
            title: t('welcome.aside.book'),
            text: t('welcome.aside.bookText'),
          },
          { icon: UserPen, title: t('welcome.aside.once'), text: t('welcome.aside.onceText') },
          { icon: ShieldCheck, title: t('welcome.aside.safe'), text: t('welcome.aside.safeText') },
        ],
      }}
    >
      <UserDetailsForm
        inputSize="lg"
        submitLabel={t('welcome.save')}
        onSaved={() => {
          toast.success(t('details.saved'))
          void navigate(next, { replace: true })
        }}
        secondary={
          <Link
            to={next}
            replace
            className="inline-flex h-12 items-center justify-center rounded-xl px-5 text-base font-medium text-muted-foreground hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:outline-none"
          >
            {t('welcome.skip')}
          </Link>
        }
      />
    </AuthCard>
  )
}
