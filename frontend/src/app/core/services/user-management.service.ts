import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import {
  CreateDepartmentRequest,
  CreateUserRequest,
  DepartmentItem,
  PagedUsers,
  RoleOption,
  UpdateDepartmentRequest,
  UpdateUserRequest,
  UserFilter,
  UserListItem
} from '../models/user-management.model';

@Injectable({ providedIn: 'root' })
export class UserManagementService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = environment.apiBaseUrl;

  getRoles(): Observable<ApiResponse<RoleOption[]>> {
    return this.http.get<ApiResponse<RoleOption[]>>(`${this.baseUrl}/roles`);
  }

  getUsers(filter: UserFilter = {}): Observable<ApiResponse<PagedUsers>> {
    let params = new HttpParams();

    if (filter.search?.trim()) {
      params = params.set('search', filter.search.trim());
    }
    if (filter.roleId !== undefined && filter.roleId !== null) {
      params = params.set('roleId', filter.roleId);
    }
    if (filter.departmentId !== undefined && filter.departmentId !== null) {
      params = params.set('departmentId', filter.departmentId);
    }
    if (filter.isActive !== undefined && filter.isActive !== null) {
      params = params.set('isActive', filter.isActive);
    }
    if (filter.page) params = params.set('page', filter.page);
    if (filter.pageSize) params = params.set('pageSize', filter.pageSize);

    return this.http.get<ApiResponse<PagedUsers>>(`${this.baseUrl}/users`, { params });
  }

  createUser(request: CreateUserRequest): Observable<ApiResponse<UserListItem>> {
    return this.http.post<ApiResponse<UserListItem>>(`${this.baseUrl}/users`, request);
  }

  updateUser(id: number, request: UpdateUserRequest): Observable<ApiResponse<UserListItem>> {
    return this.http.put<ApiResponse<UserListItem>>(`${this.baseUrl}/users/${id}`, request);
  }

  updateUserStatus(id: number, isActive: boolean): Observable<ApiResponse<UserListItem>> {
    return this.http.patch<ApiResponse<UserListItem>>(`${this.baseUrl}/users/${id}/status`, { isActive });
  }

  resetPassword(id: number, newPassword: string): Observable<ApiResponse<unknown>> {
    return this.http.post<ApiResponse<unknown>>(`${this.baseUrl}/users/${id}/reset-password`, { newPassword });
  }

  getDepartments(): Observable<ApiResponse<DepartmentItem[]>> {
    return this.http.get<ApiResponse<DepartmentItem[]>>(`${this.baseUrl}/departments`);
  }

  createDepartment(request: CreateDepartmentRequest): Observable<ApiResponse<DepartmentItem>> {
    return this.http.post<ApiResponse<DepartmentItem>>(`${this.baseUrl}/departments`, request);
  }

  updateDepartment(id: number, request: UpdateDepartmentRequest): Observable<ApiResponse<DepartmentItem>> {
    return this.http.put<ApiResponse<DepartmentItem>>(`${this.baseUrl}/departments/${id}`, request);
  }
}
