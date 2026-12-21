import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService, CsrfInitializationError } from '../services/auth.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  const isApiRequest = req.url.startsWith(environment.apiBaseUrl);
  const isSafe = ['GET', 'HEAD', 'OPTIONS'].includes(req.method);
  const send = (csrf?: string) => next(req.clone({
    withCredentials: isApiRequest,
    ...(csrf ? { setHeaders: { 'X-CSRF-TOKEN': csrf } } : {})
  }));
  const result = isApiRequest && !isSafe && !req.url.endsWith('/auth/csrf')
    ? authService.ensureCsrfToken().pipe(switchMap(() => send(authService.getCsrfToken() ?? undefined)))
    : send();

  return result.pipe(catchError((error: unknown) => {
    if (error instanceof CsrfInitializationError) {
      return throwError(() => new HttpErrorResponse({
        error: { code: 'CSRF_INITIALIZATION_FAILED', message: error.message },
        status: 0,
        statusText: 'CSRF initialization failed',
        url: req.url
      }));
    }
    const isCurrentUserRequest = req.url.endsWith('/auth/me');
    const isPublicRoot = router.url === '' || router.url === '/';
    if (
      error instanceof HttpErrorResponse &&
      error.status === 401 &&
      isApiRequest &&
      !req.url.endsWith('/auth/login')
    ) {
      authService.clearSession();
      // The app initializer probes /auth/me before the first route is rendered.
      // An anonymous result must not turn the public home route into a login redirect.
      if (!isCurrentUserRequest && !isPublicRoot) {
        void router.navigate(['/login'], { queryParams: router.url !== '/login' ? { returnUrl: router.url } : undefined });
      }
    }
    return throwError(() => error);
  }));
};
