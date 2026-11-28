import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { environment } from '../../../../environments/environment';
import { SystemHealth } from '../../../core/models/api-response.model';
import { HealthService } from '../../../core/services/health.service';

interface NavItem {
  label: string;
  route: string;
  phase: string;
}

@Component({
  selector: 'app-main-layout',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './main-layout.component.html',
  styleUrl: './main-layout.component.scss'
})
export class MainLayoutComponent implements OnInit {
  private readonly healthService = inject(HealthService);

  protected readonly appName = environment.appName;
  protected readonly sidebarOpen = signal(false);
  protected readonly healthState = signal<'checking' | 'healthy' | 'offline'>('checking');
  protected readonly healthInfo = signal<SystemHealth | null>(null);

  protected readonly navItems: NavItem[] = [
    { label: 'Overview', route: '/overview', phase: 'Phase 0' },
    { label: 'Tickets', route: '/tickets', phase: 'Phase 3-6' },
    { label: 'Raise Ticket', route: '/tickets/new', phase: 'Phase 3' },
    { label: 'Admin & Settings', route: '/admin', phase: 'Phase 2 & 11' }
  ];

  ngOnInit(): void {
    this.checkHealth();
  }

  protected toggleSidebar(): void {
    this.sidebarOpen.update((open) => !open);
  }

  protected closeSidebar(): void {
    this.sidebarOpen.set(false);
  }

  protected checkHealth(): void {
    this.healthState.set('checking');
    this.healthService.getSystemHealth().subscribe({
      next: (res) => {
        this.healthInfo.set(res.data);
        this.healthState.set(res.success ? 'healthy' : 'offline');
      },
      error: () => {
        this.healthInfo.set(null);
        this.healthState.set('offline');
      }
    });
  }
}
