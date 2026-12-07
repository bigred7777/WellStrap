import { useAppConfig } from '@/lib/api/appConfig'

export function Home() {
  const { data: config } = useAppConfig()

  return (
    <div>
      <h1 className="text-2xl font-semibold">Welcome{config?.currentUser.userName ? `, ${config.currentUser.userName}` : ''}</h1>
      <p className="mt-2 text-slate-600">
        {config?.currentTenant.isAvailable
          ? 'Use the navigation above to manage your organization.'
          : 'You are on the host side. Use the navigation above to manage tenants.'}
      </p>
    </div>
  )
}
