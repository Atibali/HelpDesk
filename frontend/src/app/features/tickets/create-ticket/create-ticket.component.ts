import { Component, inject, signal } from "@angular/core";
import {
    FormBuilder,
    ReactiveFormsModule,
    Validators
} from '@angular/forms';

import { RouterLink } from "@angular/router";
import { HttpErrorResponse } from "@angular/common/http";

import { TicketService } from "../../../core/services/ticket.service";
import { CreateTicketRequest,CreateTicketResponse,TicketCategory,TicketPriority } from "../../../core/models/ticket.model";

@Component({
    selector: 'app-create-ticket',
    standalone: true,
    imports: [ReactiveFormsModule,RouterLink],
    templateUrl: './create-ticket.component.html',
    styleUrl: './create-ticket.component.scss'
})
export class CreateTicketComponent {
    private readonly fb = inject(FormBuilder);
  private readonly ticketService = inject(TicketService);

  protected readonly isSubmitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly createdTicket = signal<CreateTicketResponse | null>(null);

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
    title: ['', [
      Validators.required,
      Validators.minLength(3),
      Validators.maxLength(200)
    ]],

    description: ['', [
      Validators.required,
      Validators.minLength(10),
      Validators.maxLength(4000)
    ]],

    category: [
      '' as TicketCategory | '',
      Validators.required
    ],

    priority: [
      'Medium' as TicketPriority,
      Validators.required
    ]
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

  protected submitTicket(): void {
    this.errorMessage.set(null);
    this.createdTicket.set(null);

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

    this.isSubmitting.set(true);

    this.ticketService.createTicket(request).subscribe({
      next: (response) => {
        if (!response.success || !response.data) {
          this.errorMessage.set(
            response.message || 'Ticket could not be created.'
          );
          this.isSubmitting.set(false);
          return;
        }

        this.createdTicket.set(response.data);

        this.ticketForm.reset({
          title: '',
          description: '',
          category: '',
          priority: 'Medium'
        });

        this.isSubmitting.set(false);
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
    this.createdTicket.set(null);
  }
}