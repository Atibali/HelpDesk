import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { SecurityMonitoringSummary } from '../../../core/models/admin.model';
import { AdminService } from '../../../core/services/admin.service';
import { PaginationComponent } from '../../../shared/components/pagination/pagination.component';
import { BadgeTone, StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';

@Component({
  selector: 'app-security-monitoring',
  standalone: true,
  imports: [DatePipe, FormsModule, PaginationComponent, StatusBadgeComponent],
  templateUrl: './security-monitoring.component.html',
  styleUrl: './security-monitoring.component.scss'
})
export class SecurityMonitoringComponent implements OnInit {
  private readonly adminService = inject(AdminService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly summary = signal<SecurityMonitoringSummary | null>(null);

  protected readonly page = signal(1);
  protected readonly pageSize = signal(15);
  protected readonly eventType = signal('');
  protected readonly severity = signal('');
  protected readonly search = signal('');
  protected readonly autoRefresh = signal(false);

  protected readonly eventTypeOptions = [
    'AuthLoginSucceeded',
    'AuthLoginFailed',
    'AuthPasswordChanged',
    'AuthPasswordChangeFailed',
    'AuthLogout',
    'BruteForceAlert',
    'RateLimitExceeded',
    'CsrfValidationFailed',
    'UnauthorizedAccess',
    'ForbiddenAccess'
  ];

  protected readonly severityOptions = ['Information', 'Warning', 'Error', 'Critical'];

  private refreshTimer: ReturnType<typeof setInterval> | null = null;

  ngOnInit(): void {
    this.loadEvents();
    this.destroyRef.onDestroy(() => this.stopAutoRefresh());
  }

  protected loadEvents(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.adminService
      .getSecurityEvents({
        page: this.page(),
        pageSize: this.pageSize(),
        eventType: this.eventType(),
        severity: this.severity(),
        search: this.search()
      })
      .subscribe({
        next: (res) => {
          this.summary.set(res.data);
          if (res.data) {
            this.page.set(res.data.page);
          }
          this.loading.set(false);
        },
        error: (err: unknown) => {
          this.loading.set(false);
          this.errorMessage.set(this.extractError(err, 'Unable to load security monitoring telemetry.'));
        }
      });
  }

  protected applyFilters(): void {
    this.page.set(1);
    this.loadEvents();
  }

  protected clearFilters(): void {
    this.eventType.set('');
    this.severity.set('');
    this.search.set('');
    this.page.set(1);
    this.loadEvents();
  }

  protected onPageChange(nextPage: number): void {
    this.page.set(nextPage);
    this.loadEvents();
  }

  protected onPageSizeChange(nextSize: number): void {
    this.pageSize.set(nextSize);
    this.page.set(1);
    this.loadEvents();
  }

  protected toggleAutoRefresh(): void {
    const next = !this.autoRefresh();
    this.autoRefresh.set(next);
    if (next) {
      this.loadEvents();
      this.refreshTimer = setInterval(() => this.loadEvents(), 15000);
    } else {
      this.stopAutoRefresh();
    }
  }

  protected severityTone(severity: string): BadgeTone {
    switch (severity.toLowerCase()) {
      case 'critical':
      case 'error':
        return 'rose';
      case 'warning':
        return 'amber';
      default:
        return 'sky';
    }
  }

  protected eventTone(eventType: string): BadgeTone {
    switch (eventType) {
      case 'BruteForceAlert':
        return 'rose';
      case 'RateLimitExceeded':
      case 'CsrfValidationFailed':
      case 'AuthLoginFailed':
      case 'AuthPasswordChangeFailed':
      case 'UnauthorizedAccess':
      case 'ForbiddenAccess':
        return 'amber';
      case 'AuthLoginSucceeded':
      case 'AuthPasswordChanged':
        return 'emerald';
      default:
        return 'slate';
    }
  }

  private stopAutoRefresh(): void {
    if (this.refreshTimer) {
      clearInterval(this.refreshTimer);
      this.refreshTimer = null;
    }
  }

  private extractError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const apiMsg = (err.error as { message?: string } | null)?.message;
      if (apiMsg) return apiMsg;
    }
    return fallback;
  }
}
