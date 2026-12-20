import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { SystemConfig } from '../../../core/models/admin.model';
import { AdminService } from '../../../core/services/admin.service';
import { UiCardComponent } from '../../../shared/components/ui-card/ui-card.component';

@Component({
  selector: 'app-admin-settings',
  standalone: true,
  imports: [FormsModule, DatePipe, UiCardComponent],
  template: `
    <div class="hd-page settings-page">
      <header class="hd-page-header">
        <div>
          <h1>System Configuration</h1>
          <p>Manage default assignment capacity, attachment limits, and ticket numbering.</p>
        </div>
        <button type="button" class="hd-btn hd-btn-secondary" (click)="loadSettings()">
          Refresh
        </button>
      </header>

      @if (feedbackMessage(); as msg) {
        <div class="hd-banner hd-banner-success" role="status">{{ msg }}</div>
      }
      @if (errorMessage(); as err) {
        <div class="hd-banner hd-banner-error" role="alert">{{ err }}</div>
      }

      @if (loading()) {
        <div class="hd-card hd-state-box">Loading system settings...</div>
      } @else {
        <app-ui-card
          title="Platform Settings"
          [subtitle]="
            lastUpdatedAtUtc()
              ? 'Last updated ' + (lastUpdatedAtUtc() | date: 'medium')
              : ''
          "
        >
          <form class="config-form" (ngSubmit)="saveSettings()">
            <div class="form-grid">
              <div class="hd-field">
                <label for="defaultCap">Default Support Capacity (1–50)</label>
                <input
                  id="defaultCap"
                  class="hd-input"
                  name="defaultCap"
                  type="number"
                  min="1"
                  max="50"
                  [(ngModel)]="defaultCapacity"
                  required
                />
              </div>

              <div class="hd-field">
                <label for="maxMb">Max Attachment Size (MB, 1–50)</label>
                <input
                  id="maxMb"
                  class="hd-input"
                  name="maxMb"
                  type="number"
                  min="1"
                  max="50"
                  [(ngModel)]="maxAttachmentMb"
                  required
                />
              </div>

              <div class="hd-field">
                <label for="prefix">Ticket Number Prefix (2–12 chars)</label>
                <input
                  id="prefix"
                  class="hd-input"
                  name="prefix"
                  type="text"
                  maxlength="12"
                  [(ngModel)]="ticketPrefix"
                  required
                />
              </div>

              <div class="checkbox-field">
                <label class="checkbox-inline">
                  <input type="checkbox" name="autoAssign" [(ngModel)]="autoAssignEnabled" />
                  <span>Enable Automatic Ticket Assignment</span>
                </label>
              </div>
            </div>

            <div class="hd-field">
              <label for="extensions">Allowed Attachment Extensions (comma-separated)</label>
              <input
                id="extensions"
                class="hd-input"
                name="extensions"
                type="text"
                maxlength="300"
                [(ngModel)]="allowedExtensions"
                required
              />
            </div>

            <div class="form-actions">
              <button type="submit" class="hd-btn hd-btn-primary" [disabled]="saving()">
                {{ saving() ? 'Saving...' : 'Save Configuration' }}
              </button>
            </div>
          </form>
        </app-ui-card>
      }
    </div>
  `,
  styles: `
    .settings-page { max-width: 980px; }
    .config-form { display: flex; flex-direction: column; gap: 1rem; }
    .form-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 1rem; }
    .checkbox-field { display: flex; align-items: flex-end; }
    .checkbox-inline { display: inline-flex; align-items: center; gap: 0.5rem; font-size: 0.85rem; font-weight: 600; color: var(--hd-text-body); padding: 0.55rem 0; cursor: pointer; }
    .form-actions { display: flex; justify-content: flex-end; padding-top: 0.5rem; border-top: 1px solid var(--hd-border-subtle); }
  `
})
export class AdminSettingsComponent implements OnInit {
  private readonly adminService = inject(AdminService);

  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly feedbackMessage = signal<string | null>(null);
  protected readonly lastUpdatedAtUtc = signal<string | null>(null);

  protected defaultCapacity = 3;
  protected autoAssignEnabled = true;
  protected maxAttachmentMb = 10;
  protected allowedExtensions = '.pdf,.png,.jpg,.jpeg,.txt,.log,.docx,.xlsx';
  protected ticketPrefix = 'TKT';

  ngOnInit(): void {
    this.loadSettings();
  }

  protected loadSettings(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.adminService.getSettings().subscribe({
      next: (res) => {
        if (res.data) this.applyConfig(res.data);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.errorMessage.set(this.extractError(err, 'Unable to load system settings.'));
      }
    });
  }

  protected saveSettings(): void {
    if (this.saving()) return;

    this.saving.set(true);
    this.errorMessage.set(null);
    this.feedbackMessage.set(null);

    this.adminService
      .updateSettings({
        defaultSupportCapacity: Number(this.defaultCapacity),
        autoAssignmentEnabled: this.autoAssignEnabled,
        maxAttachmentSizeBytes: Math.round(Number(this.maxAttachmentMb) * 1024 * 1024),
        allowedAttachmentExtensions: this.allowedExtensions.trim(),
        ticketNumberPrefix: this.ticketPrefix.trim().toUpperCase()
      })
      .subscribe({
        next: (res) => {
          this.saving.set(false);
          if (res.data) this.applyConfig(res.data);
          this.feedbackMessage.set(res.message || 'System configuration updated.');
        },
        error: (err: unknown) => {
          this.saving.set(false);
          this.errorMessage.set(this.extractError(err, 'Unable to save system configuration.'));
        }
      });
  }

  private applyConfig(config: SystemConfig): void {
    this.defaultCapacity = config.defaultSupportCapacity;
    this.autoAssignEnabled = config.autoAssignmentEnabled;
    this.maxAttachmentMb = Math.max(1, Math.round(config.maxAttachmentSizeBytes / (1024 * 1024)));
    this.allowedExtensions = config.allowedAttachmentExtensions;
    this.ticketPrefix = config.ticketNumberPrefix;
    this.lastUpdatedAtUtc.set(config.lastUpdatedAtUtc);
  }

  private extractError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const apiMsg = (err.error as { message?: string } | null)?.message;
      if (apiMsg) return apiMsg;
    }
    return fallback;
  }
}
