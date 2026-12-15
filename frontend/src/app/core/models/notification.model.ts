export interface NotificationItem {
  id: number;
  ticketId: number | null;
  ticketNumber: string | null;
  eventType: string;
  title: string;
  message: string;
  isRead: boolean;
  readAtUtc: string | null;
  createdAtUtc: string;
}

export interface NotificationSummary {
  unreadCount: number;
  items: NotificationItem[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}
