import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { environment } from '../../../environments/environment';
import { AdminService } from './admin.service';
import { TicketService } from './ticket.service';

describe('AdminService', () => {
  let service: AdminService;
  let httpMock: HttpTestingController;
  let ticketService: TicketService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });

    service = TestBed.inject(AdminService);
    ticketService = TestBed.inject(TicketService);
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

  it('should reuse a dashboard response and clear it after a ticket mutation', () => {
    service.getDashboard().subscribe();
    service.getDashboard().subscribe();
    const first = httpMock.expectOne(`${environment.apiBaseUrl}/admin/dashboard`);
    first.flush({ success: true, message: 'ok', data: null });

    ticketService.updateTicket(12, {
      title: 'Updated title',
      description: 'Updated description that meets minimum length.',
      category: 'Software',
      priority: 'High'
    }).subscribe();
    const update = httpMock.expectOne(`${environment.apiBaseUrl}/tickets/12`);
    update.flush({ success: true, message: 'updated', data: null });

    service.getDashboard().subscribe();
    const refreshed = httpMock.expectOne(`${environment.apiBaseUrl}/admin/dashboard`);
    refreshed.flush({ success: true, message: 'ok', data: null });
  });
});
