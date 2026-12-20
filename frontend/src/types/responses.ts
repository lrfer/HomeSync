export interface MacrosDto {
  calories: number;
  carbs: number;
  proteins?: number;
  fats?: number;
  fiber?: number;
  sodium?: number;
}
export type Macros = MacrosDto;

export interface UserDto {
  id?: string;
  email: string;
  name: string;
  pictureUrl?: string;
  familyId?: string;
  role: 'SystemAdmin' | 'FamilyAdmin' | 'Member';
  allowedTabs: string[];
  createdAt?: string;
}
export type User = UserDto;

export interface FamilyDto {
  id?: string;
  name: string;
  familyCode: string;
  creatorUserId: string;
  createdAt?: string;
}
export type Family = FamilyDto;

export interface PantryItemDto {
  id?: string;
  name: string;
  quantity: number;
  unit: string;
  price?: number | null;
  expirationDate?: string | null;
  barcode?: string;
  matchPatterns?: string[];
  type?: 'Food' | 'Hygiene' | 'Cleaning' | 'Others';
  macrosPer100?: MacrosDto | null;
  isGenericMacros?: boolean;
  profileId?: string;
  updatedAt?: string;

}
export type PantryItem = PantryItemDto;

export interface ShoppingItemDto {
  id?: string;
  name: string;
  quantity: number;
  unit: string;
  price?: number | null;
  isChecked: boolean;
  tags: string[];
  profileId?: string;
  listName: string;
  checkedAt?: string | null;
  createdAt?: string;
  /** Caminho único do item na árvore de tags — a subtag, ou a principal se não houver subtag. */
  tagId?: string | null;
  /** Só de ENTRADA: caminho digitado ("mercado/carne"). O backend resolve em `tagId`. */
  tagPath?: string;
}
export type ShoppingItem = ShoppingItemDto;

/** Tag de 2 níveis: principal (`parentId` nulo) → subtag. Em compras, a principal É a lista. */
export interface TagDto {
  id: string;
  name: string;
  parentId?: string | null;
  scope: string;
  usageFrequency: number;
  /** Itens ativos na tag; numa principal já soma o ramo inteiro. */
  itemCount: number;
  children: TagDto[];
}
export type Tag = TagDto;

/** Uma compra concluída. Sobrevive à finalização — o histórico não mora mais nos itens. */
export interface PurchaseRecord {
  id?: string;
  purchasedAt: string;
  scopeTagId?: string | null;
  scopeName?: string | null;
  finishedByUserId?: string | null;
  finishedByUserName?: string | null;
  totalSpent: number;
  items: PurchaseRecordItem[];
}

export interface PurchaseRecordItem {
  name: string;
  quantity: number;
  unit: string;
  price?: number | null;
  /** Falso = comprado fora da lista. */
  wasPlanned: boolean;
  sourceShoppingItemId?: string | null;
}

/** Linha de uma compra registrada fora da lista (POST /shopping/purchases). */
export interface RecordPurchaseItem {
  name: string;
  quantity: number;
  unit: string;
  price?: number | null;
  pantryType?: 'Food' | 'Hygiene' | 'Cleaning' | 'Others' | null;
}

export interface RecordPurchasePayload {
  scopeTagId?: string | null;
  /** ISO. Nulo = agora. */
  purchasedAt?: string | null;
  source?: 'receipt' | 'manual';
  items: RecordPurchaseItem[];
}

export interface ReplacePurchaseItem extends RecordPurchaseItem {
  wasPlanned?: boolean;
  sourceShoppingItemId?: string | null;
}

export interface ReplacePurchaseItemsPayload {
  items: ReplacePurchaseItem[];
}

export interface ExpensesResponse {
  totalSpent: number;
  /** Parcela gasta com itens fora da lista. */
  unplannedSpent: number;
  records: PurchaseRecord[];
}

/** Detalhe do evento realtime `ShoppingUpdated`. */
export interface ShoppingChangeNotification {
  action: 'created' | 'updated' | 'deleted' | 'cleared' | 'finished' | 'tags';
  itemId?: string | null;
  userId?: string | null;
  userName?: string | null;
  scopeTagId?: string | null;
}

export interface AlternativeIngredientDto {
  name: string;
  quantity: number;
  unit: string;
  macrosPer100?: MacrosDto | null;
}
export type AlternativeIngredient = AlternativeIngredientDto;

export interface IngredientDto {
  name: string;
  quantity: number;
  unit: string;
  macrosPer100?: MacrosDto | null;
  alternatives?: AlternativeIngredientDto[];

}
export type Ingredient = IngredientDto;

export interface RecipeDto {
  id?: string;
  title: string;
  description: string;
  category?: string;
  tags: string[];
  ingredients: IngredientDto[];
  macros?: MacrosDto | null;
  steps?: string[];
  stepTimers?: (number | null)[];
  prepTime?: number;
  servings: number;
  imageUrl?: string;
  profileId?: string;

  // Scoring fields (populated by GET /recipes/available)
  matchPercentage?: number;
  urgencyScore?: number;
}
export type Recipe = RecipeDto;

export interface DietEntryDto {
  entryType?: string;
  recipeId?: string | null;
  title: string;
  quantity: number;
  unit: string;
  macros: MacrosDto;
  time: string;
}
export type DietEntry = DietEntryDto;

export interface DietLogDto {
  id?: string;
  profileId: string;
  date: string;
  entries: DietEntryDto[];
  calorieGoal?: number | null;
  proteinGoal?: number | null;
  carbGoal?: number | null;
  fatGoal?: number | null;

}
export type DietLog = DietLogDto;

export interface MealPlanEntryDto {
  dayOfWeek: number;
  mealType: string;
  recipeId?: string;
  recipeTitle: string;
  servings: number;
}
export type MealPlanEntry = MealPlanEntryDto;

// R19-C4: campos monday..sunday + index signature eram código morto sem consumidor —
// o quadro semanal deriva os dias de `entries[].dayOfWeek`.
export interface MealPlanDto {
  id?: string;
  weekStartDate: string;
  entries: MealPlanEntryDto[];
  profileId?: string;
}
export type MealPlan = MealPlanDto;

// Divisões de treino (espelham WorkoutSplitDto do backend).
export type WorkoutSetType = 'normal' | 'warmup' | 'dropset' | 'failure';

export interface WorkoutSetDto {
  type: WorkoutSetType;
  reps?: number | null;
  repRangeStart?: number | null;
  repRangeEnd?: number | null;
  weightKg?: number | null;
  durationSeconds?: number | null;
  distanceMeters?: number | null;
}
export type WorkoutSet = WorkoutSetDto;

export interface RoutineExerciseDto {
  name: string;
  muscleGroup: string;
  restSeconds?: number | null;
  notes?: string | null;
  supersetId?: number | null;
  sets: WorkoutSetDto[];
}
export type RoutineExercise = RoutineExerciseDto;

export interface WorkoutRoutineDto {
  /** Vazio numa rotina nova: o servidor gera. */
  id?: string | null;
  title: string;
  notes?: string | null;
  exercises: RoutineExerciseDto[];
}
export type WorkoutRoutine = WorkoutRoutineDto;

export interface WorkoutSplitDto {
  id?: string;
  title: string;
  notes?: string | null;
  /** Somente leitura: a ordem muda por workoutsApi.reorder. */
  position?: number;
  routines: WorkoutRoutineDto[];
  createdAt?: string;
  updatedAt?: string;
}
export type WorkoutSplit = WorkoutSplitDto;

// Item da lista de compras inteligente do planejador semanal
// (espelha ShoppingListPredictionDto do backend).
export interface PlannerShoppingItem {
  name: string;
  needed: number;
  required: number;
  inStock: number;
  unit: string;
  estimatedCost: number;
}

export interface FamilyAuditLogDto {
  id: string;
  userId: string;
  userName: string;
  action: string;
  createdAt: string;
}
export type FamilyAuditLog = FamilyAuditLogDto;

export interface AuthResponse {
  user: UserDto;
  token: string;
}

// --- OCR (R19-C4: antes Promise<any> nas APIs) ---

/// Item retornado pelo POST /shopping/parse-receipt-ocr (já sanitizado no backend).
export interface NfceOcrItem {
  name: string;
  quantity: number;
  unit: string;
  price: number;
  tags: string[];
  requiresManualReview?: boolean;
}

export interface NfceOcrResult {
  success: boolean;
  total: number;
  items: NfceOcrItem[];
}

/// Resposta do POST /pantry/parse-product-ocr.
export interface ProductOcrData {
  name: string;
  barcode?: string | null;
  unit: string;
  matchPatterns?: string[];
  portionSize?: number;
  macros?: { calories: number; carbs: number; protein: number; fat: number } | null;
}

export interface ProductOcrResult {
  success: boolean;
  data: ProductOcrData;
}

/// Resposta do GET /pantry/lookup-nutrition (hierarquia local → global → OFF → genérico).
export interface NutritionLookupResult {
  name?: string;
  calories?: number;
  carbs?: number;
  proteins?: number;
  fats?: number;
  isGeneric?: boolean;
  source?: string;
}

/// Perfil de usuário/grupo (espelha UserProfile do backend).
export interface UserProfileDto {
  id?: string;
  name: string;
  avatarUrl?: string | null;
  ownerId?: string | null;
  createdAt?: string;
}
export type UserProfile = UserProfileDto;
