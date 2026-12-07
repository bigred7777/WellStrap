import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/*
 * ABP's role and permission APIs, as listed by the site's Swagger page:
 *   GET     /api/identity/roles/all
 *   POST    /api/identity/roles
 *   PUT     /api/identity/roles/{id}
 *   DELETE  /api/identity/roles/{id}
 *   GET     /api/permission-management/permissions?providerName=R&providerKey={roleName}
 *   PUT     /api/permission-management/permissions?providerName=R&providerKey={roleName}
 */
const rolesBase = '/api/identity/roles'
const permissionsBase = '/api/permission-management/permissions'

export interface Role {
  id: string
  name: string
  /** Given to every new user automatically. */
  isDefault: boolean
  /** Built in. It cannot be renamed or deleted. */
  isStatic: boolean
  isPublic: boolean
  concurrencyStamp: string
}

export interface SaveRoleInput {
  id?: string
  name: string
  isDefault: boolean
  isPublic: boolean
  concurrencyStamp?: string
}

export interface Permission {
  name: string
  displayName: string
  /** The permission this one sits under, or null at the top level of its group. */
  parentName: string | null
  isGranted: boolean
}

export interface PermissionGroup {
  name: string
  displayName: string
  permissions: Permission[]
}

const rolesKey = ['roles'] as const

export function useRoles() {
  return useQuery({
    queryKey: rolesKey,
    queryFn: async () => (await apiFetch<{ items: Role[] }>(`${rolesBase}/all`)).items,
  })
}

export function useSaveRole() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, ...input }: SaveRoleInput) =>
      id
        ? apiFetch<Role>(`${rolesBase}/${id}`, { method: 'PUT', body: input })
        : apiFetch<Role>(rolesBase, { method: 'POST', body: input }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: rolesKey }),
  })
}

export function useDeleteRole() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => apiFetch(`${rolesBase}/${id}`, { method: 'DELETE' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: rolesKey }),
  })
}

/** "R" is ABP's name for permissions granted to a role. */
function rolePermissionsUrl(roleName: string) {
  return `${permissionsBase}?${new URLSearchParams({ providerName: 'R', providerKey: roleName })}`
}

export function useRolePermissions(roleName: string) {
  return useQuery({
    queryKey: ['role-permissions', roleName],
    queryFn: async () => (await apiFetch<{ groups: PermissionGroup[] }>(rolePermissionsUrl(roleName))).groups,
    // Always read fresh, so the dialog never starts from out-of-date grants.
    staleTime: 0,
    gcTime: 0,
  })
}

export function useSaveRolePermissions(roleName: string) {
  return useMutation({
    mutationFn: (permissions: { name: string; isGranted: boolean }[]) =>
      apiFetch(rolePermissionsUrl(roleName), { method: 'PUT', body: { permissions } }),
  })
}
