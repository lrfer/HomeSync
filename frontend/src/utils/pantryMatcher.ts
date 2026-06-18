import { PantryItem } from '../types';

export function matchPantryItem(parsedName: string, pantryList: PantryItem[]): PantryItem | null {
  if (!parsedName || !pantryList) return null;
  const cleanParsed = parsedName.toLowerCase().trim();

  let match = pantryList.find(p => p.name.toLowerCase().trim() === cleanParsed);
  if (match) return match;

  match = pantryList.find(p => {
    if (!p.matchPatterns) return false;
    return p.matchPatterns.some(pat => {
      const cleanPat = pat.toLowerCase().trim();
      if (!cleanPat) return false;
      return cleanParsed.includes(cleanPat) || cleanPat.includes(cleanParsed);
    });
  });
  if (match) return match;

  match = pantryList.find(p => {
    const cleanPantryName = p.name.toLowerCase().trim();
    return cleanParsed.includes(cleanPantryName) || cleanPantryName.includes(cleanParsed);
  });

  return match;
}
