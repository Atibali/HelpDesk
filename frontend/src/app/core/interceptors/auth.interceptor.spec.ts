import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { authInterceptor } from './auth.interceptor';

describe('authInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    localStorage.clear();
    localStorage.setItem(
      'helpdesk_auth_session',
      JSON.stringify({
        accessToken: 'test-jwt-token',
        expiresAtUtc: new Date(Date.now() + 3600 * 1000).toISOString(),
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

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting()
      ]
    });

    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('should attach Bearer token to API requests', () => {
    http.get(`${environment.apiBaseUrl}/auth/me`).subscribe();

    const req = httpMock.expectOne(`${environment.apiBaseUrl}/auth/me`);
    expect(req.request.headers.get('Authorization')).toBe('Bearer test-jwt-token');
    req.flush({ success: true, message: 'ok', data: null });
  });

  it('should clear session and redirect to login on 401 responses', () => {
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    http.get(`${environment.apiBaseUrl}/auth/me`).subscribe({
      error: () => {
        // expected 401
      }
    });

    const req = httpMock.expectOne(`${environment.apiBaseUrl}/auth/me`);
    req.flush({ success: false, message: 'Unauthorized' }, { status: 401, statusText: 'Unauthorized' });

    expect(localStorage.getItem('helpdesk_auth_session')).toBeNull();
    expect(navigateSpy).toHaveBeenCalled();
  });
});
