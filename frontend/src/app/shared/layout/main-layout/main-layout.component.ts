import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { environment } from '../../../../environments/environment';
import { AuthService } from '../../../core/services/auth.service';
import { HealthService } from '../../../core/services/health.service';

interface NavItem {
  label: string;
  route: string;
  roles?: string[];
}

const ROLE_LABELS: Record<string, string> = {
  Admin: 'Administrator',
  SupportTeam: 'Support Team',
  ReportingHead: 'Reporting Head',
  Employee: 'Employee'
};

@Component({
  selector: 'app-main-layout',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './main-layout.component.html',
  styleUrl: './main-layout.component.scss'
})
export class MainLayoutComponent implements OnInit {
  private readonly healthService = inject(HealthService);
  private readonly authService = inject(AuthService);

  protected readonly appName = environment.appName;
  protected readonly sidebarOpen = signal(false);
  protected readonly serviceOnline = signal<boolean | null>(null);
  protected readonly currentUser = this.authService.currentUser;

  protected readonly roleLabel = computed(() => {
    const role = this.currentUser()?.role ?? '';
    return ROLE_LABELS[role] ?? role;
  });

  protected readonly userInitials = computed(() => {
    const name = this.currentUser()?.fullName?.trim();
    if (!name) {
      return 'U';
    }
    const parts = name.split(/\s+/).slice(0, 2);
    return parts.map((p) => p[0]?.toUpperCase() ?? '').join('');
  });

  private readonly allNavItems: NavItem[] = [
    { label: 'Dashboard', route: '/dashboard', roles: ['Employee'] },
    { label: 'Admin Dashboard', route: '/admin-dashboard', roles: ['Admin'] },
    { label: 'Support Dashboard', route: '/support-dashboard', roles: ['SupportTeam'] },
    { label: 'Team Dashboard', route: '/reporting-head', roles: ['ReportingHead'] },
    { label: 'Tickets', route: '/tickets', roles: ['Employee', 'SupportTeam', 'ReportingHead'] },
    { label: 'New Ticket', route: '/tickets/new', roles: ['Employee'] },
    { label: 'All Tickets', route: '/tickets', roles: ['Admin'] },
    { label: 'Reviews', route: '/reporting-head', roles: ['Admin'] },
    { label: 'Availability', route: '/support-capacity', roles: ['SupportTeam'] },
    { label: 'Team Directory', route: '/team', roles: ['ReportingHead'] },
    { label: 'Support Load & Queue', route: '/support-capacity', roles: ['Admin'] },
    { label: 'Manage Users', route: '/admin', roles: ['Admin'] },
    { label: 'System Configuration', route: '/admin-settings', roles: ['Admin'] }
  ];

  protected readonly visibleNavItems = computed(() => {
    const role = this.authService.userRole();
    return this.allNavItems.filter((item) => !item.roles || (role !== null && item.roles.includes(role)));
  });

  ngOnInit(): void {
    this.healthService.getSystemHealth().subscribe({
      next: (res) => this.serviceOnline.set(res.success),
      error: () => this.serviceOnline.set(false)
    });
  }

  protected toggleSidebar(): void {
    this.sidebarOpen.update((open) => !open);
  }

  protected closeSidebar(): void {
    this.sidebarOpen.set(false);
  }

  protected onLogout(): void {
    this.closeSidebar();
    this.authService.logout(true);
  }
}
