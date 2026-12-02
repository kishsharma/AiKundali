import { AfterViewInit, Component, ElementRef, inject, Input, OnChanges, OnDestroy, signal } from '@angular/core';
import { normalizeAspectingPlanets } from '../utils/house-aspects.util';

interface AspectHouse {
  houseNumber: number;
  aspectedBy?: unknown;
}

interface AspectHighlight {
  x: number;
  y: number;
  width: number;
  height: number;
}

@Component({
  selector: 'app-house-aspect-overlay',
  template: `
    @if (drawing(); as overlay) {
      <svg [attr.viewBox]="overlay.viewBox" preserveAspectRatio="none" aria-hidden="true">
        @for (path of overlay.paths; track path) {
          <path [attr.d]="path" />
        }
        @for (planet of overlay.planets; track planet) {
          <rect [attr.x]="planet.x" [attr.y]="planet.y" [attr.width]="planet.width"
            [attr.height]="planet.height" rx="4" />
        }
        @for (target of overlay.targets; track target) {
          <circle [attr.cx]="target.x" [attr.cy]="target.y" r="3" />
        }
      </svg>
    }
  `,
  styles: [`
    :host { position: absolute; inset: 0; pointer-events: none; z-index: 2; }
    svg { display: block; width: 100%; height: 100%; overflow: visible; }
    path, rect {
      fill: none;
      stroke: var(--theme-accent);
      stroke-width: 1.5;
      vector-effect: non-scaling-stroke;
    }
    path { stroke-dasharray: 5 4; opacity: .75; }
    circle { fill: var(--theme-accent); }
    @media print { :host { display: none; } }
  `],
  host: { 'data-html2canvas-ignore': 'true' }
})
export class HouseAspectOverlayComponent implements OnChanges, AfterViewInit, OnDestroy {
  @Input({ required: true }) chart!: Element;
  @Input() house: AspectHouse | null = null;
  @Input() planet: { name: string; houses: number[] } | null = null;

  protected readonly drawing = signal<{
    viewBox: string;
    paths: string[];
    planets: AspectHighlight[];
    targets: { x: number; y: number }[];
  } | null>(null);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private resizeObserver?: ResizeObserver;
  private mutationObserver?: MutationObserver;
  private frame?: number;
  private hoveredPlanet: Element | null = null;

  ngAfterViewInit(): void {
    this.chart.addEventListener('pointerover', this.onPlanetPointer);
    this.chart.addEventListener('pointerout', this.onPlanetPointer);
    this.resizeObserver = new ResizeObserver(this.scheduleDrawing);
    this.resizeObserver.observe(this.chart);
    this.mutationObserver = new MutationObserver(this.scheduleDrawing);
    this.mutationObserver.observe(this.chart, { subtree: true, childList: true, characterData: true, attributes: true });
    void this.host.nativeElement.ownerDocument.fonts?.ready.then(() => {
      if (this.resizeObserver) this.scheduleDrawing();
    });
    this.scheduleDrawing();
  }

  ngOnChanges(): void {
    if (this.resizeObserver) this.scheduleDrawing();
  }

  ngOnDestroy(): void {
    this.chart.removeEventListener('pointerover', this.onPlanetPointer);
    this.chart.removeEventListener('pointerout', this.onPlanetPointer);
    this.resizeObserver?.disconnect();
    this.resizeObserver = undefined;
    this.mutationObserver?.disconnect();
    if (this.frame !== undefined) cancelAnimationFrame(this.frame);
  }

  private readonly onPlanetPointer = (event: Event): void => {
    const pointer = event as PointerEvent;
    if (pointer.pointerType === 'touch') return;
    const target = pointer.type === 'pointerout' ? pointer.relatedTarget : pointer.target;
    const planet = target instanceof Element ? target.closest('[data-aspect-planet][role="button"]') : null;
    this.hoveredPlanet = planet && this.chart.contains(planet) ? planet : null;
    this.scheduleDrawing();
  };

  private readonly scheduleDrawing = (): void => {
    if (this.frame !== undefined) return;
    this.frame = requestAnimationFrame(() => {
      this.frame = undefined;
      this.draw();
    });
  };

  private draw(): void {
    if (!this.house && !this.planet && !this.hoveredPlanet) {
      this.drawing.set(null);
      return;
    }

    const bounds = this.host.nativeElement.getBoundingClientRect();
    if (!bounds.width || !bounds.height) {
      this.drawing.set(null);
      return;
    }

    const planetKeys = new Set((this.planet ? [this.planet.name] : normalizeAspectingPlanets(this.house?.aspectedBy))
      .map(name => name.trim().toLowerCase()));
    const houseNumbers = this.planet?.houses ?? (this.house ? [this.house.houseNumber] : []);
    const targets = houseNumbers.flatMap(number => {
      const label = this.chart.querySelector(`[data-aspect-house="${Number(number)}"]`)?.getBoundingClientRect();
      return label?.width && label.height ? [{
        x: label.left - bounds.left + label.width / 2,
        y: Math.min(bounds.height - 4, label.bottom - bounds.top + 4)
      }] : [];
    });
    const paths: string[] = [];
    const planets: AspectHighlight[] = [];
    for (const label of this.chart.querySelectorAll('[data-aspect-planet]')) {
      const key = label.getAttribute('data-aspect-planet')?.trim().toLowerCase();
      if (!key || !planetKeys.has(key)) continue;

      const box = label.getBoundingClientRect();
      if (!box.width || !box.height) continue;
      planetKeys.delete(key);
      const x = box.left - bounds.left - 3;
      const y = box.top - bounds.top - 2;
      const width = box.width + 6;
      const height = box.height + 4;
      planets.push({ x, y, width, height });
      const centerX = x + width / 2;
      const centerY = y + height / 2;

      for (const target of targets) {
        const dx = target.x - centerX;
        const dy = target.y - centerY;
        const edge = Math.min(width / (2 * Math.abs(dx)), height / (2 * Math.abs(dy)));
        if (edge >= 1) continue;

        const controlX = Math.max(0, Math.min(bounds.width, centerX + dx / 2 - dy * 0.18));
        const controlY = Math.max(0, Math.min(bounds.height, centerY + dy / 2 + dx * 0.18));
        paths.push(`M ${centerX + dx * edge} ${centerY + dy * edge} Q ${controlX} ${controlY} ${target.x} ${target.y}`);
      }
    }

    const showTargets = planets.length > 0;
    const hovered = this.hoveredPlanet?.isConnected ? this.hoveredPlanet.getBoundingClientRect() : null;
    if (hovered?.width && hovered.height) {
      const x = hovered.left - bounds.left - 3;
      const y = hovered.top - bounds.top - 2;
      if (!planets.some(planet => planet.x === x && planet.y === y)) {
        planets.push({ x, y, width: hovered.width + 6, height: hovered.height + 4 });
      }
    }

    this.drawing.set(planets.length
      ? { viewBox: `0 0 ${bounds.width} ${bounds.height}`, paths, planets, targets: showTargets ? targets : [] }
      : null);
  }
}
