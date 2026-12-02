import { CommonModule } from '@angular/common';
import { ChangeDetectorRef, Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { SupportRequestDetails, SupportRequestListItem, SupportRequestService, SupportCategory, formatSupportTimestamp } from '../../core/services/support-request.service';
import { PageHeaderComponent } from '../../shared/components/page-header.component';

@Component({
  selector: 'app-support-page',
  standalone: true,
  imports: [CommonModule, FormsModule, TranslocoPipe, PageHeaderComponent],
  templateUrl: './support-page.component.html',
  styleUrl: './support-page.component.scss'
})
export class SupportPageComponent implements OnInit {
  private readonly support = inject(SupportRequestService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly cdr = inject(ChangeDetectorRef);

  readonly categories: SupportCategory[] = ['account_login', 'billing_payment', 'kundali_chart', 'location_search', 'technical_issue', 'other'];
  readonly formatTimestamp = formatSupportTimestamp;
  tickets: SupportRequestListItem[] = [];
  selectedTicket: SupportRequestDetails | null = null;
  selectedCategory: SupportCategory = 'account_login';
  subject = '';
  description = '';
  loading = true;
  detailLoading = false;
  submitting = false;
  errorMessage = '';
  successMessage = '';

  ngOnInit(): void {
    this.loadTickets();
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe(params => {
      const id = params.get('id');
      this.selectedTicket = null;
      if (id) this.loadTicket(id);
    });
  }

  submit(): void {
    if (this.submitting) return;
    this.errorMessage = '';
    this.successMessage = '';
    this.submitting = true;
    this.support.create({
      subject: this.subject.trim(),
      category: this.selectedCategory,
      description: this.description.trim()
    }).subscribe({
      next: ticket => {
        this.submitting = false;
        this.subject = '';
        this.description = '';
        this.successMessage = 'support.createdMessage';
        this.tickets = [ticket, ...this.tickets];
        this.router.navigate(['/app/support', ticket.id]);
        this.cdr.markForCheck();
      },
      error: error => {
        this.submitting = false;
        this.errorMessage = error?.error?.message || 'support.createFailed';
        this.cdr.markForCheck();
      }
    });
  }

  openTicket(ticket: SupportRequestListItem): void {
    this.router.navigate(['/app/support', ticket.id]);
  }

  statusKey(status: string): string {
    return `support.status.${status}`;
  }

  categoryKey(category: string): string {
    return `support.category.${category}`;
  }

  private loadTickets(): void {
    this.loading = true;
    this.support.listMine().subscribe({
      next: tickets => { this.tickets = tickets ?? []; this.loading = false; this.cdr.markForCheck(); },
      error: () => { this.loading = false; this.errorMessage = 'support.loadFailed'; this.cdr.markForCheck(); }
    });
  }

  private loadTicket(id: string): void {
    this.detailLoading = true;
    this.support.getMine(id).subscribe({
      next: ticket => { this.selectedTicket = ticket; this.detailLoading = false; this.cdr.markForCheck(); },
      error: () => { this.detailLoading = false; this.errorMessage = 'support.ticketLoadFailed'; this.cdr.markForCheck(); }
    });
  }
}
