import { Routes } from '@angular/router';
import { authGuard, guestGuard, roleGuard } from './core/guards/auth.guard';
import { LoginComponent } from './features/auth/login/login.component';
import { HomeComponent } from './features/home/home.component';
import { OverviewComponent } from './features/overview/overview.component';
import { ComingSoonComponent } from './features/placeholder/coming-soon.component';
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
        path: 'admin',
        component: ComingSoonComponent,
        canActivate: [roleGuard],
        data: {
          roles: ['Admin'],
          title: 'Administration',
          description: 'Manage users, roles, departments, support capacities, and system settings.'
        }
      }
    ]
  },
  { path: '**', redirectTo: '' }
];
