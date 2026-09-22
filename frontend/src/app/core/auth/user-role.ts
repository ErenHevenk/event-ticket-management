/**
 * The roles as the API spells them in the `role` claim and in `[Authorize(Roles = ...)]`.
 * Kept as a union rather than a TypeScript enum so the values are exactly the strings on
 * the wire, with no numeric mapping to get out of step.
 */
export type UserRole = 'Admin' | 'Organizer' | 'Staff' | 'Participant';

export interface CurrentUser {
  id: string;
  name: string;
  email: string;
  role: UserRole;

  /**
   * Mirrors the "isApproved" claim. Meaningful only for `Organizer` - gates whether the
   * account can submit an event for approval yet. Always true for every other role.
   */
  isApproved: boolean;
}
