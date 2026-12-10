import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { AuthService } from '../../core/services/auth.service';
import { TicketService } from '../../core/services/ticket.service';

@Component({
  selector: 'app-overview',
  standalone: true,
  imports: [RouterLink, DatePipe],
  templateUrl: './overview.component.html',
  styleUrl: './overview.component.scss'
})
export class OverviewComponent implements OnInit {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly ticketService = inject(TicketService);

  protected readonly currentUser = this.authService.currentUser;
  protected readonly ticketStats = signal<{
    openRequests: number;
    inProgress: number;
    resolved: number;
    reopened: number;
  } | null>(null);
  protected readonly statsLoading = signal(true);
  protected readonly statsError = signal<string | null>(null);

  protected readonly quickCategories = [
    { name: 'Hardware', description: 'Laptops, monitors, peripherals, and desk equipment.' },
    { name: 'Software', description: 'Application installs, licenses, and OS issues.' },
    { name: 'Network', description: 'VPN, Wi-Fi connectivity, and office network access.' },
    { name: 'Access', description: 'Account permissions, SSO, and shared drive access.' }
  ];

  ngOnInit(): void {
    const role = this.authService.userRole();
    if (role === 'SupportTeam') {
      void this.router.navigateByUrl('/support-dashboard', { replaceUrl: true });
      return;
    }
    if (role === 'ReportingHead') {
      void this.router.navigateByUrl('/reporting-head', { replaceUrl: true });
      return;
    }
    if (role === 'Admin') {
      void this.router.navigateByUrl('/admin-dashboard', { replaceUrl: true });
      return;
    }

    this.loadTicketStats();

    // Refresh authenticated user profile in the background to ensure session state stays current.
    this.authService.fetchCurrentUser().subscribe({ error: () => undefined });
  }

  protected loadTicketStats(): void {
    this.statsLoading.set(true);
    this.statsError.set(null);

    forkJoin({
      openRequests: this.ticketService.getTickets({ status: 'Open', page: 1, pageSize: 1 }),
      inProgress: this.ticketService.getTickets({ status: 'InProgress', page: 1, pageSize: 1 }),
      resolved: this.ticketService.getTickets({ status: 'Resolved', page: 1, pageSize: 1 }),
      reopened: this.ticketService.getTickets({ status: 'Reopened', page: 1, pageSize: 1 })
    }).subscribe({
      next: (responses) => {
        if (
          !responses.openRequests.success ||
          !responses.openRequests.data ||
          !responses.inProgress.success ||
          !responses.inProgress.data ||
          !responses.resolved.success ||
          !responses.resolved.data ||
          !responses.reopened.success ||
          !responses.reopened.data
        ) {
          this.statsError.set('Unable to load ticket summary. Please try again.');
          this.statsLoading.set(false);
          return;
        }

        this.ticketStats.set({
          openRequests: responses.openRequests.data.totalCount,
          inProgress: responses.inProgress.data.totalCount,
          resolved: responses.resolved.data.totalCount,
          reopened: responses.reopened.data.totalCount
        });
        this.statsLoading.set(false);
      },
      error: () => {
        this.statsError.set('Unable to load ticket summary. Please try again.');
        this.statsLoading.set(false);
      }
    });
  }
}
