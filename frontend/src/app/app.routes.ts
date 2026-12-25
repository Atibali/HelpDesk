import { Routes } from '@angular/router';
import { authGuard, guestGuard, roleGuard } from './core/guards/auth.guard';
export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./features/home/home.component').then((m) => m.HomeComponent)
  },
  {
    path: 'login',
    loadComponent: () => import('./features/auth/login/login.component').then((m) => m.LoginComponent),
    canActivate: [guestGuard]
  },
  {
    path: '',
    loadComponent: () => import('./shared/layout/main-layout/main-layout.component').then((m) => m.MainLayoutComponent),
    canActivate: [authGuard],
    children: [
      { path: 'dashboard', loadComponent: () => import('./features/overview/overview.component').then((m) => m.OverviewComponent) },
      { path: 'overview', redirectTo: 'dashboard', pathMatch: 'full' },
      { path: 'tickets', loadComponent: () => import('./features/tickets/ticket-list/ticket-list.component').then((m) => m.TicketListComponent) },
      {
        path: 'tickets/new',
        loadComponent: () => import('./features/tickets/create-ticket/create-ticket.component').then((m) => m.CreateTicketComponent),
        canActivate: [roleGuard],
        data: {
          roles: ['Employee']
        }
      },
      { path: 'tickets/:id', loadComponent: () => import('./features/tickets/ticket-detail/ticket-detail.component').then((m) => m.TicketDetailComponent) },
      { path: 'notifications', loadComponent: () => import('./features/notifications/notifications.component').then((m) => m.NotificationsComponent) },
      { path: 'change-password', loadComponent: () => import('./features/auth/change-password/change-password.component').then((m) => m.ChangePasswordComponent) },
      {
        path: 'support-dashboard',
        loadComponent: () => import('./features/support/support-dashboard/support-dashboard.component').then((m) => m.SupportDashboardComponent),
        canActivate: [roleGuard],
        data: {
          roles: ['SupportTeam']
        }
      },
      {
        path: 'support-capacity',
        loadComponent: () => import('./features/support/support-capacity.component').then((m) => m.SupportCapacityComponent),
        canActivate: [roleGuard],
        data: {
          roles: ['SupportTeam', 'Admin']
        }
      },
      {
        path: 'reporting-head',
        loadComponent: () => import('./features/team/reporting-head-dashboard/reporting-head-dashboard.component').then((m) => m.ReportingHeadDashboardComponent),
        canActivate: [roleGuard],
        data: {
          roles: ['ReportingHead']
        }
      },
      {
        path: 'team',
        loadComponent: () => import('./features/team/team-directory.component').then((m) => m.TeamDirectoryComponent),
        canActivate: [roleGuard],
        data: {
          roles: ['ReportingHead', 'Admin']
        }
      },
      {
        path: 'admin-dashboard',
        loadComponent: () => import('./features/admin/admin-dashboard/admin-dashboard.component').then((m) => m.AdminDashboardComponent),
        canActivate: [roleGuard],
        data: {
          roles: ['Admin']
        }
      },
      {
        path: 'admin-settings',
        loadComponent: () => import('./features/admin/admin-settings/admin-settings.component').then((m) => m.AdminSettingsComponent),
        canActivate: [roleGuard],
        data: {
          roles: ['Admin']
        }
      },
      {
        path: 'admin-security',
        loadComponent: () => import('./features/admin/security-monitoring/security-monitoring.component').then((m) => m.SecurityMonitoringComponent),
        canActivate: [roleGuard],
        data: {
          roles: ['Admin']
        }
      },
      {
        path: 'admin-health',
        loadComponent: () => import('./features/admin/system-health/system-health.component').then((m) => m.SystemHealthComponent),
        canActivate: [roleGuard],
        data: {
          roles: ['Admin']
        }
      },
      {
        path: 'admin',
        loadComponent: () => import('./features/admin/user-management/user-management.component').then((m) => m.UserManagementComponent),
        canActivate: [roleGuard],
        data: {
          roles: ['Admin']
        }
      }
    ]
  },
  { path: '**', redirectTo: '' }
];
