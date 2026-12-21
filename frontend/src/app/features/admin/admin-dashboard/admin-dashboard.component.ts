import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { AdminDashboard } from '../../../core/models/admin.model';
import { AdminService } from '../../../core/services/admin.service';
import { PaginationComponent } from '../../../shared/components/pagination/pagination.component';

@Component({
  selector: 'app-admin-dashboard',
  standalone: true,
  imports: [PaginationComponent],
  templateUrl: './admin-dashboard.component.html',
  styleUrl: './admin-dashboard.component.scss'
})
export class AdminDashboardComponent implements OnInit {
  private readonly adminService = inject(AdminService);

  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly dashboard = signal<AdminDashboard | null>(null);
  protected readonly departmentPage = signal(1);
  protected readonly departmentPageSize = signal(10);
  protected readonly visibleDepartments = computed(() => {
    const items = this.dashboard()?.departments ?? [];
    const start = (this.departmentPage() - 1) * this.departmentPageSize();
    return items.slice(start, start + this.departmentPageSize());
  });

  ngOnInit(): void {
    this.loadDashboard();
  }

  protected loadDashboard(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.adminService.getDashboard().subscribe({
      next: (res) => {
        this.dashboard.set(res.data);
        this.departmentPage.set(1);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.errorMessage.set(this.extractError(err, 'Unable to load admin dashboard.'));
      }
    });
  }

  private extractError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const apiMsg = (err.error as { message?: string } | null)?.message;
      if (apiMsg) return apiMsg;
    }
    return fallback;
  }
}
