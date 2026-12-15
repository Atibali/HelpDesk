import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { NotificationItem, NotificationSummary } from '../models/notification.model';

@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = `${environment.apiBaseUrl}/notifications`;

  readonly notifications = signal<NotificationItem[]>([]);
  readonly unreadCount = signal(0);
  readonly latestAlert = signal<NotificationItem | null>(null);

  private highestSeenUnreadId = 0;

  loadNotifications(unreadOnly = false, take = 30): Observable<ApiResponse<NotificationSummary>> {
    const params = new HttpParams()
      .set('unreadOnly', unreadOnly)
      .set('take', take);

    return this.http.get<ApiResponse<NotificationSummary>>(this.apiUrl, { params }).pipe(
      tap((res) => {
        if (res.success && res.data) {
          this.applySummary(res.data, !unreadOnly);
        }
      })
    );
  }

  loadNotificationPage(
    unreadOnly: boolean,
    page: number,
    pageSize: number
  ): Observable<ApiResponse<NotificationSummary>> {
    const params = new HttpParams()
      .set('unreadOnly', unreadOnly)
      .set('page', page)
      .set('pageSize', pageSize);

    return this.http.get<ApiResponse<NotificationSummary>>(this.apiUrl, { params }).pipe(
      tap((res) => {
        if (res.success && res.data) {
          this.applySummary(res.data, false);
        }
      })
    );
  }

  markAsRead(notificationId: number): Observable<ApiResponse<NotificationSummary>> {
    return this.http
      .patch<ApiResponse<NotificationSummary>>(`${this.apiUrl}/${notificationId}/read`, {})
      .pipe(
        tap((res) => {
          if (res.success && res.data) {
            this.applySummary(res.data, true);
            if (this.latestAlert()?.id === notificationId) {
              this.latestAlert.set(null);
            }
          }
        })
      );
  }

  markAllAsRead(): Observable<ApiResponse<NotificationSummary>> {
    return this.http
      .post<ApiResponse<NotificationSummary>>(`${this.apiUrl}/read-all`, {})
      .pipe(
        tap((res) => {
          if (res.success && res.data) {
            this.applySummary(res.data, true);
            this.latestAlert.set(null);
          }
        })
      );
  }

  dismissAlert(): void {
    this.latestAlert.set(null);
  }

  resetState(): void {
    this.notifications.set([]);
    this.unreadCount.set(0);
    this.latestAlert.set(null);
    this.highestSeenUnreadId = 0;
  }

  private applySummary(summary: NotificationSummary, updateItems: boolean): void {
    this.unreadCount.set(summary.unreadCount);
    if (updateItems) {
      this.notifications.set(summary.items);
    }

    const newestUnread = summary.items.find((n) => !n.isRead) ?? null;
    if (newestUnread && newestUnread.id > this.highestSeenUnreadId) {
      this.highestSeenUnreadId = newestUnread.id;
      this.latestAlert.set(newestUnread);
    }
  }
}
