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
