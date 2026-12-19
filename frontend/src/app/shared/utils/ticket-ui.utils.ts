import { BadgeTone } from '../components/status-badge/status-badge.component';

export function getStatusTone(status: string): BadgeTone {
  switch (status) {
    case 'Open':
      return 'indigo';
    case 'Assigned':
      return 'violet';
    case 'InProgress':
      return 'amber';
    case 'Resolved':
      return 'emerald';
    case 'Closed':
      return 'slate';
    case 'Reopened':
      return 'rose';
    default:
      return 'slate';
  }
}

export function getPriorityTone(priority: string): BadgeTone {
  switch (priority) {
    case 'Critical':
      return 'rose';
    case 'High':
      return 'amber';
    case 'Medium':
      return 'amber';
    case 'Low':
      return 'sky';
    default:
      return 'slate';
  }
}

export function getReviewTone(reviewStatus: string): BadgeTone {
  switch (reviewStatus) {
    case 'Approved':
      return 'emerald';
    case 'Rejected':
      return 'rose';
    case 'Pending':
      return 'amber';
    default:
      return 'slate';
  }
}

export function getAuditActionTone(actionType: string): BadgeTone {
  switch (actionType) {
    case 'Reviewed':
    case 'Resolved':
      return 'emerald';
    case 'Assigned':
    case 'Reassigned':
      return 'violet';
    case 'StatusChanged':
    case 'PriorityChanged':
    case 'Queued':
      return 'amber';
    case 'AttachmentAdded':
      return 'sky';
    case 'AttachmentRemoved':
    case 'Reopened':
      return 'rose';
    case 'CommentAdded':
    case 'Created':
      return 'indigo';
    default:
      return 'slate';
  }
}

export function getInitials(name: string | null | undefined): string {
  const trimmed = name?.trim();
  if (!trimmed) {
    return 'U';
  }
  const parts = trimmed.split(/\s+/).slice(0, 2);
  return parts.map((p) => p[0]?.toUpperCase() ?? '').join('') || 'U';
}
