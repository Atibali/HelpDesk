import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { UserManagementService } from './user-management.service';

describe('UserManagementService', () => {
  let service: UserManagementService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });

    service = TestBed.inject(UserManagementService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should send filter query parameters when fetching users', () => {
    service.getUsers({ search: 'alex', roleId: 2, isActive: true }).subscribe();

    const req = httpMock.expectOne(
      (r) =>
        r.url === `${environment.apiBaseUrl}/users` &&
        r.params.get('search') === 'alex' &&
        r.params.get('roleId') === '2' &&
        r.params.get('isActive') === 'true'
    );

    expect(req.request.method).toBe('GET');
    req.flush({
      success: true,
      message: 'ok',
      data: { items: [], totalCount: 0, page: 1, pageSize: 10, totalPages: 0, hasPreviousPage: false, hasNextPage: false }
    });
  });

  it('should call PATCH status endpoint when toggling user active status', () => {
    service.updateUserStatus(12, false).subscribe();

    const req = httpMock.expectOne(`${environment.apiBaseUrl}/users/12/status`);
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ isActive: false });
    req.flush({ success: true, message: 'User deactivated.', data: null });
  });
});
