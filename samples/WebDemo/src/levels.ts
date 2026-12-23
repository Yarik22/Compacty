import type { RequestData } from './types';

export type LevelDifficulty = 'Легко' | 'Средне' | 'Сложно';

export interface LevelDefinition {
  id: string;
  title: string;
  subtitle: string;
  difficulty: LevelDifficulty;
  palletIds: string[];
  /** Item types included in the level; all copies from the base request are kept in base order. */
  typeIds: string[];
}

export interface LevelStats {
  itemCount: number;
  typeCount: number;
  palletCount: number;
}

const FIRST_TWELVE_TYPES = [
  'zabka-tray',
  'szamamm',
  'tomcio-cezar',
  'tomcio-bagietka',
  'foodini',
  'foodini-750',
  'wycisk',
  'dobra-karma',
  'good-mood',
  'good-mood-bubbly',
  'good-mood-wafel',
  'szamamm-pierogi',
];

const ALL_TYPES = [
  ...FIRST_TWELVE_TYPES,
  'water-pack',
  'milk-pack',
  'juice-pack',
  'beer-pack',
  'chips-box',
  'coffee-pack',
  'tea-pack',
  'sugar-pack',
  'flour-pack',
  'canned-pack',
  'detergent-pack',
  'paper-towels',
  'pet-food-pack',
];

export const LEVELS: LevelDefinition[] = [
  {
    id: 'warmup',
    title: 'Разминка',
    subtitle: 'Лёгкие коробки на одной палете',
    difficulty: 'Легко',
    palletIds: ['pallet-a'],
    typeIds: ['zabka-tray', 'tomcio-cezar', 'good-mood-wafel'],
  },
  {
    id: 'storefront',
    title: 'Витрина',
    subtitle: 'Заказ для торгового зала',
    difficulty: 'Легко',
    palletIds: ['pallet-a'],
    typeIds: [
      'zabka-tray',
      'tomcio-cezar',
      'tomcio-bagietka',
      'dobra-karma',
      'good-mood',
      'good-mood-bubbly',
      'good-mood-wafel',
      'szamamm-pierogi',
    ],
  },
  {
    id: 'urgent',
    title: 'Срочный заказ',
    subtitle: 'Две палеты и 24 товара',
    difficulty: 'Средне',
    palletIds: ['pallet-a', 'pallet-b'],
    typeIds: FIRST_TWELVE_TYPES,
  },
  {
    id: 'night',
    title: 'Ночная поставка',
    subtitle: 'Напитки, снеки и бакалея',
    difficulty: 'Сложно',
    palletIds: ['pallet-a', 'pallet-b'],
    typeIds: [
      ...FIRST_TWELVE_TYPES,
      'water-pack',
      'milk-pack',
      'juice-pack',
      'beer-pack',
      'chips-box',
      'coffee-pack',
    ],
  },
  {
    id: 'full',
    title: 'Полная смена',
    subtitle: '50 товаров на двух палетах',
    difficulty: 'Сложно',
    palletIds: ['pallet-a', 'pallet-b'],
    typeIds: ALL_TYPES,
  },
];

export function buildLevelRequest(base: RequestData, level: LevelDefinition): RequestData {
  const palletIds = new Set(level.palletIds);
  const typeIds = new Set(level.typeIds);
  return {
    pallets: base.pallets.filter((pallet) => palletIds.has(pallet.id)).map((pallet) => ({ ...pallet })),
    // Keep the full type list so type colors stay stable across levels and the menu.
    itemTypes: base.itemTypes.map((type) => ({
      ...type,
      size: { ...type.size },
      ...(type.allowedOrientations ? { allowedOrientations: [...type.allowedOrientations] } : {}),
      ...(type.tags ? { tags: [...type.tags] } : {}),
    })),
    // Base items are grouped by type (duplicates consecutive), so filtering preserves that order.
    items: base.items
      .filter((item) => typeIds.has(item.typeId))
      .map((item) => ({
        ...item,
        ...(item.allowedOrientations ? { allowedOrientations: [...item.allowedOrientations] } : {}),
        ...(item.extraTags ? { extraTags: [...item.extraTags] } : {}),
      })),
    settings: {
      support: { ...base.settings.support },
      boundaries: { ...base.settings.boundaries },
      gates: { ...base.settings.gates },
      chunk: { ...base.settings.chunk },
    },
  };
}

export function levelStats(base: RequestData, level: LevelDefinition): LevelStats {
  const typeIds = new Set(level.typeIds);
  return {
    itemCount: base.items.filter((item) => typeIds.has(item.typeId)).length,
    typeCount: level.typeIds.length,
    palletCount: level.palletIds.length,
  };
}
