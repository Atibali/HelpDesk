import { Routes } from '@angular/router';
import { authGuard, guestGuard, roleGuard } from './core/guards/auth.guard';
import { AdminDashboardComponent } from './features/admin/admin-dashboard/admin-dashboard.component';
import { AdminSettingsComponent } from './features/admin/admin-settings/admin-settings.component';
import { UserManagementComponent } from './features/admin/user-management/user-management.component';
import { LoginComponent } from './features/auth/login/login.component';
import { HomeComponent } from './features/home/home.component';
import { NotificationsComponent } from './features/notifications/notifications.component';
import { OverviewComponent } from './features/overview/overview.component';
import { SupportCapacityComponent } from './features/support/support-capacity.component';
import { SupportDashboardComponent } from './features/support/support-dashboard/support-dashboard.component';
import { ReportingHeadDashboardComponent } from './features/team/reporting-head-dashboard/reporting-head-dashboard.component';
import { TeamDirectoryComponent } from './features/team/team-directory.component';
import { CreateTicketComponent } from './features/tickets/create-ticket/create-ticket.component';
import { TicketDetailComponent } from './features/tickets/ticket-detail/ticket-detail.component';
import { TicketListComponent } from './features/tickets/ticket-list/ticket-list.component';
import { MainLayoutComponent } from './shared/layout/main-layout/main-layout.component';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    component: HomeComponent
  },
  {
    path: 'login',
    component: LoginComponent,
    canActivate: [guestGuard]
  },
  {
    path: '',
    component: MainLayoutComponent,
    canActivate: [authGuard],
    children: [
      { path: 'dashboard', component: OverviewComponent },
      { path: 'overview', redirectTo: 'dashboard', pathMatch: 'full' },
      { path: 'tickets', component: TicketListComponent },
      {
        path: 'tickets/new',
        component: CreateTicketComponent,
        canActivate: [roleGuard],
        data: {
          roles: ['Employee']
        }
      },
      { path: 'tickets/:id', component: TicketDetailComponent },
      { path: 'notifications', component: NotificationsComponent },
      {
        path: 'support-dashboard',
        component: SupportDashboardComponent,
        canActivate: [roleGuard],
        data: {
          roles: ['SupportTeam']
        }
      },
      {
        path: 'support-capacity',
        component: SupportCapacityComponent,
        canActivate: [roleGuard],
        data: {
          roles: ['SupportTeam', 'Admin']
        }
      },
      {
        path: 'reporting-head',
        component: ReportingHeadDashboardComponent,
        canActivate: [roleGuard],
        data: {
          roles: ['ReportingHead', 'Admin']
        }
      },
      {
        path: 'team',
        component: TeamDirectoryComponent,
        canActivate: [roleGuard],
        data: {
          roles: ['ReportingHead', 'Admin']
        }
      },
      {
        path: 'admin-dashboard',
        component: AdminDashboardComponent,
        canActivate: [roleGuard],
        data: {
          roles: ['Admin']
        }
      },
      {
        path: 'admin-settings',
        component: AdminSettingsComponent,
        canActivate: [roleGuard],
        data: {
          roles: ['Admin']
        }
      },
      {
        path: 'admin',
        component: UserManagementComponent,
        canActivate: [roleGuard],
        data: {
          roles: ['Admin']
        }
      }
    ]
  },
  { path: '**', redirectTo: '' }
];
