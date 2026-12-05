import { Pipe, PipeTransform } from '@angular/core';

/** Shows "+919876543210" (how the API stores numbers) as "+91 98765 43210", easier to read. */
@Pipe({ name: 'phone' })
export class PhonePipe implements PipeTransform {
  transform(value: string | null | undefined): string {
    if (!value) {
      return '';
    }
    const match = /^\+91(\d{5})(\d{5})$/.exec(value);
    return match ? `+91 ${match[1]} ${match[2]}` : value;
  }
}
