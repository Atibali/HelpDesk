import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnChanges, SimpleChanges, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AuditActionType, TicketAuditLogItem } from '../../../core/models/ticket.model';
import { TicketService } from '../../../core/services/ticket.service';
import { PaginationComponent } from '../pagination/pagination.component';
import { StatusBadgeComponent } from '../status-badge/status-badge.component';
import { UiCardComponent } from '../ui-card/ui-card.component';
import { getAuditActionTone } from '../../utils/ticket-ui.utils';

@Component({
  selector: 'app-ticket-timeline',
  standalone: true,
  imports: [DatePipe, FormsModule, PaginationComponent, UiCardComponent, StatusBadgeComponent],
  templateUrl: './ticket-timeline.component.html',
  styleUrl: './ticket-timeline.component.scss'
})
export class TicketTimelineComponent implements OnChanges {
  private readonly ticketService = inject(TicketService);

  readonly ticketId = input.required<number>();
  readonly refreshTrigger = input<number>(0);

  protected readonly loading = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly items = signal<TicketAuditLogItem[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(10);
  protected readonly totalPages = signal(0);
  protected readonly hasPrevious = signal(false);
  protected readonly hasNext = signal(false);
  protected readonly actionFilter = signal<AuditActionType | ''>('');
  protected readonly sortDir = signal<'asc' | 'desc'>('asc');
  protected search = '';

  protected readonly auditActionOptions: { value: AuditActionType; label: string }[] = [
    { value: 'Created', label: 'Created' },
    { value: 'Reviewed', label: 'Reviewed' },
    { value: 'Assigned', label: 'Assigned' },
    { value: 'Queued', label: 'Queued' },
    { value: 'Reassigned', label: 'Reassigned' },
    { value: 'StatusChanged', label: 'Status Changed' },
    { value: 'PriorityChanged', label: 'Priority Changed' },
    { value: 'CategoryChanged', label: 'Category Changed' },
    { value: 'Updated', label: 'Details Updated' },
    { value: 'CommentAdded', label: 'Comment Added' },
    { value: 'AttachmentAdded', label: 'Attachment Added' },
    { value: 'AttachmentRemoved', label: 'Attachment Removed' },
    { value: 'Resolved', label: 'Resolved' },
    { value: 'Reopened', label: 'Reopened' },
    { value: 'Closed', label: 'Closed' }
  ];

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['ticketId']) {
      this.loadHistory(true);
    } else if (changes['refreshTrigger'] && !changes['refreshTrigger'].firstChange) {
      this.loadHistory(false);
    }
  }

  protected loadHistory(resetPage = false): void {
    const id = this.ticketId();
    if (!id) {
      return;
    }

    if (resetPage) {
      this.page.set(1);
    }

    this.loading.set(true);
    this.errorMessage.set(null);

    this.ticketService
      .getTicketHistory(id, {
        actionType: this.actionFilter() || undefined,
        search: this.search.trim() || undefined,
        sortDir: this.sortDir(),
        page: this.page(),
        pageSize: this.pageSize()
      })
      .subscribe({
        next: (res) => {
          const paged = res.data;
          this.items.set(paged?.items ?? []);
          this.totalCount.set(paged?.totalCount ?? 0);
          this.totalPages.set(paged?.totalPages ?? 0);
          this.hasPrevious.set(paged?.hasPreviousPage ?? false);
          this.hasNext.set(paged?.hasNextPage ?? false);
          this.loading.set(false);
        },
        error: (err: unknown) => {
          this.items.set([]);
          this.totalCount.set(0);
          this.loading.set(false);
          if (err instanceof HttpErrorResponse) {
            const msg = (err.error as { message?: string } | null)?.message;
            this.errorMessage.set(msg || 'Unable to load activity timeline.');
          } else {
            this.errorMessage.set('Unable to load activity timeline.');
          }
        }
      });
  }

  protected onActionFilterChange(action: string): void {
    this.actionFilter.set(action as AuditActionType | '');
    this.loadHistory(true);
  }

  protected onSearch(): void {
    this.loadHistory(true);
  }

  protected toggleSortDir(): void {
    this.sortDir.update((dir) => (dir === 'asc' ? 'desc' : 'asc'));
    this.loadHistory(true);
  }

  protected onPageChange(nextPage: number): void {
    this.page.set(nextPage);
    this.loadHistory(false);
  }

  protected onPageSizeChange(nextPageSize: number): void {
    this.pageSize.set(nextPageSize);
    this.loadHistory(true);
  }

  protected formatActionLabel(actionType: string): string {
    const match = this.auditActionOptions.find((opt) => opt.value === actionType);
    return match ? match.label : actionType;
  }

  protected getActionTone(actionType: string) {
    return getAuditActionTone(actionType);
  }
}
