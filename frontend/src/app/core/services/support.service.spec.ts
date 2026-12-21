import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { environment } from '../../../environments/environment';
import { SupportService } from './support.service';

describe('SupportService', () => {
  let service: SupportService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });

    service = TestBed.inject(SupportService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should toggle current support availability via PATCH', () => {
    service.updateMyAvailability(false).subscribe();

    const req = httpMock.expectOne(`${environment.apiBaseUrl}/support/me/availability`);
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ isAvailable: false });
    req.flush({ success: true, message: 'ok', data: null });
  });

  it('should update member config and capacity settings via PUT', () => {
    service
      .updateMemberConfig(10, {
        isAvailable: true,
        isEligibleForAutoAssign: true,
        maxActiveTickets: 4,
        specialtyCategory: 'Network'
      })
      .subscribe();

    const memberReq = httpMock.expectOne(`${environment.apiBaseUrl}/support/members/10`);
    expect(memberReq.request.method).toBe('PUT');
    memberReq.flush({ success: true, message: 'ok', data: null });

    service
      .updateCapacitySettings({ defaultSupportCapacity: 3, autoAssignmentEnabled: true })
      .subscribe();

    const settingsReq = httpMock.expectOne(`${environment.apiBaseUrl}/support/settings`);
    expect(settingsReq.request.method).toBe('PUT');
    settingsReq.flush({ success: true, message: 'ok', data: null });
  });

  it('should fetch and process the assignment queue', () => {
    service.getQueueOverview().subscribe();
    const getReq = httpMock.expectOne(
      (request) =>
        request.url === `${environment.apiBaseUrl}/support/queue` &&
        request.params.get('queuedPage') === '1' &&
        request.params.get('queuedPageSize') === '10' &&
        request.params.get('recentLogsPage') === '1' &&
        request.params.get('recentLogsPageSize') === '10'
    );
    expect(getReq.request.method).toBe('GET');
    getReq.flush({ success: true, message: 'ok', data: null });

    service.processQueue().subscribe();
    const postReq = httpMock.expectOne(`${environment.apiBaseUrl}/support/queue/process`);
    expect(postReq.request.method).toBe('POST');
    postReq.flush({ success: true, message: 'ok', data: null });
  });

  it('should fetch support dashboard and assigned tickets', () => {
    service.getMyDashboard(2, 20, 'Resolved', false, 'printer').subscribe();
    const dashReq = httpMock.expectOne(
      (request) =>
        request.url === `${environment.apiBaseUrl}/support/dashboard` &&
        request.params.get('page') === '2' &&
        request.params.get('pageSize') === '20' &&
        request.params.get('status') === 'Resolved' &&
        request.params.get('search') === 'printer'
    );
    expect(dashReq.request.method).toBe('GET');
    dashReq.flush({ success: true, message: 'ok', data: null });

    service.getMyAssignedTickets().subscribe();
    const ticketsReq = httpMock.expectOne(`${environment.apiBaseUrl}/support/assigned-tickets`);
    expect(ticketsReq.request.method).toBe('GET');
    ticketsReq.flush({ success: true, message: 'ok', data: [] });
  });
});
