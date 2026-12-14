import { FormControl } from '@angular/forms';
import { trimmedMinLength } from './trimmed-min-length.validator';

describe('trimmedMinLength', () => {
  it('rejects whitespace-padded input that is too short after trimming', () => {
    const validator = trimmedMinLength(3);

    expect(validator(new FormControl(' a '))).toEqual({
      minlength: { requiredLength: 3, actualLength: 1 }
    });
    expect(validator(new FormControl('   '))).toEqual({
      minlength: { requiredLength: 3, actualLength: 0 }
    });
  });

  it('accepts input meeting the minimum length after trimming', () => {
    expect(trimmedMinLength(3)(new FormControl('  abc  '))).toBeNull();
  });
});
