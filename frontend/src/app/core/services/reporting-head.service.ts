import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { PagedReportingHeadTickets, ReportingHeadDashboard } from '../models/reporting-head.model';
import { AuthService } from './auth.service';
import { DASHBOARD_CACHE_TTL_MS, ResponseCacheService, userCacheScope } from './response-cache.service';

@Injectable({ providedIn: 'root' })
export class ReportingHeadService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly responseCache = inject(ResponseCacheService);
  private readonly baseUrl = `${environment.apiBaseUrl}/reporting-head`;

  getDashboard(departmentId?: number): Observable<ApiResponse<ReportingHeadDashboard>> {
    let params = new HttpParams();
    if (departmentId !== undefined && departmentId !== null) {
      params = params.set('departmentId', departmentId);
    }
    const scope = userCacheScope(this.auth.currentUser());
    return this.responseCache.getOrCreate(
      `dashboard:reporting:${scope}:requested-department:${departmentId ?? 'default'}`,
      DASHBOARD_CACHE_TTL_MS,
      () => this.http.get<ApiResponse<ReportingHeadDashboard>>(`${this.baseUrl}/dashboard`, { params })
    );
  }

  getDepartmentTickets(filters: {
    reviewStatus?: string;
    status?: string;
    search?: string;
    departmentId?: number;
    page?: number;
    pageSize?: number;
  } = {}): Observable<ApiResponse<PagedReportingHeadTickets>> {
    let params = new HttpParams();
    if (filters.reviewStatus) params = params.set('reviewStatus', filters.reviewStatus);
    if (filters.status) params = params.set('status', filters.status);
    if (filters.search?.trim()) params = params.set('search', filters.search.trim());
    if (filters.departmentId !== undefined && filters.departmentId !== null) {
      params = params.set('departmentId', filters.departmentId);
    }
    if (filters.page) params = params.set('page', filters.page);
    if (filters.pageSize) params = params.set('pageSize', filters.pageSize);
    return this.http.get<ApiResponse<PagedReportingHeadTickets>>(`${this.baseUrl}/tickets`, { params });
  }
}
