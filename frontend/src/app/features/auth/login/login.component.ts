import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { environment } from '../../../../environments/environment';
import { AuthService, CsrfInitializationError } from '../../../core/services/auth.service';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss'
})
export class LoginComponent {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly appName = environment.appName;
  protected readonly submitting = signal(false);
  protected readonly showPassword = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly loginForm = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(6)]]
  });

  protected togglePasswordVisibility(): void {
    this.showPassword.update((v) => !v);
  }

  protected onSubmit(): void {
    if (this.loginForm.invalid) {
      this.loginForm.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    const { email, password } = this.loginForm.getRawValue();
    this.authService.login({ email: email.trim(), password }).subscribe({
      next: (response) => {
        this.submitting.set(false);
        if (!response.success) {
          this.errorMessage.set(response.message || 'Sign in failed. Please try again.');
          return;
        }

        const returnUrl = this.resolveSafeReturnUrl(this.route.snapshot.queryParamMap.get('returnUrl'), response.data?.user?.role);
        void this.router.navigateByUrl(returnUrl);
      },
      error: (err: unknown) => {
        this.submitting.set(false);
        if (err instanceof CsrfInitializationError) {
          this.errorMessage.set(err.message);
          return;
        }
        if (err instanceof HttpErrorResponse) {
          const apiMessage = (err.error as { message?: string } | null)?.message;
          this.errorMessage.set(apiMessage || 'Invalid email or password.');
          return;
        }
        this.errorMessage.set('Unable to reach the server. Please try again.');
      }
    });
  }

  private resolveSafeReturnUrl(rawUrl: string | null, role?: string): string {
    if (rawUrl && rawUrl.startsWith('/') && !rawUrl.startsWith('//') && rawUrl !== '/' && rawUrl !== '/login') {
      return rawUrl;
    }
    switch (role) {
      case 'Admin': return '/admin-dashboard';
      case 'SupportTeam': return '/support-dashboard';
      case 'ReportingHead': return '/reporting-head';
      default: return '/dashboard';
    }
  }
}
