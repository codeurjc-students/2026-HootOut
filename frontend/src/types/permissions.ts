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
  DeleteMessages = 20,
  AddMembers = 30,
  KickMembers = 40,
  CreateChannels = 50,
  UpdateChannels = 60,
  DeleteChannels = 70,
  AddRoles = 80,
  ModifyRoles = 90,
  AssignRoles = 100,
  DeleteRoles = 110,
}

const ServerPermissionTypeDict: Record<ServerPermissionType, string> = {
  0: 'Undefined',
  10: 'SendMessages',
  20: 'DeleteMessages',
  30: 'AddMembers',
  40: 'KickMembers',
  50: 'CreateChannels',
  60: 'UpdateChannels',
  70: 'DeleteChannels',
  80: 'AddRoles',
  90: 'ModifyRoles',
  100: 'AssignRoles',
  110: 'DeleteRoles',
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
