import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, Input, OnChanges, SimpleChanges, inject, signal } from '@angular/core';
import { TicketAttachment } from '../../../core/models/ticket.model';
import { TicketService } from '../../../core/services/ticket.service';
import { StatusBadgeComponent } from '../status-badge/status-badge.component';
import { UiCardComponent } from '../ui-card/ui-card.component';
import {
  formatFileSize,
  getFileExtension,
  MAX_FILES_PER_TICKET,
  validateAttachmentSelection
} from '../../utils/attachment.utils';

@Component({
  selector: 'app-ticket-attachments',
  standalone: true,
  imports: [DatePipe, UiCardComponent, StatusBadgeComponent],
  templateUrl: './ticket-attachments.component.html',
  styleUrl: './ticket-attachments.component.scss'
})
export class TicketAttachmentsComponent implements OnChanges {
  private readonly ticketService = inject(TicketService);

  @Input({ required: true }) ticketId!: number;
  @Input() canUpload = true;
  @Input() canDelete = true;
  @Input() initialAttachments: TicketAttachment[] | null = null;

  protected readonly attachments = signal<TicketAttachment[]>([]);
  protected readonly selectedFiles = signal<File[]>([]);
  protected readonly loading = signal(false);
  protected readonly uploading = signal(false);
  protected readonly isDragging = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly downloadingId = signal<number | null>(null);
  protected readonly deletingId = signal<number | null>(null);

  protected readonly maxFiles = MAX_FILES_PER_TICKET;
  protected readonly formatSize = formatFileSize;
  protected readonly getExt = getFileExtension;

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['initialAttachments'] && this.initialAttachments) {
      this.attachments.set(this.initialAttachments);
    }

    if (changes['ticketId'] && this.ticketId) {
      if (!this.initialAttachments) {
        this.loadAttachments();
      }
      this.selectedFiles.set([]);
      this.errorMessage.set(null);
    }
  }

  protected loadAttachments(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.ticketService.getAttachments(this.ticketId).subscribe({
      next: (res) => {
        this.attachments.set(res.data ?? []);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.errorMessage.set(this.extractError(err, 'Failed to load attachments.'));
      }
    });
  }

  protected onFileInputChange(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      this.stageFiles(Array.from(input.files));
      input.value = '';
    }
  }

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    if (this.canUpload) {
      this.isDragging.set(true);
    }
  }

  protected onDragLeave(event: DragEvent): void {
    event.preventDefault();
    this.isDragging.set(false);
  }

  protected onDrop(event: DragEvent): void {
    event.preventDefault();
    this.isDragging.set(false);
    if (!this.canUpload) {
      return;
    }

    const files = event.dataTransfer?.files;
    if (files && files.length > 0) {
      this.stageFiles(Array.from(files));
    }
  }

  protected removeSelectedFile(index: number): void {
    this.selectedFiles.update((list) => list.filter((_, i) => i !== index));
    this.errorMessage.set(null);
  }

  protected uploadSelectedFiles(): void {
    const files = this.selectedFiles();
    if (files.length === 0 || this.uploading()) {
      return;
    }

    this.uploading.set(true);
    this.errorMessage.set(null);

    this.ticketService.uploadAttachments(this.ticketId, files).subscribe({
      next: (res) => {
        const added = res.data ?? [];
        this.attachments.update((current) => [...added, ...current]);
        this.selectedFiles.set([]);
        this.uploading.set(false);
      },
      error: (err: unknown) => {
        this.uploading.set(false);
        this.errorMessage.set(this.extractError(err, 'Unable to upload selected files.'));
      }
    });
  }

  protected downloadFile(attachment: TicketAttachment): void {
    if (this.downloadingId() === attachment.id) {
      return;
    }

    this.downloadingId.set(attachment.id);
    this.errorMessage.set(null);

    this.ticketService.downloadAttachment(this.ticketId, attachment.id).subscribe({
      next: (blob) => {
        const objectUrl = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = objectUrl;
        link.download = attachment.originalFileName;
        link.click();
        URL.revokeObjectURL(objectUrl);
        this.downloadingId.set(null);
      },
      error: (err: unknown) => {
        this.downloadingId.set(null);
        this.errorMessage.set(this.extractError(err, 'Unable to download attachment.'));
      }
    });
  }

  protected deleteFile(attachment: TicketAttachment): void {
    if (this.deletingId() === attachment.id) {
      return;
    }

    this.deletingId.set(attachment.id);
    this.errorMessage.set(null);

    this.ticketService.deleteAttachment(this.ticketId, attachment.id).subscribe({
      next: () => {
        this.attachments.update((current) => current.filter((a) => a.id !== attachment.id));
        this.deletingId.set(null);
      },
      error: (err: unknown) => {
        this.deletingId.set(null);
        this.errorMessage.set(this.extractError(err, 'Unable to delete attachment.'));
      }
    });
  }

  private stageFiles(incoming: File[]): void {
    const { accepted, errors } = validateAttachmentSelection(
      incoming,
      this.selectedFiles(),
      this.attachments().length
    );

    if (accepted.length > 0) {
      this.selectedFiles.update((current) => [...current, ...accepted]);
    }

    this.errorMessage.set(errors.length > 0 ? errors.join(' ') : null);
  }

  private extractError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const msg = (err.error as { message?: string } | null)?.message;
      if (msg) {
        return msg;
      }
    }
    return fallback;
  }
}
