import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators
} from '@angular/forms';
import { toSignal } from '@angular/core/rxjs-interop';
import { startWith } from 'rxjs';
import { AuthService, CsrfInitializationError } from '../../../core/services/auth.service';

export interface PasswordRequirement {
  id: string;
  label: string;
  met: boolean;
}

export interface PasswordStrength {
  score: 0 | 1 | 2 | 3 | 4;
  label: 'Empty' | 'Weak' | 'Fair' | 'Good' | 'Strong';
  tone: 'empty' | 'weak' | 'fair' | 'good' | 'strong';
}

const PASSWORD_COMPLEXITY_REGEX = /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9]).{8,128}$/;

function passwordComplexityValidator(): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const value = String(control.value ?? '');
    if (!value) {
      return null;
    }
    return PASSWORD_COMPLEXITY_REGEX.test(value) ? null : { passwordComplexity: true };
  };
}

function passwordsMatchValidator(): ValidatorFn {
  return (group: AbstractControl): ValidationErrors | null => {
    const newPassword = group.get('newPassword')?.value as string | undefined;
    const confirmNewPassword = group.get('confirmNewPassword')?.value as string | undefined;

    if (!newPassword || !confirmNewPassword) {
      return null;
    }

    return newPassword === confirmNewPassword ? null : { passwordMismatch: true };
  };
}

function differentFromCurrentValidator(): ValidatorFn {
  return (group: AbstractControl): ValidationErrors | null => {
    const currentPassword = group.get('currentPassword')?.value as string | undefined;
    const newPassword = group.get('newPassword')?.value as string | undefined;

    if (!currentPassword || !newPassword) {
      return null;
    }

    return currentPassword !== newPassword ? null : { sameAsCurrent: true };
  };
}

@Component({
  selector: 'app-change-password',
  standalone: true,
  imports: [ReactiveFormsModule],
  templateUrl: './change-password.component.html',
  styleUrl: './change-password.component.scss'
})
export class ChangePasswordComponent {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);

  protected readonly currentUser = this.authService.currentUser;
  protected readonly submitting = signal(false);
  protected readonly showCurrentPassword = signal(false);
  protected readonly showNewPassword = signal(false);
  protected readonly showConfirmPassword = signal(false);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group(
    {
      currentPassword: ['', [Validators.required]],
      newPassword: ['', [Validators.required, Validators.minLength(8), Validators.maxLength(128), passwordComplexityValidator()]],
      confirmNewPassword: ['', [Validators.required]]
    },
    {
      validators: [passwordsMatchValidator(), differentFromCurrentValidator()]
    }
  );

  private readonly formValue = toSignal(
    this.form.valueChanges.pipe(startWith(this.form.getRawValue())),
    { initialValue: this.form.getRawValue() }
  );

  protected readonly requirements = computed<PasswordRequirement[]>(() => {
    const values = this.formValue();
    const current = values.currentPassword ?? '';
    const next = values.newPassword ?? '';

    return [
      { id: 'length', label: 'At least 8 characters', met: next.length >= 8 && next.length <= 128 },
      { id: 'upper', label: 'At least one uppercase letter (A-Z)', met: /[A-Z]/.test(next) },
      { id: 'lower', label: 'At least one lowercase letter (a-z)', met: /[a-z]/.test(next) },
      { id: 'number', label: 'At least one number (0-9)', met: /\d/.test(next) },
      { id: 'special', label: 'At least one special character (!@#$%^&*)', met: /[^A-Za-z0-9]/.test(next) },
      { id: 'different', label: 'Different from your current password', met: next.length > 0 && current.length > 0 && next !== current }
    ];
  });

  protected readonly strength = computed<PasswordStrength>(() => {
    const next = this.formValue().newPassword ?? '';
    if (!next) {
      return { score: 0, label: 'Empty', tone: 'empty' };
    }

    let points = 0;
    if (next.length >= 8) points += 1;
    if (next.length >= 12) points += 1;
    if (/[a-z]/.test(next) && /[A-Z]/.test(next)) points += 1;
    if (/\d/.test(next)) points += 1;
    if (/[^A-Za-z0-9]/.test(next)) points += 1;

    if (points <= 2) {
      return { score: 1, label: 'Weak', tone: 'weak' };
    }
    if (points === 3) {
      return { score: 2, label: 'Fair', tone: 'fair' };
    }
    if (points === 4) {
      return { score: 3, label: 'Good', tone: 'good' };
    }
    return { score: 4, label: 'Strong', tone: 'strong' };
  });

  protected toggleVisibility(field: 'current' | 'new' | 'confirm'): void {
    if (field === 'current') {
      this.showCurrentPassword.update((v) => !v);
    } else if (field === 'new') {
      this.showNewPassword.update((v) => !v);
    } else {
      this.showConfirmPassword.update((v) => !v);
    }
  }

  protected onSubmit(): void {
    this.successMessage.set(null);
    this.errorMessage.set(null);

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    const { currentPassword, newPassword, confirmNewPassword } = this.form.getRawValue();

    this.authService
      .changePassword({
        currentPassword,
        newPassword,
        confirmNewPassword
      })
      .subscribe({
        next: (response) => {
          this.submitting.set(false);
          if (!response.success) {
            this.errorMessage.set(response.message || 'Could not update password.');
            return;
          }

          this.successMessage.set(response.message || 'Password changed successfully.');
          this.form.reset({
            currentPassword: '',
            newPassword: '',
            confirmNewPassword: ''
          });
          this.showCurrentPassword.set(false);
          this.showNewPassword.set(false);
          this.showConfirmPassword.set(false);
        },
        error: (err: unknown) => {
          this.submitting.set(false);
          if (err instanceof CsrfInitializationError) {
            this.errorMessage.set(err.message);
            return;
          }
          if (err instanceof HttpErrorResponse) {
            const apiMessage = (err.error as { message?: string } | null)?.message;
            this.errorMessage.set(apiMessage || 'Failed to change password. Please check your inputs and try again.');
            return;
          }
          this.errorMessage.set('Unable to reach the server. Please try again.');
        }
      });
  }
}
