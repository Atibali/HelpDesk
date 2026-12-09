import { DatePipe } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';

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

  protected readonly currentUser = this.authService.currentUser;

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

    // Refresh authenticated user profile in the background to ensure session state stays current.
    this.authService.fetchCurrentUser().subscribe({ error: () => undefined });
  }
}
