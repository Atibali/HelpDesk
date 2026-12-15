import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { NotificationItem } from '../../core/models/notification.model';
import { NotificationService } from '../../core/services/notification.service';

@Component({
  selector: 'app-notifications',
  standalone: true,
  imports: [DatePipe],
  template: `
    <div class="notifications-page">
      <header class="page-header">
        <div>
          <h1>Notifications</h1>
          <p>{{ unreadCount() }} unread alert(s) across your tickets and workflow updates.</p>
        </div>
        <div class="header-actions">
          <button type="button" class="btn-secondary" (click)="reload()">Refresh</button>
          <button
            type="button"
            class="btn-primary"
            [disabled]="unreadCount() === 0 || busy()"
            (click)="markAllRead()"
          >
            Mark All Read
          </button>
        </div>
      </header>

      @if (errorMessage(); as err) {
        <div class="banner-error" role="alert">{{ err }}</div>
      }

      <div class="filter-bar">
        <button
          type="button"
          class="tab-btn"
          [class.active]="filter() === 'all'"
          (click)="setFilter('all')"
        >
          All ({{ totalCount() }})
        </button>
        <button
          type="button"
          class="tab-btn"
          [class.active]="filter() === 'unread'"
          (click)="setFilter('unread')"
        >
          Unread ({{ unreadCount() }})
        </button>
      </div>

      <section class="panel-card">
        @if (loading() && pageItems().length === 0) {
          <div class="state-box">Loading notifications...</div>
        } @else if (pageItems().length === 0) {
          <div class="state-box">
            {{ filter() === 'unread' ? 'You have no unread notifications.' : 'No notifications yet.' }}
          </div>
        } @else {
          <ul class="notif-list">
            @for (item of pageItems(); track item.id) {
              <li class="notif-item" [class.unread]="!item.isRead">
                <div class="notif-body" (click)="openNotification(item)">
                  <div class="notif-meta">
                    <span class="event-pill">{{ item.eventType }}</span>
                    @if (item.ticketNumber) {
                      <span class="ticket-tag">{{ item.ticketNumber }}</span>
                    }
                    <span class="time-text">{{ item.createdAtUtc | date: 'medium' }}</span>
                  </div>
                  <h3>{{ item.title }}</h3>
                  <p>{{ item.message }}</p>
                </div>

                <div class="notif-actions">
                  @if (item.ticketId) {
                    <button type="button" class="btn-link" (click)="openNotification(item)">
                      View Ticket
                    </button>
                  }
                  @if (!item.isRead) {
                    <button
                      type="button"
                      class="btn-link"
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
          <footer class="pagination-bar">
            <div class="range-text">
              Showing {{ (page() - 1) * pageSize() + 1 }}–{{ page() * pageSize() > totalCount() ? totalCount() : page() * pageSize() }} of {{ totalCount() }} notification(s)
            </div>
            <div class="page-controls">
              <label class="page-size">
                <span>Per page</span>
                <select [value]="pageSize()" (change)="onPageSizeChange($event)" aria-label="Notifications per page">
                  <option value="10">10</option>
                  <option value="20">20</option>
                  <option value="50">50</option>
                </select>
              </label>
              <button type="button" class="btn-secondary" [disabled]="!hasPreviousPage() || loading()" (click)="goToPage(page() - 1)">Previous</button>
              <span class="page-indicator">Page {{ page() }} of {{ totalPages() || 1 }}</span>
              <button type="button" class="btn-secondary" [disabled]="!hasNextPage() || loading()" (click)="goToPage(page() + 1)">Next</button>
            </div>
          </footer>
        }
      </section>
    </div>
  `,
  styles: `
    .notifications-page { display: flex; flex-direction: column; gap: 1rem; max-width: 980px; }
    .page-header { display: flex; justify-content: space-between; align-items: center; gap: 1rem; flex-wrap: wrap; }
    .page-header h1 { margin: 0 0 0.2rem; font-size: 1.35rem; color: #0f172a; }
    .page-header p { margin: 0; color: #475569; font-size: 0.9rem; }
    .header-actions, .filter-bar { display: flex; gap: 0.5rem; flex-wrap: wrap; }
    .btn-primary, .btn-secondary {
      border-radius: 8px; padding: 0.5rem 0.9rem; font-size: 0.85rem; font-weight: 600; cursor: pointer;
      border: 1px solid transparent;
    }
    .btn-primary { background: #4f46e5; color: #fff; }
    .btn-primary:disabled { opacity: 0.55; cursor: not-allowed; }
    .btn-secondary { background: #fff; color: #334155; border-color: #cbd5e1; }
    .tab-btn {
      border: 1px solid #cbd5e1; background: #fff; color: #334155; border-radius: 999px;
      padding: 0.38rem 0.85rem; font-size: 0.82rem; font-weight: 600; cursor: pointer;
    }
    .tab-btn.active { background: #4f46e5; border-color: #4f46e5; color: #fff; }
    .panel-card { background: #fff; border: 1px solid #e2e8f0; border-radius: 12px; overflow: hidden; }
    .state-box { padding: 2.25rem; text-align: center; color: #64748b; }
    .pagination-bar {
      display: flex; justify-content: space-between; align-items: center; gap: 0.75rem; flex-wrap: wrap;
      padding: 0.8rem 1rem; border-top: 1px solid #e2e8f0; color: #475569; font-size: 0.82rem;
    }
    .range-text { white-space: nowrap; }
    .page-controls { display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap; }
    .page-size { display: flex; align-items: center; gap: 0.4rem; }
    .page-size select {
      min-height: 36px; padding: 0.35rem 0.55rem; border: 1px solid #cbd5e1; border-radius: 7px;
      background: #fff; color: #334155;
    }
    .page-indicator { white-space: nowrap; font-weight: 600; }
    .notif-list { list-style: none; margin: 0; padding: 0; }
    .notif-item {
      display: flex; justify-content: space-between; align-items: flex-start; gap: 1rem;
      padding: 1rem 1.2rem; border-bottom: 1px solid #f1f5f9;
    }
    .notif-item:last-child { border-bottom: none; }
    .notif-item.unread { background: #f8faff; border-left: 4px solid #4f46e5; }
    .notif-body { flex: 1; min-width: 0; cursor: pointer; }
    .notif-body h3 { margin: 0.35rem 0 0.2rem; font-size: 0.95rem; color: #0f172a; }
    .notif-body h3, .notif-body p { overflow-wrap: anywhere; word-break: break-word; }
    .notif-body p {
      margin: 0;
      font-size: 0.86rem;
      color: #475569;
      display: -webkit-box;
      overflow: hidden;
      -webkit-box-orient: vertical;
      -webkit-line-clamp: 3;
      line-clamp: 3;
    }
    .notif-meta { display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap; }
    .event-pill {
      background: #eef2ff; color: #3730a3; font-size: 0.72rem; font-weight: 600;
      padding: 0.14rem 0.5rem; border-radius: 999px;
    }
    .ticket-tag { font-weight: 700; font-size: 0.78rem; color: #4f46e5; }
    .time-text { font-size: 0.76rem; color: #64748b; }
    .notif-actions { display: flex; gap: 0.65rem; flex-shrink: 0; }
    .btn-link {
      background: none; border: none; color: #4f46e5; font-size: 0.82rem; font-weight: 600; cursor: pointer;
    }
    .btn-link:hover { text-decoration: underline; }
    .banner-error { background: #fef2f2; border: 1px solid #fecaca; color: #991b1b; padding: 0.75rem 1rem; border-radius: 8px; }
    @media (max-width: 600px) {
      .notif-item { flex-direction: column; }
      .notif-body { min-width: 0; width: 100%; overflow-wrap: anywhere; }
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

  protected onPageSizeChange(event: Event): void {
    const select = event.target as HTMLSelectElement;
    this.pageSize.set(Number(select.value));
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
