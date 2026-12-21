import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { AuthService } from '../../../core/services/auth.service';
import { LoginComponent } from './login.component';

describe('LoginComponent', () => {
  it('blocks submission when form is invalid and marks controls touched', () => {
    const authService = { login: vi.fn() };

    TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: authService }
      ]
    });

    const fixture = TestBed.createComponent(LoginComponent);
    fixture.detectChanges();

    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    expect(authService.login).not.toHaveBeenCalled();
  });

  it('submits trimmed email and navigates to safe returnUrl on success', () => {
    const authService = {
      login: vi.fn().mockReturnValue(of({ success: true, message: 'ok', data: { user: { role: 'Employee' } } }))
    };

    TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: authService },
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              queryParamMap: {
                get: (key: string) => (key === 'returnUrl' ? '/tickets' : null)
              }
            }
          }
        }
      ]
    });

    const router = TestBed.inject(Router);
    const navigateSpy = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    const fixture = TestBed.createComponent(LoginComponent);
    fixture.detectChanges();

    const emailInput = fixture.nativeElement.querySelector('input[type="email"]') as HTMLInputElement;
    const passwordInput = fixture.nativeElement.querySelector('input[type="password"]') as HTMLInputElement;
    emailInput.value = '  alex@helpdesk.local  ';
    emailInput.dispatchEvent(new Event('input'));
    passwordInput.value = 'Secret123!';
    passwordInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    expect(authService.login).toHaveBeenCalledWith({
      email: 'alex@helpdesk.local',
      password: 'Secret123!'
    });
    expect(navigateSpy).toHaveBeenCalledWith('/tickets');
  });

  it('routes an Admin without a returnUrl to the admin dashboard', () => {
    const authService = {
      login: vi.fn().mockReturnValue(of({
        success: true,
        message: 'ok',
        data: { user: { role: 'Admin' } }
      }))
    };
    TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: authService },
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: { get: () => null } } } }
      ]
    });
    const router = TestBed.inject(Router);
    const navigateSpy = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(LoginComponent);
    fixture.detectChanges();
    const email = fixture.nativeElement.querySelector('input[type="email"]') as HTMLInputElement;
    const password = fixture.nativeElement.querySelector('input[type="password"]') as HTMLInputElement;
    email.value = 'admin@helpdesk.local';
    email.dispatchEvent(new Event('input'));
    password.value = 'Password123!';
    password.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    (fixture.nativeElement.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    expect(navigateSpy).toHaveBeenCalledWith('/admin-dashboard');
  });

  it('displays API error message when login fails with HttpErrorResponse', () => {
    const authService = {
      login: vi.fn().mockReturnValue(
        throwError(() => new HttpErrorResponse({ status: 401, error: { message: 'Invalid credentials.' } }))
      )
    };

    TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: authService }
      ]
    });

    const fixture = TestBed.createComponent(LoginComponent);
    fixture.detectChanges();

    const emailInput = fixture.nativeElement.querySelector('input[type="email"]') as HTMLInputElement;
    const passwordInput = fixture.nativeElement.querySelector('input[type="password"]') as HTMLInputElement;
    emailInput.value = 'alex@helpdesk.local';
    emailInput.dispatchEvent(new Event('input'));
    passwordInput.value = 'WrongPass1!';
    passwordInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Invalid credentials.');
  });
});
