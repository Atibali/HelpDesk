import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { SystemConfig } from '../../../core/models/admin.model';
import { AdminService } from '../../../core/services/admin.service';

@Component({
  selector: 'app-admin-settings',
  standalone: true,
  imports: [FormsModule, DatePipe],
  template: `
    <div class="settings-page">
      <header class="page-header">
        <div>
          <h1>System Configuration</h1>
          <p>Manage default assignment capacity, attachment limits, and ticket numbering.</p>
        </div>
        <button type="button" class="btn-secondary" (click)="loadSettings()">Refresh</button>
      </header>

      @if (feedbackMessage(); as msg) {
        <div class="banner banner-success" role="status">{{ msg }}</div>
      }
      @if (errorMessage(); as err) {
        <div class="banner banner-error" role="alert">{{ err }}</div>
      }

      @if (loading()) {
        <section class="state-card">Loading system settings...</section>
      } @else {
        <section class="panel-card">
          <div class="panel-head">
            <h2>Platform Settings</h2>
            @if (lastUpdatedAtUtc(); as updated) {
              <span class="sub">Last updated {{ updated | date: 'medium' }}</span>
            }
          </div>

          <form class="config-form" (ngSubmit)="saveSettings()">
            <div class="form-grid">
              <div class="field">
                <label for="defaultCap">Default Support Capacity (1–50)</label>
                <input id="defaultCap" name="defaultCap" type="number" min="1" max="50" [(ngModel)]="defaultCapacity" required />
              </div>

              <div class="field">
                <label for="maxMb">Max Attachment Size (MB, 1–50)</label>
                <input id="maxMb" name="maxMb" type="number" min="1" max="50" [(ngModel)]="maxAttachmentMb" required />
              </div>

              <div class="field">
                <label for="prefix">Ticket Number Prefix (2–12 chars)</label>
                <input id="prefix" name="prefix" type="text" maxlength="12" [(ngModel)]="ticketPrefix" required />
              </div>

              <div class="field checkbox-field">
                <label>
                  <input type="checkbox" name="autoAssign" [(ngModel)]="autoAssignEnabled" />
                  Enable Automatic Ticket Assignment
                </label>
              </div>
            </div>

            <div class="field">
              <label for="extensions">Allowed Attachment Extensions (comma-separated)</label>
              <input id="extensions" name="extensions" type="text" maxlength="300" [(ngModel)]="allowedExtensions" required />
            </div>

            <div class="form-actions">
              <button type="submit" class="btn-primary" [disabled]="saving()">
                {{ saving() ? 'Saving...' : 'Save Configuration' }}
              </button>
            </div>
          </form>
        </section>
      }
    </div>
  `,
  styles: `
    .settings-page { display: flex; flex-direction: column; gap: 1.1rem; max-width: 960px; }
    .page-header { display: flex; justify-content: space-between; align-items: center; gap: 1rem; flex-wrap: wrap; }
    .page-header h1 { margin: 0 0 0.25rem; font-size: 1.35rem; color: #0f172a; }
    .page-header p { margin: 0; color: #475569; font-size: 0.9rem; }
    .panel-card { background: #fff; border: 1px solid #e2e8f0; border-radius: 12px; overflow: hidden; }
    .panel-head { padding: 0.95rem 1.25rem; border-bottom: 1px solid #e2e8f0; display: flex; justify-content: space-between; align-items: center; }
    .panel-head h2 { margin: 0; font-size: 1rem; color: #0f172a; }
    .sub { font-size: 0.8rem; color: #64748b; }
    .config-form { padding: 1.25rem; display: flex; flex-direction: column; gap: 1rem; }
    .form-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 1rem; }
    .field { display: flex; flex-direction: column; gap: 0.35rem; }
    .field label { font-size: 0.82rem; font-weight: 600; color: #334155; }
    .field input[type='text'], .field input[type='number'] { padding: 0.55rem 0.75rem; border: 1px solid #cbd5e1; border-radius: 8px; font-size: 0.88rem; }
    .checkbox-field { justify-content: flex-end; }
    .checkbox-field label { display: flex; align-items: center; gap: 0.5rem; padding: 0.55rem 0; cursor: pointer; }
    .form-actions { display: flex; justify-content: flex-end; }
    .btn-primary, .btn-secondary { border-radius: 8px; padding: 0.55rem 0.95rem; font-size: 0.86rem; font-weight: 600; cursor: pointer; border: 1px solid transparent; }
    .btn-primary { background: #4f46e5; color: #fff; }
    .btn-primary:disabled { opacity: 0.6; cursor: not-allowed; }
    .btn-secondary { background: #fff; color: #334155; border-color: #cbd5e1; }
    .banner { padding: 0.75rem 1rem; border-radius: 8px; font-size: 0.88rem; font-weight: 500; }
    .banner-success { background: #ecfdf5; border: 1px solid #a7f3d0; color: #065f46; }
    .banner-error { background: #fef2f2; border: 1px solid #fecaca; color: #991b1b; }
    .state-card { background: #fff; border: 1px solid #e2e8f0; border-radius: 12px; padding: 2rem; text-align: center; color: #64748b; }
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
