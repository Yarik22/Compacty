export interface LevelRecord {
  score: number;
  status: string;
  placedCount: number;
  totalItemCount: number;
  elapsedMs: number;
  date: string;
}

export interface ProgressState {
  completed: string[];
  records: Record<string, LevelRecord>;
}

export const PROGRESS_KEY = 'compacty-web-progress-v1';

function emptyProgress(): ProgressState {
  return { completed: [], records: {} };
}

export function loadProgress(): ProgressState {
  try {
    const raw = window.localStorage.getItem(PROGRESS_KEY);
    if (!raw) {
      return emptyProgress();
    }
    const parsed = JSON.parse(raw) as Partial<ProgressState> | null;
    if (!parsed || typeof parsed !== 'object') {
      return emptyProgress();
    }
    const completed = Array.isArray(parsed.completed)
      ? parsed.completed.filter((id): id is string => typeof id === 'string')
      : [];
    const records: Record<string, LevelRecord> = {};
    if (parsed.records && typeof parsed.records === 'object') {
      for (const [levelId, entry] of Object.entries(parsed.records)) {
        if (
          entry &&
          typeof entry === 'object' &&
          typeof entry.score === 'number' &&
          typeof entry.elapsedMs === 'number' &&
          typeof entry.date === 'string'
        ) {
          records[levelId] = entry;
        }
      }
    }
    return { completed: [...new Set(completed)], records };
  } catch {
    return emptyProgress();
  }
}

export function saveProgress(state: ProgressState): void {
  try {
    window.localStorage.setItem(PROGRESS_KEY, JSON.stringify(state));
  } catch {
    // Ignore unavailable storage (private mode / quota).
  }
}

export function isLevelCompleted(state: ProgressState, levelId: string): boolean {
  return state.completed.includes(levelId);
}

export function isLevelUnlocked(
  state: ProgressState,
  levels: ReadonlyArray<{ id: string }>,
  index: number,
): boolean {
  return index === 0 || isLevelCompleted(state, levels[index - 1].id);
}

export function recordLevelResult(
  state: ProgressState,
  levelId: string,
  entry: LevelRecord,
  completed: boolean,
): ProgressState {
  const next: ProgressState = {
    completed: [...state.completed],
    records: { ...state.records },
  };
  if (completed && !next.completed.includes(levelId)) {
    next.completed.push(levelId);
  }
  const previous = next.records[levelId];
  if (!previous || entry.score > previous.score) {
    next.records[levelId] = entry;
  }
  saveProgress(next);
  return next;
}

export function formatLevelRecord(state: ProgressState, levelId: string): string {
  const record = state.records[levelId];
  return record ? `${record.score} очков` : '—';
}
