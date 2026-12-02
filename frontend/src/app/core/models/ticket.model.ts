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
