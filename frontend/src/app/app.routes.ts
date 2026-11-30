import { Routes } from '@angular/router';
import { authGuard, guestGuard, roleGuard } from './core/guards/auth.guard';
import { UserManagementComponent } from './features/admin/user-management/user-management.component';
import { LoginComponent } from './features/auth/login/login.component';
import { HomeComponent } from './features/home/home.component';
import { OverviewComponent } from './features/overview/overview.component';
import { ComingSoonComponent } from './features/placeholder/coming-soon.component';
import { TeamDirectoryComponent } from './features/team/team-directory.component';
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
      {
        path: 'tickets',
        component: ComingSoonComponent,
        data: {
          title: 'Tickets',
          description: 'View, filter, and track your department and assigned IT support requests.'
        }
      },
      {
        path: 'tickets/new',
        component: ComingSoonComponent,
        data: {
          title: 'Raise New Ticket',
          description: 'Submit a new hardware, software, network, or access support request.'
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
