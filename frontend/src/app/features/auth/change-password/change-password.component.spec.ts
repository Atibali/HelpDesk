import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { AuthUser } from '../../../core/models/auth.model';
import { AuthService } from '../../../core/services/auth.service';
import { ChangePasswordComponent } from './change-password.component';

describe('ChangePasswordComponent', () => {
  let fixture: ComponentFixture<ChangePasswordComponent>;
  let authServiceMock: {
    currentUser: ReturnType<typeof signal<AuthUser | null>>;
    changePassword: ReturnType<typeof vi.fn>;
  };

  beforeEach(async () => {
    authServiceMock = {
      currentUser: signal<AuthUser | null>({
        id: 1,
        employeeCode: 'EMP-0001',
        fullName: 'Test Employee',
        email: 'employee1@helpdesk.local',
        role: 'Employee',
        departmentId: 1,
        departmentName: 'Engineering',
        lastLoginAtUtc: null
      }),
      changePassword: vi.fn()
    };

    await TestBed.configureTestingModule({
      imports: [ChangePasswordComponent],
      providers: [{ provide: AuthService, useValue: authServiceMock }]
    }).compileComponents();

    fixture = TestBed.createComponent(ChangePasswordComponent);
    fixture.detectChanges();
  });

  it('renders current, new, confirm password fields, strength indicator, and requirements', () => {
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('#currentPassword')).toBeTruthy();
    expect(el.querySelector('#newPassword')).toBeTruthy();
    expect(el.querySelector('#confirmNewPassword')).toBeTruthy();
    expect(el.querySelector('.strength-box')).toBeTruthy();
    expect(el.querySelectorAll('.requirement-item').length).toBe(6);
  });

  it('toggles show/hide password visibility for each field independently', () => {
    const el: HTMLElement = fixture.nativeElement;
    const currentInput = el.querySelector('#currentPassword') as HTMLInputElement;
    const newInput = el.querySelector('#newPassword') as HTMLInputElement;
    const confirmInput = el.querySelector('#confirmNewPassword') as HTMLInputElement;
    const toggleButtons = Array.from(el.querySelectorAll('.toggle-btn')) as HTMLButtonElement[];

    expect(currentInput.type).toBe('password');
    expect(newInput.type).toBe('password');
    expect(confirmInput.type).toBe('password');

    toggleButtons[0].click();
    fixture.detectChanges();
    expect(currentInput.type).toBe('text');
    expect(newInput.type).toBe('password');

    toggleButtons[1].click();
    fixture.detectChanges();
    expect(newInput.type).toBe('text');

    toggleButtons[2].click();
    fixture.detectChanges();
    expect(confirmInput.type).toBe('text');
  });

  it('updates strength indicator and requirement checklist as user types', () => {
    const component = fixture.componentInstance as unknown as {
      form: { patchValue: (val: Record<string, string>) => void };
    };
    const el: HTMLElement = fixture.nativeElement;

    component.form.patchValue({
      currentPassword: 'OldPassword1!',
      newPassword: 'abc'
    });
    fixture.detectChanges();
    expect(el.querySelector('.strength-label')?.textContent?.trim()).toBe('Weak');

    component.form.patchValue({
      currentPassword: 'OldPassword1!',
      newPassword: 'Strong!Password12'
    });
    fixture.detectChanges();
    expect(el.querySelector('.strength-label')?.textContent?.trim()).toBe('Strong');
    expect(el.querySelectorAll('.requirement-item.met').length).toBe(6);
  });

  it('submits valid password change, shows success message, and resets form', () => {
    authServiceMock.changePassword.mockReturnValue(
      of({ success: true, message: 'Password changed successfully.', data: null })
    );

    const component = fixture.componentInstance as unknown as {
      form: { patchValue: (val: Record<string, string>) => void; getRawValue: () => Record<string, string> };
    };
    component.form.patchValue({
      currentPassword: 'Password123!',
      newPassword: 'Strong!Password12',
      confirmNewPassword: 'Strong!Password12'
    });
    fixture.detectChanges();

    const formEl = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    formEl.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    expect(authServiceMock.changePassword).toHaveBeenCalledWith({
      currentPassword: 'Password123!',
      newPassword: 'Strong!Password12',
      confirmNewPassword: 'Strong!Password12'
    });
    expect(fixture.nativeElement.querySelector('.banner-success')?.textContent).toContain('Password changed successfully.');
    expect(component.form.getRawValue()['currentPassword']).toBe('');
  });

  it('shows error message when API returns an error', () => {
    authServiceMock.changePassword.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 400,
            error: { success: false, message: 'Current password is incorrect.' }
          })
      )
    );

    const component = fixture.componentInstance as unknown as {
      form: { patchValue: (val: Record<string, string>) => void };
    };
    component.form.patchValue({
      currentPassword: 'WrongPassword1!',
      newPassword: 'Strong!Password12',
      confirmNewPassword: 'Strong!Password12'
    });
    fixture.detectChanges();

    const formEl = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    formEl.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.banner-error')?.textContent).toContain('Current password is incorrect.');
  });
});
