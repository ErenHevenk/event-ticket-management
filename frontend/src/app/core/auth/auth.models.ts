import { UserRole } from './user-role';

/** Matches EventTicket.Domain.Enums.Gender. */
export type Gender = 'Female' | 'Male' | 'PreferNotToSay';

/**
 * Matches EventTicket.Domain.Enums.Nationality - one per language the product ships in,
 * plus a catch-all, not an exhaustive country list. Named to match the dashboard's own
 * `dashboard.slice.*` keys (#79) rather than inventing a second vocabulary for the same idea.
 */
export type Nationality =
  | 'UnitedKingdom'
  | 'Turkiye'
  | 'Deutschland'
  | 'Russia'
  | 'Italia'
  | 'France'
  | 'Other';

export interface RegisterRequest {
  name: string;
  email: string;
  password: string;
}

export interface RegisterOrganizerRequest {
  name: string;
  organizationName: string;
  email: string;
  phone: string;
  password: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}

/** Matches EventTicket.Application.Features.Auth.Dtos.AuthResultDto. */
export interface AuthResult {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
}

/** Matches EventTicket.Application.Features.Auth.Dtos.CurrentUserDto - GET/PUT /api/auth/me. */
export interface CurrentUserProfile {
  id: string;
  name: string;
  email: string;
  role: UserRole;
  createdDate: string;
  dateOfBirth: string | null;
  gender: Gender | null;
  nationality: Nationality | null;
  /** The last four digits only, prefixed for display - never the number in full. */
  nationalIdNumberMasked: string | null;
  /** #76's gate: registration is refused until this is true. */
  isProfileComplete: boolean;
  /** Set only for an Organizer, from organizer self-registration. */
  organizationName: string | null;
  /** Set only for an Organizer, from organizer self-registration. */
  phone: string | null;
  /** Meaningful only for an Organizer - see CurrentUser.isApproved. */
  isApproved: boolean;
}

export interface UpdateProfileRequest {
  name: string;
  email: string;
  dateOfBirth: string | null;
  gender: Gender | null;
  nationality: Nationality | null;
  /** Blank or omitted leaves the stored value unchanged - see CurrentUserProfile's own field. */
  nationalIdNumber: string | null;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}

export interface ForgotPasswordRequest {
  email: string;
}

export interface ResetPasswordRequest {
  token: string;
  newPassword: string;
}
