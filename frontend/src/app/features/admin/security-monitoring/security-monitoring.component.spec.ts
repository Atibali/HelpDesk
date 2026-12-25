import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { AdminService } from '../../../core/services/admin.service';
import { SecurityMonitoringComponent } from './security-monitoring.component';

describe('SecurityMonitoringComponent', () => {
  const mockSummary = {
    totalFailedLogins: 4,
    totalSuccessfulLogins: 12,
    totalRateLimitRejections: 2,
    totalCsrfFailures: 1,
    totalUnauthorizedAttempts: 3,
    totalForbiddenAttempts: 1,
    activeBruteForceAlerts: 1,
    flaggedClientIps: ['192.0.2.50'],
    recentEvents: [
      {
        timestampUtc: '2026-12-24T05:00:00Z',
        eventType: 'BruteForceAlert',
        severity: 'Critical',
        clientIp: '192.0.2.50',
        userId: null,
        userEmail: null,
        path: '/api/auth/login',
        detail: 'Client IP exceeded 5 failed login attempts.'
      }
    ],
    page: 1,
    pageSize: 15,
    totalEventCount: 1
  };

  it('loads security telemetry and supports pagination and filtering', async () => {
    const getSecurityEvents = vi.fn().mockReturnValue(
      of({ success: true, message: 'OK', data: mockSummary })
    );

    await TestBed.configureTestingModule({
      imports: [SecurityMonitoringComponent],
      providers: [{ provide: AdminService, useValue: { getSecurityEvents } }]
    }).compileComponents();

    const fixture = TestBed.createComponent(SecurityMonitoringComponent);
    fixture.detectChanges();

    expect(getSecurityEvents).toHaveBeenCalledWith({
      page: 1,
      pageSize: 15,
      eventType: '',
      severity: '',
      search: ''
    });

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Security Monitoring & Threat Telemetry');
    expect(el.textContent).toContain('192.0.2.50');
    expect(el.textContent).toContain('BruteForceAlert');

    (fixture.componentInstance as unknown as { onPageChange(p: number): void }).onPageChange(2);
    expect(getSecurityEvents).toHaveBeenLastCalledWith({
      page: 2,
      pageSize: 15,
      eventType: '',
      severity: '',
      search: ''
    });
  });

  it('includes AuthPasswordChanged and AuthPasswordChangeFailed in event type filter options', async () => {
    const getSecurityEvents = vi.fn().mockReturnValue(
      of({ success: true, message: 'OK', data: mockSummary })
    );

    await TestBed.configureTestingModule({
      imports: [SecurityMonitoringComponent],
      providers: [{ provide: AdminService, useValue: { getSecurityEvents } }]
    }).compileComponents();

    const fixture = TestBed.createComponent(SecurityMonitoringComponent);
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const options = Array.from(el.querySelectorAll('select[name="eventType"] option')).map((o) =>
      o.getAttribute('value')
    );

    expect(options).toContain('AuthPasswordChanged');
    expect(options).toContain('AuthPasswordChangeFailed');
  });
});
