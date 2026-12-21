import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, finalize, of, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { AuthSession, AuthUser, LoginRequest, LoginResponse } from '../models/auth.model';
import { ResponseCacheService } from './response-cache.service';

const AUTH_STORAGE_KEY = 'helpdesk_auth_session';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly responseCache = inject(ResponseCacheService);
  private readonly authBaseUrl = `${environment.apiBaseUrl}/auth`;

  private readonly sessionSignal = signal<AuthSession | null>(this.readStoredSession());

  readonly currentUser = computed<AuthUser | null>(() => this.sessionSignal()?.user ?? null);
  readonly isAuthenticated = computed<boolean>(() => {
    const session = this.sessionSignal();
    return session !== null && !this.isExpired(session.expiresAtUtc);
  });
  readonly userRole = computed<string | null>(() => this.sessionSignal()?.user.role ?? null);

  getAccessToken(): string | null {
    const session = this.sessionSignal();
    if (!session || this.isExpired(session.expiresAtUtc)) {
      if (session) {
        this.clearSession();
      }
      return null;
    }

    return session.accessToken;
  }

  login(request: LoginRequest): Observable<ApiResponse<LoginResponse>> {
    return this.http.post<ApiResponse<LoginResponse>>(`${this.authBaseUrl}/login`, request).pipe(
      tap((response) => {
        if (response.success && response.data) {
          this.saveSession({
            accessToken: response.data.accessToken,
            expiresAtUtc: response.data.expiresAtUtc,
            user: response.data.user
          });
        }
      })
    );
  }

  fetchCurrentUser(): Observable<ApiResponse<AuthUser>> {
    return this.http.get<ApiResponse<AuthUser>>(`${this.authBaseUrl}/me`).pipe(
      tap((response) => {
        const existing = this.sessionSignal();
        if (response.success && response.data && existing) {
          this.saveSession({
            ...existing,
            user: response.data
          });
        }
      })
    );
  }

  logout(notifyServer = true): void {
    const token = this.getAccessToken();

    if (!notifyServer || !token) {
      this.clearSession();
      void this.router.navigate(['/login']);
      return;
    }

    this.http
      .post<ApiResponse<unknown>>(`${this.authBaseUrl}/logout`, {})
      .pipe(
        catchError(() => of(null)),
        finalize(() => {
          this.clearSession();
          void this.router.navigate(['/login']);
        })
      )
      .subscribe();
  }

  clearSession(): void {
    this.responseCache.clear();
    this.sessionSignal.set(null);
    localStorage.removeItem(AUTH_STORAGE_KEY);
  }

  hasAnyRole(allowedRoles: readonly string[]): boolean {
    const role = this.userRole();
    return role !== null && allowedRoles.includes(role);
  }

  private saveSession(session: AuthSession): void {
    const previousUser = this.sessionSignal()?.user;
    if (
      previousUser &&
      (previousUser.id !== session.user.id ||
        previousUser.role !== session.user.role ||
        previousUser.departmentId !== session.user.departmentId)
    ) {
      this.responseCache.clear();
    }
    this.sessionSignal.set(session);
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session));
  }

  private readStoredSession(): AuthSession | null {
    try {
      const raw = localStorage.getItem(AUTH_STORAGE_KEY);
      if (!raw) {
        return null;
      }

      const parsed = JSON.parse(raw) as AuthSession;
      if (!parsed?.accessToken || !parsed?.expiresAtUtc || !parsed?.user || this.isExpired(parsed.expiresAtUtc)) {
        localStorage.removeItem(AUTH_STORAGE_KEY);
        return null;
      }

      return parsed;
    } catch {
      localStorage.removeItem(AUTH_STORAGE_KEY);
      return null;
    }
  }

  private isExpired(expiresAtUtc: string): boolean {
    const expiryMs = Date.parse(expiresAtUtc);
    return Number.isNaN(expiryMs) || expiryMs <= Date.now();
  }
}
