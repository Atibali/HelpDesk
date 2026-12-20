import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { NotificationItem } from '../../core/models/notification.model';
import { NotificationService } from '../../core/services/notification.service';
import { PaginationComponent } from '../../shared/components/pagination/pagination.component';
import { StatusBadgeComponent } from '../../shared/components/status-badge/status-badge.component';
import { UiCardComponent } from '../../shared/components/ui-card/ui-card.component';

@Component({
  selector: 'app-notifications',
  standalone: true,
  imports: [DatePipe, PaginationComponent, StatusBadgeComponent, UiCardComponent],
  template: `
    <div class="hd-page notifications-page">
      <header class="hd-page-header">
        <div>
          <h1>Notifications</h1>
          <p>{{ unreadCount() }} unread alert(s) across your tickets and workflow updates.</p>
        </div>
        <div class="hd-header-actions">
          <button type="button" class="hd-btn hd-btn-secondary" (click)="reload()">Refresh</button>
          <button
            type="button"
            class="hd-btn hd-btn-primary"
            [disabled]="unreadCount() === 0 || busy()"
            (click)="markAllRead()"
          >
            Mark All Read
          </button>
        </div>
      </header>

      @if (errorMessage(); as err) {
        <div class="hd-banner hd-banner-error" role="alert">{{ err }}</div>
      }

      <div class="hd-tabs" role="tablist">
        <button
          type="button"
          class="hd-tab"
          [class.active]="filter() === 'all'"
          (click)="setFilter('all')"
        >
          All ({{ totalCount() }})
        </button>
        <button
          type="button"
          class="hd-tab"
          [class.active]="filter() === 'unread'"
          (click)="setFilter('unread')"
        >
          Unread ({{ unreadCount() }})
        </button>
      </div>

      <app-ui-card [noPadding]="true">
        @if (loading() && pageItems().length === 0) {
          <div class="hd-state-box">Loading notifications...</div>
        } @else if (pageItems().length === 0) {
          <div class="hd-state-box">
            {{ filter() === 'unread' ? 'You have no unread notifications.' : 'No notifications yet.' }}
          </div>
        } @else {
          <ul class="notif-list">
            @for (item of pageItems(); track item.id) {
              <li class="notif-item" [class.unread]="!item.isRead">
                <div class="notif-body" (click)="openNotification(item)">
                  <div class="notif-meta">
                    <app-status-badge [label]="item.eventType" tone="indigo" size="sm" />
                    @if (item.ticketNumber) {
                      <app-status-badge
                        [label]="item.ticketNumber"
                        tone="slate"
                        [mono]="true"
                        size="sm"
                      />
                    }
                    <time class="time-text hd-tabular">{{ item.createdAtUtc | date: 'medium' }}</time>
                  </div>
                  <h3>{{ item.title }}</h3>
                  <p>{{ item.message }}</p>
                </div>

                <div class="notif-actions">
                  @if (item.ticketId) {
                    <button type="button" class="hd-link-btn" (click)="openNotification(item)">
                      View Ticket
                    </button>
                  }
                  @if (!item.isRead) {
                    <button
                      type="button"
                      class="hd-link-btn"
                      [disabled]="busy()"
                      (click)="markRead(item.id)"
                    >
                      Mark Read
                    </button>
                  }
                </div>
              </li>
            }
          </ul>
          <app-pagination
            [page]="page()"
            [pageSize]="pageSize()"
            [totalCount]="totalCount()"
            [totalPagesInput]="totalPages()"
            [hasPreviousPage]="hasPreviousPage()"
            [hasNextPage]="hasNextPage()"
            [disabled]="loading()"
            itemLabel="notification(s)"
            (pageChange)="goToPage($event)"
            (pageSizeChange)="onPageSizeSelected($event)"
          />
        }
      </app-ui-card>
    </div>
  `,
  styles: `
    .notifications-page { max-width: 1020px; }
    .notif-list { list-style: none; margin: 0; padding: 0; }
    .notif-item {
      display: flex; justify-content: space-between; align-items: flex-start; gap: 1rem;
      padding: 1rem 1.25rem; border-bottom: 1px solid var(--hd-border-subtle);
      transition: background-color 0.15s ease;
    }
    .notif-item:hover { background: var(--hd-surface-muted); }
    .notif-item:last-child { border-bottom: none; }
    .notif-item.unread { background: rgba(238, 242, 255, 0.45); border-left: 3px solid var(--hd-primary); }
    .notif-body { flex: 1; min-width: 0; cursor: pointer; }
    .notif-body h3 { margin: 0.4rem 0 0.2rem; font-size: 0.94rem; font-weight: 600; color: var(--hd-text); }
    .notif-body h3, .notif-body p { overflow-wrap: anywhere; word-break: break-word; }
    .notif-body p {
      margin: 0;
      font-size: 0.85rem;
      line-height: 1.45;
      color: var(--hd-text-secondary);
      display: -webkit-box;
      overflow: hidden;
      -webkit-box-orient: vertical;
      -webkit-line-clamp: 3;
      line-clamp: 3;
    }
    .notif-meta { display: flex; align-items: center; gap: 0.45rem; flex-wrap: wrap; }
    .time-text { font-size: 0.75rem; color: var(--hd-text-muted); }
    .notif-actions { display: flex; gap: 0.5rem; flex-shrink: 0; }
    @media (max-width: 600px) {
      .notif-item { flex-direction: column; }
      .notif-body { width: 100%; }
      .notif-actions { flex-wrap: wrap; }
    }
  `
})
export class NotificationsComponent implements OnInit {
  private readonly notificationService = inject(NotificationService);
  private readonly router = inject(Router);

  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly filter = signal<'all' | 'unread'>('all');
  protected readonly pageItems = signal<NotificationItem[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(10);
  protected readonly totalPages = signal(0);
  protected readonly hasPreviousPage = signal(false);
  protected readonly hasNextPage = signal(false);
  protected readonly unreadCount = this.notificationService.unreadCount;
  private loadRequestId = 0;

  ngOnInit(): void {
    this.reload();
  }

  protected reload(): void {
    const requestId = ++this.loadRequestId;
    this.loading.set(true);
    this.errorMessage.set(null);

    this.notificationService.loadNotificationPage(
      this.filter() === 'unread',
      this.page(),
      this.pageSize()
    ).subscribe({
      next: (res) => {
        if (requestId !== this.loadRequestId) return;
        if (!res.data) {
          this.errorMessage.set('The notifications response did not include data.');
          this.loading.set(false);
          return;
        }
        this.pageItems.set(res.data.items);
        this.totalCount.set(res.data.totalCount);
        this.page.set(res.data.page);
        this.pageSize.set(res.data.pageSize);
        this.totalPages.set(res.data.totalPages);
        this.hasPreviousPage.set(res.data.hasPreviousPage);
        this.hasNextPage.set(res.data.hasNextPage);
        this.loading.set(false);
      },
      error: () => {
        if (requestId !== this.loadRequestId) return;
        this.loading.set(false);
        this.errorMessage.set('Unable to load notifications.');
      }
    });
  }

  protected setFilter(filter: 'all' | 'unread'): void {
    if (this.filter() === filter) return;
    this.filter.set(filter);
    this.page.set(1);
    this.reload();
  }

  protected goToPage(page: number): void {
    this.page.set(page);
    this.reload();
  }

  protected onPageSizeSelected(nextSize: number): void {
    this.pageSize.set(nextSize);
    this.page.set(1);
    this.reload();
  }

  protected markRead(id: number): void {
    this.busy.set(true);
    this.notificationService.markAsRead(id).subscribe({
      next: () => {
        this.busy.set(false);
        this.reload();
      },
      error: () => {
        this.busy.set(false);
        this.errorMessage.set('Unable to mark the notification as read.');
      }
    });
  }

  protected markAllRead(): void {
    this.busy.set(true);
    this.notificationService.markAllAsRead().subscribe({
      next: () => {
        this.busy.set(false);
        if (this.filter() === 'unread') this.page.set(1);
        this.reload();
      },
      error: () => {
        this.busy.set(false);
        this.errorMessage.set('Unable to mark all notifications as read.');
      }
    });
  }

  protected openNotification(item: NotificationItem): void {
    if (!item.isRead) {
      this.markRead(item.id);
    }
    if (item.ticketId) {
      void this.router.navigate(['/tickets', item.ticketId]);
    }
  }
}
