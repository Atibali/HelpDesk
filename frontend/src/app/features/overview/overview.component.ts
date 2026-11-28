import { Component, OnInit, inject, signal } from '@angular/core';
import { SystemHealth } from '../../core/models/api-response.model';
import { HealthService } from '../../core/services/health.service';

@Component({
  selector: 'app-overview',
  standalone: true,
  templateUrl: './overview.component.html',
  styleUrl: './overview.component.scss'
})
export class OverviewComponent implements OnInit {
  private readonly healthService = inject(HealthService);

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly health = signal<SystemHealth | null>(null);

  protected readonly schemaTables = [
    { name: 'Roles', purpose: 'Employee, SupportTeam, ReportingHead, Admin definitions' },
    { name: 'Departments', purpose: 'Department/team scope and Reporting Head mapping' },
    { name: 'Users', purpose: 'Accounts, password hash, role, department, active state' },
    { name: 'SupportProfiles', purpose: 'Availability, auto-assign eligibility, capacity limit' },
    { name: 'Tickets', purpose: 'Core ticket lifecycle, priority, queue, resolution, review' },
    { name: 'TicketAttachments', purpose: 'Uploaded file metadata and storage references' },
    { name: 'TicketComments', purpose: 'User updates and internal support notes' },
    { name: 'TicketAssignmentLogs', purpose: 'Auto-assignment, queue, and reassignment records' },
    { name: 'TicketAuditLogs', purpose: 'Immutable activity timeline and before/after audit trail' },
    { name: 'Notifications', purpose: 'In-app user alerts for ticket lifecycle events' },
    { name: 'SystemSettings', purpose: 'Configurable capacity, attachment, and assignment rules' }
  ];

  ngOnInit(): void {
    this.refreshHealth();
  }

  protected refreshHealth(): void {
    this.loading.set(true);
    this.error.set(null);

    this.healthService.getSystemHealth().subscribe({
      next: (res) => {
        this.health.set(res.data);
        this.loading.set(false);
      },
      error: () => {
        this.health.set(null);
        this.error.set('Backend API is not running yet. Start HelpDesk.Api on http://localhost:5158 to verify live connectivity.');
        this.loading.set(false);
      }
    });
  }
}
