import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { HealthService } from '../../../core/services/health.service';
import { SystemHealthComponent } from './system-health.component';

describe('SystemHealthComponent', () => {
  it('renders health diagnostics, probes, and subsystem checks', async () => {
    const healthServiceMock = {
      getSystemHealth: vi.fn().mockReturnValue(
        of({
          success: true,
          message: 'Healthy',
          data: {
            service: 'HelpDesk.Api',
            status: 'Healthy',
            environment: 'Development',
            databaseStatus: 'Connected',
            schemaTableCount: 13,
            timestampUtc: '2026-12-24T05:00:00Z',
            uptimeSeconds: 3665,
            databaseLatencyMs: 4.2,
            memoryAllocatedMb: 64.5,
            checks: [
              { name: 'database', status: 'Healthy', durationMs: 4.2, description: 'Connected (13 tables)' },
              { name: 'attachment_storage', status: 'Healthy', durationMs: 0.4, description: 'Directory accessible' }
            ]
          }
        })
      ),
      getLiveness: vi.fn().mockReturnValue(
        of({
          success: true,
          message: 'Alive',
          data: {
            service: 'HelpDesk.Api',
            status: 'Alive',
            environment: 'Development',
            uptimeSeconds: 3665,
            timestampUtc: '2026-12-24T05:00:00Z'
          }
        })
      ),
      getReadiness: vi.fn().mockReturnValue(of({ success: true, message: 'Ready', data: null }))
    };

    await TestBed.configureTestingModule({
      imports: [SystemHealthComponent],
      providers: [{ provide: HealthService, useValue: healthServiceMock }]
    }).compileComponents();

    const fixture = TestBed.createComponent(SystemHealthComponent);
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('System Health & Diagnostics Dashboard');
    expect(el.textContent).toContain('database');
    expect(el.textContent).toContain('attachment_storage');
    expect(el.textContent).toContain('1h 1m 5s');
  });
});
