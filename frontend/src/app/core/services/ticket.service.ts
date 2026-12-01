import { HttpClient } from "@angular/common/http";
import { Injectable,inject } from "@angular/core";
import { from, Observable } from "rxjs";

import { environment } from "../../../environments/environment";
import { ApiResponse } from "../models/api-response.model";
import { CreateTicketRequest,CreateTicketResponse} from '../models/ticket.model';

@Injectable({
  providedIn: 'root'
})
export class TicketService {
    private readonly http= inject(HttpClient);

    private readonly ticketsUrl=
    `${environment.apiBaseUrl}/tickets`;
    createTicket(
    request: CreateTicketRequest
  ): Observable<ApiResponse<CreateTicketResponse>> {
    return this.http.post<ApiResponse<CreateTicketResponse>>(
      this.ticketsUrl,
      request
    );
  }
}