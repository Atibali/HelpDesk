import { AssignmentLogItem, TicketCategory } from './ticket.model';

export interface SupportMemberStatus {
  userId: number;
  employeeCode: string;
  fullName: string;
  email: string;
  departmentName: string | null;
  isUserActive: boolean;
  isAvailable: boolean;
  isEligibleForAutoAssign: boolean;
  maxActiveTickets: number;
  activeTicketCount: number;
  remainingCapacity: number;
  isCurrentlyEligible: boolean;
  eligibilityReason: string;
  specialtyCategory: TicketCategory | string | null;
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
}

export interface QueueProcessResult {
  processedCount: number;
  assignedCount: number;
  remainingQueuedCount: number;
}
