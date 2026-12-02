import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { CreateTicketRequest, CreateTicketResponse, TicketAttachment } from '../models/ticket.model';

@Injectable({
  providedIn: 'root'
})
export class TicketService {
  private readonly http = inject(HttpClient);
  private readonly ticketsUrl = `${environment.apiBaseUrl}/tickets`;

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
