export type TicketCategory =
  | 'Hardware'
  | 'Software'
  | 'Network'
  | 'Access';

export type TicketPriority =
  | 'Low'
  | 'Medium'
  | 'High'
  | 'Critical';

export type TicketStatus =
  | 'Open'
  | 'Assigned'
  | 'InProgress'
  | 'Resolved'
  | 'Closed'
  | 'Reopened';

export interface CreateTicketRequest {
  title: string;
  description: string;
  category: TicketCategory;
  priority: TicketPriority;
}

export interface CreateTicketResponse {
  id: number;
  ticketNumber: string;
  title: string;
  category: string;
  priority: string;
  status: string;
  createdAtUtc: string;
  assignmentState?: string;
  assignedToName?: string | null;
  reviewStatus?: string;
  requiresReportingHeadResolution?: boolean;
}

export interface AssignmentLogItem {
  id: number;
  ticketId: number;
  ticketNumber: string;
  eventType: string;
  assignedToName: string | null;
  previousAssignedToName: string | null;
  reason: string | null;
  supportWorkloadAtTime: number | null;
  createdAtUtc: string;
}

export interface TicketAttachment {
  id: number;
  ticketId: number;
  originalFileName: string;
  contentType: string;
  fileSizeBytes: number;
  uploadedByUserId: number;
  uploadedByName: string;
  createdAtUtc: string;
}

export interface TicketComment {
  id: number;
  authorUserId: number;
  authorName: string;
  authorRole: string;
  commentText: string;
  isInternalNote: boolean;
  createdAtUtc: string;
}

export interface TicketListItem {
  id: number;
  ticketNumber: string;
  title: string;
  category: TicketCategory | string;
  priority: TicketPriority | string;
  status: TicketStatus | string;
  reviewStatus: string;
  departmentId: number;
  departmentName: string;
  createdByUserId: number;
  createdByName: string;
  assignedToUserId: number | null;
  assignedToName: string | null;
  resolvedByName: string | null;
  isQueuedForAssignment: boolean;
  assignmentState: 'Assigned' | 'Queued' | 'Unassigned' | string;
  attachmentCount: number;
  commentCount: number;
  createdAtUtc: string;
  updatedAtUtc: string | null;
  reviewedByName?: string | null;
  reviewedAtUtc?: string | null;
  reviewRemarks?: string | null;
  requiresReportingHeadResolution?: boolean;
  assignedToDepartmentName?: string | null;
  isCrossDepartmentAssigned?: boolean;
}

export type ReviewStatus = 'NotRequired' | 'Pending' | 'Approved' | 'Rejected';
export type ReviewDecision = 'Approved' | 'Rejected';

export interface TicketApprovalHistoryItem {
  id: number;
  actionType: string;
  actorName: string;
  actorRole: string | null;
  oldValue: string | null;
  newValue: string | null;
  remarks: string | null;
  createdAtUtc: string;
}

export interface TicketAvailableActions {
  canUpdateDetails: boolean;
  canStartWork: boolean;
  canResolve: boolean;
  canReopen: boolean;
  canClose: boolean;
  canComment: boolean;
  canPostInternalNote: boolean;
  canReview?: boolean;
}

export interface TicketDetail {
  id: number;
  ticketNumber: string;
  title: string;
  description: string;
  category: TicketCategory | string;
  priority: TicketPriority | string;
  status: TicketStatus | string;
  reviewStatus: string;
  departmentId: number;
  departmentName: string;
  createdByUserId: number;
  createdByName: string;
  assignedToUserId: number | null;
  assignedToName: string | null;
  assignedAtUtc: string | null;
  isQueuedForAssignment: boolean;
  assignmentState: 'Assigned' | 'Queued' | 'Unassigned' | string;
  queuePosition: number | null;
  queuedAtUtc: string | null;
  resolutionNotes: string | null;
  resolvedByName: string | null;
  resolvedAtUtc: string | null;
  closedByName: string | null;
  closedAtUtc: string | null;
  reopenedAtUtc: string | null;
  reopenCount: number;
  reviewedByName: string | null;
  reviewedAtUtc: string | null;
  reviewRemarks: string | null;
  createdAtUtc: string;
  updatedAtUtc: string | null;
  canUploadAttachments: boolean;
  canDeleteAttachments: boolean;
  availableActions: TicketAvailableActions;
  attachments: TicketAttachment[];
  comments: TicketComment[];
  assignmentLogs: AssignmentLogItem[];
  reviewedByUserId?: number | null;
  reportingHeadId?: number | null;
  reportingHeadName?: string | null;
  requiresReportingHeadResolution?: boolean;
  approvalHistory?: TicketApprovalHistoryItem[];
  assignedToDepartmentName?: string | null;
  isCrossDepartmentAssigned?: boolean;
}

export interface UpdateTicketRequest {
  title: string;
  description: string;
  category: TicketCategory;
  priority: TicketPriority;
}

export interface ChangeTicketStatusRequest {
  targetStatus: TicketStatus;
  note?: string | null;
}

export interface ResolveTicketRequest {
  resolutionNotes: string;
}

export interface ReopenTicketRequest {
  reason: string;
}

export interface CloseTicketRequest {
  remarks?: string | null;
}

export interface ReviewTicketRequest {
  decision: ReviewDecision;
  remarks?: string | null;
  closeTicket?: boolean;
}

export interface AddCommentRequest {
  commentText: string;
  isInternalNote: boolean;
}

export interface TicketFilter {
  search?: string;
  status?: TicketStatus | '' | null;
  reviewStatus?: ReviewStatus | '' | null;
  category?: TicketCategory | '' | null;
  priority?: TicketPriority | '' | null;
  departmentId?: number | null;
  sortBy?: string;
  sortDir?: 'asc' | 'desc';
  page?: number;
  pageSize?: number;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

export type AuditActionType =
  | 'Created'
  | 'Assigned'
  | 'Queued'
  | 'Reassigned'
  | 'StatusChanged'
  | 'PriorityChanged'
  | 'CategoryChanged'
  | 'Resolved'
  | 'Reopened'
  | 'Closed'
  | 'Reviewed'
  | 'AttachmentAdded'
  | 'AttachmentRemoved'
  | 'CommentAdded'
  | 'Updated';

export interface TicketAuditLogItem {
  id: number;
  ticketId: number;
  ticketNumber: string;
  actorUserId: number | null;
  actorName: string;
  actorRole: string | null;
  actionType: AuditActionType | string;
  fieldName: string | null;
  oldValue: string | null;
  newValue: string | null;
  notes: string | null;
  isRestricted: boolean;
  createdAtUtc: string;
}

export interface TicketHistoryFilter {
  actionType?: AuditActionType | '' | null;
  search?: string;
  sortDir?: 'asc' | 'desc';
  page?: number;
  pageSize?: number;
}
