import type {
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
    return await post(`chatServers/${serverId}/roles`, request)
  },

  updateServerRole: async function (
    request: UpdateRoleRequest,
    serverId: string,
    roleId: string
  ): Promise<ServerRole> {
    return await put(`chatServers/${serverId}/roles/${roleId}`, request)
  },

  deleteServerRole: async function (serverId: string, roleId: string): Promise<void> {
    return await deleteHTTP(`chatServers/${serverId}/roles/${roleId}`)
  },

  getServerRole: async function (serverId: string, roleId: string): Promise<ServerRole> {
    return await get(`chatServers/${serverId}/roles/${roleId}`)
  },

  getServerRoles: async function (
    pageRequest: PageRequest,
    serverId: string
  ): Promise<PageResult<ServerRole>> {
    return await get(`chatServers/${serverId}/roles`, pageRequest)
  },

  addMemberToRole: async function (
    serverId: string,
    roleId: string,
    memberId: string
  ): Promise<MemberRole> {
    return await put(`chatServers/${serverId}/roles/${roleId}/members/${memberId}`)
  },

  removeMemberFromRole: async function (
    serverId: string,
    roleId: string,
    memberId: string
  ): Promise<void> {
    return await deleteHTTP(`chatServers/${serverId}/roles/${roleId}/members/${memberId}`)
  },

  getMembersInRole: async function (
    serverId: string,
    roleId: string,
    request: PageRequest
  ): Promise<PageResult<MemberRole>> {
    return await get(`chatServers/${serverId}/roles/${roleId}/members`, request)
  },

  getMembersNotInRole: async function (
    serverId: string,
    roleId: string,
    request: PageRequest
  ): Promise<PageResult<MemberRole>> {
    return await get(`chatServers/${serverId}/roles/${roleId}/nonMembers`, request)
  },

  getRolePermissions: async function (
    serverId: string,
    roleId: string
  ): Promise<ServerPermissionType[]> {
    return await get(`chatServers/${serverId}/roles/${roleId}/permissions`)
  },

  updateRolePermissions: async function (
    request: UpdateRolePermissionsRequest,
    serverId: string,
    roleId: string
  ): Promise<RolePermission[]> {
    return await post(`chatServers/${serverId}/roles/${roleId}/permissions`, request)
  },

  getUserPermissions: async function (serverId: string): Promise<ServerPermissionType[]> {
    return await get(`chatServers/${serverId}/permissions`)
  },
}

export default PermissionsService
