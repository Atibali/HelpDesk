import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { forkJoin } from 'rxjs';
import {
  DepartmentItem,
  PagedUsers,
  RoleOption,
  UserListItem
} from '../../../core/models/user-management.model';
import { AuthService } from '../../../core/services/auth.service';
import { UserManagementService } from '../../../core/services/user-management.service';
import { PaginationComponent } from '../../../shared/components/pagination/pagination.component';
import { BadgeTone, StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import { UiCardComponent } from '../../../shared/components/ui-card/ui-card.component';

const SUPPORT_ROLE_ID = 2;
const REPORTING_HEAD_ROLE_ID = 3;

@Component({
  selector: 'app-user-management',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    FormsModule,
    DatePipe,
    PaginationComponent,
    UiCardComponent,
    StatusBadgeComponent
  ],
  templateUrl: './user-management.component.html',
  styleUrl: './user-management.component.scss'
})
export class UserManagementComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly userService = inject(UserManagementService);
  private readonly authService = inject(AuthService);

  protected readonly activeTab = signal<'users' | 'departments'>('users');

  protected getRoleTone(roleName: string): BadgeTone {
    switch (roleName) {
      case 'Admin':
        return 'indigo';
      case 'SupportTeam':
        return 'violet';
      case 'ReportingHead':
        return 'amber';
      default:
        return 'slate';
    }
  }
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly bannerError = signal<string | null>(null);
  protected readonly bannerSuccess = signal<string | null>(null);

  protected readonly users = signal<UserListItem[]>([]);
  protected readonly pagedUsers = signal<PagedUsers | null>(null);
  protected page = 1;
  protected pageSize = 10;
  protected readonly roles = signal<RoleOption[]>([]);
  protected readonly departments = signal<DepartmentItem[]>([]);
  protected readonly departmentPage = signal(1);
  protected readonly departmentPageSize = signal(10);
  protected readonly visibleDepartments = computed(() => {
    const start = (this.departmentPage() - 1) * this.departmentPageSize();
    return this.departments().slice(start, start + this.departmentPageSize());
  });
  protected readonly currentUserId = computed(() => this.authService.currentUser()?.id ?? 0);

  protected readonly categories = ['Hardware', 'Software', 'Network', 'Access'] as const;
  protected selectedSkills: string[] = [];
  protected canHandleCrossDepartment = true;

  // Filters
  protected searchTerm = '';
  protected selectedRoleId: number | null = null;
  protected selectedDepartmentId: number | null = null;
  protected selectedStatus: boolean | null = null;

  // User modal state
  protected readonly userModalOpen = signal(false);
  protected readonly editingUser = signal<UserListItem | null>(null);
  protected readonly modalError = signal<string | null>(null);

  // Password reset modal state
  protected readonly resetModalUser = signal<UserListItem | null>(null);
  protected readonly resetError = signal<string | null>(null);

  // Department modal state
  protected readonly deptModalOpen = signal(false);
  protected readonly editingDepartment = signal<DepartmentItem | null>(null);
  protected readonly deptModalError = signal<string | null>(null);

  protected readonly reportingHeadUsers = computed(() =>
    this.users().filter((u) => u.roleId === REPORTING_HEAD_ROLE_ID && u.isActive)
  );

  protected readonly userForm = this.fb.nonNullable.group({
    employeeCode: ['', [Validators.required, Validators.maxLength(30)]],
    fullName: ['', [Validators.required, Validators.maxLength(150)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    password: [''],
    roleId: [1, [Validators.required, Validators.min(1)]],
    departmentId: [null as number | null],
    isActive: [true],
    maxActiveTickets: [3, [Validators.min(1), Validators.max(50)]]
  });

  protected readonly resetPasswordForm = this.fb.nonNullable.group({
    newPassword: ['', [Validators.required, Validators.minLength(6), Validators.maxLength(128)]]
  });

  protected readonly departmentForm = this.fb.nonNullable.group({
    code: ['', [Validators.required, Validators.maxLength(20)]],
    name: ['', [Validators.required, Validators.maxLength(100)]],
    description: [''],
    reportingHeadId: [null as number | null],
    isActive: [true]
  });

  protected get isSupportRoleSelected(): boolean {
    return Number(this.userForm.controls.roleId.value) === SUPPORT_ROLE_ID;
  }

  ngOnInit(): void {
    this.loadInitialData();
  }

  protected loadInitialData(): void {
    this.loading.set(true);
    this.bannerError.set(null);

    forkJoin({
      roles: this.userService.getRoles(),
      departments: this.userService.getDepartments(),
      users: this.userService.getUsers()
    }).subscribe({
      next: ({ roles, departments, users }) => {
        this.roles.set(roles.data ?? []);
        this.departments.set(departments.data ?? []);
        this.users.set(users.data?.items ?? []);
        this.pagedUsers.set(users.data);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.bannerError.set(this.extractError(err, 'Failed to load user management data.'));
      }
    });
  }

  protected applyFilters(): void {
    this.loading.set(true);
    this.bannerError.set(null);

    this.userService
      .getUsers({
        search: this.searchTerm,
        roleId: this.selectedRoleId,
        departmentId: this.selectedDepartmentId,
        isActive: this.selectedStatus,
        page: this.page,
        pageSize: this.pageSize
      })
      .subscribe({
        next: (res) => {
          this.users.set(res.data?.items ?? []);
          this.pagedUsers.set(res.data);
          this.loading.set(false);
        },
        error: (err: unknown) => {
          this.loading.set(false);
          this.bannerError.set(this.extractError(err, 'Failed to load users.'));
        }
      });
  }

  protected goToPage(page: number): void {
    if (page < 1) return;
    this.page = page;
    this.applyFilters();
  }

  protected onPageSizeChange(nextSize?: number): void {
    if (nextSize !== undefined) {
      this.pageSize = nextSize;
    }
    this.page = 1;
    this.applyFilters();
  }

  protected clearFilters(): void {
    this.searchTerm = '';
    this.selectedRoleId = null;
    this.selectedDepartmentId = null;
    this.selectedStatus = null;
    this.page = 1;
    this.applyFilters();
  }

  protected openCreateUser(): void {
    this.editingUser.set(null);
    this.modalError.set(null);
    const defaultDept = this.departments().find((d) => d.isActive)?.id ?? null;
    this.selectedSkills = [];
    this.canHandleCrossDepartment = true;
    this.userForm.reset({
      employeeCode: '',
      fullName: '',
      email: '',
      password: '',
      roleId: 1,
      departmentId: defaultDept,
      isActive: true,
      maxActiveTickets: 3
    });
    this.userForm.controls.password.setValidators([Validators.required, Validators.minLength(6), Validators.maxLength(128)]);
    this.userForm.controls.password.updateValueAndValidity();
    this.userModalOpen.set(true);
  }

  protected openEditUser(user: UserListItem): void {
    this.editingUser.set(user);
    this.modalError.set(null);
    this.selectedSkills = [...(user.supportSkillCategories ?? [])];
    this.canHandleCrossDepartment = user.supportCanHandleCrossDepartment ?? true;
    this.userForm.reset({
      employeeCode: user.employeeCode,
      fullName: user.fullName,
      email: user.email,
      password: '',
      roleId: user.roleId,
      departmentId: user.departmentId,
      isActive: user.isActive,
      maxActiveTickets: user.supportMaxActiveTickets ?? 3
    });
    this.userForm.controls.password.clearValidators();
    this.userForm.controls.password.updateValueAndValidity();
    this.userModalOpen.set(true);
  }

  protected hasSkill(cat: string): boolean {
    return this.selectedSkills.includes(cat);
  }

  protected toggleSkill(cat: string): void {
    if (this.selectedSkills.includes(cat)) {
      this.selectedSkills = this.selectedSkills.filter((c) => c !== cat);
    } else {
      this.selectedSkills = this.categories.filter((c) => c === cat || this.selectedSkills.includes(c));
    }
  }

  protected closeUserModal(): void {
    this.userModalOpen.set(false);
    this.editingUser.set(null);
  }

  protected saveUser(): void {
    if (this.userForm.invalid) {
      this.userForm.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.modalError.set(null);
    this.bannerSuccess.set(null);

    const raw = this.userForm.getRawValue();
    const roleId = Number(raw.roleId);
    const departmentId = raw.departmentId ? Number(raw.departmentId) : null;
    const maxActiveTickets = roleId === SUPPORT_ROLE_ID ? Number(raw.maxActiveTickets) : null;
    const skillCategories = roleId === SUPPORT_ROLE_ID ? [...this.selectedSkills] : null;
    const canHandleCrossDepartment = roleId === SUPPORT_ROLE_ID ? this.canHandleCrossDepartment : null;

    const editing = this.editingUser();
    const request$ = editing
      ? this.userService.updateUser(editing.id, {
          employeeCode: raw.employeeCode.trim(),
          fullName: raw.fullName.trim(),
          email: raw.email.trim(),
          roleId,
          departmentId,
          isActive: raw.isActive,
          maxActiveTickets,
          skillCategories,
          canHandleCrossDepartment
        })
      : this.userService.createUser({
          employeeCode: raw.employeeCode.trim(),
          fullName: raw.fullName.trim(),
          email: raw.email.trim(),
          password: raw.password,
          roleId,
          departmentId,
          isActive: raw.isActive,
          maxActiveTickets,
          skillCategories,
          canHandleCrossDepartment
        });

    request$.subscribe({
      next: (res) => {
        this.saving.set(false);
        this.closeUserModal();
        this.bannerSuccess.set(res.message);
        this.refreshAfterMutation();
      },
      error: (err: unknown) => {
        this.saving.set(false);
        this.modalError.set(this.extractError(err, 'Unable to save user.'));
      }
    });
  }

  protected toggleUserStatus(user: UserListItem): void {
    this.bannerError.set(null);
    this.bannerSuccess.set(null);

    this.userService.updateUserStatus(user.id, !user.isActive).subscribe({
      next: (res) => {
        this.bannerSuccess.set(res.message);
        this.applyFilters();
      },
      error: (err: unknown) => {
        this.bannerError.set(this.extractError(err, 'Failed to update user status.'));
      }
    });
  }

  protected openResetPassword(user: UserListItem): void {
    this.resetModalUser.set(user);
    this.resetError.set(null);
    this.resetPasswordForm.reset({ newPassword: '' });
  }

  protected closeResetPassword(): void {
    this.resetModalUser.set(null);
  }

  protected submitResetPassword(): void {
    const user = this.resetModalUser();
    if (!user || this.resetPasswordForm.invalid) {
      this.resetPasswordForm.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.resetError.set(null);

    this.userService.resetPassword(user.id, this.resetPasswordForm.controls.newPassword.value).subscribe({
      next: (res) => {
        this.saving.set(false);
        this.closeResetPassword();
        this.bannerSuccess.set(res.message);
      },
      error: (err: unknown) => {
        this.saving.set(false);
        this.resetError.set(this.extractError(err, 'Unable to reset password.'));
      }
    });
  }

  protected openCreateDepartment(): void {
    this.editingDepartment.set(null);
    this.deptModalError.set(null);
    this.departmentForm.reset({
      code: '',
      name: '',
      description: '',
      reportingHeadId: null,
      isActive: true
    });
    this.deptModalOpen.set(true);
  }

  protected openEditDepartment(dept: DepartmentItem): void {
    this.editingDepartment.set(dept);
    this.deptModalError.set(null);
    this.departmentForm.reset({
      code: dept.code,
      name: dept.name,
      description: dept.description ?? '',
      reportingHeadId: dept.reportingHeadId,
      isActive: dept.isActive
    });
    this.deptModalOpen.set(true);
  }

  protected closeDepartmentModal(): void {
    this.deptModalOpen.set(false);
    this.editingDepartment.set(null);
  }

  protected saveDepartment(): void {
    if (this.departmentForm.invalid) {
      this.departmentForm.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.deptModalError.set(null);
    this.bannerSuccess.set(null);

    const raw = this.departmentForm.getRawValue();
    const payload = {
      code: raw.code.trim(),
      name: raw.name.trim(),
      description: raw.description.trim() || null,
      reportingHeadId: raw.reportingHeadId ? Number(raw.reportingHeadId) : null,
      isActive: raw.isActive
    };

    const editing = this.editingDepartment();
    const request$ = editing
      ? this.userService.updateDepartment(editing.id, payload)
      : this.userService.createDepartment(payload);

    request$.subscribe({
      next: (res) => {
        this.saving.set(false);
        this.closeDepartmentModal();
        this.bannerSuccess.set(res.message);
        this.refreshAfterMutation();
      },
      error: (err: unknown) => {
        this.saving.set(false);
        this.deptModalError.set(this.extractError(err, 'Unable to save department.'));
      }
    });
  }

  private refreshAfterMutation(): void {
    this.userService.getDepartments().subscribe({
      next: (res) => {
        this.departments.set(res.data ?? []);
        this.departmentPage.set(1);
      }
    });
    this.applyFilters();
  }

  private extractError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const msg = (err.error as { message?: string } | null)?.message;
      if (msg) {
        return msg;
      }
    }
    return fallback;
  }
}
