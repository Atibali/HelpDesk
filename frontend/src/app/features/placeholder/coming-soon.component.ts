import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';

@Component({
  selector: 'app-coming-soon',
  standalone: true,
  imports: [RouterLink],
  template: `
    <div class="empty-card">
      <h1>{{ title }}</h1>
      <p>{{ description }}</p>
      <a class="back-link" routerLink="/dashboard">← Back to Dashboard</a>
    </div>
  `,
  styles: `
    .empty-card {
      background: #ffffff;
      border: 1px solid #e2e8f0;
      border-radius: 12px;
      padding: 2rem;
      max-width: 600px;
    }
    h1 {
      margin: 0 0 0.5rem;
      font-size: 1.25rem;
      color: #0f172a;
    }
    p {
      margin: 0 0 1.25rem;
      color: #475569;
      line-height: 1.5;
    }
    .back-link {
      color: #4f46e5;
      font-weight: 600;
      text-decoration: none;
    }
  `
})
export class ComingSoonComponent {
  private readonly route = inject(ActivatedRoute);
  protected readonly title = this.route.snapshot.data['title'] ?? 'Workspace Module';
  protected readonly description =
    this.route.snapshot.data['description'] ??
    'This section will be available shortly.';
}
