import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  SupportCapacitySummary,
  SupportMemberStatus
} from '../../core/models/support.model';
import { TicketCategory } from '../../core/models/ticket.model';
import { AuthService } from '../../core/services/auth.service';
import { SupportService } from '../../core/services/support.service';

@Component({
  selector: 'app-support-capacity',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './support-capacity.component.html',
  styleUrl: './support-capacity.component.scss'
})
export class SupportCapacityComponent implements OnInit {
  private readonly supportService = inject(SupportService);
  private readonly authService = inject(AuthService);

  protected readonly isAdmin = computed(() => this.authService.userRole() === 'Admin');
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);

  protected readonly myStatus = signal<SupportMemberStatus | null>(null);
  protected readonly summary = signal<SupportCapacitySummary | null>(null);
  protected readonly members = signal<SupportMemberStatus[]>([]);

  protected defaultCapacityInput = 3;
  protected autoAssignInput = true;

  protected readonly editingMember = signal<SupportMemberStatus | null>(null);
  protected editAvailable = true;
  protected editEligible = true;
  protected editMaxTickets = 3;
  protected editSpecialty: TicketCategory | '' = '';

  protected readonly categories: TicketCategory[] = ['Hardware', 'Software', 'Network', 'Access'];

  ngOnInit(): void {
    this.loadData();
  }

  protected loadData(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    if (this.isAdmin()) {
      this.supportService.getOverview().subscribe({
        next: (res) => {
          if (res.data) {
            this.summary.set(res.data.summary);
            this.members.set(res.data.members);
            this.defaultCapacityInput = res.data.summary.defaultSupportCapacity;
            this.autoAssignInput = res.data.summary.autoAssignmentEnabled;
          }
          this.loading.set(false);
        },
        error: (err: unknown) => {
          this.loading.set(false);
          this.errorMessage.set(this.extractError(err, 'Unable to load support capacity data.'));
        }
      });
      return;
    }

    this.supportService.getMyStatus().subscribe({
      next: (res) => {
        this.myStatus.set(res.data);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.errorMessage.set(this.extractError(err, 'Unable to load availability status.'));
      }
    });
  }

  protected toggleMyAvailability(): void {
    const current = this.myStatus();
    if (!current || this.saving()) return;

    this.saving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.supportService.updateMyAvailability(!current.isAvailable).subscribe({
      next: (res) => {
        this.myStatus.set(res.data);
        this.successMessage.set(res.message);
        this.saving.set(false);
      },
      error: (err: unknown) => {
        this.errorMessage.set(this.extractError(err, 'Unable to update availability.'));
        this.saving.set(false);
      }
    });
  }

  protected saveSettings(): void {
    if (this.saving()) return;

    this.saving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.supportService
      .updateCapacitySettings({
        defaultSupportCapacity: Number(this.defaultCapacityInput),
        autoAssignmentEnabled: this.autoAssignInput
      })
      .subscribe({
        next: (res) => {
          this.summary.set(res.data);
          this.successMessage.set(res.message);
          this.saving.set(false);
          this.loadData();
        },
        error: (err: unknown) => {
          this.errorMessage.set(this.extractError(err, 'Unable to update settings.'));
          this.saving.set(false);
        }
      });
  }

  protected openEditMember(member: SupportMemberStatus): void {
    this.editingMember.set(member);
    this.editAvailable = member.isAvailable;
    this.editEligible = member.isEligibleForAutoAssign;
    this.editMaxTickets = member.maxActiveTickets;
    this.editSpecialty = (member.specialtyCategory as TicketCategory | null) ?? '';
    this.errorMessage.set(null);
    this.successMessage.set(null);
  }

  protected closeEditMember(): void {
    this.editingMember.set(null);
  }

  protected saveMemberConfig(): void {
    const member = this.editingMember();
    if (!member || this.saving()) return;

    this.saving.set(true);
    this.errorMessage.set(null);

    this.supportService
      .updateMemberConfig(member.userId, {
        isAvailable: this.editAvailable,
        isEligibleForAutoAssign: this.editEligible,
        maxActiveTickets: Number(this.editMaxTickets),
        specialtyCategory: this.editSpecialty ? this.editSpecialty : null
      })
      .subscribe({
        next: (res) => {
          this.editingMember.set(null);
          this.successMessage.set(res.message);
          this.saving.set(false);
          this.loadData();
        },
        error: (err: unknown) => {
          this.errorMessage.set(this.extractError(err, 'Unable to save member configuration.'));
          this.saving.set(false);
        }
      });
  }

  private extractError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const msg = (err.error as { message?: string } | null)?.message;
      if (msg) return msg;
    }
    return fallback;
  }
}
