import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { environment } from '../../../environments/environment';
import { UserManagementService } from './user-management.service';

describe('UserManagementService', () => {
  let service: UserManagementService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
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

  it('should reuse department lookup data and invalidate it after a department update', () => {
    service.getDepartments().subscribe();
    service.getDepartments().subscribe();
    const initial = httpMock.expectOne(`${environment.apiBaseUrl}/departments`);
    initial.flush({ success: true, message: 'ok', data: [] });

    service.updateDepartment(2, {
      code: 'ENG',
      name: 'Engineering',
      description: null,
      reportingHeadId: null,
      isActive: true
    }).subscribe();
    const update = httpMock.expectOne(`${environment.apiBaseUrl}/departments/2`);
    update.flush({ success: true, message: 'updated', data: null });

    service.getDepartments().subscribe();
    const refreshed = httpMock.expectOne(`${environment.apiBaseUrl}/departments`);
    refreshed.flush({ success: true, message: 'ok', data: [] });
  });
});
