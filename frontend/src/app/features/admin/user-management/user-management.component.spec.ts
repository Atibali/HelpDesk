import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { AuthService } from '../../../core/services/auth.service';
import { UserManagementService } from '../../../core/services/user-management.service';
import { UserManagementComponent } from './user-management.component';

describe('UserManagementComponent', () => {
  it('loads users, roles, and departments on init and switches to departments tab', () => {
    const userService = {
      getUsers: vi.fn().mockReturnValue(
        of({
          success: true,
          message: 'ok',
          data: {
            items: [
              {
                id: 1,
                employeeCode: 'ADM-01',
                fullName: 'Sam Admin',
                email: 'sam@helpdesk.local',
                roleId: 4,
                roleName: 'Admin',
                departmentId: 1,
                departmentName: 'Information Technology',
                isActive: true,
                createdAtUtc: '2026-12-01T00:00:00Z'
              }
            ],
            totalCount: 1,
            page: 1,
            pageSize: 10,
            totalPages: 1
          }
        })
      ),
      getRoles: vi.fn().mockReturnValue(
        of({
          success: true,
          message: 'ok',
          data: [{ id: 4, name: 'Admin' }]
        })
      ),
      getDepartments: vi.fn().mockReturnValue(
        of({
          success: true,
          message: 'ok',
          data: [
            {
              id: 1,
              name: 'Information Technology',
              code: 'IT',
              isActive: true,
              userCount: 1
            }
          ]
        })
      )
    };

    const authService = {
      currentUser: () => ({ id: 1, role: 'Admin' })
    };

    TestBed.configureTestingModule({
      imports: [UserManagementComponent],
      providers: [
        { provide: UserManagementService, useValue: userService },
        { provide: AuthService, useValue: authService }
      ]
    });

    const fixture = TestBed.createComponent(UserManagementComponent);
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Sam Admin');
    expect(text).toContain('ADM-01');

    const deptTab = Array.from(
      fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>
    ).find((btn) => btn.textContent?.includes('Departments'));
    expect(deptTab).toBeTruthy();
    deptTab?.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Information Technology');
  });

  it('displays banner error when initial load fails', () => {
    const userService = {
      getUsers: vi.fn().mockReturnValue(
        throwError(() => new HttpErrorResponse({ status: 500, error: { message: 'Failed to load users.' } }))
      ),
      getRoles: vi.fn().mockReturnValue(of({ success: true, message: 'ok', data: [] })),
      getDepartments: vi.fn().mockReturnValue(of({ success: true, message: 'ok', data: [] }))
    };

    TestBed.configureTestingModule({
      imports: [UserManagementComponent],
      providers: [
        { provide: UserManagementService, useValue: userService },
        { provide: AuthService, useValue: { currentUser: () => ({ id: 1, role: 'Admin' }) } }
      ]
    });

    const fixture = TestBed.createComponent(UserManagementComponent);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Failed to load users.');
  });
});
