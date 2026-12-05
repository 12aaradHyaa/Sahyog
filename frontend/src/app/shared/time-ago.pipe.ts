import { Pipe, PipeTransform, inject } from '@angular/core';
import { TranslationService } from '../i18n/translation.service';

/** "today", "yesterday", "5 days ago", or the date for older items. */
@Pipe({ name: 'timeAgo' })
export class TimeAgoPipe implements PipeTransform {
  private translation = inject(TranslationService);

  transform(value: string | null | undefined, now: Date = new Date()): string {
    if (!value) {
      return '';
    }
    const date = new Date(value);
    const startOfToday = new Date(now.getFullYear(), now.getMonth(), now.getDate());
    const startOfDay = new Date(date.getFullYear(), date.getMonth(), date.getDate());
    const days = Math.round((startOfToday.getTime() - startOfDay.getTime()) / 86_400_000);

    if (days <= 0) {
      return this.translation.t('time.today');
    }
    if (days === 1) {
      return this.translation.t('time.yesterday');
    }
    if (days < 30) {
      return this.translation.t('time.daysAgo', { days });
    }
    return date.toLocaleDateString('en-IN', { day: 'numeric', month: 'short', year: 'numeric' });
  }
}
