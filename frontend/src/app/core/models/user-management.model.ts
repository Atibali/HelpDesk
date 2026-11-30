export interface RoleOption {
  id: number;
  name: string;
  description: string;
}

export interface DepartmentItem {
  id: number;
  code: string;
  name: string;
  description: string | null;
  reportingHeadId: number | null;
  reportingHeadName: string | null;
  isActive: boolean;
  memberCount: number;
}

export interface UserListItem {
  id: number;
  employeeCode: string;
  fullName: string;
  email: string;
  roleId: number;
  roleName: string;
  departmentId: number | null;
  departmentName: string | null;
  isActive: boolean;
  lastLoginAtUtc: string | null;
  createdAtUtc: string;
  supportMaxActiveTickets: number | null;
  supportIsAvailable: boolean | null;
}

export interface UserFilter {
  search?: string;
  roleId?: number | null;
  departmentId?: number | null;
  isActive?: boolean | null;
}

export interface CreateUserRequest {
  employeeCode: string;
  fullName: string;
  email: string;
  password: string;
  roleId: number;
  departmentId: number | null;
  isActive: boolean;
  maxActiveTickets?: number | null;
}

export interface UpdateUserRequest {
  employeeCode: string;
  fullName: string;
  email: string;
  roleId: number;
  departmentId: number | null;
  isActive: boolean;
  maxActiveTickets?: number | null;
}

export interface CreateDepartmentRequest {
  code: string;
  name: string;
  description: string | null;
  reportingHeadId: number | null;
  isActive: boolean;
}

export interface UpdateDepartmentRequest {
  code: string;
  name: string;
  description: string | null;
  reportingHeadId: number | null;
  isActive: boolean;
}
