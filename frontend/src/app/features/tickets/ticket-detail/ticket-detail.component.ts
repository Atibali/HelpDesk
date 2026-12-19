import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  ReviewDecision,
  TicketCategory,
  TicketDetail,
  TicketPriority
} from '../../../core/models/ticket.model';
import { TicketService } from '../../../core/services/ticket.service';
import { CollapsibleSectionComponent } from '../../../shared/components/collapsible-section/collapsible-section.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import { TicketAttachmentsComponent } from '../../../shared/components/ticket-attachments/ticket-attachments.component';
import { TicketTimelineComponent } from '../../../shared/components/ticket-timeline/ticket-timeline.component';
import { UiCardComponent } from '../../../shared/components/ui-card/ui-card.component';
import {
  getInitials,
  getPriorityTone,
  getReviewTone,
  getStatusTone
} from '../../../shared/utils/ticket-ui.utils';
import { trimmedMinLength } from '../../../shared/utils/trimmed-min-length.validator';

type ActionPanel = 'none' | 'edit' | 'resolve' | 'reopen' | 'close' | 'review';

@Component({
  selector: 'app-ticket-detail',
  standalone: true,
  imports: [
    RouterLink,
    DatePipe,
    ReactiveFormsModule,
    FormsModule,
    TicketAttachmentsComponent,
    TicketTimelineComponent,
    UiCardComponent,
    StatusBadgeComponent,
    CollapsibleSectionComponent
  ],
  templateUrl: './ticket-detail.component.html',
  styleUrl: './ticket-detail.component.scss'
})
export class TicketDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly fb = inject(FormBuilder);
  private readonly ticketService = inject(TicketService);

  protected readonly loading = signal(true);
  protected readonly working = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);
  protected readonly actionSuccess = signal<string | null>(null);
  protected readonly activePanel = signal<ActionPanel>('none');
  protected readonly ticket = signal<TicketDetail | null>(null);
  protected readonly timelineRefreshTick = signal(0);
  protected readonly copiedTicketId = signal(false);

  protected readonly getStatusTone = getStatusTone;
  protected readonly getPriorityTone = getPriorityTone;
  protected readonly getReviewTone = getReviewTone;
  protected readonly getInitials = getInitials;

  protected readonly categories: TicketCategory[] = ['Hardware', 'Software', 'Network', 'Access'];
  protected readonly priorities: TicketPriority[] = ['Low', 'Medium', 'High', 'Critical'];

  protected resolutionNotes = '';
  protected reopenReason = '';
  protected closeRemarks = '';
  protected reviewDecision: ReviewDecision = 'Approved';
  protected reviewRemarks = '';
  protected commentText = '';
  protected isInternalNote = false;

  protected readonly editForm = this.fb.nonNullable.group({
    title: ['', [Validators.required, trimmedMinLength(3), Validators.maxLength(200)]],
    description: ['', [Validators.required, trimmedMinLength(10), Validators.maxLength(4000)]],
    category: ['Hardware' as TicketCategory, Validators.required],
    priority: ['Medium' as TicketPriority, Validators.required]
  });

  private currentTicketId = 0;

  ngOnInit(): void {
    this.route.paramMap.subscribe((params) => {
      const id = Number(params.get('id'));
      if (!Number.isInteger(id) || id <= 0) {
        this.loading.set(false);
        this.ticket.set(null);
        this.errorMessage.set('Invalid ticket identifier.');
        return;
      }

      this.currentTicketId = id;
      this.loadTicket();
    });
  }

  protected loadTicket(): void {
    if (!this.currentTicketId) {
      return;
    }

    this.loading.set(true);
    this.errorMessage.set(null);

    this.ticketService.getTicketById(this.currentTicketId).subscribe({
      next: (res) => {
        this.ticket.set(res.data);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.ticket.set(null);
        this.loading.set(false);
        this.errorMessage.set(this.extractError(err, 'Unable to load ticket details.'));
      }
    });
  }

  protected openPanel(panel: ActionPanel): void {
    this.actionError.set(null);
    this.actionSuccess.set(null);

    if (this.activePanel() === panel) {
      this.activePanel.set('none');
      return;
    }

    const current = this.ticket();
    if (panel === 'edit' && current) {
      this.editForm.reset({
        title: current.title,
        description: current.description,
        category: current.category as TicketCategory,
        priority: current.priority as TicketPriority
      });
    }

    if (panel === 'resolve') this.resolutionNotes = '';
    if (panel === 'reopen') this.reopenReason = '';
    if (panel === 'close') this.closeRemarks = '';
    if (panel === 'review') {
      this.reviewDecision = 'Approved';
      this.reviewRemarks = '';
    }

    this.activePanel.set(panel);
  }

  protected openApprovalPanel(decision: ReviewDecision): void {
    this.actionError.set(null);
    this.actionSuccess.set(null);

    if (this.activePanel() === 'review' && this.reviewDecision === decision) {
      this.activePanel.set('none');
      return;
    }

    this.reviewDecision = decision;
    this.reviewRemarks = '';
    this.activePanel.set('review');
  }

  protected startWork(): void {
    const current = this.ticket();
    if (!current || this.working()) return;

    this.runAction(() =>
      this.ticketService.changeStatus(current.id, { targetStatus: 'InProgress' })
    );
  }

  protected submitEdit(): void {
    const current = this.ticket();
    if (!current || this.working()) return;

    if (this.editForm.invalid) {
      this.editForm.markAllAsTouched();
      return;
    }

    const raw = this.editForm.getRawValue();
    this.runAction(() =>
      this.ticketService.updateTicket(current.id, {
        title: raw.title.trim(),
        description: raw.description.trim(),
        category: raw.category,
        priority: raw.priority
      })
    );
  }

  protected submitResolve(): void {
    const current = this.ticket();
    if (!current || this.working()) return;

    if (this.resolutionNotes.trim().length < 5) {
      this.actionError.set('Please enter at least 5 characters of resolution notes.');
      return;
    }

    this.runAction(() =>
      this.ticketService.resolveTicket(current.id, { resolutionNotes: this.resolutionNotes.trim() })
    );
  }

  protected submitReopen(): void {
    const current = this.ticket();
    if (!current || this.working()) return;

    if (this.reopenReason.trim().length < 5) {
      this.actionError.set('Please provide a reopen reason of at least 5 characters.');
      return;
    }

    this.runAction(() =>
      this.ticketService.reopenTicket(current.id, { reason: this.reopenReason.trim() })
    );
  }

  protected submitClose(): void {
    const current = this.ticket();
    if (!current || this.working()) return;

    this.runAction(() =>
      this.ticketService.closeTicket(current.id, { remarks: this.closeRemarks.trim() || null })
    );
  }

  protected submitReview(): void {
    const current = this.ticket();
    if (!current || this.working()) return;

    const remarks = this.reviewRemarks.trim();
    if (this.reviewDecision === 'Rejected' && remarks.length < 5) {
      this.actionError.set('Please enter a rejection reason of at least 5 characters.');
      return;
    }

    this.runAction(() =>
      this.ticketService.reviewTicket(current.id, {
        decision: this.reviewDecision,
        remarks: remarks || null
      })
    );
  }

  protected submitComment(): void {
    const current = this.ticket();
    if (!current || this.working()) return;

    const text = this.commentText.trim();
    if (text.length < 2) {
      this.actionError.set('Comment must contain at least 2 characters.');
      return;
    }

    this.working.set(true);
    this.actionError.set(null);
    this.actionSuccess.set(null);

    this.ticketService
      .addComment(current.id, { commentText: text, isInternalNote: this.isInternalNote })
      .subscribe({
        next: (res) => {
          if (res.data) {
            this.ticket.update((t) =>
              t ? { ...t, comments: [...t.comments, res.data!] } : t
            );
          }
          this.commentText = '';
          this.isInternalNote = false;
          this.actionSuccess.set(res.message);
          this.working.set(false);
          this.timelineRefreshTick.update((v) => v + 1);
        },
        error: (err: unknown) => {
          this.actionError.set(this.extractError(err, 'Unable to post comment.'));
          this.working.set(false);
        }
      });
  }

  protected formatStatusLabel(status: string): string {
    return status === 'InProgress' ? 'In Progress' : status;
  }

  protected copyTicketNumber(ticketNumber: string): void {
    if (typeof navigator !== 'undefined' && navigator.clipboard?.writeText) {
      void navigator.clipboard.writeText(ticketNumber);
    }
    this.copiedTicketId.set(true);
    setTimeout(() => this.copiedTicketId.set(false), 1800);
  }

  protected dismissActionFeedback(): void {
    this.actionSuccess.set(null);
    this.actionError.set(null);
  }

  private runAction(call: () => ReturnType<TicketService['getTicketById']>): void {
    this.working.set(true);
    this.actionError.set(null);
    this.actionSuccess.set(null);

    call().subscribe({
      next: (res) => {
        if (res.data) {
          this.ticket.set(res.data);
        }
        this.activePanel.set('none');
        this.actionSuccess.set(res.message);
        this.working.set(false);
        this.timelineRefreshTick.update((v) => v + 1);
      },
      error: (err: unknown) => {
        this.actionError.set(this.extractError(err, 'Action could not be completed.'));
        this.working.set(false);
      }
    });
  }

  private extractError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const msg = (err.error as { message?: string } | null)?.message;
      if (msg) return msg;
      if (err.status === 404) return 'Ticket not found.';
    }
    return fallback;
  }
}
