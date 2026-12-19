import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  PagedResult,
  ReviewStatus,
  TicketCategory,
  TicketListItem,
  TicketPriority,
  TicketStatus
} from '../../../core/models/ticket.model';
import { AuthService } from '../../../core/services/auth.service';
import { TicketService } from '../../../core/services/ticket.service';
import { PaginationComponent } from '../../../shared/components/pagination/pagination.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import {
  getPriorityTone,
  getReviewTone,
  getStatusTone
} from '../../../shared/utils/ticket-ui.utils';

@Component({
  selector: 'app-ticket-list',
  standalone: true,
  imports: [FormsModule, RouterLink, DatePipe, PaginationComponent, StatusBadgeComponent],
  templateUrl: './ticket-list.component.html',
  styleUrl: './ticket-list.component.scss'
})
export class TicketListComponent implements OnInit {
  private readonly ticketService = inject(TicketService);
  private readonly authService = inject(AuthService);

  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly pagedResult = signal<PagedResult<TicketListItem> | null>(null);

  protected readonly getStatusTone = getStatusTone;
  protected readonly getPriorityTone = getPriorityTone;
  protected readonly getReviewTone = getReviewTone;

  protected readonly isEmployee = computed(() => this.authService.userRole() === 'Employee');

  protected readonly pageHeading = computed(() => {
    switch (this.authService.userRole()) {
      case 'SupportTeam':
        return { title: 'Assigned Tickets', subtitle: 'Tickets assigned to you for investigation and resolution.' };
      case 'ReportingHead':
        return { title: 'Department Tickets', subtitle: 'Support requests raised within your department.' };
      case 'Admin':
        return { title: 'All Tickets', subtitle: 'Organization-wide support requests across all departments.' };
      default:
        return { title: 'My Tickets', subtitle: 'Track the status and updates of your submitted IT requests.' };
    }
  });

  protected readonly statuses: TicketStatus[] = [
    'Open',
    'Assigned',
    'InProgress',
    'Resolved',
    'Closed',
    'Reopened'
  ];

  protected readonly reviewStatuses: ReviewStatus[] = [
    'Pending',
    'Approved',
    'Rejected'
  ];

  protected readonly categories: TicketCategory[] = [
    'Hardware',
    'Software',
    'Network',
    'Access'
  ];

  protected readonly priorities: TicketPriority[] = [
    'Critical',
    'High',
    'Medium',
    'Low'
  ];

  protected search = '';
  protected selectedStatus: TicketStatus | '' = '';
  protected selectedReviewStatus: ReviewStatus | '' = '';
  protected selectedCategory: TicketCategory | '' = '';
  protected selectedPriority: TicketPriority | '' = '';
  protected sortOption = 'createdAt:desc';
  protected page = 1;
  protected pageSize = 10;

  protected readonly tickets = computed(() => this.pagedResult()?.items ?? []);

  ngOnInit(): void {
    this.loadTickets();
  }

  protected loadTickets(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    const [sortBy, sortDir] = this.sortOption.split(':') as [string, 'asc' | 'desc'];

    this.ticketService
      .getTickets({
        search: this.search,
        status: this.selectedStatus,
        reviewStatus: this.selectedReviewStatus,
        category: this.selectedCategory,
        priority: this.selectedPriority,
        sortBy,
        sortDir,
        page: this.page,
        pageSize: this.pageSize
      })
      .subscribe({
        next: (res) => {
          this.pagedResult.set(res.data);
          this.loading.set(false);
        },
        error: (err: unknown) => {
          this.loading.set(false);
          if (err instanceof HttpErrorResponse) {
            this.errorMessage.set(
              (err.error as { message?: string } | null)?.message ?? 'Unable to load tickets.'
            );
            return;
          }
          this.errorMessage.set('Unable to load tickets. Please try again.');
        }
      });
  }

  protected applyFilters(): void {
    this.page = 1;
    this.loadTickets();
  }

  protected resetFilters(): void {
    this.search = '';
    this.selectedStatus = '';
    this.selectedReviewStatus = '';
    this.selectedCategory = '';
    this.selectedPriority = '';
    this.sortOption = 'createdAt:desc';
    this.page = 1;
    this.loadTickets();
  }

  protected goToPage(nextPage: number): void {
    const totalPages = this.pagedResult()?.totalPages ?? 1;
    if (nextPage < 1 || nextPage > totalPages || nextPage === this.page) {
      return;
    }
    this.page = nextPage;
    this.loadTickets();
  }

  protected onPageSizeChange(nextSize?: number): void {
    if (nextSize !== undefined) {
      this.pageSize = nextSize;
    }
    this.page = 1;
    this.loadTickets();
  }

  protected formatStatusLabel(status: string): string {
    return status === 'InProgress' ? 'In Progress' : status;
  }
}
