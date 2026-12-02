import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  CreateTicketRequest,
  CreateTicketResponse,
  TicketAttachment,
  TicketCategory,
  TicketPriority
} from '../../../core/models/ticket.model';
import { TicketService } from '../../../core/services/ticket.service';
import { TicketAttachmentsComponent } from '../../../shared/components/ticket-attachments/ticket-attachments.component';
import {
  formatFileSize,
  getFileExtension,
  MAX_FILES_PER_TICKET,
  validateAttachmentSelection
} from '../../../shared/utils/attachment.utils';

@Component({
  selector: 'app-create-ticket',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, TicketAttachmentsComponent],
  templateUrl: './create-ticket.component.html',
  styleUrl: './create-ticket.component.scss'
})
export class CreateTicketComponent {
  private readonly fb = inject(FormBuilder);
  private readonly ticketService = inject(TicketService);

  protected readonly isSubmitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly attachmentWarning = signal<string | null>(null);
  protected readonly fileSelectionError = signal<string | null>(null);
  protected readonly isDragging = signal(false);
  protected readonly selectedFiles = signal<File[]>([]);
  protected readonly createdTicket = signal<CreateTicketResponse | null>(null);
  protected readonly uploadedAttachments = signal<TicketAttachment[]>([]);

  protected readonly maxFiles = MAX_FILES_PER_TICKET;
  protected readonly formatSize = formatFileSize;
  protected readonly getExt = getFileExtension;

  protected readonly categories: TicketCategory[] = [
    'Hardware',
    'Software',
    'Network',
    'Access'
  ];

  protected readonly priorities: TicketPriority[] = [
    'Low',
    'Medium',
    'High',
    'Critical'
  ];

  protected readonly ticketForm = this.fb.nonNullable.group({
    title: [
      '',
      [Validators.required, Validators.minLength(3), Validators.maxLength(200)]
    ],
    description: [
      '',
      [Validators.required, Validators.minLength(10), Validators.maxLength(4000)]
    ],
    category: ['' as TicketCategory | '', Validators.required],
    priority: ['Medium' as TicketPriority, Validators.required]
  });

  protected get titleControl() {
    return this.ticketForm.controls.title;
  }

  protected get descriptionControl() {
    return this.ticketForm.controls.description;
  }

  protected get categoryControl() {
    return this.ticketForm.controls.category;
  }

  protected get priorityControl() {
    return this.ticketForm.controls.priority;
  }

  protected onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      this.stageFiles(Array.from(input.files));
      input.value = '';
    }
  }

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    this.isDragging.set(true);
  }

  protected onDragLeave(event: DragEvent): void {
    event.preventDefault();
    this.isDragging.set(false);
  }

  protected onDrop(event: DragEvent): void {
    event.preventDefault();
    this.isDragging.set(false);
    const files = event.dataTransfer?.files;
    if (files && files.length > 0) {
      this.stageFiles(Array.from(files));
    }
  }

  protected removeSelectedFile(index: number): void {
    this.selectedFiles.update((files) => files.filter((_, i) => i !== index));
    this.fileSelectionError.set(null);
  }

  protected submitTicket(): void {
    this.errorMessage.set(null);
    this.attachmentWarning.set(null);
    this.createdTicket.set(null);
    this.uploadedAttachments.set([]);

    if (this.ticketForm.invalid) {
      this.ticketForm.markAllAsTouched();
      return;
    }

    if (this.isSubmitting()) {
      return;
    }

    const formValue = this.ticketForm.getRawValue();
    const request: CreateTicketRequest = {
      title: formValue.title.trim(),
      description: formValue.description.trim(),
      category: formValue.category as TicketCategory,
      priority: formValue.priority
    };

    const filesToUpload = [...this.selectedFiles()];
    this.isSubmitting.set(true);

    this.ticketService.createTicket(request).subscribe({
      next: (response) => {
        if (!response.success || !response.data) {
          this.errorMessage.set(response.message || 'Ticket could not be created.');
          this.isSubmitting.set(false);
          return;
        }

        const ticket = response.data;

        if (filesToUpload.length === 0) {
          this.finishTicketCreation(ticket, []);
          return;
        }

        this.ticketService.uploadAttachments(ticket.id, filesToUpload).subscribe({
          next: (uploadRes) => {
            this.finishTicketCreation(ticket, uploadRes.data ?? []);
          },
          error: (uploadErr: HttpErrorResponse) => {
            this.finishTicketCreation(ticket, []);
            this.attachmentWarning.set(
              uploadErr.error?.message ??
                'Ticket was created, but attachments failed to upload. You can retry below.'
            );
          }
        });
      },
      error: (error: HttpErrorResponse) => {
        this.errorMessage.set(
          error.error?.message ??
            error.error?.title ??
            'Unable to create ticket. Please try again.'
        );
        this.isSubmitting.set(false);
      }
    });
  }

  protected clearMessages(): void {
    this.errorMessage.set(null);
    this.attachmentWarning.set(null);
  }

  private finishTicketCreation(
    ticket: CreateTicketResponse,
    attachments: TicketAttachment[]
  ): void {
    this.createdTicket.set(ticket);
    this.uploadedAttachments.set(attachments);
    this.selectedFiles.set([]);
    this.fileSelectionError.set(null);

    this.ticketForm.reset({
      title: '',
      description: '',
      category: '',
      priority: 'Medium'
    });

    this.isSubmitting.set(false);
  }

  private stageFiles(incoming: File[]): void {
    const { accepted, errors } = validateAttachmentSelection(incoming, this.selectedFiles(), 0);
    if (accepted.length > 0) {
      this.selectedFiles.update((current) => [...current, ...accepted]);
    }
    this.fileSelectionError.set(errors.length > 0 ? errors.join(' ') : null);
  }
}
