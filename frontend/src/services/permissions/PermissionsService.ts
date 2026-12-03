import type {
  AddMemberToRoleRequest,
  CreateRoleRequest,
  MemberRole,
  PageRequest,
  PageResult,
  RolePermission,
  ServerPermissionType,
  ServerRole,
  UpdateRolePermissionsRequest,
  UpdateRoleRequest,
} from '@/types'
import { deleteHTTP, get, post, put } from '../common/api/ApiService'

const PermissionsService = {
  createServerRole: async function (
    request: CreateRoleRequest,
    serverId: string
  ): Promise<ServerRole> {
    return await post(`serverRole/${serverId}/role`, request)
  },

  updateServerRole: async function (
    request: UpdateRoleRequest,
    serverId: string,
    roleId: string
  ): Promise<ServerRole> {
    return await put(`serverRole/${serverId}/role/${roleId}`, request)
  },

  deleteServerRole: async function (serverId: string, roleId: string): Promise<void> {
    return await deleteHTTP(`serverRole/${serverId}/role/${roleId}`)
  },

  getServerRole: async function (serverId: string, roleId: string): Promise<ServerRole> {
    return await get(`serverRole/${serverId}/role/${roleId}`)
  },

  getServerRoles: async function (
    pageRequest: PageRequest,
    serverId: string
  ): Promise<PageResult<ServerRole>> {
    return await get(`serverRole/${serverId}/roles`, pageRequest)
  },

  addMemberToRole: async function (
    request: AddMemberToRoleRequest,
    serverId: string,
    roleId: string
  ): Promise<MemberRole> {
    return await post(`serverRole/${serverId}/role/${roleId}/member`, request)
  },

  removeMemberFromRole: async function (
    memberId: string,
    serverId: string,
    roleId: string
  ): Promise<void> {
    return await post(`serverRole/${serverId}/role/${roleId}/member/${memberId}`)
  },

  updateRolePermissions: async function (
    request: UpdateRolePermissionsRequest,
    serverId: string,
    roleId: string
  ): Promise<RolePermission[]> {
    return await post(`serverRole/${serverId}/role/${roleId}/permissions`, request)
  },

  getUserPermissions: async function (serverId: string): Promise<ServerPermissionType[]> {
    return await get(`serverRoles/${serverId}/permissions`)
  },
}

export default PermissionsService
