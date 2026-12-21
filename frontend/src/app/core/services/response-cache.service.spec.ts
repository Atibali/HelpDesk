import { firstValueFrom, of } from 'rxjs';
import { ResponseCacheService, userCacheScope } from './response-cache.service';

describe('ResponseCacheService', () => {
  it('reuses an observable response until its TTL expires', async () => {
    const cache = new ResponseCacheService();
    const request = vi.fn(() => of('dashboard'));

    await expect(firstValueFrom(cache.getOrCreate('dashboard:user-1', 20, request))).resolves.toBe('dashboard');
    await expect(firstValueFrom(cache.getOrCreate('dashboard:user-1', 20, request))).resolves.toBe('dashboard');
    expect(request).toHaveBeenCalledTimes(1);

    await new Promise((resolve) => setTimeout(resolve, 30));
    await expect(firstValueFrom(cache.getOrCreate('dashboard:user-1', 20, request))).resolves.toBe('dashboard');
    expect(request).toHaveBeenCalledTimes(2);
  });

  it('invalidates matching cache groups without clearing other scopes', async () => {
    const cache = new ResponseCacheService();
    const request = vi.fn(() => of('value'));
    await firstValueFrom(cache.getOrCreate('dashboard:admin:user-1', 1000, request));
    await firstValueFrom(cache.getOrCreate('dashboard:support:user-2', 1000, request));

    cache.invalidate('dashboard:admin');
    await firstValueFrom(cache.getOrCreate('dashboard:admin:user-1', 1000, request));
    await firstValueFrom(cache.getOrCreate('dashboard:support:user-2', 1000, request));

    expect(request).toHaveBeenCalledTimes(3);
  });

  it('creates distinct user scopes for different departments and roles', () => {
    const user = { id: 10, role: 'ReportingHead', departmentId: 2 };
    expect(userCacheScope(user)).toBe('10:ReportingHead:2');
    expect(userCacheScope({ ...user, departmentId: 3 })).not.toBe(userCacheScope(user));
    expect(userCacheScope(null)).toBe('anonymous');
  });
});
