import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../config/environment/environment';

export type LocationProviderId = 'HoraLife' | 'Nominatim';

export interface SupportedLocationProvider {
  id: LocationProviderId;
  name: string;
}

export interface LocationProviderSettings {
  primaryProviderId: LocationProviderId;
  primaryProviderName: string;
  fallbackProviderId: LocationProviderId;
  fallbackProviderName: string;
  updatedAtUtc: string;
  supportedProviders: SupportedLocationProvider[];
}

@Injectable({ providedIn: 'root' })
export class LocationProviderSettingsService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = `${environment.apiBaseUrl}/locations/admin/provider-settings`;

  getSettings(): Observable<LocationProviderSettings> {
    return this.http.get<LocationProviderSettings>(this.apiUrl);
  }

  updatePrimaryProvider(providerId: LocationProviderId): Observable<LocationProviderSettings> {
    return this.http.put<LocationProviderSettings>(this.apiUrl, { providerId });
  }
}
