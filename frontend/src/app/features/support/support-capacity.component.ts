import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import {
  AssignmentQueueOverview,
  SupportCapacitySummary,
  SupportMemberStatus
} from '../../core/models/support.model';
import { TicketCategory } from '../../core/models/ticket.model';
import { AuthService } from '../../core/services/auth.service';
import { SupportService } from '../../core/services/support.service';
import { PaginationComponent } from '../../shared/components/pagination/pagination.component';
import { StatusBadgeComponent } from '../../shared/components/status-badge/status-badge.component';
import { UiCardComponent } from '../../shared/components/ui-card/ui-card.component';
import { getPriorityTone } from '../../shared/utils/ticket-ui.utils';

@Component({
  selector: 'app-support-capacity',
  standalone: true,
  imports: [
    FormsModule,
    RouterLink,
    DatePipe,
    PaginationComponent,
    UiCardComponent,
    StatusBadgeComponent
  ],
  templateUrl: './support-capacity.component.html',
  styleUrl: './support-capacity.component.scss'
})
export class SupportCapacityComponent implements OnInit {
  private readonly supportService = inject(SupportService);
  private readonly authService = inject(AuthService);

  protected readonly isAdmin = computed(() => this.authService.userRole() === 'Admin');
  protected readonly getPriorityTone = getPriorityTone;
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);

  protected readonly myStatus = signal<SupportMemberStatus | null>(null);
  protected readonly summary = signal<SupportCapacitySummary | null>(null);
  protected readonly members = signal<SupportMemberStatus[]>([]);
  protected readonly memberPage = signal(1);
  protected readonly memberPageSize = signal(10);
  protected readonly visibleMembers = computed(() => {
    const start = (this.memberPage() - 1) * this.memberPageSize();
    return this.members().slice(start, start + this.memberPageSize());
  });
  protected readonly queueOverview = signal<AssignmentQueueOverview | null>(null);
  protected readonly recentActivityRequested = signal(false);
  protected queuedPage = 1;
  protected queuedPageSize = 10;
  protected recentLogsPage = 1;
  protected recentLogsPageSize = 10;

  protected defaultCapacityInput = 3;
  protected autoAssignInput = true;

  protected readonly editingMember = signal<SupportMemberStatus | null>(null);
  protected editAvailable = true;
  protected editEligible = true;
  protected editCrossDepartment = true;
  protected editMaxTickets = 3;
  protected editSkills: TicketCategory[] = [];

  protected readonly categories: TicketCategory[] = ['Hardware', 'Software', 'Network', 'Access'];

  ngOnInit(): void {
    this.loadData();
  }

  protected loadData(includeRecentLogs = false): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    if (this.isAdmin()) {
      forkJoin({
        overview: this.supportService.getOverview(),
        queue: this.supportService.getQueueOverview(
          this.queuedPage,
          this.queuedPageSize,
          this.recentLogsPage,
          this.recentLogsPageSize,
          includeRecentLogs
        )
      }).subscribe({
        next: ({ overview, queue }) => {
          if (overview.data) {
            this.summary.set(overview.data.summary);
            this.members.set(overview.data.members);
            this.defaultCapacityInput = overview.data.summary.defaultSupportCapacity;
            this.autoAssignInput = overview.data.summary.autoAssignmentEnabled;
          }
          this.queueOverview.set(queue.data);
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
    this.editCrossDepartment = member.canHandleCrossDepartment ?? true;
    this.editMaxTickets = member.maxActiveTickets;

    if (member.skillCategories) {
      this.editSkills = member.skillCategories.filter((c): c is TicketCategory =>
        this.categories.includes(c as TicketCategory)
      );
    } else if (
      member.specialtyCategory &&
      this.categories.includes(member.specialtyCategory as TicketCategory)
    ) {
      this.editSkills = [member.specialtyCategory as TicketCategory];
    } else {
      this.editSkills = [];
    }

    this.errorMessage.set(null);
    this.successMessage.set(null);
  }

  protected hasEditSkill(cat: TicketCategory): boolean {
    return this.editSkills.includes(cat);
  }

  protected toggleEditSkill(cat: TicketCategory): void {
    if (this.editSkills.includes(cat)) {
      this.editSkills = this.editSkills.filter((c) => c !== cat);
    } else {
      this.editSkills = this.categories.filter((c) => c === cat || this.editSkills.includes(c));
    }
  }

  protected memberSkills(member: SupportMemberStatus): string[] {
    if (member.skillCategories) {
      return member.skillCategories;
    }
    return member.specialtyCategory ? [String(member.specialtyCategory)] : [];
  }

  protected closeEditMember(): void {
    this.editingMember.set(null);
  }

  protected goToQueuedPage(page: number): void {
    this.queuedPage = page;
    this.loadQueue();
  }

  protected onQueuedPageSizeChange(nextSize?: number): void {
    if (nextSize !== undefined) {
      this.queuedPageSize = nextSize;
    }
    this.queuedPage = 1;
    this.loadQueue();
  }

  protected goToRecentLogsPage(page: number): void {
    this.recentLogsPage = page;
    this.loadQueue(true);
  }

  protected onRecentLogsPageSizeChange(nextSize?: number): void {
    if (nextSize !== undefined) {
      this.recentLogsPageSize = nextSize;
    }
    this.recentLogsPage = 1;
    this.loadQueue(true);
  }

  protected loadRecentActivity(): void {
    this.recentActivityRequested.set(true);
    this.loadQueue(true);
  }

  private loadQueue(includeRecentLogs = this.recentActivityRequested()): void {
    this.supportService
      .getQueueOverview(
        this.queuedPage,
        this.queuedPageSize,
        this.recentLogsPage,
        this.recentLogsPageSize,
        includeRecentLogs
      )
      .subscribe({
        next: (res) => this.queueOverview.set(res.data),
        error: (err: unknown) =>
          this.errorMessage.set(this.extractError(err, 'Unable to load assignment queue.'))
      });
  }

  protected queuedPageCount(totalCount: number, pageSize: number): number {
    return totalCount === 0 ? 1 : Math.ceil(totalCount / pageSize);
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
        specialtyCategory: this.editSkills[0] ?? null,
        skillCategories: [...this.editSkills],
        canHandleCrossDepartment: this.editCrossDepartment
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
