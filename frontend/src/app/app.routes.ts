import { Routes } from '@angular/router';
import { OverviewComponent } from './features/overview/overview.component';
import { ComingSoonComponent } from './features/placeholder/coming-soon.component';
import { MainLayoutComponent } from './shared/layout/main-layout/main-layout.component';

export const routes: Routes = [
  {
    path: 'login',
    component: ComingSoonComponent,
    data: {
      title: 'Authentication & Sign In',
      phase: 'Phase 1',
      description: 'Login page, JWT authentication, and protected route guards will be built in Phase 1.'
    }
  },
  {
    path: '',
    component: MainLayoutComponent,
    children: [
      { path: '', redirectTo: 'overview', pathMatch: 'full' },
      { path: 'overview', component: OverviewComponent },
      {
        path: 'tickets',
        component: ComingSoonComponent,
        data: {
          title: 'Ticket Tracking & List',
          phase: 'Phases 3–6',
          description: 'Ticket listing, filtering, details, status workflow, and activity timeline.'
        }
      },
      {
        path: 'tickets/new',
        component: ComingSoonComponent,
        data: {
          title: 'Raise New IT Ticket',
          phase: 'Phases 3–4',
          description: 'Ticket creation form with category, priority, and file attachments.'
        }
      },
      {
        path: 'admin',
        component: ComingSoonComponent,
        data: {
          title: 'User Management & System Settings',
          phase: 'Phases 2 & 11',
          description: 'Manage users, roles, departments, support capacities, and system settings.'
        }
      }
    ]
  },
  { path: '**', redirectTo: 'overview' }
];
