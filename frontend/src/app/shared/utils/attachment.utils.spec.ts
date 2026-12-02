import {
  formatFileSize,
  MAX_ATTACHMENT_SIZE_BYTES,
  validateAttachmentSelection
} from './attachment.utils';

describe('attachment utils', () => {
  it('should format file sizes cleanly', () => {
    expect(formatFileSize(512)).toBe('512 B');
    expect(formatFileSize(2048)).toBe('2.0 KB');
    expect(formatFileSize(2 * 1024 * 1024)).toBe('2.00 MB');
  });

  it('should reject unsupported extensions and oversized files', () => {
    const valid = new File(['ok'], 'screenshot.png', { type: 'image/png' });
    const badExt = new File(['x'], 'run.exe', { type: 'application/octet-stream' });
    const oversized = new File([new Uint8Array(MAX_ATTACHMENT_SIZE_BYTES + 1)], 'huge.pdf', {
      type: 'application/pdf'
    });

    const result = validateAttachmentSelection([valid, badExt, oversized], [], 0);

    expect(result.accepted.length).toBe(1);
    expect(result.accepted[0].name).toBe('screenshot.png');
    expect(result.errors.length).toBe(2);
  });
});
