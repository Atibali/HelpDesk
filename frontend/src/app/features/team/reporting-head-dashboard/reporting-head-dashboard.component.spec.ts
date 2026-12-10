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
  let reportingHeadService: { getDashboard: ReturnType<typeof vi.fn> };
  let userService: { getDepartments: ReturnType<typeof vi.fn> };

  const dashboardFor = (departmentId: number): ReportingHeadDashboard => {
    const ticket: ReportingHeadTicket = {
      id: departmentId,
      ticketNumber: `TKT-${departmentId}`,
      title: `Ticket ${departmentId}`,
      category: 'Hardware',
      priority: 'High',
      status: 'Resolved',
      reviewStatus: 'Pending',
      createdByUserId: departmentId,
      createdByName: `Requester ${departmentId}`,
      assignedToName: null,
      resolvedByName: `Admin ${departmentId}`,
      attachmentCount: 0,
      commentCount: 0,
      createdAtUtc: '2026-01-01T00:00:00Z',
      updatedAtUtc: null,
      reviewedByName: null,
      reviewedAtUtc: null,
      reviewRemarks: null,
      canReview: true,
      canClose: false
    };

    return {
      summary: {
        departmentId,
        departmentCode: `D${departmentId}`,
        departmentName: `Department ${departmentId}`,
        totalTickets: 1,
        pendingReviewCount: 1,
        approvedCount: 0,
        rejectedCount: 0,
        openOrAssignedCount: 0,
        inProgressCount: 0,
        resolvedCount: 1,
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
    reportingHeadService = {
      getDashboard: vi.fn((departmentId: number) =>
        of({
          success: true,
          message: 'Dashboard loaded.',
          data: dashboardFor(departmentId)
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

  it('aggregates all active departments for Admin and hides Team Directory', () => {
    const fixture = TestBed.createComponent(ReportingHeadDashboardComponent);
    fixture.detectChanges();

    expect(reportingHeadService.getDashboard.mock.calls.map(([departmentId]) => departmentId)).toEqual([1, 2]);
    expect(fixture.nativeElement.querySelector('h1')?.textContent).toContain('All Teams');
    expect(fixture.nativeElement.querySelectorAll('tbody tr')).toHaveLength(4);
    expect(fixture.nativeElement.querySelector('tbody tr td:nth-child(6)')?.textContent).toContain(
      'Resolved by Admin 1'
    );
    expect(fixture.nativeElement.querySelector('a[routerLink="/team"]')).toBeNull();
  });

  it('keeps Team Directory available to Reporting Heads', () => {
    userRole = 'ReportingHead';
    const fixture = TestBed.createComponent(ReportingHeadDashboardComponent);
    fixture.detectChanges();

    expect(userService.getDepartments).not.toHaveBeenCalled();
    expect(reportingHeadService.getDashboard).toHaveBeenCalledWith(undefined);
    expect(fixture.nativeElement.querySelector('a[routerLink="/team"]')?.textContent).toContain('Team Directory');
  });
});
