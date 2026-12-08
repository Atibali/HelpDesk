import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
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

@Injectable({ providedIn: 'root' })
export class SupportService {
  private readonly http = inject(HttpClient);
  private readonly supportUrl = `${environment.apiBaseUrl}/support`;

  getOverview(): Observable<ApiResponse<SupportOverview>> {
    return this.http.get<ApiResponse<SupportOverview>>(this.supportUrl);
  }

  getEligible(category?: TicketCategory): Observable<ApiResponse<SupportMemberStatus[]>> {
    let params = new HttpParams();
    if (category) {
      params = params.set('category', category);
    }
    return this.http.get<ApiResponse<SupportMemberStatus[]>>(`${this.supportUrl}/eligible`, { params });
  }

  getMyStatus(): Observable<ApiResponse<SupportMemberStatus>> {
    return this.http.get<ApiResponse<SupportMemberStatus>>(`${this.supportUrl}/me`);
  }

  getMyDashboard(): Observable<ApiResponse<SupportDashboard>> {
    return this.http.get<ApiResponse<SupportDashboard>>(`${this.supportUrl}/dashboard`);
  }

  getMyAssignedTickets(): Observable<ApiResponse<SupportAssignedTicket[]>> {
    return this.http.get<ApiResponse<SupportAssignedTicket[]>>(`${this.supportUrl}/assigned-tickets`);
  }

  updateMyAvailability(isAvailable: boolean): Observable<ApiResponse<SupportMemberStatus>> {
    return this.http.patch<ApiResponse<SupportMemberStatus>>(`${this.supportUrl}/me/availability`, {
      isAvailable
    });
  }

  updateMemberConfig(
    userId: number,
    request: UpdateSupportMemberConfigRequest
  ): Observable<ApiResponse<SupportMemberStatus>> {
    return this.http.put<ApiResponse<SupportMemberStatus>>(
      `${this.supportUrl}/members/${userId}`,
      request
    );
  }

  updateCapacitySettings(
    request: UpdateSupportSettingsRequest
  ): Observable<ApiResponse<SupportCapacitySummary>> {
    return this.http.put<ApiResponse<SupportCapacitySummary>>(`${this.supportUrl}/settings`, request);
  }

  getQueueOverview(): Observable<ApiResponse<AssignmentQueueOverview>> {
    return this.http.get<ApiResponse<AssignmentQueueOverview>>(`${this.supportUrl}/queue`);
  }

  processQueue(): Observable<ApiResponse<QueueProcessResult>> {
    return this.http.post<ApiResponse<QueueProcessResult>>(`${this.supportUrl}/queue/process`, {});
  }
}
