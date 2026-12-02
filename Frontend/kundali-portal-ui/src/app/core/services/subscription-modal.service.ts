import { Injectable } from '@angular/core';
import { BehaviorSubject } from 'rxjs';

@Injectable({
  providedIn: 'root'
})
export class SubscriptionModalService {
  private readonly openSubject = new BehaviorSubject<boolean>(false);
  readonly isOpen$ = this.openSubject.asObservable();
  requestedBillingCycle: 'monthly' | 'yearly' | null = null;

  get isOpen(): boolean {
    return this.openSubject.value;
  }

  open(billingCycle?: 'monthly' | 'yearly'): void {
    this.requestedBillingCycle = billingCycle ?? null;
    this.openSubject.next(true);
  }

  close(): void {
    this.openSubject.next(false);
  }
}
