import type { Picture } from './chatServer'

export enum ServerRoleType {
  Custom = 10,
  Default = 20,
  Admin = 30,
}

const ServerRoleTypeDict: Record<ServerRoleType, string> = {
  10: 'Custom',
  20: 'Default',
  30: 'Admin',
}

export const ServerRoleTypeMapper = (type: ServerRoleType): string => ServerRoleTypeDict[type]

export enum ServerPermissionType {
  Undefined = 0,
  SendMessages = 10,
  // DeleteMessages = 20,
  AddMembers = 30,
  // KickMembers = 40,
  CreateChannels = 50,
  UpdateChannels = 60,
  DeleteChannels = 70,
  CreateRoles = 80,
  ModifyRoles = 90,
  AssignRoles = 100,
  DeleteRoles = 110,
  ManageEmojis = 120,
  ManageStickers = 130,
}

const ServerPermissionTypeDict: Record<ServerPermissionType, string> = {
  0: 'Undefined',
  10: 'Send Messages',
  // 20: 'Delete Messages',
  30: 'Add Members',
  // 40: 'Kick Members',
  50: 'Create Channels',
  60: 'Update Channels',
  70: 'Delete Channels',
  80: 'Create Roles',
  90: 'Modify Roles',
  100: 'Assign Roles',
  110: 'Delete Roles',
  120: 'Manage Emojis',
  130: 'Manage Stickers',
}

export const ServerPermissionTypeMapper = (type: ServerPermissionType): string =>
  ServerPermissionTypeDict[type]

export interface ServerRole {
  id: string
  chatServerId: string
  name: string
  type: ServerRoleType
  createdAt?: string | undefined
  modifiedAt?: string | undefined
}

export interface MemberRole {
  id: string
  serverRoleId: string
  serverMemberId: string
  username?: string | undefined
  profilePicture?: Picture | undefined
  createdAt?: string | undefined
  modifiedAt?: string | undefined
}

export interface RolePermission {
  id: string
  permission: ServerPermissionType
}

export interface CreateRoleRequest {
  name: string
}

export interface UpdateRoleRequest {
  name: string
}

export interface AddMemberToRoleRequest {
  serverMemberId: string
}

export interface RemoveMemberFromRoleRequest {
  serverMemberId: string
}

export interface UpdateRolePermissionsRequest {
  addPermissions: ServerPermissionType[]
  removePermissions: ServerPermissionType[]
}
