import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { AuthService } from './auth.service';
import { ResponseCacheService } from './response-cache.service';
import { firstValueFrom, of } from 'rxjs';

describe('AuthService', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    localStorage.clear();

    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });

    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('should authenticate, store session, and expose current user', () => {
    const expiresAtUtc = new Date(Date.now() + 60 * 60 * 1000).toISOString();

    service.login({ email: 'employee1@helpdesk.local', password: 'Password123!' }).subscribe((res) => {
      expect(res.success).toBe(true);
    });

    const req = httpMock.expectOne(`${environment.apiBaseUrl}/auth/login`);
    expect(req.request.method).toBe('POST');
    req.flush({
      success: true,
      message: 'Login successful.',
      data: {
        accessToken: 'jwt-token-123',
        expiresAtUtc,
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
    expect(service.getAccessToken()).toBe('jwt-token-123');
    expect(service.userRole()).toBe('Employee');
  });

  it('should clear session and navigate to login on logout', () => {
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const expiresAtUtc = new Date(Date.now() + 60 * 60 * 1000).toISOString();

    localStorage.setItem(
      'helpdesk_auth_session',
      JSON.stringify({
        accessToken: 'jwt-token-123',
        expiresAtUtc,
        user: {
          id: 1,
          employeeCode: 'EMP-0001',
          fullName: 'System Administrator',
          email: 'admin@helpdesk.local',
          role: 'Admin',
          departmentId: 1,
          departmentName: 'Information Technology',
          lastLoginAtUtc: null
        }
      })
    );

    // Re-create service instance to hydrate from localStorage
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });
    const hydratedService = TestBed.inject(AuthService);
    const hydratedHttpMock = TestBed.inject(HttpTestingController);
    const hydratedRouter = TestBed.inject(Router);
    const spy = vi.spyOn(hydratedRouter, 'navigate').mockResolvedValue(true);

    hydratedService.logout(true);

    const logoutReq = hydratedHttpMock.expectOne(`${environment.apiBaseUrl}/auth/logout`);
    expect(logoutReq.request.method).toBe('POST');
    logoutReq.flush({ success: true, message: 'Logged out successfully.', data: null });

    expect(hydratedService.isAuthenticated()).toBe(false);
    expect(hydratedService.getAccessToken()).toBeNull();
    expect(spy).toHaveBeenCalledWith(['/login']);
    navigateSpy.mockRestore();
  });

  it('should clear cached user responses when the session is cleared', async () => {
    const cache = TestBed.inject(ResponseCacheService);
    const request = vi.fn(() => of('cached'));
    await firstValueFrom(cache.getOrCreate('dashboard:admin:1:Admin:1', 60_000, request));

    service.clearSession();
    await firstValueFrom(cache.getOrCreate('dashboard:admin:1:Admin:1', 60_000, request));

    expect(request).toHaveBeenCalledTimes(2);
  });
});
