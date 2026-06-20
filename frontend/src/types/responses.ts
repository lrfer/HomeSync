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
}
export type ShoppingItem = ShoppingItemDto;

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

export interface MealPlanDto {
  id?: string;
  weekStartDate: string;
  entries: MealPlanEntryDto[];
  profileId?: string;
  monday?: any;
  tuesday?: any;
  wednesday?: any;
  thursday?: any;
  friday?: any;
  saturday?: any;
  sunday?: any;
  [key: string]: any;
}
export type MealPlan = MealPlanDto;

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
