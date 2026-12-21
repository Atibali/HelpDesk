import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { AuthService } from '../services/auth.service';
import { authInterceptor } from './auth.interceptor';

describe('authInterceptor', () => {
  let http: HttpClient;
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
    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => httpMock.verify());

  it('sends credentials on API requests and never attaches a Bearer token', () => {
    http.get(`${environment.apiBaseUrl}/auth/me`).subscribe();
    const req = httpMock.expectOne(`${environment.apiBaseUrl}/auth/me`);
    expect(req.request.withCredentials).toBe(true);
    expect(req.request.headers.has('Authorization')).toBe(false);
    req.flush({ success: true, message: 'ok', data: null });
  });

  it('adds a CSRF token to state-changing API requests', () => {
    http.post(`${environment.apiBaseUrl}/auth/logout`, {}).subscribe();
    httpMock.expectOne(`${environment.apiBaseUrl}/auth/csrf`).flush({ token: 'csrf-value' });
    const req = httpMock.expectOne(`${environment.apiBaseUrl}/auth/logout`);
    expect(req.request.headers.get('X-CSRF-TOKEN')).toBe('csrf-value');
    req.flush({ success: true });
  });

  it('clears authentication state without redirecting on the initial anonymous profile probe', () => {
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    http.get(`${environment.apiBaseUrl}/auth/me`).subscribe({ error: () => undefined });
    httpMock.expectOne(`${environment.apiBaseUrl}/auth/me`).flush({ success: false }, { status: 401, statusText: 'Unauthorized' });
    expect(TestBed.inject(AuthService).isAuthenticated()).toBe(false);
    expect(navigateSpy).not.toHaveBeenCalled();
  });

  it('redirects to login after a protected API request returns 401', () => {
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    vi.spyOn(router, 'url', 'get').mockReturnValue('/tickets');
    http.get(`${environment.apiBaseUrl}/tickets`).subscribe({ error: () => undefined });
    httpMock.expectOne(`${environment.apiBaseUrl}/tickets`).flush({ success: false }, { status: 401, statusText: 'Unauthorized' });
    expect(navigateSpy).toHaveBeenCalled();
  });

  it('reports CSRF bootstrap failures as security initialization errors', () => {
    let received: unknown;
    http.post(`${environment.apiBaseUrl}/tickets`, {}).subscribe({ error: (error) => { received = error; } });
    httpMock.expectOne(`${environment.apiBaseUrl}/auth/csrf`).flush('unavailable', { status: 503, statusText: 'Service Unavailable' });
    expect(received).toBeInstanceOf(HttpErrorResponse);
    expect((received as HttpErrorResponse).error.code).toBe('CSRF_INITIALIZATION_FAILED');
    expect((received as HttpErrorResponse).error.message).toContain('secure request token');
  });
});
