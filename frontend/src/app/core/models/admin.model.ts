import {
  AssignmentQueueOverview,
  SupportCapacitySummary,
  SupportMemberStatus
} from './support.model';

export interface AdminTicketStats {
  totalTickets: number;
  openCount: number;
  assignedCount: number;
  inProgressCount: number;
  resolvedCount: number;
  closedCount: number;
  reopenedCount: number;
  queuedCount: number;
  pendingReviewCount: number;
  approvedCount: number;
  rejectedCount: number;
  criticalActiveCount: number;
  highActiveCount: number;
  unassignedHeadPendingCount?: number;
}

export interface AdminUserStats {
  totalUsers: number;
  activeUsers: number;
  employeeCount: number;
  supportTeamCount: number;
  reportingHeadCount: number;
  adminCount: number;
  activeDepartments: number;
}

export interface DepartmentTicketSummary {
  departmentId: number;
  departmentCode: string;
  departmentName: string;
  reportingHeadName: string | null;
  memberCount: number;
  totalTickets: number;
  activeTickets: number;
  pendingReviewTickets: number;
  closedTickets: number;
  hasActiveReportingHead?: boolean;
}

export interface SystemConfig {
  defaultSupportCapacity: number;
  autoAssignmentEnabled: boolean;
  maxAttachmentSizeBytes: number;
  allowedAttachmentExtensions: string;
  ticketNumberPrefix: string;
  lastUpdatedAtUtc: string | null;
}

export interface UpdateSystemConfigRequest {
  defaultSupportCapacity: number;
  autoAssignmentEnabled: boolean;
  maxAttachmentSizeBytes: number;
  allowedAttachmentExtensions: string;
  ticketNumberPrefix: string;
}

export interface AdminDashboard {
  tickets: AdminTicketStats;
  users: AdminUserStats;
  capacity: SupportCapacitySummary;
  queue: AssignmentQueueOverview;
  departments: DepartmentTicketSummary[];
  supportMembers: SupportMemberStatus[];
  settings: SystemConfig;
}
