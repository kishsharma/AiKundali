import { CommonModule } from '@angular/common';
import { ChangeDetectorRef, Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { LocationProviderId, LocationProviderSettings, LocationProviderSettingsService } from '../../core/services/location-provider-settings.service';
import { NotificationService } from '../../shared/services/notification.service';
import { PageHeaderComponent } from '../../shared/components/page-header.component';

@Component({
  selector: 'app-location-provider-settings',
  standalone: true,
  imports: [CommonModule, FormsModule, TranslocoPipe, PageHeaderComponent],
  templateUrl: './location-provider-settings.component.html',
  styleUrl: './location-provider-settings.component.scss'
})
export class LocationProviderSettingsComponent implements OnInit {
  private readonly settingsService = inject(LocationProviderSettingsService);
  private readonly notifications = inject(NotificationService);
  private readonly transloco = inject(TranslocoService);
  private readonly cdr = inject(ChangeDetectorRef);

  settings: LocationProviderSettings | null = null;
  selectedProviderId: LocationProviderId = 'HoraLife';
  loading = true;
  saving = false;
  errorMessage = '';

  ngOnInit(): void {
    this.loadSettings();
  }

  loadSettings(): void {
    this.loading = true;
    this.errorMessage = '';
    this.settingsService.getSettings().subscribe({
      next: settings => {
        this.settings = settings;
        this.selectedProviderId = settings.primaryProviderId;
        this.loading = false;
        this.cdr.markForCheck();
      },
      error: error => {
        this.errorMessage = error?.error?.message || this.transloco.translate('locationProvider.loadFailed');
        this.loading = false;
        this.notifications.error(this.errorMessage);
        this.cdr.markForCheck();
      }
    });
  }

  save(): void {
    if (this.saving || !this.settings || this.selectedProviderId === this.settings.primaryProviderId) {
      return;
    }

    this.saving = true;
    this.errorMessage = '';
    this.settingsService.updatePrimaryProvider(this.selectedProviderId).subscribe({
      next: settings => {
        this.settings = settings;
        this.selectedProviderId = settings.primaryProviderId;
        this.saving = false;
        this.notifications.success(this.transloco.translate('locationProvider.saved'));
        this.cdr.markForCheck();
      },
      error: error => {
        this.errorMessage = error?.error?.message || this.transloco.translate('locationProvider.saveFailed');
        this.saving = false;
        this.notifications.error(this.errorMessage);
        this.cdr.markForCheck();
      }
    });
  }

  get hasChanges(): boolean {
    return !!this.settings && this.selectedProviderId !== this.settings.primaryProviderId;
  }
}
