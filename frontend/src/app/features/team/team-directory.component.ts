import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { PagedUsers, UserListItem } from '../../core/models/user-management.model';
import { AuthService } from '../../core/services/auth.service';
import { UserManagementService } from '../../core/services/user-management.service';
import { PaginationComponent } from '../../shared/components/pagination/pagination.component';

@Component({
  selector: 'app-team-directory',
  standalone: true,
  imports: [FormsModule, PaginationComponent],
  template: `
    <div class="team-page">
      <header class="page-header">
        <div>
          <h1>Department Team Directory</h1>
          <p>
            Active and inactive members in
            <strong>{{ isAdmin() ? 'all departments' : (currentUser()?.departmentName ?? 'your department') }}</strong>.
          </p>
        </div>
      </header>

      <section class="panel">
        <div class="toolbar">
          <input
            type="search"
            class="search-input"
            placeholder="Search name, email, or employee code..."
            [(ngModel)]="searchTerm"
            (keyup.enter)="applySearch()"
          />
          <button type="button" class="search-btn" (click)="applySearch()">Search</button>
          <button type="button" class="reset-btn" (click)="clearSearch()">Reset</button>
        </div>

        @if (loading()) {
          <div class="state-box">Loading team members...</div>
        } @else if (error()) {
          <div class="state-box error">{{ error() }}</div>
        } @else if (members().length === 0) {
          <div class="state-box">No members found in your department.</div>
        } @else {
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Employee</th>
                  <th>Email</th>
                  <th>Role</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                @for (member of members(); track member.id) {
                  <tr>
                    <td>
                      <div class="name">{{ member.fullName }}</div>
                      <div class="code">{{ member.employeeCode }}</div>
                    </td>
                    <td>{{ member.email }}</td>
                    <td><span class="role-pill">{{ member.roleName }}</span></td>
                    <td>
                      <span class="status-pill" [class.inactive]="!member.isActive">
                        {{ member.isActive ? 'Active' : 'Inactive' }}
                      </span>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          @if (pagedUsers(); as pageData) {
            <app-pagination
              [page]="pageData.page"
              [pageSize]="pageData.pageSize"
              [totalCount]="pageData.totalCount"
              [totalPagesInput]="pageData.totalPages"
              [hasPreviousPage]="pageData.hasPreviousPage"
              [hasNextPage]="pageData.hasNextPage"
              itemLabel="member(s)"
              (pageChange)="goToPage($event)"
              (pageSizeChange)="onPageSizeChange($event)"
            />
          }
        }
      </section>
    </div>
  `,
  styles: `
    .team-page { display: flex; flex-direction: column; gap: 1rem; max-width: 1000px; }
    .page-header h1 { margin: 0 0 0.25rem; font-size: 1.35rem; color: #0f172a; }
    .page-header p { margin: 0; color: #475569; font-size: 0.9rem; }
    .panel { background: #fff; border: 1px solid #e2e8f0; border-radius: 12px; overflow: hidden; }
    .state-box { padding: 2rem; text-align: center; color: #64748b; }
    .state-box.error { color: #991b1b; }
    .table-wrap { overflow-x: auto; }
    table { width: 100%; border-collapse: collapse; font-size: 0.88rem; }
    th {
      text-align: left; padding: 0.75rem 1rem; font-size: 0.76rem; text-transform: uppercase;
      letter-spacing: 0.03em; color: #64748b; background: #f8fafc; border-bottom: 1px solid #e2e8f0;
    }
    td { padding: 0.85rem 1rem; border-bottom: 1px solid #f1f5f9; color: #334155; }
    .name { font-weight: 600; color: #0f172a; }
    .code { font-size: 0.78rem; color: #64748b; }
    .role-pill, .status-pill {
      display: inline-block; padding: 0.2rem 0.6rem; border-radius: 999px; font-size: 0.75rem; font-weight: 600;
    }
    .role-pill { background: #f1f5f9; color: #334155; }
    .status-pill { background: #dcfce7; color: #166534; }
    .status-pill.inactive { background: #fee2e2; color: #991b1b; }
    .toolbar {
      display: flex;
      align-items: center;
      gap: 0.6rem;
      padding: 1rem;
      border-bottom: 1px solid #e2e8f0;
      background: #f8fafc;
      flex-wrap: wrap;
    }
    .search-input {
      flex: 1 1 280px;
      min-width: 0;
      padding: 0.55rem 0.75rem;
      border: 1px solid #cbd5e1;
      border-radius: 8px;
      background: #fff;
      font: inherit;
      font-size: 0.86rem;
    }
    .search-btn, .reset-btn {
      min-height: 38px;
      border-radius: 8px;
      padding: 0.5rem 0.85rem;
      font-size: 0.84rem;
      font-weight: 600;
      cursor: pointer;
    }
    .search-btn { border: 1px solid #4f46e5; background: #4f46e5; color: #fff; }
    .reset-btn { border: 1px solid transparent; background: transparent; color: #64748b; }
    .reset-btn:hover { background: #e2e8f0; color: #0f172a; }
    @media (max-width: 600px) {
      .toolbar { align-items: stretch; }
      .search-input { flex-basis: 100%; }
    }
  `
})
export class TeamDirectoryComponent implements OnInit {
  private readonly userService = inject(UserManagementService);
  private readonly authService = inject(AuthService);

  protected readonly currentUser = this.authService.currentUser;
  protected readonly isAdmin = computed(() => this.authService.userRole() === 'Admin');
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly members = signal<UserListItem[]>([]);
  protected readonly pagedUsers = signal<PagedUsers | null>(null);
  protected searchTerm = '';
  protected page = 1;
  protected pageSize = 10;

  ngOnInit(): void {
    this.loadMembers();
  }

  protected loadMembers(): void {
    this.loading.set(true);
    this.error.set(null);
    this.userService.getUsers({
      search: this.searchTerm,
      departmentId: this.isAdmin() ? null : (this.currentUser()?.departmentId ?? null),
      page: this.page,
      pageSize: this.pageSize
    }).subscribe({
      next: (res) => {
        this.members.set(res.data?.items ?? []);
        this.pagedUsers.set(res.data);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Unable to load department members.');
        this.loading.set(false);
      }
    });
  }

  protected applySearch(): void {
    this.page = 1;
    this.loadMembers();
  }

  protected clearSearch(): void {
    this.searchTerm = '';
    this.page = 1;
    this.loadMembers();
  }

  protected goToPage(page: number): void {
    if (page < 1) return;
    this.page = page;
    this.loadMembers();
  }

  protected onPageSizeChange(nextSize?: number): void {
    if (nextSize !== undefined) {
      this.pageSize = nextSize;
    }
    this.page = 1;
    this.loadMembers();
  }
}
