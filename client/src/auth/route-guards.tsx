import { Navigate, Outlet, useLocation } from 'react-router'
import { useAuth } from '@/auth/auth-context'
import { authPath, REDIRECT_PARAM, returnPathFrom } from '@/auth/return-path'
import { homePathFor, type Role } from '@/auth/roles'
import { PageLoader } from '@/components/page-loader'
import { ForbiddenPage } from '@/pages/forbidden-page'

interface RequireAuthProps {
  /** Roles allowed to open the child routes. Leave out to allow any signed-in user. */
  roles?: readonly Role[]
}

/**
 * Route guard for signed-in pages. Guests go to the login page and come back after logging in;
 * a signed-in user without one of `roles` sees a "no access" page.
 */
export function RequireAuth({ roles }: RequireAuthProps) {
  const { status, hasRole } = useAuth()
  const location = useLocation()

  if (status === 'loading') {
    return <PageLoader />
  }

  if (status === 'guest') {
    return <Navigate to={authPath(location.pathname + location.search + location.hash)} replace />
  }

  if (roles && !hasRole(...roles)) {
    return <ForbiddenPage />
  }

  return <Outlet />
}

/**
 * Route guard for the login and register pages. Once the user is signed in (including right after
 * a successful login) it sends them on: to the page they came from, or to their role's start page.
 * Right after signing up it goes to the welcome page instead, which offers to fill in personal details.
 */
export function GuestOnly() {
  const { status, user } = useAuth()
  const location = useLocation()

  if (status === 'loading') {
    return <PageLoader />
  }

  if (user) {
    const next = returnPathFrom(location.search)
    // Just signed up: offer to fill in personal details first; the welcome page then goes on.
    if (location.pathname === '/register') {
      const query = next ? `?${new URLSearchParams({ [REDIRECT_PARAM]: next })}` : ''
      return <Navigate to={`/welcome${query}`} replace />
    }
    return <Navigate to={next ?? homePathFor(user.roles)} replace />
  }

  return <Outlet />
}
