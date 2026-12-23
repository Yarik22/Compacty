import type { RequestData } from './types';

export type LevelDifficulty = 'Легко' | 'Средне' | 'Сложно' | 'Эксперт';

export interface LevelProduct {
  typeId: string;
  /** Number of identical items; copies are emitted consecutively (duplicates in a row). */
  count: number;
}

export interface LevelDefinition {
  id: string;
  title: string;
  subtitle: string;
  difficulty: LevelDifficulty;
  palletIds: string[];
  /** Ordered picking sequence by departments; repeated products stay next to each other. */
  products: LevelProduct[];
}

export interface LevelStats {
  itemCount: number;
  typeCount: number;
  palletCount: number;
}

function products(entries: Array<[typeId: string, count: number]>): LevelProduct[] {
  return entries.map(([typeId, count]) => ({ typeId, count }));
}

export const LEVELS: LevelDefinition[] = [
  {
    id: 'bakery',
    title: 'Хлебный отдел',
    subtitle: 'Свежая выпечка: 10 товаров на одной палете',
    difficulty: 'Легко',
    palletIds: ['pallet-a'],
    products: products([
      ['bread-classic', 2],
      ['bread-toast', 1],
      ['bread-rye', 1],
      ['bread-rolls', 1],
      ['baguette-wheat', 1],
      ['croissant-box', 1],
      ['pita-pack', 1],
      ['tomcio-cezar', 1],
      ['tomcio-bagietka', 1],
    ]),
  },
  {
    id: 'dairy',
    title: 'Молочный отдел',
    subtitle: 'Молоко, сыры и йогурты: 16 товаров на одной палете',
    difficulty: 'Легко',
    palletIds: ['pallet-a'],
    products: products([
      ['milk-pack', 3],
      ['kefir-pack', 2],
      ['yogurt-pack', 2],
      ['cheese-pack', 2],
      ['butter-pack', 1],
      ['cottage-cheese', 1],
      ['sour-cream', 1],
      ['milk-small', 2],
      ['butter-small', 2],
    ]),
  },
  {
    id: 'drinks',
    title: 'Отдел напитков',
    subtitle: 'Вода, соки и газировка: 24 товара на одной палете',
    difficulty: 'Средне',
    palletIds: ['pallet-a'],
    products: products([
      ['water-pack', 4],
      ['sparkling-water', 2],
      ['cola-pack', 3],
      ['foodini', 2],
      ['foodini-750', 2],
      ['wycisk', 2],
      ['juice-pack', 3],
      ['energy-small', 2],
      ['mineral-water-small', 2],
      ['juice-small', 2],
    ]),
  },
  {
    id: 'beer-snacks',
    title: 'Пиво и снеки',
    subtitle: 'Пивные ящики и закуски: 32 товара на одной палете',
    difficulty: 'Средне',
    palletIds: ['pallet-a'],
    products: products([
      ['beer-pack', 5],
      ['beer-bottle-pack', 4],
      ['beer-light-pack', 4],
      ['beer-small', 4],
      ['chips-box', 4],
      ['chips-small', 4],
      ['nuts-small', 4],
      ['crackers-small', 3],
    ]),
  },
  {
    id: 'grocery',
    title: 'Бакалея',
    subtitle: 'Крупы, консервы и масла: 44 товара на двух палетах',
    difficulty: 'Средне',
    palletIds: ['pallet-a', 'pallet-b'],
    products: products([
      ['sugar-pack', 5],
      ['flour-pack', 4],
      ['coffee-pack', 4],
      ['tea-pack', 4],
      ['canned-pack', 4],
      ['pasta-pack', 4],
      ['rice-pack', 4],
      ['oil-pack', 3],
      ['oats-pack', 4],
      ['spice-small', 3],
      ['tea-small', 3],
      ['bouillon-small', 2],
    ]),
  },
  {
    id: 'confectionery',
    title: 'Кондитерский отдел',
    subtitle: 'Сладости и выпечка к чаю: 60 товаров на двух палетах',
    difficulty: 'Сложно',
    palletIds: ['pallet-a', 'pallet-b'],
    products: products([
      ['good-mood', 6],
      ['good-mood-bubbly', 6],
      ['good-mood-wafel', 6],
      ['cookies-small', 6],
      ['wafer-small', 6],
      ['marshmallow-pack', 6],
      ['halva-pack', 6],
      ['candy-small', 6],
      ['lollipop-small', 6],
      ['chocolate-small', 6],
    ]),
  },
  {
    id: 'household',
    title: 'Бытовая химия',
    subtitle: 'Химия и гигиена: 80 товаров на двух палетах',
    difficulty: 'Сложно',
    palletIds: ['pallet-a', 'pallet-b'],
    products: products([
      ['detergent-pack', 10],
      ['paper-towels', 6],
      ['toilet-paper', 6],
      ['dish-soap', 10],
      ['sponges-small', 16],
      ['soap-small', 16],
      ['toothpaste-small', 16],
    ]),
  },
  {
    id: 'evening',
    title: 'Вечерний заказ',
    subtitle: 'Готовая еда, молочка и выпечка: 108 товаров на двух палетах',
    difficulty: 'Сложно',
    palletIds: ['pallet-a', 'pallet-b'],
    products: products([
      ['zabka-tray', 10],
      ['dobra-karma', 6],
      ['szamamm-pierogi', 8],
      ['pet-food-pack', 6],
      ['szamamm', 4],
      ['milk-small', 12],
      ['butter-small', 12],
      ['yogurt-pack', 10],
      ['cheese-pack', 8],
      ['bread-rolls', 8],
      ['croissant-box', 8],
      ['cookies-small', 8],
      ['chocolate-small', 8],
    ]),
  },
  {
    id: 'central-warehouse',
    title: 'Центральный склад',
    subtitle: 'Все отделы и 150 товаров на двух палетах',
    difficulty: 'Эксперт',
    palletIds: ['pallet-a', 'pallet-b'],
    products: products([
      ['bread-classic', 1],
      ['milk-pack', 1],
      ['milk-small', 8],
      ['butter-small', 8],
      ['water-pack', 1],
      ['cola-pack', 1],
      ['energy-small', 8],
      ['mineral-water-small', 6],
      ['juice-small', 8],
      ['beer-pack', 1],
      ['beer-small', 8],
      ['chips-box', 1],
      ['chips-small', 8],
      ['nuts-small', 8],
      ['crackers-small', 8],
      ['sugar-pack', 1],
      ['coffee-pack', 1],
      ['spice-small', 6],
      ['tea-small', 6],
      ['bouillon-small', 6],
      ['good-mood', 1],
      ['cookies-small', 6],
      ['wafer-small', 6],
      ['candy-small', 6],
      ['lollipop-small', 6],
      ['chocolate-small', 6],
      ['detergent-pack', 1],
      ['dish-soap', 1],
      ['sponges-small', 6],
      ['soap-small', 6],
      ['toothpaste-small', 6],
      ['zabka-tray', 1],
      ['dobra-karma', 1],
      ['pet-food-pack', 1],
    ]),
  },
];

export function buildLevelRequest(base: RequestData, level: LevelDefinition): RequestData {
  const palletIds = new Set(level.palletIds);
  const items = level.products.flatMap(({ typeId, count }) =>
    Array.from({ length: count }, (_, index) => ({
      id: `${typeId}-${String(index + 1).padStart(2, '0')}`,
      typeId,
    })),
  );
  return {
    pallets: base.pallets.filter((pallet) => palletIds.has(pallet.id)).map((pallet) => ({ ...pallet })),
    // Keep the full type list so type colors stay stable across levels and the menu.
    itemTypes: base.itemTypes.map((type) => ({
      ...type,
      size: { ...type.size },
      ...(type.allowedOrientations ? { allowedOrientations: [...type.allowedOrientations] } : {}),
      ...(type.tags ? { tags: [...type.tags] } : {}),
    })),
    items,
    settings: {
      support: { ...base.settings.support },
      boundaries: { ...base.settings.boundaries },
      gates: { ...base.settings.gates },
      chunk: { ...base.settings.chunk },
    },
  };
}

export function levelStats(base: RequestData, level: LevelDefinition): LevelStats {
  const knownTypes = new Set(base.itemTypes.map((type) => type.id));
  const products = level.products.filter((product) => knownTypes.has(product.typeId));
  return {
    itemCount: products.reduce((sum, product) => sum + product.count, 0),
    typeCount: products.length,
    palletCount: level.palletIds.length,
  };
}
