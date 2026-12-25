import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { firstValueFrom, of } from 'rxjs';
import { environment } from '../../../environments/environment';
import { authInterceptor } from '../interceptors/auth.interceptor';
import { AuthService } from './auth.service';
import { ResponseCacheService } from './response-cache.service';

describe('AuthService', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting()
      ]
    });
    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => httpMock.verify());

  it('authenticates with cookies and keeps only the user profile in memory', () => {
    service.login({ email: 'employee1@helpdesk.local', password: 'Password123!' }).subscribe();

    const csrf = httpMock.expectOne(`${environment.apiBaseUrl}/auth/csrf`);
    expect(csrf.request.withCredentials).toBe(true);
    csrf.flush({ token: 'anonymous-csrf' });

    const login = httpMock.expectOne(`${environment.apiBaseUrl}/auth/login`);
    expect(login.request.method).toBe('POST');
    expect(login.request.withCredentials).toBe(true);
    expect(login.request.headers.get('X-CSRF-TOKEN')).toBe('anonymous-csrf');
    login.flush({
      success: true,
      message: 'Login successful.',
      data: {
        user: {
          id: 4,
          employeeCode: 'EMP-0004',
          fullName: 'Jamie Employee',
          email: 'employee1@helpdesk.local',
          role: 'Employee',
          departmentId: 2,
          departmentName: 'Engineering',
          lastLoginAtUtc: null
        }
      }
    });

    expect(service.isAuthenticated()).toBe(true);
    expect(service.userRole()).toBe('Employee');
  });

  it('fetches a new authenticated CSRF token for logout and clears local profile state', () => {
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    service.login({ email: 'employee1@helpdesk.local', password: 'Password123!' }).subscribe();
    httpMock.expectOne(`${environment.apiBaseUrl}/auth/csrf`).flush({ token: 'anonymous-csrf' });
    httpMock.expectOne(`${environment.apiBaseUrl}/auth/login`).flush({
      success: true,
      message: 'ok',
      data: { user: { id: 4, employeeCode: 'E4', fullName: 'Jamie', email: 'employee1@helpdesk.local', role: 'Employee', departmentId: 2, departmentName: 'Engineering', lastLoginAtUtc: null } }
    });

    service.logout();
    const csrf = httpMock.expectOne(`${environment.apiBaseUrl}/auth/csrf`);
    csrf.flush({ token: 'authenticated-csrf' });
    const logout = httpMock.expectOne(`${environment.apiBaseUrl}/auth/logout`);
    expect(logout.request.headers.get('X-CSRF-TOKEN')).toBe('authenticated-csrf');
    logout.flush({ success: true, message: 'Logged out.', data: null });

    expect(service.isAuthenticated()).toBe(false);
    expect(navigateSpy).toHaveBeenCalledWith(['/login']);

    service.login({ email: 'employee1@helpdesk.local', password: 'Password123!' }).subscribe();
    const anonymousCsrf = httpMock.expectOne(`${environment.apiBaseUrl}/auth/csrf`);
    anonymousCsrf.flush({ token: 'new-anonymous-csrf' });
    const nextLogin = httpMock.expectOne(`${environment.apiBaseUrl}/auth/login`);
    expect(nextLogin.request.headers.get('X-CSRF-TOKEN')).toBe('new-anonymous-csrf');
    nextLogin.flush({ success: false, message: 'Invalid credentials.', data: null });
  });

  it('clears cached user responses when the session is cleared', async () => {
    const cache = TestBed.inject(ResponseCacheService);
    const request = vi.fn(() => of('cached'));
    await firstValueFrom(cache.getOrCreate('dashboard:admin:user-1', 60_000, request));
    service.clearSession();
    await firstValueFrom(cache.getOrCreate('dashboard:admin:user-1', 60_000, request));
    expect(request).toHaveBeenCalledTimes(2);
  });

  it('bootstraps anonymous visitors via /auth/session without triggering 401', () => {
    service.fetchCurrentUser().subscribe();

    httpMock.expectOne(`${environment.apiBaseUrl}/auth/csrf`).flush({ token: 'anon-csrf' });
    const sessionReq = httpMock.expectOne(`${environment.apiBaseUrl}/auth/session`);
    expect(sessionReq.request.method).toBe('GET');
    expect(sessionReq.request.withCredentials).toBe(true);
    sessionReq.flush({ success: true, message: 'No active session.', data: null });

    expect(service.isAuthenticated()).toBe(false);
    expect(service.currentUser()).toBeNull();
  });

  it('sends changePassword request with CSRF token and credentials', () => {
    let message = '';
    service.changePassword({
      currentPassword: 'Password123!',
      newPassword: 'Updated!Password2026',
      confirmNewPassword: 'Updated!Password2026'
    }).subscribe((res) => {
      message = res.message;
    });

    const csrf = httpMock.expectOne(`${environment.apiBaseUrl}/auth/csrf`);
    csrf.flush({ token: 'auth-csrf-token' });

    const req = httpMock.expectOne(`${environment.apiBaseUrl}/auth/change-password`);
    expect(req.request.method).toBe('POST');
    expect(req.request.withCredentials).toBe(true);
    expect(req.request.headers.get('X-CSRF-TOKEN')).toBe('auth-csrf-token');
    req.flush({ success: true, message: 'Password changed successfully.', data: null });

    expect(message).toBe('Password changed successfully.');
  });
});
