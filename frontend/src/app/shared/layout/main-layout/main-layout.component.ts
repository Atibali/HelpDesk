import { DatePipe } from '@angular/common';
import {
  Component,
  DestroyRef,
  ElementRef,
  HostListener,
  OnInit,
  computed,
  inject,
  signal,
  viewChild
} from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { environment } from '../../../../environments/environment';
import { NotificationItem } from '../../../core/models/notification.model';
import { AuthService } from '../../../core/services/auth.service';
import { HealthService } from '../../../core/services/health.service';
import { NotificationService } from '../../../core/services/notification.service';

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
  imports: [RouterOutlet, RouterLink, RouterLinkActive, DatePipe],
  templateUrl: './main-layout.component.html',
  styleUrl: './main-layout.component.scss'
})
export class MainLayoutComponent implements OnInit {
  private readonly healthService = inject(HealthService);
  private readonly authService = inject(AuthService);
  private readonly notificationService = inject(NotificationService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly appName = environment.appName;
  protected readonly notifWrap = viewChild<ElementRef<HTMLElement>>('notifWrap');
  protected readonly sidebarOpen = signal(false);
  protected readonly notificationsOpen = signal(false);
  protected readonly serviceOnline = signal<boolean | null>(null);
  protected readonly currentUser = this.authService.currentUser;
  protected readonly notifications = this.notificationService.notifications;
  protected readonly unreadCount = this.notificationService.unreadCount;
  protected readonly latestAlert = this.notificationService.latestAlert;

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
    { label: 'Availability', route: '/support-capacity', roles: ['SupportTeam'] },
    { label: 'Team Directory', route: '/team', roles: ['ReportingHead'] },
    { label: 'Support Load & Queue', route: '/support-capacity', roles: ['Admin'] },
    { label: 'Manage Users', route: '/admin', roles: ['Admin'] },
    { label: 'Security Monitoring', route: '/admin-security', roles: ['Admin'] },
    { label: 'System Health', route: '/admin-health', roles: ['Admin'] },
    { label: 'System Configuration', route: '/admin-settings', roles: ['Admin'] },
    { label: 'Change Password', route: '/change-password' }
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

    this.refreshNotifications();
    const timer = setInterval(() => this.refreshNotifications(), 30000);
    this.destroyRef.onDestroy(() => clearInterval(timer));
  }

  protected toggleSidebar(): void {
    this.sidebarOpen.update((open) => !open);
  }

  protected closeSidebar(): void {
    this.sidebarOpen.set(false);
  }

  protected toggleNotifications(): void {
    const next = !this.notificationsOpen();
    this.notificationsOpen.set(next);
    if (next) {
      this.refreshNotifications();
    }
  }

  protected closeNotifications(): void {
    this.notificationsOpen.set(false);
  }

  @HostListener('document:click', ['$event'])
  protected onDocumentClick(event: MouseEvent): void {
    if (!this.notificationsOpen()) {
      return;
    }
    const target = event.target as Node | null;
    const container = this.notifWrap()?.nativeElement;
    if (container && target && !container.contains(target)) {
      this.notificationsOpen.set(false);
    }
  }

  @HostListener('document:keydown.escape')
  protected onEscapeKey(): void {
    if (this.notificationsOpen()) {
      this.notificationsOpen.set(false);
    }
  }

  protected openNotificationItem(item: NotificationItem): void {
    this.notificationsOpen.set(false);
    if (!item.isRead) {
      this.notificationService.markAsRead(item.id).subscribe({ error: () => undefined });
    }
    if (item.ticketId) {
      void this.router.navigate(['/tickets', item.ticketId]);
    } else {
      void this.router.navigate(['/notifications']);
    }
  }

  protected markAllNotificationsRead(): void {
    this.notificationService.markAllAsRead().subscribe({ error: () => undefined });
  }

  protected dismissAlert(): void {
    this.notificationService.dismissAlert();
  }

  protected onLogout(): void {
    this.closeSidebar();
    this.closeNotifications();
    this.notificationService.resetState();
    this.authService.logout(true);
  }

  private refreshNotifications(): void {
    if (!this.authService.isAuthenticated()) return;
    this.notificationService.loadNotifications(false, 20).subscribe({ error: () => undefined });
  }
}
