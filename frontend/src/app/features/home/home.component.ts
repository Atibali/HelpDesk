import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { environment } from '../../../environments/environment';
import { AuthService } from '../../core/services/auth.service';

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss'
})
export class HomeComponent {
  private readonly authService = inject(AuthService);

  protected readonly appName = environment.appName;
  protected readonly isAuthenticated = this.authService.isAuthenticated;
  protected readonly currentUser = this.authService.currentUser;

  protected readonly highlights = [
    {
      title: 'Structured Issue Reporting',
      description: 'Submit hardware, software, network, or access requests with supporting files.'
    },
    {
      title: 'Automatic Assignment',
      description: 'Requests route automatically based on priority and support team availability.'
    },
    {
      title: 'Clear Progress Tracking',
      description: 'Follow ticket status updates, resolution notes, and activity history in one place.'
    }
  ];
}
