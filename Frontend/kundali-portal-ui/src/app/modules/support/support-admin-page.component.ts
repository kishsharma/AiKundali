import { CommonModule } from '@angular/common';
import { ChangeDetectorRef, Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoPipe } from '@jsverse/transloco';
import { AdminSupportRequestListItem, SupportCategory, SupportRequestDetails, SupportRequestService, formatSupportTimestamp } from '../../core/services/support-request.service';
import { PageHeaderComponent } from '../../shared/components/page-header.component';

@Component({
  selector: 'app-support-admin-page',
  standalone: true,
  imports: [CommonModule, FormsModule, TranslocoPipe, PageHeaderComponent],
  templateUrl: './support-admin-page.component.html',
  styleUrl: './support-admin-page.component.scss'
})
export class SupportAdminPageComponent implements OnInit {
  private readonly support = inject(SupportRequestService);
  private readonly cdr = inject(ChangeDetectorRef);

  readonly categories: SupportCategory[] = ['account_login', 'billing_payment', 'kundali_chart', 'location_search', 'technical_issue', 'other'];
  readonly statuses = ['unattended', 'opened', 'responded', 'closed'];
  readonly formatTimestamp = formatSupportTimestamp;
  rows: AdminSupportRequestListItem[] = [];
  selected: SupportRequestDetails | null = null;
  statusFilter = '';
  categoryFilter = '';
  replyText = '';
  loading = true;
  detailLoading = false;
  saving = false;
  errorMessage = '';

  ngOnInit(): void { this.load(); }

  load(): void {
    this.loading = true;
    this.support.listAdmin({ status: this.statusFilter, category: this.categoryFilter }).subscribe({
      next: rows => { this.rows = rows ?? []; this.loading = false; this.cdr.markForCheck(); },
      error: error => { this.loading = false; this.errorMessage = error?.error?.message || 'support.adminLoadFailed'; this.cdr.markForCheck(); }
    });
  }

  open(row: AdminSupportRequestListItem): void {
    this.errorMessage = '';
    this.selected = null;
    this.detailLoading = true;
    this.support.getAdmin(row.id).subscribe({
      next: ticket => { this.selected = ticket; this.detailLoading = false; this.load(); this.cdr.markForCheck(); },
      error: error => { this.detailLoading = false; this.errorMessage = error?.error?.message || 'support.ticketLoadFailed'; this.cdr.markForCheck(); }
    });
  }

  sendReply(): void {
    if (!this.selected || this.saving || !this.replyText.trim()) return;
    const body = this.replyText.trim();
    this.saving = true;
    this.errorMessage = '';
    this.support.reply(this.selected.id, body).subscribe({
      next: ticket => { this.selected = ticket; this.replyText = ''; this.saving = false; this.load(); this.cdr.markForCheck(); },
      error: error => { this.saving = false; this.errorMessage = error?.error?.message || 'support.replyFailed'; this.cdr.markForCheck(); }
    });
  }

  closeTicket(): void {
    if (!this.selected || this.saving || this.selected.status === 'closed') return;
    this.saving = true;
    this.errorMessage = '';
    this.support.close(this.selected.id).subscribe({
      next: ticket => { this.selected = ticket; this.saving = false; this.load(); this.cdr.markForCheck(); },
      error: error => { this.saving = false; this.errorMessage = error?.error?.message || 'support.closeFailed'; this.cdr.markForCheck(); }
    });
  }

  statusKey(status: string): string { return `support.status.${status}`; }
  categoryKey(category: string): string { return `support.category.${category}`; }
}
