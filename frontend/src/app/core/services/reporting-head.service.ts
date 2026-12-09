import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { ReportingHeadDashboard, ReportingHeadTicket } from '../models/reporting-head.model';

@Injectable({ providedIn: 'root' })
export class ReportingHeadService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/reporting-head`;

  getDashboard(departmentId?: number): Observable<ApiResponse<ReportingHeadDashboard>> {
    let params = new HttpParams();
    if (departmentId !== undefined && departmentId !== null) {
      params = params.set('departmentId', departmentId);
    }
    return this.http.get<ApiResponse<ReportingHeadDashboard>>(`${this.baseUrl}/dashboard`, { params });
  }

  getDepartmentTickets(filters: {
    reviewStatus?: string;
    status?: string;
    search?: string;
    departmentId?: number;
  } = {}): Observable<ApiResponse<ReportingHeadTicket[]>> {
    let params = new HttpParams();
    if (filters.reviewStatus) params = params.set('reviewStatus', filters.reviewStatus);
    if (filters.status) params = params.set('status', filters.status);
    if (filters.search?.trim()) params = params.set('search', filters.search.trim());
    if (filters.departmentId !== undefined && filters.departmentId !== null) {
      params = params.set('departmentId', filters.departmentId);
    }
    return this.http.get<ApiResponse<ReportingHeadTicket[]>>(`${this.baseUrl}/tickets`, { params });
  }
}
