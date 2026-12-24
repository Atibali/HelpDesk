import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse, SystemHealth, SystemLiveness } from '../models/api-response.model';

@Injectable({ providedIn: 'root' })
export class HealthService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = environment.apiBaseUrl;

  getSystemHealth(): Observable<ApiResponse<SystemHealth>> {
    return this.http.get<ApiResponse<SystemHealth>>(`${this.baseUrl}/health`);
  }

  getLiveness(): Observable<ApiResponse<SystemLiveness>> {
    return this.http.get<ApiResponse<SystemLiveness>>(`${this.baseUrl}/health/live`);
  }

  getReadiness(): Observable<ApiResponse<SystemHealth>> {
    return this.http.get<ApiResponse<SystemHealth>>(`${this.baseUrl}/health/ready`);
  }
}
