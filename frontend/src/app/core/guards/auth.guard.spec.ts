import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, provideRouter, RouterStateSnapshot, UrlTree } from '@angular/router';
import { authGuard, roleGuard } from './auth.guard';

describe('auth guards', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient()]
    });
  });

  afterEach(() => {
    localStorage.clear();
  });

  it('authGuard should redirect unauthenticated users to /login', () => {
    const result = TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, { url: '/overview' } as RouterStateSnapshot)
    );

    expect(result instanceof UrlTree).toBe(true);
    expect((result as UrlTree).toString()).toContain('/login');
  });

  it('roleGuard should block users without required role', () => {
    localStorage.setItem(
      'helpdesk_auth_session',
      JSON.stringify({
        accessToken: 'jwt',
        expiresAtUtc: new Date(Date.now() + 3600 * 1000).toISOString(),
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
      })
    );

    const route = { data: { roles: ['Admin'] } } as unknown as ActivatedRouteSnapshot;
    const result = TestBed.runInInjectionContext(() =>
      roleGuard(route, { url: '/admin' } as RouterStateSnapshot)
    );

    expect(result instanceof UrlTree).toBe(true);
    expect((result as UrlTree).toString()).toBe('/dashboard');
  });
});
