import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { NotificationService } from './notification.service';

describe('NotificationService', () => {
  let service: NotificationService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });

    service = TestBed.inject(NotificationService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should load notifications and set unread count and latest alert', () => {
    service.loadNotifications(false, 20).subscribe();

    const req = httpMock.expectOne(
      (r) =>
        r.url === `${environment.apiBaseUrl}/notifications` &&
        r.params.get('unreadOnly') === 'false' &&
        r.params.get('take') === '20'
    );
    expect(req.request.method).toBe('GET');

    req.flush({
      success: true,
      message: 'ok',
      data: {
        unreadCount: 1,
        items: [
          {
            id: 5,
            ticketId: 10,
            ticketNumber: 'TKT-2026-01010',
            eventType: 'TicketAssigned',
            title: 'TKT-2026-01010 assigned to you',
            message: 'VPN ticket assigned.',
            isRead: false,
            readAtUtc: null,
            createdAtUtc: '2026-12-11T09:00:00Z'
          }
        ]
      }
    });

    expect(service.unreadCount()).toBe(1);
    expect(service.notifications().length).toBe(1);
    expect(service.latestAlert()?.id).toBe(5);
  });

  it('should request a selected notification page and unread filter', () => {
    service.loadNotificationPage(true, 3, 20).subscribe();

    const req = httpMock.expectOne(
      (request) =>
        request.url === `${environment.apiBaseUrl}/notifications` &&
        request.params.get('unreadOnly') === 'true' &&
        request.params.get('page') === '3' &&
        request.params.get('pageSize') === '20'
    );
    expect(req.request.method).toBe('GET');
    req.flush({
      success: true,
      message: 'ok',
      data: {
        unreadCount: 45,
        items: [],
        totalCount: 45,
        page: 3,
        pageSize: 20,
        totalPages: 3,
        hasPreviousPage: true,
        hasNextPage: false
      }
    });
    expect(service.unreadCount()).toBe(45);
  });

  it('should mark one notification and all notifications as read', () => {
    service.markAsRead(5).subscribe();
    const readReq = httpMock.expectOne(`${environment.apiBaseUrl}/notifications/5/read`);
    expect(readReq.request.method).toBe('PATCH');
    readReq.flush({ success: true, message: 'read', data: { unreadCount: 0, items: [] } });
    expect(service.unreadCount()).toBe(0);

    service.markAllAsRead().subscribe();
    const allReq = httpMock.expectOne(`${environment.apiBaseUrl}/notifications/read-all`);
    expect(allReq.request.method).toBe('POST');
    allReq.flush({ success: true, message: 'all read', data: { unreadCount: 0, items: [] } });
  });
});
