import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { SupportAssignedTicket, SupportDashboard } from '../../../core/models/support.model';
import { SupportService } from '../../../core/services/support.service';
import { TicketService } from '../../../core/services/ticket.service';

type StatusFilter = 'Active' | 'All' | 'Assigned' | 'InProgress' | 'Reopened' | 'Resolved' | 'Closed';

@Component({
  selector: 'app-support-dashboard',
  standalone: true,
  imports: [FormsModule, RouterLink, DatePipe],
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

  protected readonly filteredTickets = computed(() => {
    const items = this.dashboard()?.assignedTickets ?? [];
    const filter = this.statusFilter();
    const term = this.searchQuery().trim().toLowerCase();

    return items.filter((t) => {
      if (filter === 'Active') {
        if (t.status !== 'Assigned' && t.status !== 'InProgress' && t.status !== 'Reopened') {
          return false;
        }
      } else if (filter !== 'All' && t.status !== filter) {
        return false;
      }

      if (!term) {
        return true;
      }

      return (
        t.ticketNumber.toLowerCase().includes(term) ||
        t.title.toLowerCase().includes(term) ||
        t.departmentName.toLowerCase().includes(term) ||
        t.createdByName.toLowerCase().includes(term) ||
        t.category.toLowerCase().includes(term)
      );
    });
  });

  ngOnInit(): void {
    this.loadDashboard();
  }

  protected loadDashboard(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.supportService.getMyDashboard().subscribe({
      next: (res) => {
        this.dashboard.set(res.data);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.errorMessage.set(this.extractError(err, 'Unable to load support dashboard.'));
      }
    });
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

  protected closeTicket(ticket: SupportAssignedTicket): void {
    if (!ticket.canClose || this.actionTicketId() !== null) {
      return;
    }

    this.runTicketAction(
      ticket.id,
      this.ticketService.closeTicket(ticket.id, {}),
      `${ticket.ticketNumber} closed.`
    );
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
