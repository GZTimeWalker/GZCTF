import { Role } from '@Api'

export const RoleColorMap = new Map<Role, string>([
  [Role.Admin, 'blue'],
  [Role.User, 'green'],
  [Role.Monitor, 'yellow'],
  [Role.Banned, 'red'],
])
