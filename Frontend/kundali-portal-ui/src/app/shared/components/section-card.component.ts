// Section Card Component - reusable card container
import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';

@Component({
  selector: 'app-section-card',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="card" [class.interactive]="interactive" [class.highlight]="highlight">
      <div *ngIf="title" class="card-header">
        <h3 class="card-title">{{ title }}</h3>
        <div *ngIf="headerAction" class="card-action">
          <ng-content select="[card-action]"></ng-content>
        </div>
      </div>
      <div class="card-content">
        <ng-content></ng-content>
      </div>
      <div *ngIf="footer" class="card-footer">
        <ng-content select="[card-footer]"></ng-content>
      </div>
    </div>
  `,
  styles: [`
    .card {
      display: block;
      width: 100%;
      max-width: none;
      min-width: 0;
      background: transparent;
      padding: 0;
      transition: all 300ms ease-in-out;
      // border: 1px solid transparent;

      &.interactive {
        cursor: pointer;

        &:hover {
          background: color-mix(in srgb, var(--theme-accent) 3%, transparent);
        }
      }

      &.highlight {
        border-color: #274472;
        background: linear-gradient(135deg, rgba(126, 59, 168, 0.02), rgba(255, 30, 100, 0.02));
      }
    }

    .card-header {
      display: flex;
      justify-content: space-between;
      align-items: center;
      margin-bottom: 0.85rem;
      padding: 0.75rem;
      border-bottom: 1px solid #E0E0E0;
    }

    .card-title {
      margin: 0;
      font-size: 1.125rem;
      font-weight: 600;
      color: #212121;
    }

    .card-content {
      color: #424242;
      line-height: 1.5;
    }

    .card-footer {
      margin-top: 0.85rem;
      padding: 0.75rem;
      border-top: 1px solid #E0E0E0;
    }

    /* Runtime theme card */
    :host {
      display: block;
      width: 100%;
      max-width: none;
      min-width: 0;
      color: var(--theme-text);
    }

    .card,
    .card-content {
      width: 100%;
      max-width: none;
      min-width: 0;
    }

    .card {
      border: 0;
      border-radius: 0;
      background: transparent;
      color: var(--theme-text);
      box-shadow: none;
    }

    .card.interactive:hover {
      border-color: transparent;
    }

    .card.highlight {
      border: 1px solid color-mix(in srgb, var(--theme-accent) 28%, var(--theme-line));
      border-radius: var(--theme-radius-card);
      background: color-mix(in srgb, var(--theme-accent) 8%, var(--theme-surface));
      padding: 1rem;
    }

    .card-header,
    .card-footer {
      border-color: var(--theme-line-soft);
    }

    .card-title {
      color: var(--theme-text);
    }

    .card-content {
      color: var(--theme-text-muted);
    }  `],
})
export class SectionCardComponent {
  @Input() title: string = '';
  @Input() interactive: boolean = false;
  @Input() highlight: boolean = false;
  @Input() footer: boolean = false;
  @Input() headerAction: boolean = false;
}
