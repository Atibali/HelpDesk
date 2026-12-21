import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import {
  AssignmentQueueOverview,
  QueueProcessResult,
  SupportAssignedTicket,
  SupportCapacitySummary,
  SupportDashboard,
  SupportMemberStatus,
  SupportOverview,
  UpdateSupportMemberConfigRequest,
  UpdateSupportSettingsRequest
} from '../models/support.model';
import { TicketCategory } from '../models/ticket.model';
import { AuthService } from './auth.service';
import { DASHBOARD_CACHE_TTL_MS, ResponseCacheService, userCacheScope } from './response-cache.service';

@Injectable({ providedIn: 'root' })
export class SupportService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly responseCache = inject(ResponseCacheService);
  private readonly supportUrl = `${environment.apiBaseUrl}/support`;

  getOverview(): Observable<ApiResponse<SupportOverview>> {
    return this.http.get<ApiResponse<SupportOverview>>(this.supportUrl);
  }

  getEligible(category?: TicketCategory, departmentId?: number): Observable<ApiResponse<SupportMemberStatus[]>> {
    let params = new HttpParams();
    if (category) {
      params = params.set('category', category);
    }
    if (departmentId !== undefined && departmentId !== null) {
      params = params.set('departmentId', departmentId);
    }
    return this.http.get<ApiResponse<SupportMemberStatus[]>>(`${this.supportUrl}/eligible`, { params });
  }

  getMyStatus(): Observable<ApiResponse<SupportMemberStatus>> {
    return this.http.get<ApiResponse<SupportMemberStatus>>(`${this.supportUrl}/me`);
  }

  getMyDashboard(
    page = 1,
    pageSize = 10,
    status?: string,
    activeOnly = false,
    search = ''
  ): Observable<ApiResponse<SupportDashboard>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (status) {
      params = params.set('status', status);
    }
    if (activeOnly) {
      params = params.set('activeOnly', true);
    }
    if (search.trim()) {
      params = params.set('search', search.trim());
    }
    const scope = userCacheScope(this.auth.currentUser());
    const key = `dashboard:support:${scope}:${page}:${pageSize}:${status ?? ''}:${activeOnly}:${search.trim().toLowerCase()}`;
    return this.responseCache.getOrCreate(key, DASHBOARD_CACHE_TTL_MS, () =>
      this.http.get<ApiResponse<SupportDashboard>>(`${this.supportUrl}/dashboard`, { params })
    );
  }

  getMyAssignedTickets(): Observable<ApiResponse<SupportAssignedTicket[]>> {
    return this.http.get<ApiResponse<SupportAssignedTicket[]>>(`${this.supportUrl}/assigned-tickets`);
  }

  updateMyAvailability(isAvailable: boolean): Observable<ApiResponse<SupportMemberStatus>> {
    return this.http.patch<ApiResponse<SupportMemberStatus>>(`${this.supportUrl}/me/availability`, {
      isAvailable
    }).pipe(tap((response) => response.success && this.invalidateDashboards()));
  }

  updateMemberConfig(
    userId: number,
    request: UpdateSupportMemberConfigRequest
  ): Observable<ApiResponse<SupportMemberStatus>> {
    return this.http.put<ApiResponse<SupportMemberStatus>>(
      `${this.supportUrl}/members/${userId}`,
      request
    ).pipe(tap((response) => response.success && this.invalidateDashboards()));
  }

  updateCapacitySettings(
    request: UpdateSupportSettingsRequest
  ): Observable<ApiResponse<SupportCapacitySummary>> {
    return this.http.put<ApiResponse<SupportCapacitySummary>>(`${this.supportUrl}/settings`, request).pipe(
      tap((response) => response.success && this.invalidateDashboards())
    );
  }

  getQueueOverview(
    queuedPage = 1,
    queuedPageSize = 10,
    recentLogsPage = 1,
    recentLogsPageSize = 10,
    includeRecentLogs = true
  ): Observable<ApiResponse<AssignmentQueueOverview>> {
    const params = new HttpParams()
      .set('queuedPage', queuedPage)
      .set('queuedPageSize', queuedPageSize)
      .set('recentLogsPage', recentLogsPage)
      .set('recentLogsPageSize', recentLogsPageSize)
      .set('includeRecentLogs', includeRecentLogs);
    return this.http.get<ApiResponse<AssignmentQueueOverview>>(`${this.supportUrl}/queue`, { params });
  }

  processQueue(): Observable<ApiResponse<QueueProcessResult>> {
    return this.http.post<ApiResponse<QueueProcessResult>>(`${this.supportUrl}/queue/process`, {}).pipe(
      tap((response) => response.success && this.invalidateDashboards())
    );
  }

  private invalidateDashboards(): void {
    this.responseCache.invalidate('dashboard:admin', 'dashboard:support', 'dashboard:reporting');
  }
}
