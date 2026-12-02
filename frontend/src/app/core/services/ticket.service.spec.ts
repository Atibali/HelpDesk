import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { TicketService } from './ticket.service';

describe('TicketService', () => {
  let service: TicketService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });

    service = TestBed.inject(TicketService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should upload attachments as multipart FormData', () => {
    const file = new File(['hello'], 'error.log', { type: 'text/plain' });

    service.uploadAttachments(15, [file]).subscribe();

    const req = httpMock.expectOne(`${environment.apiBaseUrl}/tickets/15/attachments`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body instanceof FormData).toBe(true);
    expect((req.request.body as FormData).getAll('files').length).toBe(1);

    req.flush({ success: true, message: 'Uploaded', data: [] });
  });

  it('should request attachment download as blob', () => {
    service.downloadAttachment(15, 3).subscribe();

    const req = httpMock.expectOne(`${environment.apiBaseUrl}/tickets/15/attachments/3/download`);
    expect(req.request.method).toBe('GET');
    expect(req.request.responseType).toBe('blob');
    req.flush(new Blob(['data'], { type: 'text/plain' }));
  });

  it('should call DELETE endpoint when removing an attachment', () => {
    service.deleteAttachment(15, 3).subscribe();

    const req = httpMock.expectOne(`${environment.apiBaseUrl}/tickets/15/attachments/3`);
    expect(req.request.method).toBe('DELETE');
    req.flush({ success: true, message: 'Deleted', data: null });
  });
});
