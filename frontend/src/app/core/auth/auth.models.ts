import { UserRole } from './user-role';

export interface RegisterRequest {
  name: string;
  email: string;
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
}

export interface UpdateProfileRequest {
  name: string;
  email: string;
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
