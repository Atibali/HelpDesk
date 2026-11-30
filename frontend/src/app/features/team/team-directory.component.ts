import { Component, OnInit, inject, signal } from '@angular/core';
import { UserListItem } from '../../core/models/user-management.model';
import { AuthService } from '../../core/services/auth.service';
import { UserManagementService } from '../../core/services/user-management.service';

@Component({
  selector: 'app-team-directory',
  standalone: true,
  template: `
    <div class="team-page">
      <header class="page-header">
        <div>
          <h1>Department Team Directory</h1>
          <p>
            Active and inactive members in
            <strong>{{ currentUser()?.departmentName ?? 'your department' }}</strong>.
          </p>
        </div>
      </header>

      <section class="panel">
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
  `
})
export class TeamDirectoryComponent implements OnInit {
  private readonly userService = inject(UserManagementService);
  private readonly authService = inject(AuthService);

  protected readonly currentUser = this.authService.currentUser;
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly members = signal<UserListItem[]>([]);

  ngOnInit(): void {
    this.userService.getUsers().subscribe({
      next: (res) => {
        this.members.set(res.data ?? []);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Unable to load department members.');
        this.loading.set(false);
      }
    });
  }
}
