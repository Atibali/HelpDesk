import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { TicketDetail } from '../../../core/models/ticket.model';
import { TicketService } from '../../../core/services/ticket.service';
import { TicketDetailComponent } from './ticket-detail.component';

describe('TicketDetailComponent approval workflow', () => {
  const baseTicket = (overrides: Partial<TicketDetail> = {}): TicketDetail => ({
    id: 42,
    ticketNumber: 'TKT-2026-01042',
    title: 'Request 32GB RAM upgrade',
    description: 'Local container builds require 32GB RAM upgrade.',
    category: 'Hardware',
    priority: 'High',
    status: 'Open',
    reviewStatus: 'Pending',
    departmentId: 2,
    departmentName: 'Engineering',
    createdByUserId: 10,
    createdByName: 'Jamie Employee',
    assignedToUserId: null,
    assignedToName: null,
    assignedAtUtc: null,
    isQueuedForAssignment: false,
    assignmentState: 'Unassigned',
    queuePosition: null,
    queuedAtUtc: null,
    resolutionNotes: null,
    resolvedByName: null,
    resolvedAtUtc: null,
    closedByName: null,
    closedAtUtc: null,
    reopenedAtUtc: null,
    reopenCount: 0,
    reviewedByUserId: null,
    reviewedByName: null,
    reviewedAtUtc: null,
    reviewRemarks: null,
    reportingHeadId: 3,
    reportingHeadName: 'Morgan Head',
    requiresReportingHeadResolution: false,
    createdAtUtc: '2026-12-16T06:00:00Z',
    updatedAtUtc: null,
    canUploadAttachments: true,
    canDeleteAttachments: true,
    availableActions: {
      canUpdateDetails: false,
      canStartWork: false,
      canResolve: false,
      canReopen: false,
      canClose: false,
      canComment: true,
      canPostInternalNote: true,
      canReview: true
    },
    attachments: [],
    comments: [],
    assignmentLogs: [],
    approvalHistory: [
      {
        id: 1,
        actionType: 'Created',
        actorName: 'Jamie Employee',
        actorRole: 'Employee',
        oldValue: null,
        newValue: null,
        remarks: 'Ticket created by employee and submitted to Reporting Head for approval.',
        createdAtUtc: '2026-12-16T06:00:00Z'
      }
    ],
    ...overrides
  });

  it('renders approval information, history, and lets Reporting Head reject only with a valid reason', async () => {
    const rejectedTicket = baseTicket({
      status: 'Closed',
      reviewStatus: 'Rejected',
      closedByName: 'Morgan Head',
      closedAtUtc: '2026-12-16T06:30:00Z',
      reviewedByUserId: 3,
      reviewedByName: 'Morgan Head',
      reviewedAtUtc: '2026-12-16T06:30:00Z',
      reviewRemarks: 'Existing laptop already has 32GB allocated.',
      availableActions: {
        canUpdateDetails: false,
        canStartWork: false,
        canResolve: false,
        canReopen: false,
        canClose: false,
        canComment: false,
        canPostInternalNote: false,
        canReview: false
      }
    });

    const ticketServiceMock = {
      getTicketById: vi.fn(() => of({ success: true, message: 'ok', data: baseTicket() })),
      reviewTicket: vi.fn(() => of({ success: true, message: 'Ticket request rejected and closed.', data: rejectedTicket })),
      getAttachments: vi.fn(() => of({ success: true, message: 'ok', data: [] })),
      getTicketHistory: vi.fn(() =>
        of({
          success: true,
          message: 'ok',
          data: {
            items: [],
            totalCount: 0,
            page: 1,
            pageSize: 10,
            totalPages: 0,
            hasPreviousPage: false,
            hasNextPage: false
          }
        })
      )
    };

    TestBed.configureTestingModule({
      imports: [TicketDetailComponent],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { paramMap: of(convertToParamMap({ id: '42' })) } },
        { provide: TicketService, useValue: ticketServiceMock }
      ]
    });
    await TestBed.compileComponents();

    const fixture = TestBed.createComponent(TicketDetailComponent);
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    expect(host.textContent).toContain('Ticket Metadata');
    expect(host.textContent).toContain('Approval Summary');
    expect(host.textContent).toContain('Morgan Head');
    expect(host.textContent).not.toContain('Reporting Head Approval');
    expect(host.textContent).not.toContain('Assignment Activity');

    const rejectBtn = Array.from(host.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'Reject');
    expect(rejectBtn).toBeDefined();
    rejectBtn?.click();
    fixture.detectChanges();

    const confirmBtn = Array.from(host.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('Confirm Rejected')
    ) as HTMLButtonElement | undefined;
    expect(confirmBtn).toBeDefined();
    expect(confirmBtn?.disabled).toBe(true);

    const textarea = host.querySelector('#reviewRemarks') as HTMLTextAreaElement;
    textarea.value = 'Existing laptop already has 32GB allocated.';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(confirmBtn?.disabled).toBe(false);
    confirmBtn?.click();
    fixture.detectChanges();

    expect(ticketServiceMock.reviewTicket).toHaveBeenCalledWith(42, {
      decision: 'Rejected',
      remarks: 'Existing laptop already has 32GB allocated.'
    });
    expect(host.textContent).toContain('Existing laptop already has 32GB allocated.');
    expect(host.textContent).toContain('Rejected & closed by Morgan Head');
    expect(host.textContent).toContain('Not assigned (rejected)');
  });

  it('renders chronological activity timeline with actor, action, change details, notes, and filters', async () => {
    const historyPage = {
      items: [
        {
          id: 10,
          ticketId: 42,
          ticketNumber: 'TKT-2026-01042',
          actorUserId: 10,
          actorName: 'Jamie Employee',
          actorRole: 'Employee',
          actionType: 'Created',
          fieldName: null,
          oldValue: null,
          newValue: null,
          notes: 'Ticket created by employee and submitted to Reporting Head for approval.',
          isRestricted: false,
          createdAtUtc: '2026-12-16T06:00:00Z'
        },
        {
          id: 11,
          ticketId: 42,
          ticketNumber: 'TKT-2026-01042',
          actorUserId: 5,
          actorName: 'Admin User',
          actorRole: 'Admin',
          actionType: 'PriorityChanged',
          fieldName: 'Priority',
          oldValue: 'Medium',
          newValue: 'High',
          notes: 'Priority updated.',
          isRestricted: false,
          createdAtUtc: '2026-12-16T06:10:00Z'
        },
        {
          id: 12,
          ticketId: 42,
          ticketNumber: 'TKT-2026-01042',
          actorUserId: 7,
          actorName: 'Sam Support',
          actorRole: 'SupportTeam',
          actionType: 'CommentAdded',
          fieldName: 'Comment',
          oldValue: null,
          newValue: null,
          notes: 'Internal note added.',
          isRestricted: true,
          createdAtUtc: '2026-12-16T06:20:00Z'
        }
      ],
      totalCount: 3,
      page: 1,
      pageSize: 10,
      totalPages: 1,
      hasPreviousPage: false,
      hasNextPage: false
    };

    const ticketServiceMock = {
      getTicketById: vi.fn(() => of({ success: true, message: 'ok', data: baseTicket() })),
      getAttachments: vi.fn(() => of({ success: true, message: 'ok', data: [] })),
      getTicketHistory: vi.fn(() => of({ success: true, message: 'ok', data: historyPage }))
    };

    TestBed.configureTestingModule({
      imports: [TicketDetailComponent],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { paramMap: of(convertToParamMap({ id: '42' })) } },
        { provide: TicketService, useValue: ticketServiceMock }
      ]
    });
    await TestBed.compileComponents();

    const fixture = TestBed.createComponent(TicketDetailComponent);
    fixture.detectChanges();

    const loadHistoryButton = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll('button')
    ).find((button) => button.textContent?.includes('Load activity history'));
    expect(loadHistoryButton).toBeDefined();
    loadHistoryButton?.click();
    await new Promise((resolve) => setTimeout(resolve, 200));
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    expect(host.textContent).toContain('Activity Timeline (3)');
    expect(host.textContent).toContain('Priority Changed');
    expect(host.textContent).toContain('Priority:');
    expect(host.textContent).toContain('Medium');
    expect(host.textContent).toContain('High');
    expect(host.textContent).toContain('Admin User');
    expect(host.textContent).toContain('Restricted');
    expect(host.textContent).toContain('Internal note added.');

    const actionSelect = host.querySelector('select[aria-label="Filter activity by action"]') as HTMLSelectElement;
    expect(actionSelect).toBeTruthy();
    actionSelect.value = 'PriorityChanged';
    actionSelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    expect(ticketServiceMock.getTicketHistory).toHaveBeenLastCalledWith(
      42,
      expect.objectContaining({
        actionType: 'PriorityChanged',
        sortDir: 'asc',
        page: 1,
        pageSize: 10
      })
    );
  });
});
