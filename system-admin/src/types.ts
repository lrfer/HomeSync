export interface UserDto {
  id?: string;
  email: string;
  name: string;
  pictureUrl?: string | null;
  familyId?: string | null;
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

export interface SystemLog {
  id?: string;
  level: 'Info' | 'Warning' | 'Error' | 'Fatal';
  source: 'Backend' | 'Frontend-Web' | 'Frontend-Mobile';
  message: string;
  stackTrace?: string;
  requestPath?: string;
  requestMethod?: string;
  userId?: string;
  userEmail?: string;
  userAgent?: string;
  deviceDetails?: string;
  createdAt: string;
}

// Request DTOs
export interface LoginRequest {
  email: string;
  password?: string;
}

export interface RegisterRequest {
  email: string;
  password?: string;
  name?: string;
  familyCode?: string;
}

export interface ForgotPasswordRequest {
  email: string;
}

export interface AuthResponse {
  user: UserDto;
  token: string;
}

// ── Database stats (dashboard) ─────────────────────────────────────────────────
export interface DbStats {
  storageSizeMb: number;
  storageLimitMb: number;
  dataSizeMb: number;
  indexSizeMb: number;
  tablesCount: number;
  recipesCount?: number;
  pantryCount?: number;
  shoppingCount?: number;
  mealPlansCount?: number;
  dietLogsCount?: number;
  userProfilesCount?: number;
  ingredientesBasesCount?: number;
  produtosComerciaisCount?: number;
  logsCount?: number;
  activeConnectionsCount?: number;
  isFallback?: boolean;
}

// ── GitHub Issues (painel de issues) ───────────────────────────────────────────
export interface GithubUser {
  login: string;
  avatar_url: string;
}

export interface GithubLabel {
  name: string;
  color: string;
}

export interface GithubIssue {
  number: number;
  title: string;
  body?: string | null;
  state: 'open' | 'closed';
  state_reason?: string | null;
  labels?: GithubLabel[];
  assignee?: GithubUser | null;
  html_url: string;
  created_at: string;
  comments?: number;
}

export interface GithubTimelineEvent {
  event: string;
  commit_id?: string;
  message?: string;
  actor?: GithubUser;
  created_at: string;
}

export interface GithubComment {
  id: number;
  user?: GithubUser;
  body: string;
  created_at: string;
}
