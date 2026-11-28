import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';

@Component({
  selector: 'app-coming-soon',
  standalone: true,
  imports: [RouterLink],
  template: `
    <div class="placeholder-card">
      <span class="badge">{{ phase }}</span>
      <h1>{{ title }}</h1>
      <p>{{ description }}</p>
      <a class="back-link" routerLink="/overview">← Back to Phase 0 Overview</a>
    </div>
  `,
  styles: `
    .placeholder-card {
      background: #ffffff;
      border: 1px solid #e2e8f0;
      border-radius: 12px;
      padding: 2rem;
      max-width: 640px;
    }
    .badge {
      display: inline-block;
      background: #eef2ff;
      color: #4338ca;
      font-size: 0.75rem;
      font-weight: 600;
      padding: 0.25rem 0.65rem;
      border-radius: 999px;
      margin-bottom: 0.75rem;
    }
    h1 {
      margin: 0 0 0.5rem;
      font-size: 1.3rem;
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
  protected readonly title = this.route.snapshot.data['title'] ?? 'Module Planned';
  protected readonly phase = this.route.snapshot.data['phase'] ?? 'Upcoming Phase';
  protected readonly description =
    this.route.snapshot.data['description'] ??
    'This route is scaffolded in Phase 0 and will be implemented in its scheduled development phase.';
}
