import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { SupportService } from '../../../core/services/support.service';
import { TicketService } from '../../../core/services/ticket.service';
import { SupportDashboardComponent } from './support-dashboard.component';

describe('SupportDashboardComponent', () => {
  it('loads assigned tickets on init and filters by status tab', () => {
    const dashboardResponse = {
      success: true,
      message: 'ok',
      data: {
        profile: {
          userId: 10,
          employeeCode: 'SUP-01',
          fullName: 'Priya Support',
          email: 'priya@helpdesk.local',
          departmentId: 1,
          departmentName: 'Information Technology',
          isUserActive: true,
          isAvailable: true,
          isEligibleForAutoAssign: true,
          canHandleCrossDepartment: true,
          maxActiveTickets: 3,
          activeTicketCount: 1,
          remainingCapacity: 2,
          isCurrentlyEligible: true,
          eligibilityReason: 'Eligible',
          specialtyCategory: 'Hardware',
          skills: ['Hardware']
        },
        workload: {
          assignedCount: 1,
          inProgressCount: 0,
          reopenedCount: 0,
          resolvedCount: 2,
          closedCount: 1,
          activeTotal: 1
        },
        assignedTickets: {
          items: [
            {
              id: 42,
              ticketNumber: 'TKT-2026-00042',
              title: 'Laptop dock not detected',
              category: 'Hardware',
              priority: 'High',
              status: 'Assigned',
              reviewStatus: 'Pending',
              departmentName: 'Information Technology',
              createdByName: 'Alex Employee',
              createdAtUtc: '2026-12-15T10:00:00Z',
              updatedAtUtc: '2026-12-15T10:05:00Z'
            }
          ],
          totalCount: 1,
          page: 1,
          pageSize: 10,
          totalPages: 1
        }
      }
    };

    const supportService = {
      getMyDashboard: vi.fn().mockReturnValue(of(dashboardResponse)),
      toggleMyAvailability: vi.fn()
    };
    const ticketService = {
      updateStatus: vi.fn()
    };

    TestBed.configureTestingModule({
      imports: [SupportDashboardComponent],
      providers: [
        provideRouter([]),
        { provide: SupportService, useValue: supportService },
        { provide: TicketService, useValue: ticketService }
      ]
    });

    const fixture = TestBed.createComponent(SupportDashboardComponent);
    fixture.detectChanges();

    expect(supportService.getMyDashboard).toHaveBeenCalledWith(1, 10, undefined, true, '');
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('TKT-2026-00042');
    expect(text).toContain('Laptop dock not detected');

    const inProgressTab = Array.from(
      fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>
    ).find((btn) => btn.textContent?.includes('In Progress'));
    expect(inProgressTab).toBeTruthy();
    inProgressTab?.click();
    fixture.detectChanges();

    expect(supportService.getMyDashboard).toHaveBeenCalledWith(1, 10, 'InProgress', false, '');
  });

  it('displays error message when loading dashboard fails', () => {
    const supportService = {
      getMyDashboard: vi.fn().mockReturnValue(
        throwError(() => new HttpErrorResponse({ status: 500, error: { message: 'Dashboard unavailable.' } }))
      )
    };

    TestBed.configureTestingModule({
      imports: [SupportDashboardComponent],
      providers: [
        provideRouter([]),
        { provide: SupportService, useValue: supportService },
        { provide: TicketService, useValue: { updateStatus: vi.fn() } }
      ]
    });

    const fixture = TestBed.createComponent(SupportDashboardComponent);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Dashboard unavailable.');
  });
});
