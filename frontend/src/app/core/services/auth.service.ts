import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, finalize, map, of, switchMap, tap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { AuthSession, AuthUser, ChangePasswordRequest, LoginRequest, LoginResponse } from '../models/auth.model';
import { ResponseCacheService } from './response-cache.service';

export class CsrfInitializationError extends Error {
  constructor(readonly originalError: unknown) {
    super('Could not initialize the secure request token. Check that the API is reachable, then retry.');
    this.name = 'CsrfInitializationError';
  }
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly responseCache = inject(ResponseCacheService);
  private readonly authBaseUrl = `${environment.apiBaseUrl}/auth`;
  private readonly sessionSignal = signal<AuthSession | null>(null);
  private csrfToken: string | null = null;
  private csrfRequest?: Observable<void>;
  private bootstrapRequest?: Observable<ApiResponse<AuthUser | null>>;

  readonly currentUser = computed<AuthUser | null>(() => this.sessionSignal()?.user ?? null);
  readonly isAuthenticated = computed<boolean>(() => this.sessionSignal() !== null);
  readonly userRole = computed<string | null>(() => this.sessionSignal()?.user.role ?? null);

  login(request: LoginRequest): Observable<ApiResponse<LoginResponse>> {
    return this.ensureCsrfToken().pipe(
      switchMap(() => this.http.post<ApiResponse<LoginResponse>>(`${this.authBaseUrl}/login`, request, { withCredentials: true })),
      tap((response) => {
        if (response.success && response.data) {
          this.saveSession({ user: response.data.user });
          // ASP.NET antiforgery request tokens are bound to the current identity.
          // The pre-login anonymous token must not be reused after sign-in.
          this.csrfToken = null;
        }
      })
    );
  }

  changePassword(request: ChangePasswordRequest): Observable<ApiResponse<unknown>> {
    return this.ensureCsrfToken().pipe(
      switchMap(() =>
        this.http.post<ApiResponse<unknown>>(`${this.authBaseUrl}/change-password`, request, { withCredentials: true })
      )
    );
  }

  fetchCurrentUser(): Observable<ApiResponse<AuthUser | null>> {
    if (this.bootstrapRequest) return this.bootstrapRequest;
    this.bootstrapRequest = this.ensureCsrfToken().pipe(
      switchMap(() => this.http.get<ApiResponse<AuthUser | null>>(`${this.authBaseUrl}/session`, { withCredentials: true })),
      tap((response) => {
        if (response.success && response.data) {
          this.saveSession({ user: response.data });
        } else {
          this.clearSession();
        }
      }),
      catchError((error) => { this.clearSession(); throw error; }),
      finalize(() => { this.bootstrapRequest = undefined; })
    );
    return this.bootstrapRequest;
  }

  logout(notifyServer = true): void {
    const request: Observable<unknown> = notifyServer
      ? this.ensureCsrfToken().pipe(switchMap(() => this.http.post<ApiResponse<unknown>>(`${this.authBaseUrl}/logout`, {}, { withCredentials: true })))
      : of(null);
    request.pipe(catchError(() => of(null as ApiResponse<unknown> | null)), finalize(() => { this.clearSession(); void this.router.navigate(['/login']); })).subscribe();
  }

  clearSession(): void {
    this.responseCache.clear();
    this.sessionSignal.set(null);
    // Antiforgery tokens are bound to the current identity. Never carry an
    // authenticated token into the next anonymous login attempt.
    this.csrfToken = null;
  }

  hasAnyRole(allowedRoles: readonly string[]): boolean {
    const role = this.userRole();
    return role !== null && allowedRoles.includes(role);
  }

  ensureCsrfToken(): Observable<void> {
    if (this.csrfToken) return of(void 0);
    if (!this.csrfRequest) {
      this.csrfRequest = this.http.get<{ token: string }>(`${this.authBaseUrl}/csrf`, { withCredentials: true }).pipe(
        tap((result) => {
          if (!result?.token) throw new CsrfInitializationError(null);
          this.csrfToken = result.token;
        }), map(() => void 0),
        catchError((error: unknown) => throwError(() => error instanceof CsrfInitializationError ? error : new CsrfInitializationError(error))),
        finalize(() => { this.csrfRequest = undefined; })
      );
    }
    return this.csrfRequest;
  }

  getCsrfToken(): string | null { return this.csrfToken; }

  private saveSession(session: AuthSession): void {
    const previousUser = this.sessionSignal()?.user;
    if (previousUser && (previousUser.id !== session.user.id || previousUser.role !== session.user.role || previousUser.departmentId !== session.user.departmentId)) this.responseCache.clear();
    this.sessionSignal.set(session);
  }
}
