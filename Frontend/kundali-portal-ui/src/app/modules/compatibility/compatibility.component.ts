import { ChangeDetectorRef, Component, HostListener, ViewChild, inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import html2canvas from 'html2canvas';
import jsPDF from 'jspdf';
import { PageHeaderComponent } from '../../shared/components/page-header.component';
import { NorthIndianChartComponent } from '../../components/north-indian-chart/north-indian-chart.component';
import { AstrologyIconComponent } from '../../shared/components/astrology-icon.component';
import { ScoreDetailsModalComponent } from '../../components/score-details-modal/score-details-modal';
import { CompatibilityApiService, CompatibilityRequest, MatchRequestPerson, SavedCompatibilityDetail } from '../../core/services/compatibility-api.service';
import { BirthChart, CompatibilityDoshaItem, CompatibilityRelationshipHouseAnalysis, CompatibilityResponse, CompatibilityScoreComponent } from '../../shared/models/compatibility.model';
import { LocationService } from '../../core/services/location.service';
import { firstValueFrom, of } from 'rxjs';
import { debounceTime, distinctUntilChanged, switchMap } from 'rxjs/operators';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { NotificationService } from '../../shared/services/notification.service';
import { ThemeService } from '../../core/services/theme.service';
import { SavedChartSelectorComponent } from '../../shared/components/saved-chart-selector/saved-chart-selector.component';
import { SavedChartMapperService, SavedKundaliDetail } from '../../shared/services/saved-chart-mapper.service';
import { PortalNotesComponent } from '../../shared/components/portal-notes/portal-notes.component';
import { ResultFeedbackComponent } from '../../shared/components/result-feedback/result-feedback.component';
import { AuthService } from '../../core/auth/auth.service';
import { AstrologerBrandingSetting, AstrologerBrandingSettingsService } from '../../core/services/astrologer-branding-settings.service';
import { isPaidUser } from '../../core/auth/plan.util';
import { SubscriptionModalService } from '../../core/services/subscription-modal.service';
import { DhruvaNarrationService } from '../../core/services/dhruva-narration.service';
import { UserActivityTrackingService } from '../../core/services/user-activity-tracking.service';
import { ConfirmDialogService } from '../../shared/components/confirm-dialog/confirm-dialog.service';

interface PersonSummary {
  role: 'Boy' | 'Girl';
  name: string;
  gender: string;
  moonSign: string;
  nakshatra: string;
  ascendant: string;
  birthDate: string;
  birthTime: string;
  birthPlace: string;
}

interface CompatibilityAspectCard {
  name: string;
  score: number;
  grade: string;
  tone: string;
  summary: string;
  confidence: number;
  factors: string[];
  scoreBreakdown: CompatibilityScoreComponent[];
}

interface CompatibilityDoshaCard extends CompatibilityDoshaItem {
  detail: string;
  whoHas: string;
  isDetected: boolean;
}

@Component({
  selector: 'app-compatibility',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, PageHeaderComponent, NorthIndianChartComponent, AstrologyIconComponent, ScoreDetailsModalComponent, TranslocoPipe, SavedChartSelectorComponent, PortalNotesComponent, ResultFeedbackComponent],
  templateUrl: './compatibility.component.html',
  styleUrls: ['./compatibility.component.scss'],
})
export class CompatibilityComponent {
  @ViewChild(PortalNotesComponent) private portalNotes?: PortalNotesComponent;

  private fb = inject(FormBuilder);
  private compatibilityApi = inject(CompatibilityApiService);
  private route = inject(ActivatedRoute);
  private locationService = inject(LocationService);
  private cdr = inject(ChangeDetectorRef);
  private transloco = inject(TranslocoService);
  private notifications = inject(NotificationService);
  private readonly themeService = inject(ThemeService);
  private readonly savedChartMapper = inject(SavedChartMapperService);
  private readonly authService = inject(AuthService);
  private readonly subscriptionModal = inject(SubscriptionModalService);
  private readonly dhruvaNarration = inject(DhruvaNarrationService);
  private readonly userActivityTracking = inject(UserActivityTrackingService);
  private readonly confirmDialog = inject(ConfirmDialogService);
  private readonly brandingSettingsService = inject(AstrologerBrandingSettingsService);
  private readonly pdfStyleSnapshots = new Map<HTMLElement, string | null>();
  private readonly houseSummaryAiCache = new Map<string, string>();
  private houseSummaryAiLoadingKey: string | null = null;
  private brandingSettings: AstrologerBrandingSetting | null = null;
  ageConfirmationPending = false;

  get reportBrandLogoSrc(): string {
    return this.themeService.mode() === 'dark'
      ? 'assets/brand/horalife/horalife-icon-white.svg'
      : 'assets/brand/horalife/horalife-icon-color.svg';
  }

  get activeCompatibilityBranding(): AstrologerBrandingSetting | null {
    const settings = this.brandingSettings;
    return settings?.isActive && settings.showOnCompatibilityPage ? settings : null;
  }

  get compatibilityAstrologerName(): string {
    return this.activeCompatibilityBranding?.astrologerName
      || this.transloco.translate('kundali.reportAuthorName');
  }

  get compatibilityAstrologerDesignation(): string {
    return this.activeCompatibilityBranding
      ? this.activeCompatibilityBranding.designation || ''
      : this.transloco.translate('kundali.reportAuthorRole');
  }

  get compatibilityAstrologerContact(): string {
    const branding = this.activeCompatibilityBranding;
    if (!branding) {
      return this.transloco.translate('kundali.reportAuthorContact');
    }

    return [branding.contactNumber, branding.email, branding.address].filter(Boolean).join(' | ');
  }
  loading = false;
  exportingPdf = false;
  savingCompatibility = false;
  shareEmail = '';
  shareEmailTouched = false;
  shareSending = false;
  shareFailed = false;
  loadingSavedCompatibility = false;
  savedCompatibilityId: string | null = null;
  reportFeedbackReady = false;
  readonly compatibilityFeedbackTopics = [
    { key: 'score', label: 'Score' },
    { key: 'explanation', label: 'Explanation' },
    { key: 'layout', label: 'Layout' },
  ];
  readonly reportFeedbackTopics = [
    { key: 'content', label: 'Report' },
    { key: 'delivery', label: 'Sending' },
  ];
  isNotesOpen = false;
  selectedBoyChartId: string | null = null;
  selectedGirlChartId: string | null = null;
  showReport=false;
  showBirthDetailsForm = true;
  errorMessage = '';
  boyLocationResults: any[] = [];
  girlLocationResults: any[] = [];
  result: CompatibilityResponse | null = null;
  personAhouses: any = null;
  personBhouses: any = null;
  personAplanetPositions: any = null;
  personBplanetPositions: any = null;
  personAchart: BirthChart | null = null;
  personBchart: BirthChart | null = null;
  selectedCompatibilityAspect: CompatibilityAspectCard | null = null;
  isCompatibilityScoreModalOpen = false;
  selectedDosha: CompatibilityDoshaCard | null = null;
  isDoshaModalOpen = false;
  isDetailedRemediesOpen = false;
  openRemedyEvidenceName: string | null = null;
  openHouseEvidenceNumber: number | null = null;
  isHouseSummaryAiLoading = false;
  houseSummaryAiText = '';

  get houseSummaryAiNatureParagraphs(): string[] {
    return this.houseSummaryAiParagraphs.slice(0, 2);
  }

  get houseSummaryAiCompatibilityParagraphs(): string[] {
    return this.houseSummaryAiParagraphs.slice(2);
  }

  private get houseSummaryAiParagraphs(): string[] {
    return this.houseSummaryAiText
      .split(/\n\s*\n/)
      .map(paragraph => paragraph.trim())
      .filter(Boolean);
  }
  houseSummaryAiError = '';
  //result: any | null = null;
  readonly form = this.fb.group({
    boyName: ['Kishor Sharma', Validators.required],
    boyBirthDate: ['1986-10-06', Validators.required],
    boyBirthTime: ['11:45', Validators.required],
    boyBirthPlace: ['Hingoli, Maharashtra, India', Validators.required],
    boyLatitude: [19.5431163, Validators.required],
    boyLongitude: [77.1739432, Validators.required],
    girlName: ['Pooja Vyas', Validators.required],
    girlBirthDate: ['1991-12-01', Validators.required],
    girlBirthTime: ['02:15', Validators.required],
    girlBirthPlace: ['Aurangabad, Maharashtra, India', Validators.required],
    girlLatitude: [19.8762, Validators.required],
    girlLongitude: [75.3433, Validators.required],
  });

  get compatibilityFeedbackContext(): string {
    if (this.savedCompatibilityId) {
      return this.savedCompatibilityId;
    }

    const value = this.form.getRawValue();
    const key = [value.boyName, value.boyBirthDate, value.girlName, value.girlBirthDate]
      .map((item) => String(item || '').trim())
      .filter(Boolean)
      .join('|');
    return (key || 'compatibility').slice(0, 200);
  }

  ngOnInit(): void {
    this.brandingSettingsService.getMine().subscribe({
      next: (settings) => {
        this.brandingSettings = settings;
        this.cdr.detectChanges();
      },
      error: () => {
        this.brandingSettings = null;
      }
    });

    this.form.controls.boyBirthPlace.valueChanges
      .pipe(
        debounceTime(500),
        distinctUntilChanged(),
        switchMap((value) => value && value.length >= 3 ? this.locationService.searchLocation(value) : of([]))
      )
      .subscribe((results) => { this.boyLocationResults = results; this.cdr.detectChanges(); });

    this.form.controls.girlBirthPlace.valueChanges
      .pipe(
        debounceTime(500),
        distinctUntilChanged(),
        switchMap((value) => value && value.length >= 3 ? this.locationService.searchLocation(value) : of([]))
      )
      .subscribe((results) => { this.girlLocationResults = results; this.cdr.detectChanges(); });

    this.route.paramMap.subscribe(params => {
      const savedId = params.get('id');
      if (savedId) {
        this.loadSavedCompatibility(savedId);
      }
    });
  }

  selectLocation(role: 'boy' | 'girl', place: any): void {
    this.form.patchValue({
      [`${role}BirthPlace`]: place.displayName,
      [`${role}Latitude`]: Number(place.latitude),
      [`${role}Longitude`]: Number(place.longitude),
    });

    if (role === 'boy') {
      this.boyLocationResults = [];
    } else {
      this.girlLocationResults = [];
    }
  }

  onSavedChartSelected(role: 'boy' | 'girl', chart: SavedKundaliDetail): void {
    const fallbackGender = role === 'boy' ? 'Male' : 'Female';
    const person = this.savedChartMapper.toMatchPerson(chart, fallbackGender);

    this.form.patchValue({
      [`${role}Name`]: person.name,
      [`${role}BirthDate`]: this.savedChartMapper.toDateInput(chart),
      [`${role}BirthTime`]: this.savedChartMapper.toTimeInput(chart),
      [`${role}BirthPlace`]: person.birthPlace,
      [`${role}Latitude`]: person.latitude,
      [`${role}Longitude`]: person.longitude,
    });

    if (role === 'boy') {
      this.selectedBoyChartId = chart.id;
      this.boyLocationResults = [];
    } else {
      this.selectedGirlChartId = chart.id;
      this.girlLocationResults = [];
    }

    this.savedCompatibilityId = null;
    this.result = null;
    this.showReport = false;
    this.showBirthDetailsForm = true;
    this.personAhouses = null;
    this.personBhouses = null;
    this.personAplanetPositions = null;
    this.personBplanetPositions = null;
    this.personAchart = null;
    this.personBchart = null;
    this.cdr.markForCheck();
  }

  editBirthDetails(): void {
    this.showBirthDetailsForm = true;
    this.cdr.markForCheck();
  }
  readonly kutaTones = ['orange', 'blue', 'purple', 'pink', 'green', 'orange', 'blue', 'purple'];

  get boy(): PersonSummary {
    return {
      role: 'Boy',
      name: this.form.value.boyName || 'Rahul Sharma',
      gender: 'Male',
      moonSign: 'Leo (सिंह)',
      nakshatra: 'Magha',
      ascendant: 'Aries (मेष)',
      birthDate: this.formatDate(this.form.value.boyBirthDate),
      birthTime: this.form.value.boyBirthTime || '11:45',
      birthPlace: this.form.value.boyBirthPlace || 'Hingoli, Maharashtra, India',
    };
  }

  get girl(): PersonSummary {
    return {
      role: 'Girl',
      name: this.form.value.girlName || 'Priya Verma',
      gender: 'Female',
      moonSign: 'Taurus (वृषभ)',
      nakshatra: 'Rohini',
      ascendant: 'Cancer (कर्क)',
      birthDate: this.formatDate(this.form.value.girlBirthDate),
      birthTime: this.form.value.girlBirthTime || '09:20',
      birthPlace: this.form.value.girlBirthPlace || 'Aurangabad, Maharashtra, India',
    };
  }

  get overallScore(): number {
    return this.result?.overallCompatibilityScore ?? 78;
  }

  get scoreLabel(): string {
    if (this.overallScore >= 75) return this.t('compatibility.excellentMatch');
    if (this.overallScore >= 60) return this.t('compatibility.goodMatch');
    if (this.overallScore >= 45) return this.t('compatibility.moderateMatch');
    return this.t('compatibility.needsCarefulReview');
  }

  get totalKutaScore(): number {
    return this.result?.ashtakoota?.totalScore ?? 0;
  }

  get totalKutaLabel(): string {
    const score = this.totalKutaScore;
    if (score >= 28) return this.t('compatibility.excellentCompatibility');
    if (score >= 22) return this.t('compatibility.goodCompatibility');
    if (score >= 18) return this.t('compatibility.goodCompatibility');
    return this.t('compatibility.needsReview');
  }

  get nadiExceptionApplied(): boolean {
    return this.result?.ashtakoota?.scores?.some(
      (item) => item.name.trim().toLowerCase() === 'nadi' && item.nadiExceptionApplied === true
    ) ?? false;
  }

  get nadiExceptionReasons(): string[] {
    const nadiScore = this.result?.ashtakoota?.scores?.find(
      (item) => item.name.trim().toLowerCase() === 'nadi' && item.nadiExceptionApplied === true
    );

    return (nadiScore?.nadiExceptionReasons ?? []).map((reason) => `compatibility.nadiException.${reason}`);
  }

  get kutaScores() {
    return (this.result?.ashtakoota?.scores ?? []).map((item, index) => ({
      name: this.translateCompatibilityTerm(item.name),
      score: item.score,
      max: item.maxScore,
      grade: this.translateCompatibilityTerm(item.grade),
      detail: item.detail,
      nadiExceptionApplied: item.nadiExceptionApplied === true,
      tone: this.kutaTones[index % this.kutaTones.length],
    }));
  }

  get compatibilityAspects() {
    const fallback = [
      { name: this.t('compatibility.emotionalCompatibility'), score: 82, grade: this.t('compatibility.veryStrong'), tone: 'green', summary: this.t('compatibility.sampleEmotionalScore'), confidence: 0, factors: [this.t('compatibility.generateReportForFactors')], scoreBreakdown: [] },
      { name: this.t('compatibility.communication'), score: 75, grade: this.t('compatibility.strong'), tone: 'blue', summary: this.t('compatibility.sampleCommunicationScore'), confidence: 0, factors: [this.t('compatibility.generateReportForFactors')], scoreBreakdown: [] },
      { name: this.t('compatibility.financialHarmony'), score: 70, grade: this.t('compatibility.good'), tone: 'purple', summary: this.t('compatibility.sampleFinancialScore'), confidence: 0, factors: [this.t('compatibility.generateReportForFactors')], scoreBreakdown: [] },
      { name: this.t('compatibility.physicalCompatibility'), score: 80, grade: this.t('compatibility.veryStrong'), tone: 'pink', summary: this.t('compatibility.sampleAttractionScore'), confidence: 0, factors: [this.t('compatibility.generateReportForFactors')], scoreBreakdown: [] },
      { name: this.t('compatibility.spiritualAlignment'), score: 85, grade: this.t('compatibility.excellent'), tone: 'orange', summary: this.t('compatibility.sampleSpiritualScore'), confidence: 0, factors: [this.t('compatibility.generateReportForFactors')], scoreBreakdown: [] },
      { name: this.t('compatibility.familyHarmony'), score: 78, grade: this.t('compatibility.strong'), tone: 'blue', summary: this.t('compatibility.sampleFamilyScore'), confidence: 0, factors: [this.t('compatibility.generateReportForFactors')], scoreBreakdown: [] },
    ];

    if (!this.result?.dimensions?.length) {
      return fallback;
    }

    return this.result.dimensions.map((dimension, index) => ({
      name: this.translateCompatibilityTerm(dimension.name),
      score: dimension.score,
      grade: this.getGrade(dimension.score),
      tone: fallback[index % fallback.length].tone,
      summary: dimension.summary,
      confidence: dimension.confidence,
      factors: dimension.factors ?? [],
      scoreBreakdown: dimension.scoreBreakdown ?? [],
    }));
  }

  get doshas(): CompatibilityDoshaCard[] {
    return (this.result?.doshaAnalysis?.items ?? []).map((dosha) => ({
      ...dosha,
      name: this.translateCompatibilityTerm(dosha.name),
      status: this.translateCompatibilityTerm(dosha.status),
      severity: this.translateCompatibilityTerm(dosha.severity),
      factors: dosha.factors ?? [],
      remedies: dosha.remedies ?? [],
      references: dosha.references ?? [],
      scoreBreakdown: dosha.scoreBreakdown ?? [],
      detail: dosha.reason || this.t('compatibility.noDoshaPressure'),
      whoHas: this.getDoshaOwnership(dosha),
      isDetected: this.isDoshaDetected(dosha),
    }));
  }

  get activeDoshaItems(): CompatibilityDoshaCard[] {
    return this.doshas.filter(dosha => dosha.isDetected);
  }

  get progenyHouseAnalysis() {
    return this.result?.relationshipHouseAnalysis?.find(item => item.houseNumber === 5) ?? null;
  }

  get houseAnalysisSummary() {
    const houses = this.result?.relationshipHouseAnalysis ?? [];
    return {
      supportive: houses.filter(item => item.concernLevel === 'Low'),
      discuss: houses.filter(item => item.concernLevel === 'Moderate' || item.concernLevel === 'High'),
      unavailable: houses.filter(item => !item.personA.isAvailable || !item.personB.isAvailable || item.combinedScore === null),
    };
  }

  expandHouseSummaryWithAi(): void {
    if (!this.result?.relationshipHouseAnalysis?.length || this.isHouseSummaryAiLoading) return;
    if (!this.isPremiumUser) {
      this.subscriptionModal.open();
      return;
    }

    const narrationCacheKey = this.getHouseSummaryAiCacheKey();
    const cachedNarration = this.houseSummaryAiCache.get(narrationCacheKey);
    if (cachedNarration) {
      this.houseSummaryAiText = cachedNarration;
      this.houseSummaryAiError = '';
      this.cdr.markForCheck();
      return;
    }
    if (this.houseSummaryAiText) return;

    this.isHouseSummaryAiLoading = true;
    this.houseSummaryAiLoadingKey = narrationCacheKey;
    this.houseSummaryAiError = '';
    const trimEvidence = (value: string | null | undefined, limit = 160): string =>
      (value ?? '').trim().slice(0, limit);
    const trimEvidenceList = (values: string[] | null | undefined, maxItems = 2, itemLimit = 90): string[] =>
      (values ?? []).slice(0, maxItems).map(value => trimEvidence(value, itemLimit));
    const relationshipHouseAnalysis = this.result.relationshipHouseAnalysis.map(item => ({
      houseNumber: item.houseNumber,
      theme: this.t(item.themeKey),
      concernLevel: item.concernLevel,
      combinedScore: item.combinedScore,
      personA: {
        isAvailable: item.personA.isAvailable,
        supportScore: item.personA.supportScore,
        concernLevel: item.personA.concernLevel,
        houseLord: trimEvidence(item.personA.houseLord, 60),
        houseLordStrength: item.personA.houseLordStrength,
        occupants: trimEvidenceList(item.personA.occupants, 2, 50),
        beneficInfluences: trimEvidenceList(item.personA.beneficInfluences, 2, 70),
        maleficInfluences: trimEvidenceList(item.personA.maleficInfluences, 2, 70),
        mitigatingFactors: trimEvidenceList(item.personA.mitigatingFactors, 2, 90),
        factors: trimEvidenceList(item.personA.factors, 2, 110),
      },
      personB: {
        isAvailable: item.personB.isAvailable,
        supportScore: item.personB.supportScore,
        concernLevel: item.personB.concernLevel,
        houseLord: trimEvidence(item.personB.houseLord, 60),
        houseLordStrength: item.personB.houseLordStrength,
        occupants: trimEvidenceList(item.personB.occupants, 2, 50),
        beneficInfluences: trimEvidenceList(item.personB.beneficInfluences, 2, 70),
        maleficInfluences: trimEvidenceList(item.personB.maleficInfluences, 2, 70),
        mitigatingFactors: trimEvidenceList(item.personB.mitigatingFactors, 2, 90),
        factors: trimEvidenceList(item.personB.factors, 2, 110),
      },
    }));
    const ashtakoota = this.result.ashtakoota;
    const doshaAnalysis = this.result.doshaAnalysis;
    const personAName = this.result.personAName?.trim() || this.boy.name || 'Boy';
    const personBName = this.result.personBName?.trim() || this.girl.name || 'Girl';
    this.dhruvaNarration.narrate({
      mode: 'compatibility',
      tone: 'friendly',
      locale: this.transloco.getActiveLang(),
      question: `Write a warm, balanced compatibility consultation for ${personAName} and ${personBName}, using the server-resolved individual nature profiles, Ashtakoota (Guna) scores, dosha findings, relationship-house evidence, and overall compatibility percentage. Organize it into three short paragraphs separated by a blank line: first describe ${personAName}'s likely temperament, then ${personBName}'s, then how their styles may interact alongside the compatibility evidence. Always refer to the people by their names; never call them "Person A" or "Person B" in the narration. The chart data uses personA fields for ${personAName} and personB fields for ${personBName}. Ground each person's outward approach in their Lagna and its lord, emotional context in their Moon sign, and individual nuance in their Janma Nakshatra. Use only the supplied profile descriptions and placements; omit unavailable details. Frame these as traditional Jyotisha tendencies, not fixed character or certainty; do not infer traits from gender, names, or place, and do not make psychological diagnoses or moral judgments. Explain the total Guna score in context and mention the strongest or lowest kootas when useful. Explain only detected doshas using supplied evidence; if the Nadi exception is marked applied, do not describe Nadi dosha as active. Refer to actual house themes, named partners, and concern levels, and include two practical suggestions for respectful conversation or shared planning. Make the final sentence a clear, conditional conclusion based on overallCompatibilityScorePercent: above 50, say they may consider moving forward only if both people freely accept each other and both families are comfortable; at 50 or below, advise discussing specific concerns together rather than treating the score as an automatic rejection. In that final sentence, remind them that the percentage is only one perspective and the decision belongs to the two people. Do not append a general disclaimer; the interface presents guidance separately. Use at most eight concise sentences, omit claims when supporting chart evidence is unavailable, and do not predict marriage, fertility, or child outcomes or claim facts absent from the evidence.`,
      chart: {
        personAName: this.result.personAName,
        personBName: this.result.personBName,
        overallCompatibilityScore: this.result.overallCompatibilityScore,
        overallCompatibilityScorePercent: this.result.overallCompatibilityScore,
        ashtakoota: {
          totalScore: ashtakoota.totalScore,
          maxScore: ashtakoota.maxScore,
          scores: ashtakoota.scores.map(item => ({
            name: this.translateCompatibilityTerm(item.name),
            score: item.score,
            maxScore: item.maxScore,
            grade: this.translateCompatibilityTerm(item.grade),
            nadiExceptionApplied: item.nadiExceptionApplied === true,
            nadiExceptionReasons: (item.nadiExceptionReasons ?? [])
              .slice(0, 2)
              .map(reason => this.t(`compatibility.nadiException.${reason}`)),
          })),
        },
        doshaAnalysis: {
          overallDoshaScore: doshaAnalysis.overallDoshaScore,
          overallDoshaStatus: doshaAnalysis.overallDoshaStatus,
          items: doshaAnalysis.items.filter(item => this.isDoshaDetected(item)).map(item => ({
            key: item.key,
            name: this.translateCompatibilityTerm(item.name),
            severity: this.translateCompatibilityTerm(item.severity),
            detected: true,
            reason: trimEvidence(item.reason, 240),
            personA: {
              isPresent: !!item.personA?.isPresent,
              reason: trimEvidence(item.personA?.reason, 140),
              involvedPlanets: trimEvidenceList(item.personA?.involvedPlanets, 3, 40),
              mitigatingFactors: trimEvidenceList(item.personA?.mitigatingFactors, 2, 90),
            },
            personB: {
              isPresent: !!item.personB?.isPresent,
              reason: trimEvidence(item.personB?.reason, 140),
              involvedPlanets: trimEvidenceList(item.personB?.involvedPlanets, 3, 40),
              mitigatingFactors: trimEvidenceList(item.personB?.mitigatingFactors, 2, 90),
            },
            factors: trimEvidenceList(item.factors, 2, 100),
            remedies: trimEvidenceList(item.remedies, 2, 100),
          })),
        },
        relationshipHouseAnalysis,
        individualTemperamentEvidence: {
          personA: this.buildTemperamentEvidence(this.result.personAName, this.result.personAchart, this.result.personANature),
          personB: this.buildTemperamentEvidence(this.result.personBName, this.result.personBchart, this.result.personBNature),
        },
      },
    }).subscribe({
      next: response => {
        if (narrationCacheKey !== this.getHouseSummaryAiCacheKey()) {
          if (this.houseSummaryAiLoadingKey === narrationCacheKey) {
            this.isHouseSummaryAiLoading = false;
            this.houseSummaryAiLoadingKey = null;
            this.cdr.markForCheck();
          }
          return;
        }
        this.houseSummaryAiText = (response.narration || '')
          .replace(/(?:\r?\n\s*)?For educational and spiritual guidance only\.\s*Not medical, legal, or financial advice\.\s*Outcomes are not guaranteed\.?/gi, '')
          .trim()
          .replace(/\bPerson\s+A\b/gi, personAName)
          .replace(/\bPerson\s+B\b/gi, personBName);
        this.isHouseSummaryAiLoading = false;
        this.houseSummaryAiLoadingKey = null;
        if (this.houseSummaryAiText) {
          this.houseSummaryAiCache.set(narrationCacheKey, this.houseSummaryAiText);
          if (this.savedCompatibilityId) {
            this.persistHouseSummaryAiForSavedReport(this.savedCompatibilityId, narrationCacheKey, this.houseSummaryAiText);
          }
          while (this.houseSummaryAiCache.size > 10) {
            const oldestKey = this.houseSummaryAiCache.keys().next().value;
            if (oldestKey === undefined) break;
            this.houseSummaryAiCache.delete(oldestKey);
          }
        } else {
          this.houseSummaryAiError = this.t('compatibility.houseSummaryAiUnavailable');
        }
        this.cdr.markForCheck();
      },
      error: error => {
        if (narrationCacheKey !== this.getHouseSummaryAiCacheKey()) {
          if (this.houseSummaryAiLoadingKey === narrationCacheKey) {
            this.isHouseSummaryAiLoading = false;
            this.houseSummaryAiLoadingKey = null;
            this.cdr.markForCheck();
          }
          return;
        }
        this.isHouseSummaryAiLoading = false;
        this.houseSummaryAiLoadingKey = null;
        const serverMessage = typeof error?.error?.message === 'string' ? error.error.message : '';
        if (error?.status === 403) {
          this.houseSummaryAiError = serverMessage || this.t('compatibility.houseSummaryAiAccess');
        } else if (error?.status === 401) {
          this.houseSummaryAiError = this.t('compatibility.houseSummaryAiUnauthorized');
        } else if (error?.status === 0) {
          this.houseSummaryAiError = this.t('compatibility.houseSummaryAiConnection');
        } else if (error?.status === 502) {
          const providerStatus = error?.error?.providerStatusCode;
          this.houseSummaryAiError = providerStatus === 401 || providerStatus === 403
            ? this.t('compatibility.houseSummaryAiProviderAuth')
            : providerStatus === 429
              ? this.t('compatibility.houseSummaryAiRateLimited')
              : providerStatus === 413
                ? this.t('compatibility.houseSummaryAiPayloadTooLarge')
              : providerStatus === 400
                ? this.t('compatibility.houseSummaryAiProviderRequest')
                : this.t('compatibility.houseSummaryAiProviderUnavailable');
        } else {
          this.houseSummaryAiError = serverMessage || this.t('compatibility.houseSummaryAiRequestFailed', { status: error?.status ?? '—' });
        }
        this.cdr.markForCheck();
      },
    });
  }

  getOverallDoshaAssessmentLabel(score: number | null | undefined): string {
    const value = Number(score ?? 0);
    if (value <= 20) return this.t('compatibility.doshaConcern.low');
    if (value <= 50) return this.t('compatibility.doshaConcern.moderate');
    if (value <= 75) return this.t('compatibility.doshaConcern.review');
    return this.t('compatibility.doshaConcern.high');
  }

  getDoshaStatusLabel(dosha: CompatibilityDoshaCard): string {
    if (!dosha.isDetected) {
      return this.t('compatibility.doshaStatusNone');
    }

    return this.t(dosha.personA?.isPresent && dosha.personB?.isPresent
      ? 'compatibility.doshaStatusBoth'
      : 'compatibility.doshaStatusOne');
  }

  getDoshaImpactLabel(dosha: CompatibilityDoshaCard): string {
    return dosha.isDetected
      ? this.t('compatibility.doshaImpact', { severity: dosha.severity })
      : this.t('compatibility.doshaImpact', { severity: this.t('compatibility.none') });
  }

  getDoshaAffectedPersonLabel(dosha: CompatibilityDoshaCard): string {
    return dosha.isDetected
      ? this.t('compatibility.doshaAffected', { name: dosha.whoHas })
      : this.t('compatibility.doshaAffected', { name: this.t('compatibility.none') });
  }

  get doshaRemedies(): string[] {
    return this.result?.doshaAnalysis?.doshaRemedies ?? [];
  }

  get doshaRemedyTitle(): string {
    const status = this.result?.doshaAnalysis?.overallDoshaStatus;
    if (!status || status === 'No Dosha') {
      return this.t('compatibility.noActiveDoshaRemediesRequired');
    }

    return `${this.translateCompatibilityTerm(status)}. ${this.t('compatibility.suggestedRemedies')}`;
  }

  get insights() {
    const strengths = this.result?.dominantStrengths?.length
      ? this.result.dominantStrengths
      : [this.t('compatibility.defaultStrengthText')];
    const challenges = this.result?.dominantChallenges?.length
      ? this.result.dominantChallenges
      : [this.t('compatibility.defaultChallengeText')];

    return [
      { title: this.t('compatibility.relationshipStrengths'), text: strengths[0], tone: 'green' },
      { title: this.t('compatibility.potentialChallenges'), text: challenges[0], tone: 'orange' },
      { title: this.t('compatibility.marriageStability'), text: this.t('compatibility.marriageStabilityText'), tone: 'blue' },
      { title: this.t('compatibility.careerSupport'), text: this.t('compatibility.careerSupportText'), tone: 'purple' },
      { title: this.t('compatibility.emotionalBonding'), text: this.result?.summary ?? this.t('compatibility.emotionalBondingText'), tone: 'pink' },
      { title: this.t('compatibility.familyLife'), text: this.t('compatibility.familyLifeText'), tone: 'orange' },
    ];
  }

  async analyzeCompatibility(): Promise<void> {
    if (this.loading || this.ageConfirmationPending) {
      return;
    }

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.cdr.detectChanges();
      return;
    }

    const peopleBelowMinimum = this.peopleBelowMinimum;
    if (peopleBelowMinimum.length > 0) {
      const people = peopleBelowMinimum
        .map(person => this.t('compatibility.ageConfirmationPerson', person))
        .join('; ');
      this.ageConfirmationPending = true;
      this.cdr.detectChanges();
      const confirmed = await this.confirmDialog.confirm({
        title: this.t('compatibility.ageConfirmationTitle'),
        message: this.t('compatibility.ageConfirmationMessage', { people }),
        confirmLabel: this.t('compatibility.ageConfirmationProceed'),
        cancelLabel: this.t('compatibility.ageConfirmationReview'),
      });
      this.ageConfirmationPending = false;
      if (!confirmed) {
        this.cdr.detectChanges();
        return;
      }
    }

    this.loading = true;
    this.errorMessage = '';
    this.cdr.detectChanges();
    const activityOperationId = this.userActivityTracking.startOperation('CompatibilityMatch');

    this.compatibilityApi.match({
      personA: this.toPersonRequest('boy'),
      personB: this.toPersonRequest('girl'),
    }).subscribe({
      next: (result) => {
        this.userActivityTracking.finishOperation(activityOperationId, true);
        this.savedCompatibilityId = null;
        this.applyCompatibilityResult(result);
        this.loading = false;
        this.cdr.detectChanges();
      },
      error: (error) => {
        this.userActivityTracking.finishOperation(activityOperationId, false);
        this.errorMessage = error.message || this.t('compatibility.calculateError');
        this.notifications.error(this.errorMessage);
        this.loading = false;
        this.cdr.detectChanges();
      },
    });
  }

  readonly unsavedChangesMessage = 'This compatibility report has not been saved. Leave without saving it?';

  hasUnsavedChanges(): boolean {
    return !!this.result && !this.savedCompatibilityId;
  }

  @HostListener('window:beforeunload', ['$event'])
  warnBeforeLeavingWithUnsavedCompatibility(event: BeforeUnloadEvent): void {
    if (!this.hasUnsavedChanges()) {
      return;
    }

    event.preventDefault();
    event.returnValue = '';
  }
  saveCompatibility(): void {
    if (!this.result || this.savingCompatibility) {
      return;
    }

    this.savingCompatibility = true;
    this.errorMessage = '';
    this.compatibilityApi.saveCompatibility({
      request: this.buildCompatibilityRequest(),
      result: this.result,
    }).subscribe({
      next: (saved) => {
        this.savedCompatibilityId = saved?.id ?? this.savedCompatibilityId;
        if (this.savedCompatibilityId && this.houseSummaryAiText) {
          const narrationCacheKey = this.getHouseSummaryAiCacheKey();
          this.persistHouseSummaryAiForSavedReport(this.savedCompatibilityId, narrationCacheKey, this.houseSummaryAiText);
        }
        if (this.savedCompatibilityId) {
          this.userActivityTracking.markReportSaved('CompatibilityMatch');
        }
        this.savingCompatibility = false;
        this.notifications.success('Compatibility saved.');
        window.dispatchEvent(new CustomEvent('compatibility-saved'));
        this.cdr.detectChanges();
      },
      error: (error) => {
        const message = error?.message || 'Unable to save compatibility.';
        this.errorMessage = message;
        this.savingCompatibility = false;
        this.notifications.error(message);
        this.cdr.detectChanges();
      }
    });
  }
  get isPremiumUser(): boolean {
    return isPaidUser(this.authService.getCurrentUser());
  }

  openNotes(): void {
    if (!this.isPremiumUser) {
      this.subscriptionModal.open();
      return;
    }

    this.isNotesOpen = true;
  }

  closeNotes(): void {
    this.isNotesOpen = false;
  }

  private saveDraftNotesForSavedCompatibility(compatibilityId: string): void {
    if (!compatibilityId || !this.portalNotes?.hasPendingDraft) {
      return;
    }

    this.portalNotes.saveForContext(compatibilityId);
  }
  openCompatibilityFactors(aspect: CompatibilityAspectCard): void {
    this.selectedCompatibilityAspect = aspect;
    this.isCompatibilityScoreModalOpen = true;
  }

  closeCompatibilityFactors(): void {
    this.isCompatibilityScoreModalOpen = false;
    setTimeout(() => {
      this.selectedCompatibilityAspect = null;
    }, 300);
  }

  openDoshaFactors(dosha: CompatibilityDoshaCard): void {
    this.selectedDosha = dosha;
    this.isDoshaModalOpen = true;
  }

  closeDoshaFactors(): void {
    this.isDoshaModalOpen = false;
    setTimeout(() => {
      this.selectedDosha = null;
    }, 300);
  }

  openDetailedRemedies(): void {
    if (!this.isPremiumUser) {
      this.subscriptionModal.open();
      return;
    }
    this.isDetailedRemediesOpen = true;
    this.openRemedyEvidenceName = null;
  }

  toggleRemedyEvidence(name: string): void {
    this.openRemedyEvidenceName = this.openRemedyEvidenceName === name ? null : name;
  }

  toggleHouseEvidence(houseNumber: number): void {
    this.openHouseEvidenceNumber = this.openHouseEvidenceNumber === houseNumber ? null : houseNumber;
  }

  openPremiumHouseAnalysis(): void {
    this.subscriptionModal.open();
  }

  closeDetailedRemedies(): void {
    this.isDetailedRemediesOpen = false;
    this.openRemedyEvidenceName = null;
  }

  @HostListener('document:keydown.escape')
  closeDetailedRemediesOnEscape(): void {
    this.closeDetailedRemedies();
  }


  get isShareEmailValid(): boolean {
    return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(this.shareEmail.trim());
  }

  get showShareEmailError(): boolean {
    return this.shareEmailTouched && !this.isShareEmailValid;
  }

  onShareEmailInput(value: string): void {
    this.shareEmail = value;
    this.shareEmailTouched = true;
    this.shareFailed = false;
  }

  @HostListener('document:click', ['$event'])
  closeReportPickersOnOutsideClick(event: MouseEvent): void {
    const target = event.target as HTMLElement | null;
    if (target?.closest('.compatibility-actions')) {
      return;
    }

    document
      .querySelectorAll<HTMLDetailsElement>('.compatibility-actions details[open]')
      .forEach(picker => picker.removeAttribute('open'));
  }

  onReportPickerToggle(event: Event): void {
    const currentPicker = event.currentTarget as HTMLDetailsElement | null;
    if (!currentPicker?.open) {
      return;
    }

    document
      .querySelectorAll<HTMLDetailsElement>('.compatibility-actions details[open]')
      .forEach(picker => {
        if (picker !== currentPicker) {
          picker.removeAttribute('open');
        }
      });
  }

  async sendCompatibilityReportByEmail(): Promise<void> {
    this.shareEmailTouched = true;
    this.shareFailed = false;

    if (!isPaidUser(this.authService.getCurrentUser())) {
      this.subscriptionModal.open();
      return;
    }

    if (!this.isShareEmailValid || this.shareSending) {
      return;
    }

    if (!this.result || !this.showReport) {
      this.shareFailed = true;
      this.notifications.warning('Generate a compatibility report before sharing.');
      return;
    }

    this.shareSending = true;
    this.exportingPdf = true;

    try {
      const pdf = await this.buildCompatibilityPdfDocument();
      const fileName = this.getCompatibilityPdfFileName();
      const subject = `HoraLife Compatibility Report - ${this.boy.name} & ${this.girl.name}`;
      const message = [
        'Namaste,',
        `Please find attached the compatibility PDF report for ${this.boy.name} and ${this.girl.name}.`,
        `Overall compatibility: ${this.overallScore}% (${this.scoreLabel})`,
        `Ashtakoota score: ${this.totalKutaScore} / 36 (${this.totalKutaLabel})`,
        this.savedCompatibilityId ? `Saved match ID: ${this.savedCompatibilityId}` : '',
        'Regards,\nHoraLife Precision Vedic Astrology'
      ].filter(Boolean).join('\n\n');

      await firstValueFrom(this.compatibilityApi.sendReportEmail({
        toEmail: this.shareEmail.trim(),
        subject,
        message,
        fileName,
        mode: 'compatibility',
        attachmentFileName: fileName,
        attachmentContentType: 'application/pdf',
        attachmentBase64: pdf.output('datauristring'),
        birthProfile: this.buildCompatibilityEmailProfile(),
        report: this.result,
      }));

      this.shareFailed = false;
      this.reportFeedbackReady = true;
      this.notifications.success('Compatibility report email submitted for delivery.');
      document
        .querySelectorAll<HTMLDetailsElement>('.compatibility-actions details[open]')
        .forEach(picker => picker.removeAttribute('open'));
    } catch (error) {
      console.error('Compatibility report email error:', error);
      this.shareFailed = true;
      this.notifications.error(await this.resolveReportEmailError(error));
    } finally {
      this.shareSending = false;
      this.resetPdfExportState();
    }
  }

  shareCompatibilityOnWhatsApp(): void {
    if (!this.showReport) {
      return;
    }

    const text = this.getCompatibilityShareText();
    window.open(`https://wa.me/?text=${encodeURIComponent(text)}`, '_blank', 'noopener,noreferrer');
    this.reportFeedbackReady = true;
  }

  private getCompatibilityShareText(): string {
    return [
      `HoraLife Compatibility Report`,
      `${this.boy.name} & ${this.girl.name}`,
      `Overall compatibility: ${this.overallScore}% (${this.scoreLabel})`,
      `Ashtakoota score: ${this.totalKutaScore} / 36 (${this.totalKutaLabel})`,
      this.result?.summary ? `Summary: ${this.result.summary}` : '',
      '',
      'Prepared with HoraLife Precision Vedic Astrology.'
    ].filter(Boolean).join('\n');
  }

  private buildCompatibilityEmailProfile(): Record<string, unknown> {
    return {
      reportType: 'Compatibility',
      personA: this.toPersonRequest('boy'),
      personB: this.toPersonRequest('girl'),
      displayName: `${this.boy.name} & ${this.girl.name}`,
      savedCompatibilityId: this.savedCompatibilityId,
      generatedAt: new Date().toISOString(),
    };
  }

  private async resolveReportEmailError(error: unknown): Promise<string> {
    const fallbackMessage = 'Unable to send compatibility report email right now.';
    const errorName = error && typeof error === 'object' && 'name' in error ? String(error.name) : '';

    if (errorName === 'TimeoutError') {
      return 'Report email is taking longer than expected. Please try again in a moment.';
    }

    if (!error || typeof error !== 'object') {
      return fallbackMessage;
    }

    const status = 'status' in error ? Number((error as { status?: unknown }).status) : 0;
    const responseError = 'error' in error ? (error as { error?: unknown }).error : null;
    const backendMessage = await this.extractReportErrorMessage(responseError);

    if (backendMessage) {
      return backendMessage;
    }

    switch (status) {
      case 0:
        return 'Unable to reach the report email service. Check the API connection and try again.';
      case 400:
        return 'The report email request is incomplete. Please check the email address and try again.';
      case 401:
      case 403:
        return 'Please sign in again before sending the report email.';
      case 413:
        return 'The compatibility PDF is too large to send by email. Please download it instead.';
      case 502:
        return 'The email provider could not send the report right now. Please verify SMTP settings or try again later.';
      case 503:
        return 'Report email service is not configured yet.';
      case 504:
        return 'Report email timed out while contacting the email server. Please try again.';
      default:
        return fallbackMessage;
    }
  }

  private async extractReportErrorMessage(responseError: unknown): Promise<string> {
    if (!responseError) {
      return '';
    }

    if (responseError instanceof Blob) {
      try {
        const text = await responseError.text();
        const parsed = JSON.parse(text) as { message?: unknown; title?: unknown };
        return String(parsed.message || parsed.title || '').trim();
      } catch {
        return '';
      }
    }

    if (typeof responseError === 'string') {
      return responseError.trim();
    }

    if (typeof responseError === 'object' && 'message' in responseError) {
      return String((responseError as { message?: unknown }).message || '').trim();
    }

    return '';
  }

  async downloadPdf(): Promise<void> {
    if (!isPaidUser(this.authService.getCurrentUser())) {
      this.subscriptionModal.open();
      return;
    }

    if (!this.showReport || this.exportingPdf) {
      return;
    }

    this.exportingPdf = true;
    const exportWatchdog = window.setTimeout(() => this.resetPdfExportState(), 30000);

    try {
      const pdf = await this.buildCompatibilityPdfDocument();
      pdf.save(this.getCompatibilityPdfFileName());
      this.reportFeedbackReady = true;
      this.notifications.success('Compatibility PDF downloaded.');
    } catch (error) {
      console.error('Compatibility PDF export failed:', error);
      this.errorMessage = this.t('compatibility.pdfError');
      this.notifications.error(this.errorMessage);
    } finally {
      window.clearTimeout(exportWatchdog);
      this.resetPdfExportState();
    }
  }

  private async buildCompatibilityPdfDocument(): Promise<jsPDF> {
    const report = document.getElementById('compatibility-report');

    if (!report || !this.showReport) {
      throw new Error('Generate a compatibility report before exporting.');
    }

    this.isCompatibilityScoreModalOpen = false;
    this.isDoshaModalOpen = false;
    this.selectedCompatibilityAspect = null;
    this.selectedDosha = null;
    this.cdr.detectChanges();

    await new Promise((resolve) => setTimeout(resolve, 350));
    await this.waitForPdfFonts();
    document.body.classList.add('compatibility-pdf-mode');
    // Component-scoped styles cannot reliably target a class placed on <body>.
    // Put the same mode on the report root so print-only sections are visible
    // before getPdfElementSize() measures their expanded height.
    report.classList.add('compatibility-pdf-mode');
    this.applyLivePdfCaptureStyles(report);
    this.cdr.detectChanges();
    await this.waitForPdfFonts();
    await new Promise((resolve) => setTimeout(resolve, 180));

    const pdf = new jsPDF({
      orientation: 'p',
      unit: 'mm',
      format: 'a4',
      compress: true,
    });

    const pdfWidth = pdf.internal.pageSize.getWidth();
    const pdfHeight = pdf.internal.pageSize.getHeight();
    const elementsToRender = Array.from(
      report.querySelectorAll<HTMLElement>(':scope > .compatibility-report-intro, :scope > .hero-report, :scope > .report-section, :scope > .report-note')
    );
    const doshaPageStart = elementsToRender.find((element) => element.classList.contains('dosha-analysis-section'));
    const finalPageStart = elementsToRender.find((element) => element.classList.contains('pdf-last-page-start'));

    let pageHeightUsed = 0;
    for (const element of elementsToRender) {
      if ((element === doshaPageStart || element === finalPageStart) && pageHeightUsed > 0) {
        pdf.addPage();
        pageHeightUsed = 0;
      }
      pageHeightUsed = await this.addElementToPdf(pdf, element, pdfWidth, pdfHeight, 6, pageHeightUsed, 4);
    }

    return pdf;
  }

  private resetPdfExportState(): void {
    this.restoreLivePdfCaptureStyles();
    document.body.classList.remove('compatibility-pdf-mode');
    document.getElementById('compatibility-report')?.classList.remove('compatibility-pdf-mode');
    this.exportingPdf = false;
    this.cdr.detectChanges();
  }

  private applyLivePdfCaptureStyles(report: HTMLElement): void {
    const setTemporaryStyle = (element: HTMLElement, name: string, value: string): void => {
      if (!this.pdfStyleSnapshots.has(element)) {
        this.pdfStyleSnapshots.set(element, element.getAttribute('style'));
      }
      element.style.setProperty(name, value, 'important');
    };

    report.querySelectorAll<HTMLElement>('.pdf-detailed-remedies').forEach((element) => {
      setTemporaryStyle(element, 'display', 'block');
      setTemporaryStyle(element, 'visibility', 'visible');
      setTemporaryStyle(element, 'height', 'auto');
      setTemporaryStyle(element, 'overflow', 'visible');
    });
    report.querySelectorAll<HTMLElement>('.remedies-section, .dosha-analysis-section, .relationship-house-section, .pdf-house-rationale').forEach((section) => {
      setTemporaryStyle(section, 'height', 'auto');
      setTemporaryStyle(section, 'max-height', 'none');
      setTemporaryStyle(section, 'overflow', 'visible');
      setTemporaryStyle(section, 'contain', 'none');
    });
    report.querySelectorAll<HTMLElement>(
      '.report-shell button, .house-rationale-disclosure, .house-evidence-popover, .remedy-evidence-popover, .cosmic-export-overlay'
    ).forEach((element) => setTemporaryStyle(element, 'display', 'none'));
  }

  private restoreLivePdfCaptureStyles(): void {
    for (const [element, originalStyle] of this.pdfStyleSnapshots) {
      if (originalStyle === null) {
        element.removeAttribute('style');
      } else {
        element.setAttribute('style', originalStyle);
      }
    }
    this.pdfStyleSnapshots.clear();
  }

  private getPdfImageData(canvas: HTMLCanvasElement): string {
    // Every report section is rasterized before it is added to the PDF. JPEG keeps
    // the colorful charts and text readable while avoiding the very large PNGs
    // that made a short report exceed 100 MB.
    return canvas.toDataURL('image/jpeg', 0.92);
  }

  private getPdfElementSize(element: HTMLElement): { width: number; height: number } {
    const rect = element.getBoundingClientRect();
    const width = Math.ceil(Math.max(element.scrollWidth, element.offsetWidth, rect.width));
    const height = Math.ceil(Math.max(element.scrollHeight, element.offsetHeight, rect.height));

    return { width, height };
  }

  private isPositiveFinite(value: number): boolean {
    return Number.isFinite(value) && value > 0;
  }

  private async waitForPdfFonts(): Promise<void> {
    const fonts = document.fonts;
    if (!fonts) {
      return;
    }

    try {
      await fonts.ready;
    } catch {
      // Continue export with fallback fonts if the browser reports a font loading issue.
    }
  }
  private applyHtml2CanvasSafeStyles(clonedDocument: Document): void {
    const style = clonedDocument.createElement('style');
    style.textContent = `
      :root, body, body.compatibility-pdf-mode {
        --theme-bg: #fffaf5 !important;
        --theme-surface: #ffffff !important;
        --theme-surface-2: #fffaf7 !important;
        --theme-input-bg: #ffffff !important;
        --theme-text: #2a170f !important;
        --theme-text-muted: #765c4f !important;
        --theme-line: #f0d9bf !important;
        --theme-line-soft: #f7e9d8 !important;
        --theme-accent: #d65f00 !important;
        --theme-info: #2563eb !important;
        --theme-success: #16a34a !important;
        --theme-warning: #f28c12 !important;
        --theme-danger: #e84d74 !important;
        --theme-shadow: transparent !important;
      }

      body.compatibility-pdf-mode,
      body.compatibility-pdf-mode app-root,
      body.compatibility-pdf-mode .compatibility-page {
        background: #fffaf5 !important;
        color: #2a170f !important;
      }

      body.compatibility-pdf-mode .report-shell,
      body.compatibility-pdf-mode .report-section,
      body.compatibility-pdf-mode .hero-report {
        background: #ffffff !important;
        color: #2a170f !important;
        box-shadow: none !important;
      }

      body.compatibility-pdf-mode .report-shell,
      body.compatibility-pdf-mode .report-shell h1,
      body.compatibility-pdf-mode .report-shell h2,
      body.compatibility-pdf-mode .report-shell h3,
      body.compatibility-pdf-mode .report-shell h4,
      body.compatibility-pdf-mode .report-shell p,
      body.compatibility-pdf-mode .report-shell li,
      body.compatibility-pdf-mode .report-shell dt,
      body.compatibility-pdf-mode .report-shell dd,
      body.compatibility-pdf-mode .report-shell small,
      body.compatibility-pdf-mode .report-shell summary,
      body.compatibility-pdf-mode .report-shell span {
        font-family: var(--font-app) !important;
        letter-spacing: 0 !important;
      }

      body.compatibility-pdf-mode .report-shell p,
      body.compatibility-pdf-mode .report-shell li,
      body.compatibility-pdf-mode .report-shell dd,
      body.compatibility-pdf-mode .report-shell summary {
        line-height: 1.65 !important;
      }

      body.compatibility-pdf-mode .report-shell h1,
      body.compatibility-pdf-mode .report-shell h2,
      body.compatibility-pdf-mode .report-shell h3,
      body.compatibility-pdf-mode .report-shell h4 {
        line-height: var(--type-line-body) !important;
      }

      body.compatibility-pdf-mode .report-shell button,
      body.compatibility-pdf-mode .house-evidence-popover,
      body.compatibility-pdf-mode .remedy-evidence-popover,
      body.compatibility-pdf-mode .house-rationale-disclosure,
      body.compatibility-pdf-mode .ai-insights-heading,
      body.compatibility-pdf-mode .house-summary-ai-error,
      body.compatibility-pdf-mode .report-section--placeholder {
        display: none !important;
      }

      body.compatibility-pdf-mode .pdf-detailed-remedies {
        display: block !important;
      }

      body.compatibility-pdf-mode .pdf-house-rationale,
      body.compatibility-pdf-mode .pdf-house-rationale-item {
        color: #2a170f !important;
        break-inside: avoid;
        page-break-inside: avoid;
      }

      body.compatibility-pdf-mode .pdf-house-rationale-intro,
      body.compatibility-pdf-mode .pdf-house-rationale-item p,
      body.compatibility-pdf-mode .pdf-house-rationale-caution {
        color: #3d342f !important;
        font-size: var(--type-size-sm) !important;
        line-height: 1.65 !important;
        white-space: normal !important;
        overflow-wrap: anywhere !important;
      }

      body.compatibility-pdf-mode .pdf-house-rationale-item {
        margin: 0 0 8px !important;
        padding: 8px 10px !important;
        border: 1px solid #eadfce !important;
        border-left: 3px solid #c78c45 !important;
        border-radius: 7px !important;
        background: #fffdf9 !important;
      }

      body.compatibility-pdf-mode .pdf-house-rationale-item h3 {
        margin: 0 0 3px !important;
        color: #49372c !important;
        font-size: var(--type-size-sm) !important;
        line-height: var(--type-line-body) !important;
      }

      body.compatibility-pdf-mode .pdf-detailed-remedies .detailed-dosha-remedy,
      body.compatibility-pdf-mode .pdf-remedy-evidence,
      body.compatibility-pdf-mode .house-tradition-note,
      body.compatibility-pdf-mode .house-analysis-summary,
      body.compatibility-pdf-mode .ai-insights-panel,
      body.compatibility-pdf-mode .house-summary-ai-result {
        break-inside: avoid;
        page-break-inside: avoid;
      }

      body.compatibility-pdf-mode .house-rationale-list {
        display: block !important;
        padding-left: 24px !important;
      }

      body.compatibility-pdf-mode .house-rationale-list li {
        margin: 0 0 8px !important;
        font-size: var(--type-size-sm) !important;
      }

      body.compatibility-pdf-mode .house-analysis-intro,
      body.compatibility-pdf-mode .house-tradition-note > p,
      body.compatibility-pdf-mode .house-tradition-note small {
        margin: 0 0 10px !important;
        font-size: var(--type-size-sm) !important;
      }

      body.compatibility-pdf-mode .relationship-house-grid,
      body.compatibility-pdf-mode .house-summary-grid {
        grid-template-columns: repeat(2, minmax(0, 1fr)) !important;
      }

      body.compatibility-pdf-mode details > summary {
        list-style: none !important;
      }

      body.compatibility-pdf-mode details > summary::-webkit-details-marker {
        display: none !important;
      }

      body.compatibility-pdf-mode .kundali-svg {
        background: #ffffff !important;
      }

      body.compatibility-pdf-mode .kundali-svg .chart-outline {
        fill: #ffffff !important;
        stroke: #a75e45 !important;
        stroke-width: 2 !important;
      }

      body.compatibility-pdf-mode .kundali-svg .chart-secondary-outline,
      body.compatibility-pdf-mode .kundali-svg .chart-muted-line {
        fill: none !important;
        stroke: #c6a395 !important;
        stroke-width: 1.35 !important;
        opacity: 1 !important;
      }

      body.compatibility-pdf-mode .kundali-svg polygon.house {
        fill: #ffffff !important;
        stroke: #c6a395 !important;
        stroke-width: 1.35 !important;
      }

      body.compatibility-pdf-mode .kundali-svg polygon.house.active {
        fill: #fbf3eb !important;
      }

      body.compatibility-pdf-mode .kundali-svg .planet-text.tone-supportive,
      body.compatibility-pdf-mode .kundali-svg .planet-text.tone-special {
        fill: #176b43 !important;
      }

      body.compatibility-pdf-mode .kundali-svg .planet-text.tone-neutral {
        fill: #245d96 !important;
      }

      body.compatibility-pdf-mode .kundali-svg .planet-text.tone-mixed {
        fill: #8a5000 !important;
      }

      body.compatibility-pdf-mode .kundali-svg .planet-text.tone-challenging {
        fill: #962e3c !important;
      }

      body.compatibility-pdf-mode .compatibility-report-intro.premium-report-header {
        border-top-color: #e15f3d !important;
        background: linear-gradient(180deg, #ffffff 0%, #fffaf7 100%) !important;
      }

      body.compatibility-pdf-mode .compatibility-brand-copy h1,
      body.compatibility-pdf-mode .input-heading h2,
      body.compatibility-pdf-mode .report-toolbar h1,
      body.compatibility-pdf-mode .report-section h2,
      body.compatibility-pdf-mode .person-form h3 {
        color: #5b1f0c !important;
      }

      body.compatibility-pdf-mode .compatibility-brand-copy h1 span:last-child,
      body.compatibility-pdf-mode .premium-report-header .compatibility-owner-statement strong,
      body.compatibility-pdf-mode .report-kicker {
        color: #e15f3d !important;
      }

      body.compatibility-pdf-mode .compatibility-brand-copy small,
      body.compatibility-pdf-mode .premium-report-header .report-pandit-block span:not(.report-kicker),
      body.compatibility-pdf-mode .premium-report-header .report-pandit-block p,
      body.compatibility-pdf-mode .profile-card dt,
      body.compatibility-pdf-mode .kuta-card small,
      body.compatibility-pdf-mode .dosha-card p,
      body.compatibility-pdf-mode .insight-card p {
        color: #765c4f !important;
      }

      body.compatibility-pdf-mode .profile-card,
      body.compatibility-pdf-mode .kuta-card,
      body.compatibility-pdf-mode .aspect-card,
      body.compatibility-pdf-mode .dosha-card,
      body.compatibility-pdf-mode .insight-card,
      body.compatibility-pdf-mode .period-card,
      body.compatibility-pdf-mode .total-score-row,
      body.compatibility-pdf-mode .dosha-summary,
      body.compatibility-pdf-mode .chart-comparison {
        border-color: #f0d9bf !important;
        color: #2a170f !important;
        box-shadow: none !important;
      }

      body.compatibility-pdf-mode .profile-card {
        background: linear-gradient(135deg, #fff8ec, #ffffff) !important;
      }

      body.compatibility-pdf-mode .profile-card--girl {
        background: linear-gradient(135deg, #fff6f8, #ffffff) !important;
      }

      body.compatibility-pdf-mode .tone-orange { color: #f28c12 !important; background-color: #fff8ec !important; border-color: #f3c987 !important; }
      body.compatibility-pdf-mode .tone-blue { color: #2563eb !important; background-color: #f6f9ff !important; border-color: #cbdcff !important; }
      body.compatibility-pdf-mode .tone-green { color: #16a34a !important; background-color: #f5fff8 !important; border-color: #c9efd4 !important; }
      body.compatibility-pdf-mode .tone-pink { color: #e84d74 !important; background-color: #fff6f8 !important; border-color: #ffd0dc !important; }
      body.compatibility-pdf-mode .tone-purple { color: #8b5cf6 !important; background-color: #fbf7ff !important; border-color: #dec9ff !important; }

      body.compatibility-pdf-mode svg,
      body.compatibility-pdf-mode svg * {
        background-color: transparent !important;
      }

      body.compatibility-pdf-mode svg text,
      body.compatibility-pdf-mode svg tspan {
        fill: #2a170f !important;
        stroke: none !important;
      }
    `;
    clonedDocument.head.appendChild(style);
  }

  private sanitizeCssColorFunctions(value: string): string {
    return value
      .replace(/color-mix\([^;]*(?:\)[^;]*)?\)/gi, '#ffffff')
      .replace(/oklab\([^)]*\)/gi, '#000000')
      .replace(/oklch\([^)]*\)/gi, '#000000')
      .replace(/lab\([^)]*\)/gi, '#000000')
      .replace(/lch\([^)]*\)/gi, '#000000')
      .replace(/color\([^)]*\)/gi, '#000000');
  }

  private sanitizePdfClone(clonedDocument: Document): void {
    // Apply PDF mode inside html2canvas's isolated clone as well. A body class
    // added only to the live document is not consistently copied by every
    // html2canvas/browser combination; print-only remedies then stay hidden and
    // interactive controls leak into the captured report.
    clonedDocument.body.classList.add('compatibility-pdf-mode');
    clonedDocument.querySelectorAll<HTMLElement>('#compatibility-report .pdf-detailed-remedies').forEach((node) => {
      node.style.setProperty('display', 'block', 'important');
      node.style.setProperty('visibility', 'visible', 'important');
      node.style.setProperty('height', 'auto', 'important');
      node.style.setProperty('max-height', 'none', 'important');
      node.style.setProperty('overflow', 'visible', 'important');
    });
    clonedDocument.querySelectorAll<HTMLElement>('#compatibility-report .remedies-section, #compatibility-report .dosha-analysis-section, #compatibility-report .relationship-house-section, #compatibility-report .pdf-house-rationale').forEach((section) => {
      section.style.setProperty('height', 'auto', 'important');
      section.style.setProperty('max-height', 'none', 'important');
      section.style.setProperty('overflow', 'visible', 'important');
      section.style.setProperty('contain', 'none', 'important');
    });
    clonedDocument.querySelectorAll<HTMLElement>('#compatibility-report .remedies-section button').forEach((button) => {
      button.style.setProperty('display', 'none', 'important');
    });
    clonedDocument.querySelectorAll<HTMLElement>('#compatibility-report .relationship-house-section, #compatibility-report .pdf-house-rationale').forEach((section) => {
      section.style.setProperty('background', '#ffffff', 'important');
      section.style.setProperty('background-color', '#ffffff', 'important');
      section.style.setProperty('color', '#2a170f', 'important');
      section.style.setProperty('filter', 'none', 'important');
      section.style.setProperty('opacity', '1', 'important');
    });
    clonedDocument.querySelectorAll<HTMLElement>('#compatibility-report .house-rationale-disclosure').forEach((disclosure) => {
      disclosure.style.setProperty('display', 'none', 'important');
    });
    clonedDocument.querySelectorAll<HTMLDetailsElement>('#compatibility-report details.dosha-evidence-toggle').forEach((details) => {
      details.open = true;
    });
    clonedDocument.body.removeAttribute('data-theme');
    clonedDocument.body.classList.remove('dark-theme', 'theme-dark');
    clonedDocument.documentElement.classList.remove('dark-theme', 'theme-dark');
    clonedDocument.querySelectorAll<HTMLElement>('.dark-theme, .theme-dark').forEach((node) => {
      node.classList.remove('dark-theme', 'theme-dark');
    });

    this.applyHtml2CanvasSafeStyles(clonedDocument);
    const unsupportedColorPattern = /(color-mix|oklab|oklch|lab\(|lch\(|color\()/i;

    clonedDocument.querySelectorAll<HTMLElement | SVGElement>('*').forEach((node) => {
      const inlineStyle = node.getAttribute('style');
      if (inlineStyle && unsupportedColorPattern.test(inlineStyle)) {
        node.setAttribute('style', this.sanitizeCssColorFunctions(inlineStyle));
      }

      node.style.setProperty('box-shadow', 'none', 'important');
      node.style.setProperty('text-shadow', 'none', 'important');
    });

    clonedDocument.body.style.setProperty('background-color', '#fffaf5', 'important');
    clonedDocument.body.style.setProperty('color', '#2a170f', 'important');
    this.applyPdfSafeChartStyles(clonedDocument);
  }

  private applyPdfSafeChartStyles(clonedDocument: Document): void {
    const chartSvgs = clonedDocument.querySelectorAll<SVGSVGElement>('#compatibility-report .kundali-svg');
    for (const svg of chartSvgs) {
      svg.style.setProperty('background-color', '#ffffff', 'important');

      const outline = svg.querySelector<SVGRectElement>('.chart-outline');
      outline?.style.setProperty('fill', '#ffffff', 'important');
      outline?.style.setProperty('stroke', '#a75e45', 'important');
      outline?.style.setProperty('stroke-width', '2px', 'important');

      svg.querySelectorAll<SVGPolygonElement>('.chart-secondary-outline').forEach((shape) => {
        shape.style.setProperty('fill', 'none', 'important');
        shape.style.setProperty('stroke', '#c6a395', 'important');
        shape.style.setProperty('stroke-width', '1.35px', 'important');
        shape.style.setProperty('opacity', '1', 'important');
      });

      svg.querySelectorAll<SVGPolygonElement>('polygon.house').forEach((shape) => {
        shape.style.setProperty('fill', shape.classList.contains('active') ? '#fbf3eb' : '#ffffff', 'important');
        shape.style.setProperty('stroke', '#c6a395', 'important');
        shape.style.setProperty('stroke-width', '1.35px', 'important');
      });

      svg.querySelectorAll<SVGLineElement>('line.chart-line').forEach((line) => {
        line.style.setProperty('fill', 'none', 'important');
        line.style.setProperty('stroke', '#c6a395', 'important');
        line.style.setProperty('stroke-width', '1.35px', 'important');
        line.style.setProperty('opacity', '1', 'important');
      });

      svg.querySelectorAll<SVGTextElement>('text').forEach((label) => {
        label.style.setProperty('font-family', 'var(--font-app)', 'important');
        if (label.classList.contains('house-label')) {
          label.style.setProperty('fill', '#176b43', 'important');
          label.style.setProperty('stroke', '#ffffff', 'important');
          label.style.setProperty('stroke-width', '2.5px', 'important');
          label.style.setProperty('paint-order', 'stroke', 'important');
          return;
        }

        const toneColor = label.classList.contains('tone-supportive') || label.classList.contains('tone-special')
          ? '#176b43'
          : label.classList.contains('tone-neutral')
            ? '#245d96'
            : label.classList.contains('tone-mixed')
              ? '#8a5000'
              : label.classList.contains('tone-challenging')
                ? '#962e3c'
                : '#2a170f';
        label.style.setProperty('fill', toneColor, 'important');
        label.style.setProperty('stroke', 'none', 'important');
      });
    }
  }
  private async addElementToPdf(
    pdf: jsPDF,
    element: HTMLElement,
    pdfWidth: number,
    pageHeight: number,
    margin: number,
    pageHeightUsed: number,
    spacing: number
  ): Promise<number> {
    const elementSize = this.getPdfElementSize(element);
    let currentPageHeight = this.isPositiveFinite(pageHeightUsed) ? pageHeightUsed : 0;

    if (!this.isPositiveFinite(elementSize.width) || !this.isPositiveFinite(elementSize.height)) {
      return currentPageHeight;
    }

    const canvas = await html2canvas(element, {
      // At 2.5x, an A4 page still renders at roughly 240 dpi, which is sharp on
      // screen and in print without multiplying the PDF size unnecessarily.
      scale: 2.5,
      backgroundColor: '#ffffff',
      useCORS: true,
      logging: false,
      windowWidth: elementSize.width,
      width: elementSize.width,
      height: elementSize.height,
      onclone: (clonedDocument: Document) => this.sanitizePdfClone(clonedDocument)
    });

    const usableWidth = pdfWidth - margin * 2;
    const contentHeight = pageHeight - margin * 2;

    if (!this.isPositiveFinite(usableWidth) || !this.isPositiveFinite(contentHeight) || !this.isPositiveFinite(canvas.width) || !this.isPositiveFinite(canvas.height)) {
      return currentPageHeight;
    }

    const renderedHeight = (canvas.height * usableWidth) / canvas.width;

    if (!this.isPositiveFinite(renderedHeight)) {
      return currentPageHeight;
    }

    if (renderedHeight > contentHeight) {
      let startY = 0;
      while (startY < canvas.height) {
        const remainingHeight = canvas.height - startY;
        const sliceHeight = Math.min(remainingHeight, Math.ceil((contentHeight * canvas.width) / usableWidth));

        if (!this.isPositiveFinite(sliceHeight)) {
          break;
        }

        if (currentPageHeight > 0) {
          pdf.addPage();
          currentPageHeight = 0;
        }

        const sliceCanvas = document.createElement('canvas');
        sliceCanvas.width = canvas.width;
        sliceCanvas.height = sliceHeight;
        const context = sliceCanvas.getContext('2d');

        if (!context) {
          break;
        }

        context.fillStyle = '#ffffff';
        context.fillRect(0, 0, canvas.width, sliceHeight);
        context.drawImage(canvas, 0, startY, canvas.width, sliceHeight, 0, 0, canvas.width, sliceHeight);
        const sliceHeightMm = (sliceHeight * usableWidth) / canvas.width;

        if (!this.isPositiveFinite(sliceHeightMm)) {
          break;
        }

        pdf.addImage(this.getPdfImageData(sliceCanvas), 'JPEG', margin, margin + currentPageHeight, usableWidth, sliceHeightMm);

        currentPageHeight = sliceHeightMm;
        startY += sliceHeight;
      }

      return currentPageHeight;
    }

    if (currentPageHeight + renderedHeight + spacing > contentHeight) {
      pdf.addPage();
      currentPageHeight = 0;
    }

    pdf.addImage(this.getPdfImageData(canvas), 'JPEG', margin, margin + currentPageHeight, usableWidth, renderedHeight);

    return currentPageHeight + renderedHeight + spacing;
  }

  private getCompatibilityPdfFileName(): string {
    const boyName = this.slugify(this.boy.name || 'boy');
    const girlName = this.slugify(this.girl.name || 'girl');
    return `compatibility-${boyName}-${girlName}.pdf`;
  }

  private slugify(value: string): string {
    const slug = value
      .trim()
      .toLowerCase()
      .replace(/[^a-z0-9]+/g, '-')
      .replace(/^-+|-+$/g, '');

    return slug || 'report';
  }

  private loadSavedCompatibility(id: string): void {
    this.loadingSavedCompatibility = true;
    this.loading = true;
    this.errorMessage = '';
    this.cdr.detectChanges();

    this.compatibilityApi.getCompatibilityAnalysis(id).subscribe({
      next: (saved) => {
        this.savedCompatibilityId = saved?.id ?? id;
        this.patchFormFromSavedCompatibility(saved);
        this.applyCompatibilityResult(saved?.result ?? null);
        this.loadingSavedCompatibility = false;
        this.loading = false;
        this.cdr.detectChanges();
      },
      error: (error) => {
        const message = error?.message || 'Unable to open saved compatibility.';
        this.errorMessage = message;
        this.loadingSavedCompatibility = false;
        this.loading = false;
        this.notifications.error(message);
        this.cdr.detectChanges();
      }
    });
  }

  private patchFormFromSavedCompatibility(saved: SavedCompatibilityDetail): void {
    const personA = saved?.request?.personA;
    const personB = saved?.request?.personB;

    this.form.patchValue({
      boyName: personA?.name ?? saved?.personAName ?? '',
      boyBirthDate: this.toDateInput(personA?.birthDateTime ?? saved?.personADateOfBirth),
      boyBirthTime: this.toTimeInput(personA?.birthDateTime ?? saved?.personATimeOfBirth),
      boyBirthPlace: personA?.birthPlace ?? saved?.personABirthPlace ?? '',
      boyLatitude: Number(personA?.latitude ?? saved?.personALatitude ?? 0),
      boyLongitude: Number(personA?.longitude ?? saved?.personALongitude ?? 0),
      girlName: personB?.name ?? saved?.personBName ?? '',
      girlBirthDate: this.toDateInput(personB?.birthDateTime ?? saved?.personBDateOfBirth),
      girlBirthTime: this.toTimeInput(personB?.birthDateTime ?? saved?.personBTimeOfBirth),
      girlBirthPlace: personB?.birthPlace ?? saved?.personBBirthPlace ?? '',
      girlLatitude: Number(personB?.latitude ?? saved?.personBLatitude ?? 0),
      girlLongitude: Number(personB?.longitude ?? saved?.personBLongitude ?? 0),
    }, { emitEvent: false });

    this.boyLocationResults = [];
    this.girlLocationResults = [];
  }

  private applyCompatibilityResult(result: CompatibilityResponse | null): void {
    this.result = result;
    const narrationCacheKey = result?.relationshipHouseAnalysis?.length ? this.getHouseSummaryAiCacheKey() : '';
    const savedNarration = narrationCacheKey && this.savedCompatibilityId
      ? this.readHouseSummaryAiForSavedReport(this.savedCompatibilityId, narrationCacheKey)
      : null;
    const memoryNarration = narrationCacheKey ? this.houseSummaryAiCache.get(narrationCacheKey) : undefined;
    this.houseSummaryAiText = savedNarration ?? memoryNarration ?? '';
    if (!savedNarration && this.savedCompatibilityId && narrationCacheKey && memoryNarration) {
      this.persistHouseSummaryAiForSavedReport(this.savedCompatibilityId, narrationCacheKey, memoryNarration);
    }
    this.houseSummaryAiError = '';
    this.isHouseSummaryAiLoading = false;
    this.houseSummaryAiLoadingKey = null;
    this.selectedCompatibilityAspect = null;
    this.isCompatibilityScoreModalOpen = false;
    this.selectedDosha = null;
    this.isDoshaModalOpen = false;
    this.showReport = !!result;
    if (result) {
      this.showBirthDetailsForm = false;
    }
    this.personAhouses = result?.personAchart?.houses || null;
    this.personBhouses = result?.personBchart?.houses || null;
    this.personAplanetPositions = result?.personAchart?.planetPositions || null;
    this.personBplanetPositions = result?.personBchart?.planetPositions || null;
    this.personAchart = result?.personAchart || null;
    this.personBchart = result?.personBchart || null;
  }

  private getHouseSummaryAiCacheKey(): string {
    const value = this.form.getRawValue();
    return JSON.stringify({
      locale: this.transloco.getActiveLang(),
      people: [
        [value.boyName, value.boyBirthDate, value.boyBirthTime, value.boyBirthPlace, value.boyLatitude, value.boyLongitude],
        [value.girlName, value.girlBirthDate, value.girlBirthTime, value.girlBirthPlace, value.girlLatitude, value.girlLongitude],
      ],
      score: this.result?.overallCompatibilityScore,
      ashtakoota: this.result?.ashtakoota,
      doshas: this.result?.doshaAnalysis,
      relationshipHouseAnalysis: this.result?.relationshipHouseAnalysis,
      personANature: this.result?.personANature,
      personBNature: this.result?.personBNature,
      compatibilityNaturePromptVersion: 'compatibility-nature-v2',
      individualTemperamentEvidence: [
        this.buildTemperamentEvidence(this.result?.personAName, this.result?.personAchart, this.result?.personANature),
        this.buildTemperamentEvidence(this.result?.personBName, this.result?.personBchart, this.result?.personBNature),
      ],
    });
  }

  private getHouseSummaryAiStorageKey(compatibilityId: string): string {
    const userId = this.authService.getCurrentUser()?.userId || 'anonymous';
    return `horalife:compatibility-ai:v1:${encodeURIComponent(userId)}:${encodeURIComponent(compatibilityId)}`;
  }

  private getHouseSummaryAiFingerprint(cacheKey: string): string {
    let hash = 14695981039346656037n;
    for (let index = 0; index < cacheKey.length; index++) {
      hash ^= BigInt(cacheKey.charCodeAt(index));
      hash = BigInt.asUintN(64, hash * 1099511628211n);
    }
    return hash.toString(16).padStart(16, '0');
  }

  private readHouseSummaryAiForSavedReport(compatibilityId: string, cacheKey: string): string | null {
    try {
      const storageKey = this.getHouseSummaryAiStorageKey(compatibilityId);
      const stored = localStorage.getItem(storageKey);
      if (!stored) return null;

      const entry = JSON.parse(stored) as { fingerprint?: string; narration?: string };
      if (entry.fingerprint !== this.getHouseSummaryAiFingerprint(cacheKey) || !entry.narration?.trim()) {
        localStorage.removeItem(storageKey);
        return null;
      }

      this.houseSummaryAiCache.set(cacheKey, entry.narration);
      return entry.narration;
    } catch {
      return null;
    }
  }

  private persistHouseSummaryAiForSavedReport(compatibilityId: string, cacheKey: string, narration: string): void {
    try {
      localStorage.setItem(this.getHouseSummaryAiStorageKey(compatibilityId), JSON.stringify({
        fingerprint: this.getHouseSummaryAiFingerprint(cacheKey),
        narration,
        savedAt: new Date().toISOString(),
      }));
    } catch {
      // Browser storage can be disabled or full; the in-memory cache remains available.
    }
  }

  private buildTemperamentEvidence(name: string | null | undefined, chart: BirthChart | null | undefined, profile?: CompatibilityResponse['personANature']) {
    return {
      name: name || null,
      ascendant: chart ? this.getAscendant(chart) : null,
      moonSign: chart ? this.getMoonSign(chart) : null,
      birthStar: chart?.panchang?.nakshatra || null,
      birthStarPada: chart?.panchang?.pada || null,
      lagnaLord: profile?.lagnaLord || null,
    };
  }

  private toDateInput(value: string | null | undefined): string {
    return String(value ?? '').slice(0, 10);
  }

  private toTimeInput(value: string | null | undefined): string {
    const text = String(value ?? '');
    if (text.includes('T')) {
      return text.slice(11, 16);
    }
    return text.slice(0, 5);
  }

  private buildCompatibilityRequest(): CompatibilityRequest {
    return {
      language: this.transloco.getActiveLang(),
      personA: this.toPersonRequest('boy'),
      personB: this.toPersonRequest('girl'),
    };
  }

  private toPersonRequest(prefix: 'boy' | 'girl'): MatchRequestPerson {
    const value = this.form.value;
    const birthDate = value[`${prefix}BirthDate`];
    const birthTime = value[`${prefix}BirthTime`];

    return {
      name: String(value[`${prefix}Name`] ?? ''),
      gender: prefix === 'boy' ? 'Male' : 'Female',
      birthDateTime: `${birthDate}T${birthTime}:00`,
      birthPlace: String(value[`${prefix}BirthPlace`] ?? ''),
      latitude: Number(value[`${prefix}Latitude`] ?? 0),
      longitude: Number(value[`${prefix}Longitude`] ?? 0),
      timeZoneOffset: 5.5,
    };
  }

  getMoonSign(chart: BirthChart | null): string {
    const moon = chart?.planetPositions?.find((item) => this.isMoonPlanet(item.planet));
    return this.formatSign(moon?.sign);
  }

  getNakshatra(chart: BirthChart | null): string {
    return chart?.panchang?.nakshatra || '—';
  }

  getAscendant(chart: BirthChart | null): string {
    return this.formatSign(chart?.ascendantSign ?? chart?.ascendantSignAndNumber);
  }

  getNakshatraDisplay(chart: BirthChart | null): string {
    const nakshatra = chart?.panchang?.nakshatra;
    const pada = chart?.panchang?.pada;
    const akshara = chart?.panchang?.akshara;

    if (!nakshatra) return '—';

    const padaText = pada ? ` ${this.t('compatibility.pada')} ${pada}` : '';
    const aksharaText = akshara ? ` (${akshara})` : '';
    return `${nakshatra}${padaText}${aksharaText}`;
  }

  translateCompatibilityTerm(value: string | number | null | undefined): string {
    if (value === null || value === undefined || value === '') {
      return '?';
    }

    const raw = String(value).trim();
    const key = this.compatibilityTermKeys[this.normalizeCompatibilityTerm(raw)];

    if (!key) {
      return raw;
    }

    const translated = this.transloco.translate(key);
    return translated === key ? raw : translated;
  }

  private readonly compatibilityTermKeys: Record<string, string> = {
    varna: 'compatibility.term.varna',
    vasya: 'compatibility.term.vasya',
    tara: 'compatibility.term.tara',
    yoni: 'compatibility.term.yoni',
    grahamaitri: 'compatibility.term.grahaMaitri',
    gana: 'compatibility.term.gana',
    bhakoot: 'compatibility.term.bhakoot',
    nadi: 'compatibility.term.nadi',
    excellent: 'compatibility.term.excellent',
    average: 'compatibility.term.average',
    challenging: 'compatibility.term.challenging',
    good: 'compatibility.term.good',
    strong: 'compatibility.term.strong',
    verystrong: 'compatibility.term.veryStrong',
    needswork: 'compatibility.term.needsWork',
    emotionalharmony: 'compatibility.term.emotionalHarmony',
    emotionalcompatibility: 'compatibility.emotionalCompatibility',
    communicationcompatibility: 'compatibility.term.communicationCompatibility',
    communication: 'compatibility.communication',
    marriagestability: 'compatibility.marriageStability',
    attractionromance: 'compatibility.term.attractionRomance',
    attractionandromance: 'compatibility.term.attractionRomance',
    physicalcompatibility: 'compatibility.physicalCompatibility',
    spiritualcompatibility: 'compatibility.term.spiritualCompatibility',
    spiritualalignment: 'compatibility.spiritualAlignment',
    growthtogether: 'compatibility.term.growthTogether',
    financialharmony: 'compatibility.financialHarmony',
    familyharmony: 'compatibility.familyHarmony',
    nodosha: 'compatibility.term.noDosha',
    mangaldosha: 'compatibility.term.mangalDosha',
    kujadosha: 'compatibility.term.mangalDosha',
    nadidosha: 'compatibility.term.nadiDosha',
    bhakootdosha: 'compatibility.term.bhakootDosha',
    ganadosha: 'compatibility.term.ganaDosha',
    grahamaitridosha: 'compatibility.term.grahaMaitriDosha',
    chandragrahamdosha: 'compatibility.term.chandraGrahanDosha',
    chandragrahandosha: 'compatibility.term.chandraGrahanDosha',
    chandragrahanadosha: 'compatibility.term.chandraGrahanDosha',
    present: 'compatibility.term.present',
    absent: 'compatibility.term.absent',
    low: 'compatibility.term.low',
    medium: 'compatibility.term.medium',
    high: 'compatibility.term.high',
    none: 'compatibility.none',
    both: 'compatibility.both',
    boy: 'compatibility.boy',
    girl: 'compatibility.girl'
  };

  private normalizeCompatibilityTerm(value: string): string {
    return value.replace(/&/g, 'and').replace(/[^a-z0-9]/gi, '').toLowerCase();
  }

  private formatDate(value: string | null | undefined): string {
    if (!value) return '—';
    const [year, month, day] = value.split('-').map(Number);
    const lang = this.transloco.getActiveLang();
    const locale = lang === 'hi' ? 'hi-IN' : lang === 'kn' ? 'kn-IN' : 'en-GB';
    return new Date(year, month - 1, day).toLocaleDateString(locale, {
      day: '2-digit',
      month: 'short',
      year: 'numeric',
    });
  }

  getAge(value: string | null | undefined): number | null {
    if (!value) return null;

    const [year, month, day] = value.split('-').map(Number);
    if (!year || !month || !day) return null;

    const birthDate = new Date(year, month - 1, day);
    if (birthDate.getFullYear() !== year || birthDate.getMonth() !== month - 1 || birthDate.getDate() !== day) return null;

    const today = new Date();
    if (birthDate > today) return null;

    let age = today.getFullYear() - year;
    if (today.getMonth() < month - 1 || (today.getMonth() === month - 1 && today.getDate() < day)) age--;
    return age;
  }

  get boyAge(): number | null {
    return this.getAge(this.form.value.boyBirthDate);
  }

  get girlAge(): number | null {
    return this.getAge(this.form.value.girlBirthDate);
  }

  get peopleBelowMinimum(): Array<{ name: string; age: number; minimumAge: number }> {
    const people: Array<{ name: string; age: number; minimumAge: number }> = [];
    const boyAge = this.boyAge;
    const girlAge = this.girlAge;
    const boyName = String(this.form.value.boyName ?? '').trim();
    const girlName = String(this.form.value.girlName ?? '').trim();

    if (boyAge !== null && boyAge < 21) {
      people.push({ name: boyName || this.t('compatibility.boy'), age: boyAge, minimumAge: 21 });
    }
    if (girlAge !== null && girlAge < 18) {
      people.push({ name: girlName || this.t('compatibility.girl'), age: girlAge, minimumAge: 18 });
    }

    return people;
  }

  private formatSign(value: number | string | null | undefined): string {
    const signsByNumber: Record<number, string> = {
      1: 'sign.Aries',
      2: 'sign.Taurus',
      3: 'sign.Gemini',
      4: 'sign.Cancer',
      5: 'sign.Leo',
      6: 'sign.Virgo',
      7: 'sign.Libra',
      8: 'sign.Scorpio',
      9: 'sign.Sagittarius',
      10: 'sign.Capricorn',
      11: 'sign.Aquarius',
      12: 'sign.Pisces',
    };

    const signsByName: Record<string, string> = {
      aries: 'sign.Aries',
      taurus: 'sign.Taurus',
      gemini: 'sign.Gemini',
      cancer: 'sign.Cancer',
      leo: 'sign.Leo',
      virgo: 'sign.Virgo',
      libra: 'sign.Libra',
      scorpio: 'sign.Scorpio',
      sagittarius: 'sign.Sagittarius',
      capricorn: 'sign.Capricorn',
      aquarius: 'sign.Aquarius',
      pisces: 'sign.Pisces',
    };

    if (value === null || value === undefined || value === '') {
      return '—';
    }

    if (typeof value === 'number') {
      const key = signsByNumber[value];
      return key ? this.t(key) : '—';
    }

    const normalized = value.trim();
    const leadingNumber = normalized.match(/^\d+/)?.[0];
    const numberKey = leadingNumber ? signsByNumber[Number(leadingNumber)] : signsByNumber[Number(normalized)];

    if (numberKey) {
      return this.t(numberKey);
    }

    const signName = normalized
      .replace(/^\d+\s*-\s*/, '')
      .replace(/[^a-z]/gi, '')
      .toLowerCase();
    const nameKey = signsByName[signName];

    return nameKey ? this.t(nameKey) : normalized;
  }

  private isMoonPlanet(value: number | string | null | undefined): boolean {
    if (typeof value === 'number') {
      return value === 1;
    }

    return String(value ?? '').trim().toLowerCase() === 'moon';
  }

  private getGrade(score: number): string {
    if (score >= 82) return this.t('compatibility.excellent');
    if (score >= 75) return this.t('compatibility.veryStrong');
    if (score >= 65) return this.t('compatibility.strong');
    if (score >= 50) return this.t('compatibility.good');
    return this.t('compatibility.needsWork');
  }

  private getDoshaOwnership(dosha: CompatibilityDoshaItem): string {
    const boyHas = dosha.personA?.isPresent;
    const girlHas = dosha.personB?.isPresent;

    if (boyHas && girlHas) return this.t('compatibility.both');
    if (boyHas) return this.t('compatibility.boy');
    if (girlHas) return this.t('compatibility.girl');
    return this.t('compatibility.none');
  }

  private isDoshaDetected(dosha: CompatibilityDoshaItem): boolean {
    return Boolean(dosha.personA?.isPresent || dosha.personB?.isPresent);
  }

  private t(key: string, params?: Record<string, string | number>): string {
    return this.transloco.translate(key, params);
  }
}

