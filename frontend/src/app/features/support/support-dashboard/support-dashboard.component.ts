import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { SupportAssignedTicket, SupportDashboard } from '../../../core/models/support.model';
import { SupportService } from '../../../core/services/support.service';
import { TicketService } from '../../../core/services/ticket.service';
import { PaginationComponent } from '../../../shared/components/pagination/pagination.component';

type StatusFilter = 'Active' | 'All' | 'Assigned' | 'InProgress' | 'Reopened' | 'Resolved' | 'Closed';

@Component({
  selector: 'app-support-dashboard',
  standalone: true,
  imports: [FormsModule, RouterLink, DatePipe, PaginationComponent],
  templateUrl: './support-dashboard.component.html',
  styleUrl: './support-dashboard.component.scss'
})
export class SupportDashboardComponent implements OnInit {
  private readonly supportService = inject(SupportService);
  private readonly ticketService = inject(TicketService);

  protected readonly loading = signal(true);
  protected readonly togglingAvailability = signal(false);
  protected readonly actionTicketId = signal<number | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly feedbackMessage = signal<string | null>(null);

  protected readonly dashboard = signal<SupportDashboard | null>(null);
  protected readonly statusFilter = signal<StatusFilter>('Active');
  protected readonly searchQuery = signal('');
  protected page = 1;
  protected pageSize = 10;
  private dashboardRequestId = 0;

  protected readonly resolvingTicket = signal<SupportAssignedTicket | null>(null);
  protected resolutionNotes = '';

  protected readonly filterTabs: { label: string; value: StatusFilter }[] = [
    { label: 'Active Queue', value: 'Active' },
    { label: 'Assigned', value: 'Assigned' },
    { label: 'In Progress', value: 'InProgress' },
    { label: 'Reopened', value: 'Reopened' },
    { label: 'Resolved', value: 'Resolved' },
    { label: 'Closed', value: 'Closed' },
    { label: 'All Assigned', value: 'All' }
  ];

  ngOnInit(): void {
    this.loadDashboard();
  }

  protected loadDashboard(): void {
    const requestId = ++this.dashboardRequestId;
    this.loading.set(true);
    this.errorMessage.set(null);

    const filter = this.statusFilter();
    const status = filter !== 'Active' && filter !== 'All' ? filter : undefined;
    this.supportService.getMyDashboard(
      this.page,
      this.pageSize,
      status,
      filter === 'Active',
      this.searchQuery()
    ).subscribe({
      next: (res) => {
        if (requestId !== this.dashboardRequestId) {
          return;
        }
        if (!res.data) {
          this.loading.set(false);
          this.errorMessage.set('The support dashboard response did not include data.');
          return;
        }
        this.dashboard.set(res.data);
        this.page = res.data.assignedTickets.page;
        this.loading.set(false);
      },
      error: (err: unknown) => {
        if (requestId !== this.dashboardRequestId) {
          return;
        }
        this.loading.set(false);
        this.errorMessage.set(this.extractError(err, 'Unable to load support dashboard.'));
      }
    });
  }

  protected onStatusFilterChange(filter: StatusFilter): void {
    this.statusFilter.set(filter);
    this.page = 1;
    this.loadDashboard();
  }

  protected onSearchChange(search: string): void {
    this.searchQuery.set(search);
    this.page = 1;
    this.loadDashboard();
  }

  protected goToPage(page: number): void {
    this.page = page;
    this.loadDashboard();
  }

  protected onPageSizeChange(nextSize?: number): void {
    if (nextSize !== undefined) {
      this.pageSize = nextSize;
    }
    this.page = 1;
    this.loadDashboard();
  }

  protected clearFilters(): void {
    this.searchQuery.set('');
    this.statusFilter.set('All');
    this.page = 1;
    this.loadDashboard();
  }

  protected toggleAvailability(): void {
    const profile = this.dashboard()?.profile;
    if (!profile || this.togglingAvailability()) {
      return;
    }

    this.togglingAvailability.set(true);
    this.errorMessage.set(null);
    this.feedbackMessage.set(null);

    this.supportService.updateMyAvailability(!profile.isAvailable).subscribe({
      next: (res) => {
        this.togglingAvailability.set(false);
        this.feedbackMessage.set(res.message);
        this.loadDashboard();
      },
      error: (err: unknown) => {
        this.togglingAvailability.set(false);
        this.errorMessage.set(this.extractError(err, 'Unable to update availability.'));
      }
    });
  }

  protected startWork(ticket: SupportAssignedTicket): void {
    if (!ticket.canStartWork || this.actionTicketId() !== null) {
      return;
    }

    this.runTicketAction(
      ticket.id,
      this.ticketService.changeStatus(ticket.id, { targetStatus: 'InProgress' }),
      `${ticket.ticketNumber} moved to In Progress.`
    );
  }

  protected openResolveDialog(ticket: SupportAssignedTicket): void {
    this.resolvingTicket.set(ticket);
    this.resolutionNotes = '';
    this.errorMessage.set(null);
  }

  protected cancelResolveDialog(): void {
    this.resolvingTicket.set(null);
    this.resolutionNotes = '';
  }

  protected submitResolve(): void {
    const ticket = this.resolvingTicket();
    const notes = this.resolutionNotes.trim();
    if (!ticket || notes.length < 5 || this.actionTicketId() !== null) {
      return;
    }

    this.actionTicketId.set(ticket.id);
    this.errorMessage.set(null);
    this.feedbackMessage.set(null);

    this.ticketService.resolveTicket(ticket.id, { resolutionNotes: notes }).subscribe({
      next: (res) => {
        this.actionTicketId.set(null);
        this.resolvingTicket.set(null);
        this.resolutionNotes = '';
        this.feedbackMessage.set(res.message || `${ticket.ticketNumber} resolved.`);
        this.loadDashboard();
      },
      error: (err: unknown) => {
        this.actionTicketId.set(null);
        this.errorMessage.set(this.extractError(err, `Failed to resolve ${ticket.ticketNumber}.`));
      }
    });
  }

  protected priorityClass(priority: string): string {
    return `badge-priority-${priority.toLowerCase()}`;
  }

  protected statusClass(status: string): string {
    return `badge-status-${status.toLowerCase()}`;
  }

  private runTicketAction(
    ticketId: number,
    request$: ReturnType<TicketService['changeStatus']>,
    fallbackMessage: string
  ): void {
    this.actionTicketId.set(ticketId);
    this.errorMessage.set(null);
    this.feedbackMessage.set(null);

    request$.subscribe({
      next: (res) => {
        this.actionTicketId.set(null);
        this.feedbackMessage.set(res.message || fallbackMessage);
        this.loadDashboard();
      },
      error: (err: unknown) => {
        this.actionTicketId.set(null);
        this.errorMessage.set(this.extractError(err, 'Ticket action failed.'));
      }
    });
  }

  private extractError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const apiMsg = (err.error as { message?: string } | null)?.message;
      if (apiMsg) {
        return apiMsg;
      }
    }
    return fallback;
  }
}
