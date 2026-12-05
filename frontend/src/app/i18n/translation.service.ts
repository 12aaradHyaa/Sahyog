import { Injectable, Pipe, PipeTransform, inject } from '@angular/core';
import { EN } from './en';

/**
 * Looks up interface text by key. Only English exists in Version 1;
 * another language is added by registering one more dictionary here.
 */
@Injectable({ providedIn: 'root' })
export class TranslationService {
  private texts: Record<string, string> = EN;

  /** t('home.welcome', { name: 'Asha' }) -> "Welcome, Asha" */
  t(key: string, params?: Record<string, string | number>): string {
    let text = this.texts[key] ?? key; // a missing key shows itself, so it is easy to spot
    if (params) {
      for (const name of Object.keys(params)) {
        text = text.replace(`{${name}}`, String(params[name]));
      }
    }
    return text;
  }
}

/** Template helper: {{ 'nav.findHelp' | t }} or {{ 'home.welcome' | t: { name: user.displayName } }} */
@Pipe({ name: 't' })
export class TranslatePipe implements PipeTransform {
  private translation = inject(TranslationService);

  transform(key: string, params?: Record<string, string | number>): string {
    return this.translation.t(key, params);
  }
}
