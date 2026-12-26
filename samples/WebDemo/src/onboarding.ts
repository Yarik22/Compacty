export interface OnboardingController {
  showIfNeeded(): void;
  close(): void;
  isOpen(): boolean;
}

interface OnboardingStep {
  icon: string;
  title: string;
  text: string;
}

const ONBOARDING_STORAGE_KEY = 'compacty-web-onboarding-v1';

const STEPS: readonly OnboardingStep[] = [
  {
    icon: '📦',
    title: 'Ставьте коробки на паллету',
    text:
      'Наведите призрак на паллету и нажмите ЛКМ — на телефоне просто коснитесь нужного места. ' +
      'Зелёный призрак можно ставить, жёлтый примагничен к краю, красный — нельзя.',
  },
  {
    icon: '🔄',
    title: 'Поворачивайте коробку',
    text:
      'Клавиша R перебирает разрешённые ориентации по кругу, Shift+R — в обратную сторону. ' +
      'На телефоне для этого есть кнопка «Повернуть» на нижней панели.',
  },
  {
    icon: '🎥',
    title: 'Управляйте камерой',
    text:
      'Перетаскивание вращает камеру, WASD двигает её в ограниченной области, колесо меняет масштаб. ' +
      'На сенсорном экране: короткий тап по коробке ставит её, перетаскивание коробки двигает ' +
      'предмет, перетаскивание вне коробки вращает камеру, два пальца — масштаб и панорама.',
  },
  {
    icon: '↩️',
    title: 'Отмена и удаление',
    text:
      'Ctrl+Z или кнопка «Отменить» убирает последний ход. В песочнице кнопка «Удалить» снимает ' +
      'выбранную коробку, панель «Товары» помогает выбрать следующий тип, а «Новый набор» генерирует новый случайный набор.',
  },
];

function byId<T extends HTMLElement>(id: string): T {
  const element = document.getElementById(id);
  if (!element) {
    throw new Error(`Missing DOM element #${id}`);
  }
  return element as T;
}

function isDismissed(): boolean {
  try {
    return window.localStorage.getItem(ONBOARDING_STORAGE_KEY) === '1';
  } catch {
    return false;
  }
}

export function createOnboarding(onVisibilityChange?: (open: boolean) => void): OnboardingController {
  const overlay = byId<HTMLDivElement>('onboarding-overlay');
  const icon = byId<HTMLDivElement>('onboarding-icon');
  const counter = byId<HTMLDivElement>('onboarding-counter');
  const title = byId<HTMLHeadingElement>('onboarding-title');
  const text = byId<HTMLParagraphElement>('onboarding-text');
  const dots = byId<HTMLDivElement>('onboarding-dots');
  const skipButton = byId<HTMLButtonElement>('onboarding-skip-btn');
  const prevButton = byId<HTMLButtonElement>('onboarding-prev-btn');
  const nextButton = byId<HTMLButtonElement>('onboarding-next-btn');
  const dontShowCheckbox = byId<HTMLInputElement>('onboarding-dont-show');

  let open = false;
  let stepIndex = 0;
  let previousFocus: HTMLElement | null = null;

  function render(): void {
    const step = STEPS[stepIndex];
    icon.textContent = step.icon;
    title.textContent = step.title;
    text.textContent = step.text;
    counter.textContent = `Шаг ${stepIndex + 1} из ${STEPS.length}`;
    prevButton.disabled = stepIndex === 0;
    nextButton.textContent = stepIndex === STEPS.length - 1 ? 'Начать укладку' : 'Далее';
    dots.replaceChildren(
      ...STEPS.map((_, index) => {
        const dot = document.createElement('span');
        dot.className = `onboarding-dot${index === stepIndex ? ' active' : ''}${
          index < stepIndex ? ' done' : ''
        }`;
        return dot;
      }),
    );
  }

  function savePreference(): void {
    try {
      if (dontShowCheckbox.checked) {
        window.localStorage.setItem(ONBOARDING_STORAGE_KEY, '1');
      } else {
        window.localStorage.removeItem(ONBOARDING_STORAGE_KEY);
      }
    } catch {
      // localStorage may be unavailable; the onboarding still works for this session.
    }
  }

  function close(): void {
    if (!open) {
      return;
    }
    savePreference();
    open = false;
    overlay.classList.remove('visible');
    onVisibilityChange?.(false);
    if (previousFocus && previousFocus.isConnected && previousFocus.getClientRects().length > 0) {
      previousFocus.focus();
    } else {
      const fallback =
        document.querySelector<HTMLElement>('.scene-canvas') ??
        document.getElementById('menu-btn');
      fallback?.focus({ preventScroll: true });
    }
  }

  function show(): void {
    if (open || isDismissed()) {
      return;
    }
    open = true;
    stepIndex = 0;
    previousFocus = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    dontShowCheckbox.checked = true;
    render();
    overlay.classList.add('visible');
    onVisibilityChange?.(true);
    window.setTimeout(() => {
      if (open) {
        nextButton.focus();
      }
    }, 0);
  }

  skipButton.addEventListener('click', () => close());
  prevButton.addEventListener('click', () => {
    if (stepIndex > 0) {
      stepIndex -= 1;
      render();
      nextButton.focus();
    }
  });
  nextButton.addEventListener('click', () => {
    if (stepIndex < STEPS.length - 1) {
      stepIndex += 1;
      render();
      nextButton.focus();
    } else {
      close();
    }
  });

  document.addEventListener('keydown', (event) => {
    if (!open) {
      return;
    }
    if (event.key === 'Escape') {
      event.preventDefault();
      event.stopPropagation();
      close();
    } else if (event.key === 'ArrowRight') {
      event.preventDefault();
      event.stopPropagation();
      if (stepIndex < STEPS.length - 1) {
        stepIndex += 1;
        render();
        nextButton.focus();
      }
    } else if (event.key === 'ArrowLeft') {
      event.preventDefault();
      event.stopPropagation();
      if (stepIndex > 0) {
        stepIndex -= 1;
        render();
        nextButton.focus();
      }
    }
  });

  return {
    showIfNeeded: show,
    close,
    isOpen: () => open,
  };
}
