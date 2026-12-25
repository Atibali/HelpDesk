export type UserRole = 'Employee' | 'SupportTeam' | 'ReportingHead' | 'Admin';

export interface LoginRequest {
  email: string;
  password: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  confirmNewPassword: string;
}

export interface AuthUser {
  id: number;
  employeeCode: string;
  fullName: string;
  email: string;
  role: UserRole | string;
  departmentId: number | null;
  departmentName: string | null;
  lastLoginAtUtc: string | null;
}

export interface LoginResponse {
  user: AuthUser;
}

export interface AuthSession {
  user: AuthUser;
}
