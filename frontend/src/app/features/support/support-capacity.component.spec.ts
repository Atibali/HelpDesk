import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { AuthService } from '../../core/services/auth.service';
import { SupportService } from '../../core/services/support.service';
import { SupportCapacityComponent } from './support-capacity.component';

describe('SupportCapacityComponent', () => {
  it('displays department, technical skills, cross-department permission, waiting queue, and updates member skills', () => {
    const overviewResponse = {
      success: true,
      message: 'ok',
      data: {
        summary: {
          totalMembers: 2,
          availableCount: 2,
          eligibleNowCount: 2,
          atCapacityCount: 0,
          defaultSupportCapacity: 3,
          autoAssignmentEnabled: true
        },
        members: [
          {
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
            skillCategories: ['Hardware', 'Network'],
            lastAssignedAtUtc: null
          }
        ]
      }
    };

    const queueResponse = {
      success: true,
      message: 'ok',
      data: {
        autoAssignmentEnabled: true,
        queuedCount: 1,
        criticalQueuedCount: 1,
        highQueuedCount: 0,
        mediumQueuedCount: 0,
        lowQueuedCount: 0,
        queuedTickets: [
          {
            queuePosition: 1,
            ticketId: 99,
            ticketNumber: 'TKT-2026-01099',
            title: 'Core switch offline',
            category: 'Network',
            priority: 'Critical',
            departmentName: 'Finance',
            createdByName: 'Finance Employee',
            queuedAtUtc: '2026-12-17T08:00:00Z',
            createdAtUtc: '2026-12-17T07:50:00Z'
          }
        ],
        recentAssignmentLogs: [],
        queuedPage: 1,
        queuedPageSize: 10,
        queuedTotalCount: 1,
        recentLogsPage: 1,
        recentLogsPageSize: 10,
        recentLogsTotalCount: 0
      }
    };

    const supportServiceMock = {
      getOverview: vi.fn(() => of(overviewResponse)),
      getQueueOverview: vi.fn(() => of(queueResponse)),
      updateMemberConfig: vi.fn(() =>
        of({
          success: true,
          message: 'Support member configuration updated.',
          data: overviewResponse.data.members[0]
        })
      )
    };

    TestBed.configureTestingModule({
      imports: [SupportCapacityComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { userRole: () => 'Admin' } },
        { provide: SupportService, useValue: supportServiceMock }
      ]
    });

    const fixture = TestBed.createComponent(SupportCapacityComponent);
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    expect(host.textContent).toContain('Priya Support');
    expect(host.textContent).toContain('Information Technology');
    expect(host.textContent).toContain('Hardware');
    expect(host.textContent).toContain('Network');
    expect(host.textContent).toContain('Allowed');
    expect(host.textContent).toContain('Priority Waiting Queue (1)');
    expect(host.textContent).toContain('TKT-2026-01099');
    expect(host.textContent).not.toContain('Assign Manually');

    const configBtn = Array.from(host.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('Configure')
    );
    configBtn?.click();
    fixture.detectChanges();

    const softwareCheckbox = Array.from(host.querySelectorAll('.skills-grid label')).find((lbl) =>
      lbl.textContent?.includes('Software')
    )?.querySelector('input[type="checkbox"]') as HTMLInputElement | undefined;
    expect(softwareCheckbox).toBeDefined();
    softwareCheckbox?.click();
    fixture.detectChanges();

    const saveBtn = Array.from(host.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('Save Changes')
    );
    saveBtn?.click();
    fixture.detectChanges();

    expect(supportServiceMock.updateMemberConfig).toHaveBeenCalledWith(10, {
      isAvailable: true,
      isEligibleForAutoAssign: true,
      maxActiveTickets: 3,
      specialtyCategory: 'Hardware',
      skillCategories: ['Hardware', 'Software', 'Network'],
      canHandleCrossDepartment: true
    });
  });
});
