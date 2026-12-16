import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { ReportingHeadDashboard, ReportingHeadTicket } from '../../../core/models/reporting-head.model';
import { AuthService } from '../../../core/services/auth.service';
import { ReportingHeadService } from '../../../core/services/reporting-head.service';
import { TicketService } from '../../../core/services/ticket.service';
import { UserManagementService } from '../../../core/services/user-management.service';
import { ReportingHeadDashboardComponent } from './reporting-head-dashboard.component';

describe('ReportingHeadDashboardComponent', () => {
  let userRole: string;
  let ticketIsResolved: boolean;
  let reportingHeadService: { getDashboard: ReturnType<typeof vi.fn> };
  let userService: { getDepartments: ReturnType<typeof vi.fn> };

  const dashboardFor = (departmentId: number, isOpenPending: boolean): ReportingHeadDashboard => {
    const ticket: ReportingHeadTicket = {
      id: departmentId,
      ticketNumber: `TKT-${departmentId}`,
      title: `Ticket ${departmentId}`,
      category: 'Hardware',
      priority: 'High',
      status: isOpenPending ? 'Open' : 'InProgress',
      reviewStatus: 'Pending',
      createdByUserId: departmentId,
      createdByName: `Requester ${departmentId}`,
      assignedToName: isOpenPending ? null : `Alex Support ${departmentId}`,
      resolvedByName: null,
      attachmentCount: 0,
      commentCount: 0,
      createdAtUtc: '2026-01-01T00:00:00Z',
      updatedAtUtc: null,
      reviewedByName: null,
      reviewedAtUtc: null,
      reviewRemarks: null,
      canReview: userRole === 'ReportingHead' && isOpenPending,
      canClose: false
    };

    return {
      summary: {
        departmentId,
        departmentCode: `D${departmentId}`,
        departmentName: `Department ${departmentId}`,
        totalTickets: 1,
        pendingReviewCount: isOpenPending ? 1 : 0,
        approvedCount: 0,
        rejectedCount: 0,
        openOrAssignedCount: isOpenPending ? 1 : 0,
        inProgressCount: isOpenPending ? 0 : 1,
        resolvedCount: 0,
        closedCount: 0,
        reopenedCount: 0,
        teamMemberCount: 1
      },
      teamMembers: [
        {
          userId: departmentId,
          employeeCode: `E${departmentId}`,
          fullName: `Member ${departmentId}`,
          email: `member${departmentId}@helpdesk.local`,
          roleName: 'ReportingHead',
          isActive: true,
          submittedTicketCount: 1,
          activeTicketCount: 0
        }
      ],
      tickets: [ticket]
    };
  };

  beforeEach(() => {
    userRole = 'Admin';
    ticketIsResolved = true;
    reportingHeadService = {
      getDashboard: vi.fn((departmentId: number | undefined) =>
        of({
          success: true,
          message: 'Dashboard loaded.',
          data: dashboardFor(departmentId ?? 1, ticketIsResolved)
        })
      )
    };
    userService = {
      getDepartments: vi.fn(() =>
        of({
          success: true,
          message: 'Departments loaded.',
          data: [
            { id: 1, code: 'D1', name: 'Department 1', isActive: true },
            { id: 2, code: 'D2', name: 'Department 2', isActive: true }
          ]
        })
      )
    };

    TestBed.configureTestingModule({
      imports: [ReportingHeadDashboardComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { userRole: () => userRole } },
        { provide: ReportingHeadService, useValue: reportingHeadService },
        { provide: UserManagementService, useValue: userService },
        { provide: TicketService, useValue: { reviewTicket: vi.fn(), closeTicket: vi.fn() } }
      ]
    });
  });

  it('aggregates all active departments for Admin and hides Team Directory and approval actions', () => {
    const fixture = TestBed.createComponent(ReportingHeadDashboardComponent);
    fixture.detectChanges();

    expect(reportingHeadService.getDashboard.mock.calls.map(([departmentId]) => departmentId)).toEqual([1, 2]);
    expect(fixture.nativeElement.querySelector('h1')?.textContent).toContain('All Teams');
    expect(fixture.nativeElement.querySelectorAll('tbody tr')).toHaveLength(4);
    expect(fixture.nativeElement.querySelector('a[routerLink="/team"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('.btn-approve')).toBeNull();
  });

  it('shows Approve and Reject actions on pending intake tickets for Reporting Head', () => {
    userRole = 'ReportingHead';
    const fixture = TestBed.createComponent(ReportingHeadDashboardComponent);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.btn-approve')?.textContent).toContain('Approve');
    expect(fixture.nativeElement.querySelector('.btn-reject')?.textContent).toContain('Reject');
  });

  it('shows the assigned support member when a ticket is in progress', () => {
    userRole = 'ReportingHead';
    ticketIsResolved = false;
    const fixture = TestBed.createComponent(ReportingHeadDashboardComponent);
    fixture.detectChanges();

    const buttons = fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>;
    const allTicketsTab = Array.from(buttons).find((button) => button.textContent?.includes('All Tickets'));
    expect(allTicketsTab).toBeDefined();
    allTicketsTab?.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('tbody tr td:nth-child(6)')?.textContent).toContain('Alex Support 1');
  });

  it('keeps Team Directory available to Reporting Heads', () => {
    userRole = 'ReportingHead';
    const fixture = TestBed.createComponent(ReportingHeadDashboardComponent);
    fixture.detectChanges();

    expect(userService.getDepartments).not.toHaveBeenCalled();
    expect(reportingHeadService.getDashboard).toHaveBeenCalledWith(undefined);
    expect(fixture.nativeElement.querySelector('a[routerLink="/team"]')?.textContent).toContain('Team Directory');
  });

  it('shows Rejected by Reporting Head in Assigned To / Resolved By column for rejected tickets', () => {
    userRole = 'ReportingHead';
    reportingHeadService.getDashboard.mockReturnValueOnce(
      of({
        success: true,
        message: 'Dashboard loaded.',
        data: {
          ...dashboardFor(2, false),
          tickets: [
            {
              ...dashboardFor(2, false).tickets[0],
              status: 'Closed',
              reviewStatus: 'Rejected',
              assignedToName: null,
              resolvedByName: null,
              reviewedByName: 'Morgan Head',
              reviewRemarks: 'Not required',
              canReview: false
            }
          ]
        }
      })
    );

    const fixture = TestBed.createComponent(ReportingHeadDashboardComponent);
    fixture.detectChanges();

    const buttons = fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>;
    const rejectedTab = Array.from(buttons).find((button) => button.textContent?.includes('Rejected'));
    rejectedTab?.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('tbody tr td:nth-child(6)')?.textContent).toContain(
      'Rejected by Morgan Head'
    );
    expect(fixture.nativeElement.querySelector('app-pagination .page-summary')?.textContent).toContain(
      'Showing 1–1 of 1 ticket(s)'
    );
  });
});
