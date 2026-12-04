import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TicketDetail } from '../../../core/models/ticket.model';
import { TicketService } from '../../../core/services/ticket.service';
import { TicketAttachmentsComponent } from '../../../shared/components/ticket-attachments/ticket-attachments.component';

@Component({
  selector: 'app-ticket-detail',
  standalone: true,
  imports: [RouterLink, DatePipe, TicketAttachmentsComponent],
  templateUrl: './ticket-detail.component.html',
  styleUrl: './ticket-detail.component.scss'
})
export class TicketDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly ticketService = inject(TicketService);

  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly ticket = signal<TicketDetail | null>(null);

  private currentTicketId = 0;

  ngOnInit(): void {
    this.route.paramMap.subscribe((params) => {
      const id = Number(params.get('id'));
      if (!Number.isInteger(id) || id <= 0) {
        this.loading.set(false);
        this.ticket.set(null);
        this.errorMessage.set('Invalid ticket identifier.');
        return;
      }

      this.currentTicketId = id;
      this.loadTicket();
    });
  }

  protected loadTicket(): void {
    if (!this.currentTicketId) {
      return;
    }

    this.loading.set(true);
    this.errorMessage.set(null);

    this.ticketService.getTicketById(this.currentTicketId).subscribe({
      next: (res) => {
        this.ticket.set(res.data);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.ticket.set(null);
        this.loading.set(false);
        if (err instanceof HttpErrorResponse) {
          this.errorMessage.set(
            (err.error as { message?: string } | null)?.message ??
              (err.status === 404 ? 'Ticket not found.' : 'Unable to load ticket details.')
          );
          return;
        }
        this.errorMessage.set('Unable to load ticket details.');
      }
    });
  }

  protected formatStatusLabel(status: string): string {
    return status === 'InProgress' ? 'In Progress' : status;
  }
}
