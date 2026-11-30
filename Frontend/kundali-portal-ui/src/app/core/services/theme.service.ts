import { Injectable, signal } from '@angular/core';

export type ThemeMode = 'dark' | 'light';

const THEME_STORAGE_KEY = 'kundali-theme';

@Injectable({
  providedIn: 'root',
})
export class ThemeService {
  readonly mode = signal<ThemeMode>('light');

  constructor() {
    this.setTheme('light');
  }

  setTheme(_mode: ThemeMode, persist = true): void {
    this.mode.set('light');

    if (typeof document !== 'undefined') {
      document.body.dataset['theme'] = 'light';
      writeSharedThemeCookie('light');
    }

    if (persist) {
      try {
        localStorage.setItem(THEME_STORAGE_KEY, 'light');
      } catch {
        // Theme still applies for the current session.
      }
    }
  }

}

function writeSharedThemeCookie(mode: ThemeMode): void {
  const secure = window.location.protocol === 'https:' ? '; Secure' : '';
  const domain = sharedThemeCookieDomain();
  const domainPart = domain ? `; Domain=${domain}` : '';
  document.cookie = `${THEME_STORAGE_KEY}=${mode}; Path=/; Max-Age=31536000; SameSite=Lax${domainPart}${secure}`;
}

function sharedThemeCookieDomain(): string | null {
  const host = window.location.hostname.toLowerCase();
  if (host === 'horalife.in' || host.endsWith('.horalife.in')) {
    return '.horalife.in';
  }

  return null;
}
