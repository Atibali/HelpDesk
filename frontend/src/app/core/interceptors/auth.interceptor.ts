import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService } from '../services/auth.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const router = inject(Router);

  const isApiRequest = req.url.startsWith(environment.apiBaseUrl);
  const token = isApiRequest ? authService.getAccessToken() : null;

  const outgoingRequest = token
    ? req.clone({
        setHeaders: {
          Authorization: `Bearer ${token}`
        }
      })
    : req;

  return next(outgoingRequest).pipe(
    catchError((error: unknown) => {
      if (
        error instanceof HttpErrorResponse &&
        error.status === 401 &&
        isApiRequest &&
        !req.url.endsWith('/auth/login') &&
        !req.url.endsWith('/auth/logout')
      ) {
        authService.clearSession();
        void router.navigate(['/login'], {
          queryParams: router.url && router.url !== '/login' ? { returnUrl: router.url } : undefined
        });
      }

      return throwError(() => error);
    })
  );
};
