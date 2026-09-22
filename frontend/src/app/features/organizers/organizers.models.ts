/** Mirrors OrganizerListItemDto. */
export interface OrganizerListItem {
  id: string;
  name: string;
  organizationName: string | null;
  email: string;
  phone: string | null;
  createdDate: string;
  isApproved: boolean;
}
