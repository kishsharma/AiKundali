import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit, ChangeDetectorRef } from '@angular/core';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { Subscription } from 'rxjs';
import { finalize } from 'rxjs/operators';
import { LearningLanguage, LearningLevelManifest, LearningLevelSummary, LearningSessionSummary } from './learning.models';
import { LearningService } from './learning.service';

@Component({
  selector: 'app-learning-home',
  standalone: true,
  imports: [CommonModule, RouterModule, TranslocoPipe],
  templateUrl: './learning-home.component.html',
  styleUrl: './learning-home.component.scss'
})
export class LearningHomeComponent implements OnInit, OnDestroy {
  levels: LearningLevelSummary[] = [];
  level?: LearningLevelManifest;
  selectedLevelCode = 'level-1';
  loading = true;
  errorMessage = '';
  private language: LearningLanguage = 'en';
  private readonly subscriptions = new Subscription();
  private levelsRequestId = 0;
  private levelRequestId = 0;

  constructor(
    private readonly route: ActivatedRoute,
    private readonly router: Router,
    private readonly learningService: LearningService,
    private readonly transloco: TranslocoService,
    private readonly cdr: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.language = this.toLearningLanguage(this.transloco.getActiveLang());
    this.subscriptions.add(this.transloco.langChanges$.subscribe(lang => {
      const nextLanguage = this.toLearningLanguage(lang);
      if (nextLanguage === this.language) return;
      this.language = nextLanguage;
      this.loadLevels();
      this.loadLevel(this.selectedLevelCode);
    }));
    this.loadLevels();
    this.subscriptions.add(this.route.paramMap.subscribe(params => {
      this.loadLevel(params.get('levelCode') || 'level-1');
    }));
  }

  ngOnDestroy(): void {
    this.subscriptions.unsubscribe();
  }

  selectLevel(level: LearningLevelSummary): void {
    if (!this.isLevelAvailable(level)) {
      return;
    }

    this.router.navigate(['/app/learning/level', level.code]);
  }

  openSession(session: LearningSessionSummary): void {
    if (!this.isSessionAvailable(session)) {
      return;
    }

    this.router.navigate(['/app/learning/session', session.id]);
  }

  isLevelAvailable(level: LearningLevelSummary): boolean {
    return level.status === 'published' || level.status === 'review' || level.status === 'content-in-progress' || level.code === 'level-1' || level.sessionCount > 0;
  }

  isSessionAvailable(session: LearningSessionSummary): boolean {
    return session.isPreviewAvailable === true || session.sessionNumber === 1 || session.status === 'published' || session.status === 'review' || session.status === 'content-in-progress';
  }

  levelStatusKey(status: string): string {
    switch (status.toLowerCase()) {
      case 'published': return 'learning.home.status.published';
      case 'review': return 'learning.home.status.review';
      case 'content-in-progress': return 'learning.home.status.contentInProgress';
      default: return 'learning.home.planned';
    }
  }

  private loadLevels(): void {
    const requestId = ++this.levelsRequestId;
    const language = this.language;
    this.learningService.getLevels(language).subscribe({
      next: levels => {
        if (requestId !== this.levelsRequestId) return;
        this.levels = levels;
        this.cdr.markForCheck();
      },
      error: error => {
        console.error('Learning levels load error:', error);
      }
    });
  }

  private loadLevel(levelCode: string): void {
    const requestId = ++this.levelRequestId;
    const language = this.language;
    this.selectedLevelCode = levelCode;
    this.loading = true;
    this.errorMessage = '';

    this.learningService.getLevel(levelCode, language).pipe(
      finalize(() => {
        if (requestId !== this.levelRequestId) return;
        this.loading = false;
        this.cdr.markForCheck();
      })
    ).subscribe({
      next: level => {
        if (requestId !== this.levelRequestId) return;
        this.level = level;
        this.cdr.markForCheck();
      },
      error: error => {
        if (requestId !== this.levelRequestId) return;
        console.error('Learning level load error:', error);
        this.errorMessage = 'learning.home.loadError';
        this.cdr.markForCheck();
      }
    });
  }

  private toLearningLanguage(value: string): LearningLanguage {
    return value === 'hi' || value === 'kn' ? value : 'en';
  }
}
