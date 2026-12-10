import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { AdminService } from './admin.service';

describe('AdminService', () => {
  let service: AdminService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });

    service = TestBed.inject(AdminService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should fetch admin dashboard and system settings', () => {
    service.getDashboard().subscribe();
    const dashReq = httpMock.expectOne(`${environment.apiBaseUrl}/admin/dashboard`);
    expect(dashReq.request.method).toBe('GET');
    dashReq.flush({ success: true, message: 'ok', data: null });

    service.getSettings().subscribe();
    const settingsReq = httpMock.expectOne(`${environment.apiBaseUrl}/admin/settings`);
    expect(settingsReq.request.method).toBe('GET');
    settingsReq.flush({ success: true, message: 'ok', data: null });
  });

  it('should update system configuration via PUT', () => {
    service
      .updateSettings({
        defaultSupportCapacity: 4,
        autoAssignmentEnabled: true,
        maxAttachmentSizeBytes: 10485760,
        allowedAttachmentExtensions: '.pdf,.png',
        ticketNumberPrefix: 'TKT'
      })
      .subscribe();

    const req = httpMock.expectOne(`${environment.apiBaseUrl}/admin/settings`);
    expect(req.request.method).toBe('PUT');
    req.flush({ success: true, message: 'updated', data: null });
  });
});
