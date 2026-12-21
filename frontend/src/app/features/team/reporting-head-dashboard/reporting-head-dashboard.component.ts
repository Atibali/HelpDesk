import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { ReportingHeadDashboard, ReportingHeadTicket } from '../../../core/models/reporting-head.model';
import { ReviewDecision } from '../../../core/models/ticket.model';
import { DepartmentItem } from '../../../core/models/user-management.model';
import { AuthService } from '../../../core/services/auth.service';
import { ReportingHeadService } from '../../../core/services/reporting-head.service';
import { TicketService } from '../../../core/services/ticket.service';
import { UserManagementService } from '../../../core/services/user-management.service';
import { PaginationComponent } from '../../../shared/components/pagination/pagination.component';

type ReviewTab = 'Pending' | 'All' | 'Approved' | 'Rejected';

@Component({
  selector: 'app-reporting-head-dashboard',
  standalone: true,
  imports: [FormsModule, RouterLink, DatePipe, PaginationComponent],
  templateUrl: './reporting-head-dashboard.component.html',
  styleUrl: './reporting-head-dashboard.component.scss'
})
export class ReportingHeadDashboardComponent implements OnInit {
  private readonly reportingHeadService = inject(ReportingHeadService);
  private readonly ticketService = inject(TicketService);
  private readonly userService = inject(UserManagementService);
  private readonly authService = inject(AuthService);

  protected readonly isAdmin = computed(() => this.authService.userRole() === 'Admin');
  protected readonly loading = signal(true);
  protected readonly savingReview = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly feedbackMessage = signal<string | null>(null);

  protected readonly dashboard = signal<ReportingHeadDashboard | null>(null);
  protected readonly departments = signal<DepartmentItem[]>([]);
  protected selectedDepartmentId: number | undefined;

  protected readonly reviewTab = signal<ReviewTab>('Pending');
  protected readonly searchQuery = signal('');
  protected page = 1;
  protected pageSize = 10;

  protected readonly reviewingTicket = signal<ReportingHeadTicket | null>(null);
  protected reviewDecision: ReviewDecision = 'Approved';
  protected reviewRemarks = '';

  protected readonly reviewTabs: { label: string; value: ReviewTab }[] = [
    { label: 'Pending Approval', value: 'Pending' },
    { label: 'Approved', value: 'Approved' },
    { label: 'Rejected', value: 'Rejected' },
    { label: 'All Tickets', value: 'All' }
  ];

  protected readonly filteredTickets = computed(() => {
    const items = this.dashboard()?.tickets ?? [];
    const tab = this.reviewTab();
    const term = this.searchQuery().trim().toLowerCase();

    return items.filter((t) => {
      if (tab === 'Pending') {
        if (t.reviewStatus !== 'Pending' || t.status !== 'Open') return false;
      } else if (tab !== 'All' && t.reviewStatus !== tab) {
        return false;
      }

      if (!term) return true;

      return (
        t.ticketNumber.toLowerCase().includes(term) ||
        t.title.toLowerCase().includes(term) ||
        t.createdByName.toLowerCase().includes(term) ||
        (t.assignedToName?.toLowerCase().includes(term) ?? false)
      );
    });
  });

  protected readonly pagedTickets = computed(() => {
    const items = this.filteredTickets();
    const start = (this.page - 1) * this.pageSize;
    return items.slice(start, start + this.pageSize);
  });

  protected readonly teamPage = signal(1);
  protected readonly teamPageSize = signal(10);
  protected readonly pagedTeamMembers = computed(() => {
    const members = this.dashboard()?.teamMembers ?? [];
    const start = (this.teamPage() - 1) * this.teamPageSize();
    return members.slice(start, start + this.teamPageSize());
  });

  protected readonly reviewPageTotalPages = computed(() =>
    Math.ceil(this.filteredTickets().length / this.pageSize)
  );

  protected setReviewTab(tab: ReviewTab): void {
    this.reviewTab.set(tab);
    this.page = 1;
  }

  protected setSearch(query: string): void {
    this.searchQuery.set(query);
    this.page = 1;
  }

  protected goToReviewPage(page: number): void {
    if (page < 1 || page > this.reviewPageTotalPages()) return;
    this.page = page;
  }

  protected onReviewPageSizeChange(nextSize?: number): void {
    if (nextSize !== undefined) {
      this.pageSize = nextSize;
    }
    this.page = 1;
  }

  ngOnInit(): void {
    if (this.isAdmin()) {
      this.userService.getDepartments().subscribe({
        next: (res) => {
          this.departments.set(res.data ?? []);
          this.loadDashboard();
        },
        error: (err: unknown) => {
          this.loading.set(false);
          this.errorMessage.set(this.extractError(err, 'Unable to load departments.'));
        }
      });
      return;
    }

    this.loadDashboard();
  }

  protected loadDashboard(): void {
    this.loading.set(true);
    this.errorMessage.set(null);
    this.teamPage.set(1);

    if (this.isAdmin() && this.selectedDepartmentId === undefined) {
      const departments = this.departments();
      if (departments.length === 0) {
        this.loading.set(false);
        this.errorMessage.set('No active teams are available to report.');
        return;
      }

      forkJoin(departments.map((department) => this.reportingHeadService.getDashboard(department.id))).subscribe({
        next: (responses) => {
          const dashboards = responses.map((response) => response.data);
          if (dashboards.some((data) => data === null)) {
            this.loading.set(false);
            this.errorMessage.set('Unable to load all team dashboards.');
            return;
          }

          this.dashboard.set(
            this.combineDashboards(dashboards.filter((data): data is ReportingHeadDashboard => data !== null))
          );
          this.loading.set(false);
        },
        error: (err: unknown) => {
          this.loading.set(false);
          this.errorMessage.set(this.extractError(err, 'Unable to load reporting head dashboard.'));
        }
      });
      return;
    }

    this.reportingHeadService.getDashboard(this.selectedDepartmentId).subscribe({
      next: (res) => {
        this.dashboard.set(res.data);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.errorMessage.set(this.extractError(err, 'Unable to load reporting head dashboard.'));
      }
    });
  }

  private combineDashboards(dashboards: ReportingHeadDashboard[]): ReportingHeadDashboard {
    const summaries = dashboards.map((data) => data.summary);
    const sum = (getValue: (summary: (typeof summaries)[number]) => number): number =>
      summaries.reduce((total, summary) => total + getValue(summary), 0);

    return {
      summary: {
        departmentId: 0,
        departmentCode: 'ALL',
        departmentName: 'All Teams',
        totalTickets: sum((summary) => summary.totalTickets),
        pendingReviewCount: sum((summary) => summary.pendingReviewCount),
        approvedCount: sum((summary) => summary.approvedCount),
        rejectedCount: sum((summary) => summary.rejectedCount),
        openOrAssignedCount: sum((summary) => summary.openOrAssignedCount),
        inProgressCount: sum((summary) => summary.inProgressCount),
        resolvedCount: sum((summary) => summary.resolvedCount),
        closedCount: sum((summary) => summary.closedCount),
        reopenedCount: sum((summary) => summary.reopenedCount),
        teamMemberCount: dashboards.reduce((total, data) => total + data.teamMembers.length, 0)
      },
      teamMembers: dashboards.flatMap((data) => data.teamMembers),
      tickets: dashboards.flatMap((data) => data.tickets)
    };
  }

  protected openReviewModal(ticket: ReportingHeadTicket, decision: ReviewDecision): void {
    this.reviewingTicket.set(ticket);
    this.reviewDecision = decision;
    this.reviewRemarks = '';
    this.errorMessage.set(null);
  }

  protected closeReviewModal(): void {
    this.reviewingTicket.set(null);
    this.reviewRemarks = '';
  }

  protected submitReview(): void {
    const ticket = this.reviewingTicket();
    if (!ticket || this.savingReview()) return;

    const remarks = this.reviewRemarks.trim();
    if (this.reviewDecision === 'Rejected' && remarks.length < 5) {
      this.errorMessage.set('Please enter a rejection reason of at least 5 characters.');
      return;
    }

    this.savingReview.set(true);
    this.errorMessage.set(null);
    this.feedbackMessage.set(null);

    this.ticketService
      .reviewTicket(ticket.id, {
        decision: this.reviewDecision,
        remarks: remarks || null
      })
      .subscribe({
        next: (res) => {
          this.savingReview.set(false);
          this.reviewingTicket.set(null);
          this.reviewRemarks = '';
          this.feedbackMessage.set(res.message || `${ticket.ticketNumber} ${this.reviewDecision.toLowerCase()}.`);
          this.loadDashboard();
        },
        error: (err: unknown) => {
          this.savingReview.set(false);
          this.errorMessage.set(this.extractError(err, `Unable to submit approval decision for ${ticket.ticketNumber}.`));
        }
      });
  }

  protected closeTicket(ticket: ReportingHeadTicket): void {
    if (!ticket.canClose || this.savingReview()) return;

    this.savingReview.set(true);
    this.errorMessage.set(null);
    this.feedbackMessage.set(null);

    this.ticketService.closeTicket(ticket.id, {}).subscribe({
      next: (res) => {
        this.savingReview.set(false);
        this.feedbackMessage.set(res.message || `${ticket.ticketNumber} closed.`);
        this.loadDashboard();
      },
      error: (err: unknown) => {
        this.savingReview.set(false);
        this.errorMessage.set(this.extractError(err, `Unable to close ${ticket.ticketNumber}.`));
      }
    });
  }

  protected reviewBadgeClass(status: string): string {
    return `badge-review-${status.toLowerCase()}`;
  }

  protected priorityBadgeClass(priority: string): string {
    return `badge-priority-${priority.toLowerCase()}`;
  }

  private extractError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const apiMsg = (err.error as { message?: string } | null)?.message;
      if (apiMsg) return apiMsg;
    }
    return fallback;
  }
}
