import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { environment } from '../../../environments/environment';
import { ReportingHeadService } from './reporting-head.service';

describe('ReportingHeadService', () => {
  let service: ReportingHeadService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });

    service = TestBed.inject(ReportingHeadService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should fetch department dashboard with optional departmentId', () => {
    service.getDashboard(2).subscribe();

    const req = httpMock.expectOne(
      (r) =>
        r.url === `${environment.apiBaseUrl}/reporting-head/dashboard` &&
        r.params.get('departmentId') === '2'
    );
    expect(req.request.method).toBe('GET');
    req.flush({ success: true, message: 'ok', data: null });
  });

  it('should fetch department tickets with review and search filters', () => {
    service.getDepartmentTickets({ reviewStatus: 'Pending', search: 'docker' }).subscribe();

    const req = httpMock.expectOne(
      (r) =>
        r.url === `${environment.apiBaseUrl}/reporting-head/tickets` &&
        r.params.get('reviewStatus') === 'Pending' &&
        r.params.get('search') === 'docker'
    );
    expect(req.request.method).toBe('GET');
    req.flush({ success: true, message: 'ok', data: [] });
  });
});
