import { Component, input } from '@angular/core';

/**
 * Reusable surface card with an optional header bar and action slot.
 */
@Component({
  selector: 'app-ui-card',
  standalone: true,
  template: `
    <section class="hd-card">
      @if (title()) {
        <header class="hd-card-header">
          <div class="hd-card-title-group">
            <ng-content select="[card-icon]" />
            <div>
              <h2 class="hd-card-title">{{ title() }}</h2>
              @if (subtitle()) {
                <p class="hd-card-subtitle">{{ subtitle() }}</p>
              }
            </div>
          </div>
          <div class="card-actions-slot">
            <ng-content select="[card-actions]" />
          </div>
        </header>
      }
      <div [class.hd-card-body]="!noPadding()">
        <ng-content />
      </div>
    </section>
  `,
  styles: [
    `
      .card-actions-slot:empty {
        display: none;
      }
    `
  ]
})
export class UiCardComponent {
  readonly title = input<string>('');
  readonly subtitle = input<string>('');
  readonly noPadding = input<boolean>(false);
}
