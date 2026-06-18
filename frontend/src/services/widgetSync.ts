import { ShoppingItem } from '../types';

async function getCapacitorPreferences(): Promise<{ set: (opts: { key: string; value: string }) => Promise<void> } | null> {
  try {
    const { Preferences } = await import('@capacitor/preferences');
    return Preferences;
  } catch {
    return null;
  }
}

export async function syncShoppingWidgetData(items: ShoppingItem[]): Promise<void> {
  const prefs = await getCapacitorPreferences();
  if (!prefs) return;

  const pending = items.filter(i => !i.isChecked).slice(0, 5);
  const payload = pending.map(i => ({
    name: i.name,
    quantity: i.quantity,
    unit: i.unit,
  }));

  await prefs.set({
    key: 'widget_shopping_items',
    value: JSON.stringify(payload),
  });
}
