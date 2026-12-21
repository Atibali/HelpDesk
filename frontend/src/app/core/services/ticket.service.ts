import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { DASHBOARD_CACHE_GROUPS, ResponseCacheService } from './response-cache.service';
import {
  AddCommentRequest,
  ChangeTicketStatusRequest,
  CloseTicketRequest,
  CreateTicketRequest,
  CreateTicketResponse,
  PagedResult,
  ReopenTicketRequest,
  ResolveTicketRequest,
  ReviewTicketRequest,
  TicketAttachment,
  TicketAuditLogItem,
  TicketComment,
  TicketDetail,
  TicketFilter,
  TicketHistoryFilter,
  TicketListItem,
  UpdateTicketRequest
} from '../models/ticket.model';

@Injectable({
  providedIn: 'root'
})
export class TicketService {
  private readonly http = inject(HttpClient);
  private readonly responseCache = inject(ResponseCacheService);
  private readonly ticketsUrl = `${environment.apiBaseUrl}/tickets`;

  getTickets(filter: TicketFilter = {}): Observable<ApiResponse<PagedResult<TicketListItem>>> {
    let params = new HttpParams();

    if (filter.search?.trim()) {
      params = params.set('search', filter.search.trim());
    }
    if (filter.status) {
      params = params.set('status', filter.status);
    }
    if (filter.reviewStatus) {
      params = params.set('reviewStatus', filter.reviewStatus);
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
    return this.invalidateAfterSuccess(this.http.post<ApiResponse<CreateTicketResponse>>(this.ticketsUrl, request));
  }

  updateTicket(ticketId: number, request: UpdateTicketRequest): Observable<ApiResponse<TicketDetail>> {
    return this.invalidateAfterSuccess(this.http.put<ApiResponse<TicketDetail>>(`${this.ticketsUrl}/${ticketId}`, request));
  }

  changeStatus(ticketId: number, request: ChangeTicketStatusRequest): Observable<ApiResponse<TicketDetail>> {
    return this.invalidateAfterSuccess(this.http.patch<ApiResponse<TicketDetail>>(`${this.ticketsUrl}/${ticketId}/status`, request));
  }

  resolveTicket(ticketId: number, request: ResolveTicketRequest): Observable<ApiResponse<TicketDetail>> {
    return this.invalidateAfterSuccess(this.http.post<ApiResponse<TicketDetail>>(`${this.ticketsUrl}/${ticketId}/resolve`, request));
  }

  reopenTicket(ticketId: number, request: ReopenTicketRequest): Observable<ApiResponse<TicketDetail>> {
    return this.invalidateAfterSuccess(this.http.post<ApiResponse<TicketDetail>>(`${this.ticketsUrl}/${ticketId}/reopen`, request));
  }

  closeTicket(ticketId: number, request: CloseTicketRequest = {}): Observable<ApiResponse<TicketDetail>> {
    return this.invalidateAfterSuccess(this.http.post<ApiResponse<TicketDetail>>(`${this.ticketsUrl}/${ticketId}/close`, request));
  }

  reviewTicket(ticketId: number, request: ReviewTicketRequest): Observable<ApiResponse<TicketDetail>> {
    return this.invalidateAfterSuccess(this.http.post<ApiResponse<TicketDetail>>(`${this.ticketsUrl}/${ticketId}/review`, request));
  }

  addComment(ticketId: number, request: AddCommentRequest): Observable<ApiResponse<TicketComment>> {
    return this.invalidateAfterSuccess(this.http.post<ApiResponse<TicketComment>>(`${this.ticketsUrl}/${ticketId}/comments`, request));
  }

  getAttachments(ticketId: number): Observable<ApiResponse<TicketAttachment[]>> {
    return this.http.get<ApiResponse<TicketAttachment[]>>(`${this.ticketsUrl}/${ticketId}/attachments`);
  }

  uploadAttachments(ticketId: number, files: File[]): Observable<ApiResponse<TicketAttachment[]>> {
    const formData = new FormData();
    for (const file of files) {
      formData.append('files', file, file.name);
    }

    return this.invalidateAfterSuccess(this.http.post<ApiResponse<TicketAttachment[]>>(
      `${this.ticketsUrl}/${ticketId}/attachments`,
      formData
    ));
  }

  downloadAttachment(ticketId: number, attachmentId: number): Observable<Blob> {
    return this.http.get(`${this.ticketsUrl}/${ticketId}/attachments/${attachmentId}/download`, {
      responseType: 'blob'
    });
  }

  deleteAttachment(ticketId: number, attachmentId: number): Observable<ApiResponse<unknown>> {
    return this.invalidateAfterSuccess(this.http.delete<ApiResponse<unknown>>(
      `${this.ticketsUrl}/${ticketId}/attachments/${attachmentId}`
    ));
  }

  getTicketHistory(
    ticketId: number,
    filter: TicketHistoryFilter = {}
  ): Observable<ApiResponse<PagedResult<TicketAuditLogItem>>> {
    let params = new HttpParams();

    if (filter.actionType) {
      params = params.set('actionType', filter.actionType);
    }
    if (filter.search?.trim()) {
      params = params.set('search', filter.search.trim());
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

    return this.http.get<ApiResponse<PagedResult<TicketAuditLogItem>>>(
      `${this.ticketsUrl}/${ticketId}/history`,
      { params }
    );
  }

  private invalidateAfterSuccess<T>(request: Observable<ApiResponse<T>>): Observable<ApiResponse<T>> {
    return request.pipe(
      tap((response) => {
        if (response.success) this.responseCache.invalidate(...DASHBOARD_CACHE_GROUPS);
      })
    );
  }
}
