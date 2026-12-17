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
  supportSkillCategories?: string[] | null;
  supportCanHandleCrossDepartment?: boolean | null;
}

export interface UserFilter {
  search?: string;
  roleId?: number | null;
  departmentId?: number | null;
  isActive?: boolean | null;
  page?: number;
  pageSize?: number;
}

export interface PagedUsers {
  items: UserListItem[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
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
  skillCategories?: string[] | null;
  canHandleCrossDepartment?: boolean | null;
}

export interface UpdateUserRequest {
  employeeCode: string;
  fullName: string;
  email: string;
  roleId: number;
  departmentId: number | null;
  isActive: boolean;
  maxActiveTickets?: number | null;
  skillCategories?: string[] | null;
  canHandleCrossDepartment?: boolean | null;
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
