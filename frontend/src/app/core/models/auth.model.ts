export type UserRole = 'Employee' | 'SupportTeam' | 'ReportingHead' | 'Admin';

export interface LoginRequest {
  email: string;
  password: string;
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
  accessToken: string;
  expiresAtUtc: string;
  user: AuthUser;
}

export interface AuthSession {
  accessToken: string;
  expiresAtUtc: string;
  user: AuthUser;
}
