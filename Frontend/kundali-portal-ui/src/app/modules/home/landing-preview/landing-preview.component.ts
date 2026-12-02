import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { BillingPlan, BillingService } from '../../../core/services/billing.service';
import { LocationSearchResult, LocationService } from '../../../core/services/location.service';
import { SubscriptionModalService } from '../../../core/services/subscription-modal.service';
import { environment } from '../../../config/environment/environment';

interface PreviewPlanet {
  planet: string;
  sign: string;
  degree: number;
  minute: number;
  house: number;
  isCombust: boolean;
  isRetrograde: boolean;
  detailedStrength: string;
  nakshatra: string;
  pada: number;
}

interface PreviewChart {
  chartType: string;
  ascendant: string;
  planets: PreviewPlanet[];
  houses: unknown[];
}

@Component({
  selector: 'app-landing-preview',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, TranslocoPipe],
  templateUrl: './landing-preview.component.html',
  styleUrl: './landing-preview.component.scss',
})
export class LandingPreviewComponent implements OnInit, OnDestroy {
  birthDate = '';
  birthTime = '';
  placeQuery = '';
  selectedLocation: LocationSearchResult | null = null;
  locationResults: LocationSearchResult[] = [];
  locationBusy = false;
  submitting = false;
  errorMessage = '';
  chart: PreviewChart | null = null;
  plans: BillingPlan[] = [];
  plansBusy = true;
  plansUnavailable = false;
  billingCycle: 'monthly' | 'yearly' = 'yearly';
  readonly maxBirthDate = this.localToday();

  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly billingService = inject(BillingService);
  private readonly locationService = inject(LocationService);
  private readonly subscriptionModal = inject(SubscriptionModalService);
  private readonly transloco = inject(TranslocoService);
  private locationTimer?: ReturnType<typeof setTimeout>;

  ngOnInit(): void {
    this.billingService.getPlans().subscribe({
      next: plans => {
        this.plans = plans ?? [];
        this.plansBusy = false;
        this.plansUnavailable = !this.plans.length;
      },
      error: () => {
        this.plansBusy = false;
        this.plansUnavailable = true;
      },
    });
  }

  ngOnDestroy(): void {
    if (this.locationTimer) clearTimeout(this.locationTimer);
  }

  onPlaceInput(value: string): void {
    this.placeQuery = value;
    this.selectedLocation = null;
    this.locationResults = [];
    if (this.locationTimer) clearTimeout(this.locationTimer);
    if (value.trim().length < 3) {
      this.locationBusy = false;
      return;
    }

    this.locationBusy = true;
    this.locationTimer = setTimeout(() => {
      this.locationService.searchLocation(value).subscribe(results => {
        this.locationResults = results;
        this.locationBusy = false;
      });
    }, 300);
  }

  selectLocation(location: LocationSearchResult): void {
    this.selectedLocation = location;
    this.placeQuery = location.displayName;
    this.locationResults = [];
    this.errorMessage = '';
  }

  generatePreview(): void {
    this.errorMessage = '';
    this.chart = null;
    if (!this.birthDate || !this.birthTime || !this.selectedLocation) {
      this.errorMessage = this.transloco.translate('landingPreview.errorDetails');
      return;
    }
    if (!this.selectedLocation.timezone) {
      this.errorMessage = this.transloco.translate('landingPreview.errorTimezone');
      return;
    }
    if (this.birthDate > this.maxBirthDate) {
      this.errorMessage = this.transloco.translate('landingPreview.errorFutureDate');
      return;
    }

    let birthDateTime: string;
    try {
      birthDateTime = this.localDateTimeToUtc(this.birthDate, this.birthTime, this.selectedLocation.timezone);
    } catch {
      this.errorMessage = this.transloco.translate('landingPreview.errorTimezone');
      return;
    }

    this.submitting = true;
    const request = {
      name: 'Preview',
      gender: 'Unspecified',
      birthDateTime,
      birthPlace: this.selectedLocation.displayName,
      latitude: this.selectedLocation.latitude,
      longitude: this.selectedLocation.longitude,
      timeZoneOffset: 0,
      language: this.transloco.getActiveLang(),
      chartTypes: [1],
    };

    this.http.post<PreviewChart | PreviewChart[]>(`${environment.apiBaseUrl}/DivisionalChart/generate`, request).subscribe({
      next: response => {
        this.chart = Array.isArray(response) ? response.find(item => item.chartType === 'D1') ?? response[0] ?? null : response;
        this.submitting = false;
        if (!this.chart?.planets?.length) {
          this.errorMessage = this.transloco.translate('landingPreview.errorIncomplete');
          this.chart = null;
          return;
        }
        window.setTimeout(() => document.getElementById('preview-result')?.scrollIntoView({ behavior: 'smooth', block: 'start' }), 0);
      },
      error: () => {
        this.submitting = false;
        this.errorMessage = this.transloco.translate('landingPreview.errorService');
      },
    });
  }

  toggleCycle(cycle: 'monthly' | 'yearly'): void {
    this.billingCycle = cycle;
  }

  priceLabel(plan: BillingPlan): string {
    const paise = this.billingCycle === 'yearly' ? plan.yearlyAmountPaise : plan.monthlyAmountPaise;
    return new Intl.NumberFormat('en-IN', {
      style: 'currency', currency: plan.currency || 'INR', maximumFractionDigits: 0,
    }).format(paise / 100);
  }

  cycleLabel(plan: BillingPlan): string {
    return plan.monthlyAmountPaise <= 0 && plan.yearlyAmountPaise <= 0 ? 'Free' : `/ ${this.billingCycle === 'yearly' ? 'year' : 'month'}`;
  }

  planDescription(plan: BillingPlan): string {
    const code = plan.code.toLowerCase();
    if (code === 'premiumplus' || code === 'plus') return this.transloco.translate('landingPreview.planPlus');
    if (code === 'premium') return this.transloco.translate('landingPreview.planPremium');
    return this.transloco.translate('landingPreview.planFree');
  }

  openPlan(plan: BillingPlan): void {
    if (plan.code.toLowerCase() === 'free') {
      void this.router.navigate(['/register']);
      return;
    }
    this.subscriptionModal.open(this.billingCycle);
  }

  planetDetail(planet: PreviewPlanet): string {
    const details = [planet.isCombust ? 'Combust' : '', planet.isRetrograde ? 'Retrograde' : ''].filter(Boolean);
    return details.join(' · ') || planet.detailedStrength || 'Position calculated';
  }

  get moon(): PreviewPlanet | undefined {
    return this.chart?.planets.find(planet => planet.planet.toLowerCase() === 'moon');
  }

  get sun(): PreviewPlanet | undefined {
    return this.chart?.planets.find(planet => planet.planet.toLowerCase() === 'sun');
  }

  get notablePlanets(): PreviewPlanet[] {
    return (this.chart?.planets ?? []).filter(planet => planet.isCombust || planet.isRetrograde).slice(0, 4);
  }

  get ascendantLabel(): string {
    return this.chart?.ascendant.split(' - ').pop() ?? '—';
  }

  private localToday(): string {
    const now = new Date();
    const year = now.getFullYear();
    const month = String(now.getMonth() + 1).padStart(2, '0');
    const day = String(now.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }

  private localDateTimeToUtc(date: string, time: string, timeZone: string): string {
    const [year, month, day] = date.split('-').map(Number);
    const [hour, minute] = time.split(':').map(Number);
    const localAsUtc = Date.UTC(year, month - 1, day, hour, minute);
    const formatter = new Intl.DateTimeFormat('en-CA', {
      timeZone,
      year: 'numeric', month: '2-digit', day: '2-digit',
      hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23',
    });
    let candidate = localAsUtc;
    for (let i = 0; i < 2; i++) {
      const parts = Object.fromEntries(formatter.formatToParts(new Date(candidate)).map(part => [part.type, part.value]));
      const renderedAsUtc = Date.UTC(Number(parts['year']), Number(parts['month']) - 1, Number(parts['day']), Number(parts['hour']), Number(parts['minute']), Number(parts['second']));
      candidate = localAsUtc - (renderedAsUtc - candidate);
    }
    const confirmation = Object.fromEntries(formatter.formatToParts(new Date(candidate)).map(part => [part.type, part.value]));
    if (Number(confirmation['year']) !== year || Number(confirmation['month']) !== month || Number(confirmation['day']) !== day || Number(confirmation['hour']) !== hour || Number(confirmation['minute']) !== minute) {
      throw new Error('Invalid or ambiguous local birth time');
    }
    return new Date(candidate).toISOString();
  }
}
