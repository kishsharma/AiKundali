import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../config/environment/environment';

export type SupportCategory = 'account_login' | 'billing_payment' | 'kundali_chart' | 'location_search' | 'technical_issue' | 'other';
export type SupportStatus = 'unattended' | 'opened' | 'responded' | 'closed';

export interface CreateSupportRequest {
  subject: string;
  category: SupportCategory;
  description: string;
}

export interface SupportRequestListItem {
  id: string;
  ticketNumber: string;
  subject: string;
  category: SupportCategory;
  priority: 'high' | 'normal' | 'low';
  status: SupportStatus;
  createdAtUtc: string;
  updatedAtUtc: string;
  replyCount: number;
}

export interface AdminSupportRequestListItem extends SupportRequestListItem {
  userId: string;
  fullName: string;
  email?: string | null;
  phoneNumber?: string | null;
}

export interface SupportRequestMessage {
  id: string;
  senderRole: 'admin' | 'user';
  senderDisplayName: string;
  body: string;
  createdAtUtc: string;
}

export interface SupportRequestDetails extends SupportRequestListItem {
  requestType: 'support_ticket';
  description: string;
  openedAtUtc?: string | null;
  respondedAtUtc?: string | null;
  closedAtUtc?: string | null;
  user: { id: string; fullName: string; email?: string | null; phoneNumber?: string | null };
  messages: SupportRequestMessage[];
}

@Injectable({ providedIn: 'root' })
export class SupportRequestService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = `${environment.apiBaseUrl}/support`;

  listMine(): Observable<SupportRequestListItem[]> {
    return this.http.get<SupportRequestListItem[]>(`${this.apiUrl}/requests`);
  }

  create(request: CreateSupportRequest): Observable<SupportRequestDetails> {
    return this.http.post<SupportRequestDetails>(`${this.apiUrl}/requests`, request);
  }

  getMine(id: string): Observable<SupportRequestDetails> {
    return this.http.get<SupportRequestDetails>(`${this.apiUrl}/requests/${id}`);
  }

  listAdmin(filters: { status?: string; category?: string } = {}): Observable<AdminSupportRequestListItem[]> {
    let params = new HttpParams();
    if (filters.status) params = params.set('status', filters.status);
    if (filters.category) params = params.set('category', filters.category);
    return this.http.get<AdminSupportRequestListItem[]>(`${this.apiUrl}/admin/requests`, { params });
  }

  getAdmin(id: string): Observable<SupportRequestDetails> {
    return this.http.get<SupportRequestDetails>(`${this.apiUrl}/admin/requests/${id}`);
  }

  reply(id: string, message: string): Observable<SupportRequestDetails> {
    return this.http.post<SupportRequestDetails>(`${this.apiUrl}/admin/requests/${id}/replies`, { message });
  }

  close(id: string): Observable<SupportRequestDetails> {
    return this.http.post<SupportRequestDetails>(`${this.apiUrl}/admin/requests/${id}/close`, {});
  }
}

export function formatSupportTimestamp(value: string | null | undefined): string {
  if (!value) return '—';
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '—';
  return new Intl.DateTimeFormat('en-IN', {
    timeZone: 'Asia/Kolkata',
    day: '2-digit',
    month: 'long',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    hour12: true
  }).format(date);
}
