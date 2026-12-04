import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import {
  CreateTicketRequest,
  CreateTicketResponse,
  PagedResult,
  TicketAttachment,
  TicketDetail,
  TicketFilter,
  TicketListItem
} from '../models/ticket.model';

@Injectable({
  providedIn: 'root'
})
export class TicketService {
  private readonly http = inject(HttpClient);
  private readonly ticketsUrl = `${environment.apiBaseUrl}/tickets`;

  getTickets(filter: TicketFilter = {}): Observable<ApiResponse<PagedResult<TicketListItem>>> {
    let params = new HttpParams();

    if (filter.search?.trim()) {
      params = params.set('search', filter.search.trim());
    }
    if (filter.status) {
      params = params.set('status', filter.status);
    }
    if (filter.category) {
      params = params.set('category', filter.category);
    }
    if (filter.priority) {
      params = params.set('priority', filter.priority);
    }
    if (filter.departmentId !== undefined && filter.departmentId !== null) {
      params = params.set('departmentId', filter.departmentId);
    }
    if (filter.sortBy) {
      params = params.set('sortBy', filter.sortBy);
    }
    if (filter.sortDir) {
      params = params.set('sortDir', filter.sortDir);
    }
    if (filter.page) {
      params = params.set('page', filter.page);
    }
    if (filter.pageSize) {
      params = params.set('pageSize', filter.pageSize);
    }

    return this.http.get<ApiResponse<PagedResult<TicketListItem>>>(this.ticketsUrl, { params });
  }

  getTicketById(ticketId: number): Observable<ApiResponse<TicketDetail>> {
    return this.http.get<ApiResponse<TicketDetail>>(`${this.ticketsUrl}/${ticketId}`);
  }

  createTicket(request: CreateTicketRequest): Observable<ApiResponse<CreateTicketResponse>> {
    return this.http.post<ApiResponse<CreateTicketResponse>>(this.ticketsUrl, request);
  }

  getAttachments(ticketId: number): Observable<ApiResponse<TicketAttachment[]>> {
    return this.http.get<ApiResponse<TicketAttachment[]>>(`${this.ticketsUrl}/${ticketId}/attachments`);
  }

  uploadAttachments(ticketId: number, files: File[]): Observable<ApiResponse<TicketAttachment[]>> {
    const formData = new FormData();
    for (const file of files) {
      formData.append('files', file, file.name);
    }

    return this.http.post<ApiResponse<TicketAttachment[]>>(
      `${this.ticketsUrl}/${ticketId}/attachments`,
      formData
    );
  }

  downloadAttachment(ticketId: number, attachmentId: number): Observable<Blob> {
    return this.http.get(`${this.ticketsUrl}/${ticketId}/attachments/${attachmentId}/download`, {
      responseType: 'blob'
    });
  }

  deleteAttachment(ticketId: number, attachmentId: number): Observable<ApiResponse<unknown>> {
    return this.http.delete<ApiResponse<unknown>>(
      `${this.ticketsUrl}/${ticketId}/attachments/${attachmentId}`
    );
  }
}
