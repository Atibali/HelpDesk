export const MAX_ATTACHMENT_SIZE_BYTES = 10 * 1024 * 1024;
export const MAX_FILES_PER_TICKET = 5;
export const ALLOWED_ATTACHMENT_EXTENSIONS = [
  '.pdf',
  '.png',
  '.jpg',
  '.jpeg',
  '.txt',
  '.log',
  '.docx',
  '.xlsx'
];

export function formatFileSize(bytes: number): string {
  if (bytes < 1024) {
    return `${bytes} B`;
  }
  if (bytes < 1024 * 1024) {
    return `${(bytes / 1024).toFixed(1)} KB`;
  }
  return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
}

export function getFileExtension(fileName: string): string {
  const dotIndex = fileName.lastIndexOf('.');
  return dotIndex >= 0 ? fileName.slice(dotIndex).toLowerCase() : '';
}

export function validateAttachmentSelection(
  incomingFiles: File[],
  existingSelected: File[],
  alreadyUploadedCount = 0
): { accepted: File[]; errors: string[] } {
  const accepted: File[] = [];
  const errors: string[] = [];

  for (const file of incomingFiles) {
    const ext = getFileExtension(file.name);

    if (file.size <= 0) {
      errors.push(`"${file.name}" is empty.`);
      continue;
    }

    if (file.size > MAX_ATTACHMENT_SIZE_BYTES) {
      errors.push(`"${file.name}" exceeds the 10 MB file size limit.`);
      continue;
    }

    if (!ALLOWED_ATTACHMENT_EXTENSIONS.includes(ext)) {
      errors.push(`"${file.name}" has an unsupported file type.`);
      continue;
    }

    const isDuplicate =
      existingSelected.some((f) => f.name === file.name && f.size === file.size) ||
      accepted.some((f) => f.name === file.name && f.size === file.size);
    if (isDuplicate) {
      continue;
    }

    if (alreadyUploadedCount + existingSelected.length + accepted.length >= MAX_FILES_PER_TICKET) {
      errors.push(`Maximum ${MAX_FILES_PER_TICKET} attachments are allowed per ticket.`);
      break;
    }

    accepted.push(file);
  }

  return { accepted, errors };
}
