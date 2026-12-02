export function normalizeAspectingPlanets(value: unknown): string[] {
  const entries = Array.isArray(value) ? value : typeof value === 'string' ? value.split(',') : [];
  return entries.map(entry => String(entry).trim()).filter(Boolean);
}
