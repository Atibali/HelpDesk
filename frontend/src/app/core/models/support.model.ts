import { AssignmentLogItem, TicketCategory } from './ticket.model';

export interface SupportMemberStatus {
  userId: number;
  employeeCode: string;
  fullName: string;
  email: string;
  departmentId?: number | null;
  departmentName: string | null;
  isUserActive: boolean;
  isAvailable: boolean;
  isEligibleForAutoAssign: boolean;
  canHandleCrossDepartment?: boolean;
  maxActiveTickets: number;
  activeTicketCount: number;
  remainingCapacity: number;
  isCurrentlyEligible: boolean;
  eligibilityReason: string;
  specialtyCategory: TicketCategory | string | null;
  skillCategories?: (TicketCategory | string)[] | null;
  lastAssignedAtUtc: string | null;
}

export interface SupportCapacitySummary {
  totalMembers: number;
  availableCount: number;
  eligibleNowCount: number;
  atCapacityCount: number;
  defaultSupportCapacity: number;
  autoAssignmentEnabled: boolean;
}

export interface SupportOverview {
  summary: SupportCapacitySummary;
  members: SupportMemberStatus[];
}

export interface UpdateSupportMemberConfigRequest {
  isAvailable: boolean;
  isEligibleForAutoAssign: boolean;
  maxActiveTickets: number;
  specialtyCategory: TicketCategory | null;
  skillCategories?: TicketCategory[] | null;
  canHandleCrossDepartment?: boolean;
}

export interface UpdateSupportSettingsRequest {
  defaultSupportCapacity: number;
  autoAssignmentEnabled: boolean;
}

export interface QueuedTicket {
  queuePosition: number;
  ticketId: number;
  ticketNumber: string;
  title: string;
  category: string;
  priority: string;
  departmentName: string;
  createdByName: string;
  queuedAtUtc: string;
  createdAtUtc: string;
}

export interface AssignmentQueueOverview {
  autoAssignmentEnabled: boolean;
  queuedCount: number;
  criticalQueuedCount: number;
  highQueuedCount: number;
  mediumQueuedCount: number;
  lowQueuedCount: number;
  queuedTickets: QueuedTicket[];
  recentAssignmentLogs: AssignmentLogItem[];
  queuedPage: number;
  queuedPageSize: number;
  queuedTotalCount: number;
  recentLogsPage: number;
  recentLogsPageSize: number;
  recentLogsTotalCount: number;
}

export interface QueueProcessResult {
  processedCount: number;
  assignedCount: number;
  remainingQueuedCount: number;
}

export interface SupportWorkloadStats {
  activeCount: number;
  assignedCount: number;
  inProgressCount: number;
  reopenedCount: number;
  resolvedCount: number;
  closedCount: number;
  criticalActiveCount: number;
  highActiveCount: number;
  utilizationPercent: number;
}

export interface SupportAssignedTicket {
  id: number;
  ticketNumber: string;
  title: string;
  category: string;
  priority: string;
  status: string;
  reviewStatus: string;
  departmentName: string;
  createdByName: string;
  createdAtUtc: string;
  updatedAtUtc: string | null;
  assignedAtUtc: string | null;
  attachmentCount: number;
  commentCount: number;
  canStartWork: boolean;
  canResolve: boolean;
  canClose: boolean;
  canComment: boolean;
}

export interface SupportDashboard {
  profile: SupportMemberStatus;
  workload: SupportWorkloadStats;
  assignedTickets: {
    items: SupportAssignedTicket[];
    totalCount: number;
    page: number;
    pageSize: number;
    totalPages: number;
    hasPreviousPage: boolean;
    hasNextPage: boolean;
  };
}
