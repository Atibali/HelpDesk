import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { AuthService } from '../../../core/services/auth.service';
import { TicketService } from '../../../core/services/ticket.service';
import { TicketListComponent } from './ticket-list.component';

describe('TicketListComponent', () => {
  it('renders reviewer name with Rejected by pill instead of Unassigned for rejected closed tickets', () => {
    const ticketServiceMock = {
      getTickets: vi.fn(() =>
        of({
          success: true,
          message: 'ok',
          data: {
            items: [
              {
                id: 17,
                ticketNumber: 'TKT-2026-01017',
                title: 'RAM Upgrade Request',
                category: 'Hardware',
                priority: 'Medium',
                status: 'Closed',
                reviewStatus: 'Rejected',
                departmentId: 2,
                departmentName: 'Engineering',
                createdByUserId: 4,
                createdByName: 'Jamie Employee',
                assignedToUserId: null,
                assignedToName: null,
                resolvedByName: null,
                isQueuedForAssignment: false,
                assignmentState: 'Unassigned',
                attachmentCount: 0,
                commentCount: 0,
                createdAtUtc: '2026-12-16T06:00:00Z',
                updatedAtUtc: '2026-12-16T06:10:00Z',
                reviewedByName: 'Morgan Head',
                reviewedAtUtc: '2026-12-16T06:10:00Z',
                reviewRemarks: 'You dont require it'
              }
            ],
            totalCount: 1,
            page: 1,
            pageSize: 10,
            totalPages: 1,
            hasPreviousPage: false,
            hasNextPage: false
          }
        })
      )
    };

    TestBed.configureTestingModule({
      imports: [TicketListComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { userRole: () => 'Employee' } },
        { provide: TicketService, useValue: ticketServiceMock }
      ]
    });

    const fixture = TestBed.createComponent(TicketListComponent);
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    const assignedCol = host.querySelector('tbody tr td:nth-child(7)');
    expect(assignedCol?.textContent).toContain('Morgan Head');
    expect(assignedCol?.textContent).toContain('Rejected by');
    expect(assignedCol?.textContent).not.toContain('Unassigned');
    expect(host.querySelector('app-pagination .page-summary')?.textContent).toContain(
      'Showing 1–1 of 1 ticket(s)'
    );
  });
});
