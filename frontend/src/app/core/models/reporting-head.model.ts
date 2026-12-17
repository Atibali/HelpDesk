export interface ReportingHeadSummary {
  departmentId: number;
  departmentCode: string;
  departmentName: string;
  totalTickets: number;
  pendingReviewCount: number;
  approvedCount: number;
  rejectedCount: number;
  openOrAssignedCount: number;
  inProgressCount: number;
  resolvedCount: number;
  closedCount: number;
  reopenedCount: number;
  teamMemberCount: number;
}

export interface ReportingHeadTeamMember {
  userId: number;
  employeeCode: string;
  fullName: string;
  email: string;
  roleName: string;
  isActive: boolean;
  submittedTicketCount: number;
  activeTicketCount: number;
}

export interface ReportingHeadTicket {
  id: number;
  ticketNumber: string;
  title: string;
  category: string;
  priority: string;
  status: string;
  reviewStatus: string;
  createdByUserId: number;
  createdByName: string;
  assignedToName: string | null;
  resolvedByName: string | null;
  attachmentCount: number;
  commentCount: number;
  createdAtUtc: string;
  updatedAtUtc: string | null;
  reviewedByName: string | null;
  reviewedAtUtc: string | null;
  reviewRemarks: string | null;
  canReview: boolean;
  canClose: boolean;
  reviewedByUserId?: number | null;
  requiresReportingHeadResolution?: boolean;
  isQueuedForAssignment?: boolean;
  assignmentState?: string;
  assignedToDepartmentName?: string | null;
  isCrossDepartmentAssigned?: boolean;
}

export interface ReportingHeadDashboard {
  summary: ReportingHeadSummary;
  teamMembers: ReportingHeadTeamMember[];
  tickets: ReportingHeadTicket[];
}

export interface PagedReportingHeadTickets {
  items: ReportingHeadTicket[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}
