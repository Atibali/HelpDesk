import { Injectable } from '@angular/core';
import { Observable, catchError, defer, shareReplay, tap, throwError } from 'rxjs';
import { AuthUser } from '../models/auth.model';

interface CacheEntry<T> {
  expiresAt: number;
  stream: Observable<T>;
}

@Injectable({ providedIn: 'root' })
export class ResponseCacheService {
  private readonly entries = new Map<string, CacheEntry<unknown>>();

  getOrCreate<T>(key: string, ttlMs: number, request: () => Observable<T>): Observable<T> {
    const existing = this.entries.get(key) as CacheEntry<T> | undefined;
    if (existing && existing.expiresAt > Date.now()) {
      return existing.stream;
    }
    if (existing) this.entries.delete(key);

    const entry: CacheEntry<T> = { expiresAt: Number.POSITIVE_INFINITY, stream: new Observable<T>() };
    entry.stream = defer(request).pipe(
      tap({ next: () => (entry.expiresAt = Date.now() + ttlMs) }),
      catchError((error: unknown) => {
        if (this.entries.get(key) === entry) this.entries.delete(key);
        return throwError(() => error);
      }),
      shareReplay(1)
    );
    this.entries.set(key, entry as CacheEntry<unknown>);
    return entry.stream;
  }

  invalidate(...keysOrPrefixes: string[]): void {
    for (const key of [...this.entries.keys()]) {
      if (keysOrPrefixes.some((candidate) => key === candidate || key.startsWith(`${candidate}:`))) {
        this.entries.delete(key);
      }
    }
  }

  clear(): void {
    this.entries.clear();
  }
}

export const DASHBOARD_CACHE_TTL_MS = 30_000;
export const DASHBOARD_CACHE_GROUPS = [
  'dashboard:admin',
  'dashboard:support',
  'dashboard:reporting'
] as const;
export const DEPARTMENT_LOOKUP_CACHE_GROUP = 'lookup:departments';

export function userCacheScope(user: Pick<AuthUser, 'id' | 'role' | 'departmentId'> | null): string {
  return user ? `${user.id}:${user.role}:${user.departmentId ?? 'none'}` : 'anonymous';
}
