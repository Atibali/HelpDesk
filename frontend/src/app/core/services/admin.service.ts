import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  AdminDashboard,
  SecurityEventsQuery,
  SecurityMonitoringSummary,
  SystemConfig,
  UpdateSystemConfigRequest
} from '../models/admin.model';
import { ApiResponse } from '../models/api-response.model';
import { AuthService } from './auth.service';
import { DASHBOARD_CACHE_GROUPS, DASHBOARD_CACHE_TTL_MS, ResponseCacheService, userCacheScope } from './response-cache.service';

@Injectable({ providedIn: 'root' })
export class AdminService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly responseCache = inject(ResponseCacheService);
  private readonly adminUrl = `${environment.apiBaseUrl}/admin`;

  getDashboard(): Observable<ApiResponse<AdminDashboard>> {
    const scope = userCacheScope(this.auth.currentUser());
    return this.responseCache.getOrCreate(`dashboard:admin:${scope}`, DASHBOARD_CACHE_TTL_MS, () =>
      this.http.get<ApiResponse<AdminDashboard>>(`${this.adminUrl}/dashboard`)
    );
  }

  getSecurityEvents(query: SecurityEventsQuery = {}): Observable<ApiResponse<SecurityMonitoringSummary>> {
    let params = new HttpParams();
    if (query.page) params = params.set('page', query.page);
    if (query.pageSize) params = params.set('pageSize', query.pageSize);
    if (query.eventType?.trim()) params = params.set('eventType', query.eventType.trim());
    if (query.severity?.trim()) params = params.set('severity', query.severity.trim());
    if (query.search?.trim()) params = params.set('search', query.search.trim());

    return this.http.get<ApiResponse<SecurityMonitoringSummary>>(`${this.adminUrl}/security-events`, { params });
  }

  getSettings(): Observable<ApiResponse<SystemConfig>> {
    return this.http.get<ApiResponse<SystemConfig>>(`${this.adminUrl}/settings`);
  }

  updateSettings(request: UpdateSystemConfigRequest): Observable<ApiResponse<SystemConfig>> {
    return this.http.put<ApiResponse<SystemConfig>>(`${this.adminUrl}/settings`, request).pipe(
      tap((response) => {
        if (response.success) this.responseCache.invalidate(...DASHBOARD_CACHE_GROUPS);
      })
    );
  }
}
