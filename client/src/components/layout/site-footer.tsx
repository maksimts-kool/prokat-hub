import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { Logo } from '@/components/logo'

const year = new Date().getFullYear()

/** The dark full-width footer: logo and tagline on the left, copyright on the right. */
export function SiteFooter() {
  const { t } = useTranslation()

  return (
    <footer className="bg-band text-band-foreground">
      <div className="container-page flex flex-col gap-4 py-8 sm:flex-row sm:items-center sm:justify-between">
        <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:gap-5">
          <Link
            to="/"
            className="inline-flex self-start rounded-sm outline-none focus-visible:ring-3 focus-visible:ring-band-accent sm:self-auto"
          >
            <Logo variant="light" className="h-8" />
          </Link>
          <p className="text-sm text-band-muted">{t('layout.tagline')}</p>
        </div>
        <p className="text-xs text-band-muted">{t('layout.copyright', { year })}</p>
      </div>
    </footer>
  )
}
