import { createRootRoute, createRoute, createRouter, Outlet } from '@tanstack/react-router'
import { AppLayout } from '@/components/layout/AppLayout'
import { RolesPage } from '@/features/roles/RolesPage'
import { BatteriesPage } from '@/features/setup/BatteriesPage'
import { LeasesPage } from '@/features/setup/LeasesPage'
import { ListsPage } from '@/features/setup/ListsPage'
import { OperatorsPage } from '@/features/setup/OperatorsPage'
import { SetupLayout } from '@/features/setup/SetupLayout'
import { TenantsPage } from '@/features/tenants/TenantsPage'
import { UsersPage } from '@/features/users/UsersPage'
import { RequireAuth } from '@/lib/auth/RequireAuth'
import { AuthCallback } from './AuthCallback'
import { Home } from './Home'

const rootRoute = createRootRoute({ component: Outlet })

// The sign-in callback sits outside the signed-in area: the user is not signed in yet when it loads.
const authCallbackRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/auth/callback',
  component: AuthCallback,
})

const signedInRoute = createRoute({
  getParentRoute: () => rootRoute,
  id: 'signed-in',
  component: () => (
    <RequireAuth>
      <AppLayout />
    </RequireAuth>
  ),
})

const homeRoute = createRoute({ getParentRoute: () => signedInRoute, path: '/', component: Home })

const tenantsRoute = createRoute({
  getParentRoute: () => signedInRoute,
  path: '/tenants',
  component: TenantsPage,
})

const usersRoute = createRoute({
  getParentRoute: () => signedInRoute,
  path: '/users',
  component: UsersPage,
})

const rolesRoute = createRoute({
  getParentRoute: () => signedInRoute,
  path: '/roles',
  component: RolesPage,
})

const setupRoute = createRoute({ getParentRoute: () => signedInRoute, id: 'setup', component: SetupLayout })
const operatorsRoute = createRoute({ getParentRoute: () => setupRoute, path: '/setup/operators', component: OperatorsPage })
const leasesRoute = createRoute({ getParentRoute: () => setupRoute, path: '/setup/leases', component: LeasesPage })
const batteriesRoute = createRoute({ getParentRoute: () => setupRoute, path: '/setup/batteries', component: BatteriesPage })
const listsRoute = createRoute({ getParentRoute: () => setupRoute, path: '/setup/lists', component: ListsPage })

const setupRoutes = [operatorsRoute, leasesRoute, batteriesRoute, listsRoute]

const routeTree = rootRoute.addChildren([
  authCallbackRoute,
  signedInRoute.addChildren([homeRoute, tenantsRoute, usersRoute, rolesRoute, setupRoute.addChildren(setupRoutes)]),
])

export const router = createRouter({ routeTree, basepath: '/app' })

declare module '@tanstack/react-router' {
  interface Register {
    router: typeof router
  }
}
