import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { SystemHealth, SystemLiveness } from '../../../core/models/api-response.model';
import { HealthService } from '../../../core/services/health.service';
import { PaginationComponent } from '../../../shared/components/pagination/pagination.component';
import { BadgeTone, StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';

interface HealthHistoryEntry {
  timestampUtc: string;
  status: string;
  databaseStatus: string;
  databaseLatencyMs: number;
  memoryAllocatedMb: number;
}

@Component({
  selector: 'app-system-health',
  standalone: true,
  imports: [DatePipe, DecimalPipe, PaginationComponent, StatusBadgeComponent],
  templateUrl: './system-health.component.html',
  styleUrl: './system-health.component.scss'
})
export class SystemHealthComponent implements OnInit {
  private readonly healthService = inject(HealthService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly health = signal<SystemHealth | null>(null);
  protected readonly liveness = signal<SystemLiveness | null>(null);
  protected readonly readyHealthy = signal<boolean | null>(null);
  protected readonly autoRefresh = signal(false);

  protected readonly checksPage = signal(1);
  protected readonly checksPageSize = signal(10);
  protected readonly visibleChecks = computed(() => {
    const items = this.health()?.checks ?? [];
    const start = (this.checksPage() - 1) * this.checksPageSize();
    return items.slice(start, start + this.checksPageSize());
  });

  protected readonly history = signal<HealthHistoryEntry[]>([]);
  protected readonly historyPage = signal(1);
  protected readonly historyPageSize = signal(10);
  protected readonly visibleHistory = computed(() => {
    const items = this.history();
    const start = (this.historyPage() - 1) * this.historyPageSize();
    return items.slice(start, start + this.historyPageSize());
  });

  private refreshTimer: ReturnType<typeof setInterval> | null = null;

  ngOnInit(): void {
    this.loadHealth();
    this.destroyRef.onDestroy(() => this.stopAutoRefresh());
  }

  protected loadHealth(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    forkJoin({
      health: this.healthService.getSystemHealth().pipe(
        catchError((err: unknown) => {
          if (err instanceof HttpErrorResponse && err.status === 503 && err.error?.data) {
            return of(err.error as { success: boolean; message: string; data: SystemHealth });
          }
          throw err;
        })
      ),
      live: this.healthService.getLiveness().pipe(catchError(() => of(null))),
      ready: this.healthService.getReadiness().pipe(
        catchError((err: unknown) => {
          if (err instanceof HttpErrorResponse && err.status === 503) {
            return of({ success: false });
          }
          return of(null);
        })
      )
    }).subscribe({
      next: ({ health, live, ready }) => {
        if (health.data) {
          this.health.set(health.data);
          this.checksPage.set(1);
          this.history.update((prev) => [
            {
              timestampUtc: health.data!.timestampUtc,
              status: health.data!.status,
              databaseStatus: health.data!.databaseStatus,
              databaseLatencyMs: health.data!.databaseLatencyMs ?? 0,
              memoryAllocatedMb: health.data!.memoryAllocatedMb ?? 0
            },
            ...prev
          ].slice(0, 50));
          this.historyPage.set(1);
        }
        this.liveness.set(live?.data ?? null);
        this.readyHealthy.set(ready ? ready.success : null);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.errorMessage.set(this.extractError(err, 'Unable to load system health diagnostics.'));
      }
    });
  }

  protected toggleAutoRefresh(): void {
    const next = !this.autoRefresh();
    this.autoRefresh.set(next);
    if (next) {
      this.loadHealth();
      this.refreshTimer = setInterval(() => this.loadHealth(), 15000);
    } else {
      this.stopAutoRefresh();
    }
  }

  protected statusTone(status: string | null | undefined): BadgeTone {
    switch ((status ?? '').toLowerCase()) {
      case 'healthy':
      case 'alive':
      case 'connected':
      case 'ready':
        return 'emerald';
      case 'degraded':
        return 'amber';
      case 'unhealthy':
      case 'disconnected':
        return 'rose';
      default:
        return 'slate';
    }
  }

  protected formatUptime(seconds: number | undefined): string {
    const total = Math.max(0, Math.floor(seconds ?? 0));
    const days = Math.floor(total / 86400);
    const hours = Math.floor((total % 86400) / 3600);
    const mins = Math.floor((total % 3600) / 60);
    const secs = total % 60;
    if (days > 0) return `${days}d ${hours}h ${mins}m`;
    if (hours > 0) return `${hours}h ${mins}m ${secs}s`;
    if (mins > 0) return `${mins}m ${secs}s`;
    return `${secs}s`;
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
