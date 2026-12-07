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
    serverId: string,
    roleId: string,
    memberId: string
  ): Promise<void> {
    return await deleteHTTP(`serverRole/${serverId}/role/${roleId}/member/${memberId}`)
  },

  getMembersInRole: async function (
    serverId: string,
    roleId: string,
    request: PageRequest
  ): Promise<PageResult<MemberRole>> {
    return await get(`serverRole/${serverId}/role/${roleId}/members`, request)
  },

  getMembersNotInRole: async function (
    serverId: string,
    roleId: string,
    request: PageRequest
  ): Promise<PageResult<MemberRole>> {
    return await get(`serverRole/${serverId}/role/${roleId}/nonMembers`, request)
  },

  getRolePermissions: async function (
    serverId: string,
    roleId: string
  ): Promise<ServerPermissionType[]> {
    return await get(`serverRole/${serverId}/role/${roleId}/permissions`)
  },

  updateRolePermissions: async function (
    request: UpdateRolePermissionsRequest,
    serverId: string,
    roleId: string
  ): Promise<RolePermission[]> {
    return await post(`serverRole/${serverId}/role/${roleId}/permissions`, request)
  },

  getUserPermissions: async function (serverId: string): Promise<ServerPermissionType[]> {
    return await get(`serverRole/${serverId}/permissions`)
  },
}

export default PermissionsService
