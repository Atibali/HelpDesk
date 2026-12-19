import { Component, input } from '@angular/core';

export type BadgeTone = 'indigo' | 'emerald' | 'amber' | 'rose' | 'sky' | 'violet' | 'slate';

/**
 * Reusable semantic pill badge for statuses, priorities, ticket IDs, and event types.
 */
@Component({
  selector: 'app-status-badge',
  standalone: true,
  template: `
    <span
      class="hd-badge"
      [attr.data-tone]="tone()"
      [attr.data-mono]="mono() ? 'true' : null"
      [attr.data-size]="size()"
    >
      @if (showDot()) {
        <span class="hd-badge-dot" aria-hidden="true"></span>
      }
      {{ label() }}
    </span>
  `
})
export class StatusBadgeComponent {
  readonly label = input.required<string>();
  readonly tone = input<BadgeTone>('slate');
  readonly showDot = input<boolean>(false);
  readonly mono = input<boolean>(false);
  readonly size = input<'sm' | 'md'>('md');
}
