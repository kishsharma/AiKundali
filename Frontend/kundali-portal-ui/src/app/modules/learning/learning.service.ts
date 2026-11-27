import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../config/environment/environment';
import { LearningKnowledgeMap, LearningKnowledgeReferenceDetails, LearningLanguage, LearningLevelManifest, LearningLevelSummary, LearningSessionResponse } from './learning.models';

@Injectable({ providedIn: 'root' })
export class LearningService {
  private readonly baseUrl = `${environment.apiBaseUrl}/learning`;

  constructor(private readonly http: HttpClient) {}

  getLevels(language: LearningLanguage = 'en'): Observable<LearningLevelSummary[]> {
    const params = new HttpParams().set('language', language);
    return this.http.get<LearningLevelSummary[]>(`${this.baseUrl}/levels`, { params });
  }

  getLevel(levelCode: string, language: LearningLanguage = 'en'): Observable<LearningLevelManifest> {
    const params = new HttpParams().set('language', language);
    return this.http.get<LearningLevelManifest>(`${this.baseUrl}/levels/${encodeURIComponent(levelCode)}`, { params });
  }

  getSession(sessionGuid: string, language: LearningLanguage): Observable<LearningSessionResponse> {
    const params = new HttpParams().set('language', language);
    return this.http.get<LearningSessionResponse>(`${this.baseUrl}/sessions/${encodeURIComponent(sessionGuid)}`, { params });
  }

  getKnowledgeMap(language: LearningLanguage): Observable<LearningKnowledgeMap> {
    const params = new HttpParams().set('language', language);
    return this.http.get<LearningKnowledgeMap>(`${this.baseUrl}/gyan-kosha`, { params });
  }

  getKnowledgeReferenceDetails(): Observable<LearningKnowledgeReferenceDetails> {
    return this.http.get<LearningKnowledgeReferenceDetails>(`${this.baseUrl}/gyan-kosha/details`);
  }
}
