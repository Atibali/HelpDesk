import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { environment } from '../../../environments/environment';
import { OverviewComponent } from './overview.component';

describe('OverviewComponent', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [OverviewComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });

    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('displays ticket totals for each summary status', () => {
    const fixture = TestBed.createComponent(OverviewComponent);
    fixture.detectChanges();

    const requests = httpMock.match((request) => request.url === `${environment.apiBaseUrl}/tickets`);
    const counts: Record<string, number> = {
      Open: 6,
      InProgress: 3,
      Resolved: 8,
      Reopened: 2
    };

    expect(requests).toHaveLength(4);
    for (const request of requests) {
      expect(request.request.params.get('pageSize')).toBe('1');
      const status = request.request.params.get('status') ?? '';
      request.flush({
        success: true,
        message: 'Tickets retrieved.',
        data: {
          items: [],
          totalCount: counts[status],
          page: 1,
          pageSize: 1,
          totalPages: counts[status],
          hasPreviousPage: false,
          hasNextPage: counts[status] > 1
        }
      });
    }

    httpMock.expectOne(`${environment.apiBaseUrl}/auth/csrf`).flush({ token: 'csrf-test-token' });
    httpMock.expectOne(`${environment.apiBaseUrl}/auth/session`).flush({
      success: true,
      message: 'Profile retrieved.',
      data: null
    });

    fixture.detectChanges();
    const values = Array.from(
      fixture.nativeElement.querySelectorAll('.stat-value'),
      (element: HTMLElement) => element.textContent?.trim()
    );

    expect(values).toEqual(['6', '3', '8', '2']);
  });
});
