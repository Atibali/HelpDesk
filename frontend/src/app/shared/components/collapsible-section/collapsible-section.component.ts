import { Component, OnInit, input, signal } from '@angular/core';

/**
 * Reusable collapsible accordion section for metadata sidebars and grouped details.
 */
@Component({
  selector: 'app-collapsible-section',
  standalone: true,
  template: `
    <div class="collapsible-block">
      <button
        type="button"
        class="collapsible-trigger"
        [attr.aria-expanded]="open()"
        (click)="toggle()"
      >
        <span class="collapsible-title">{{ title() }}</span>
        <svg
          class="collapsible-chevron"
          [class.rotated]="!open()"
          width="16"
          height="16"
          viewBox="0 0 24 24"
          fill="none"
          stroke="currentColor"
          stroke-width="2"
          stroke-linecap="round"
          stroke-linejoin="round"
          aria-hidden="true"
        >
          <path d="m6 9 6 6 6-6" />
        </svg>
      </button>

      @if (open()) {
        <div class="collapsible-content">
          <ng-content />
        </div>
      }
    </div>
  `,
  styles: [
    `
      .collapsible-block {
        padding: 1rem 1.25rem;
      }

      .collapsible-trigger {
        width: 100%;
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 0.5rem;
        background: transparent;
        border: none;
        padding: 0;
        cursor: pointer;
        text-align: left;
        color: var(--hd-text-muted);
        transition: color 0.15s ease;

        &:hover {
          color: var(--hd-text);
        }
      }

      .collapsible-title {
        font-size: 0.72rem;
        font-weight: 700;
        text-transform: uppercase;
        letter-spacing: 0.06em;
      }

      .collapsible-chevron {
        flex-shrink: 0;
        transition: transform 0.2s ease;

        &.rotated {
          transform: rotate(-90deg);
        }
      }

      .collapsible-content {
        margin-top: 0.85rem;
      }
    `
  ]
})
export class CollapsibleSectionComponent implements OnInit {
  readonly title = input.required<string>();
  readonly defaultOpen = input<boolean>(true);
  protected readonly open = signal(true);

  ngOnInit(): void {
    this.open.set(this.defaultOpen());
  }

  protected toggle(): void {
    this.open.update((prev) => !prev);
  }
}
