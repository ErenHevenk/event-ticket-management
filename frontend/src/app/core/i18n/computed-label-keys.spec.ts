import { describe, expect, it } from 'vitest';
import { UserRole } from '../auth/user-role';
import { AttendeeField } from '../../features/events/events.models';
import { CATEGORY_SLUGS } from '../../features/categories/categories.models';
import { TicketStatus } from '../../features/tickets/ticket.models';
import { LANGUAGES } from './languages';
// The eager, all-six-languages assembly - deliberately not what TranslationService itself
// reads (ADR-0023 splits that into one lazy chunk per language), kept here *because* this file
// needs all six synchronously to check every one of them at once. This is the only reason
// translations.ts still exists - if it ever looks unused from the app's own side, this import
// is why deleting it would silently turn every assertion below into a no-op.
import { TRANSLATIONS } from './translations';

/**
 * The rest of the vocabularies whose label keys are built by an expression rather than
 * written out, and so are invisible to any check that reads templates for literal keys.
 *
 * `event-status-labels.spec.ts` beside this one covers `eventStatus.*` and says why that
 * class of bug survives review: `PendingApproval` arrived with the approval gate, its label
 * did not, and the badge rendered the literal string `eventStatus.PendingApproval` in every
 * language because the English fallback was missing too.
 *
 * This is the same guard for the vocabularies that have labels today:
 *
 * - `attendeeField.*` - the six details an organizer can require at registration
 * - `role.*` - shown on the profile screen
 * - `ticketStatus.*` - My tickets and the ticket detail page (#72, #83)
 *
 * They are here rather than folded into that file only because it is somebody else's and
 * works; one spec covering all four would be better and is a rename away, if its author
 * would rather have it that way.
 *
 * **Province names are deliberately not here, and never will be.** A venue's city is
 * one of the 81 (ADR-0210) and a proper noun: İstanbul is İstanbul in all six languages, so
 * there is no `city.*` key to guard and inventing one would mean translating place names. The
 * screens translate everything around them - the field label, the "all cities" option, the
 * refusal - which is where the language actually shows. Same reasoning that has an
 * Admin-typed category printed exactly as typed rather than resolved.
 *
 * The `Record<Union, true>` shape is what keeps each list honest: adding a member to the
 * union without adding it here **fails to compile**, so a list cannot silently fall behind
 * the type it covers. Do not replace them with plain arrays.
 */
describe('labels for keys built by expression', () => {
  const EVERY_ATTENDEE_FIELD: Record<AttendeeField, true> = {
    FirstName: true,
    Surname: true,
    DateOfBirth: true,
    Gender: true,
    Nationality: true,
    IdNumber: true,
  };

  const EVERY_ROLE: Record<UserRole, true> = {
    Admin: true,
    Organizer: true,
    Staff: true,
    Participant: true,
  };

  const EVERY_TICKET_STATUS: Record<TicketStatus, true> = {
    Active: true,
    Cancelled: true,
    CheckedIn: true,
  };

  const vocabularies = [
    { prefix: 'attendeeField', members: Object.keys(EVERY_ATTENDEE_FIELD) },
    { prefix: 'role', members: Object.keys(EVERY_ROLE) },
    // The categories the product ships. Their slugs are the key (ADR-0208), and this is
    // exactly the case the guard was written for: a shipped vocabulary whose label lives in
    // a static file while the row itself lives in the database.
    { prefix: 'category', members: [...CATEGORY_SLUGS] },
    { prefix: 'ticketStatus', members: Object.keys(EVERY_TICKET_STATUS) },
  ];

  for (const { prefix, members } of vocabularies) {
    describe(`${prefix}.*`, () => {
      it.each(LANGUAGES.map((language) => language.code))(
        '%s has a label for every member',
        (code) => {
          const missing = members.filter((member) => !TRANSLATIONS[code][`${prefix}.${member}`]);

          expect(missing, `${code} is missing: ${missing.join(', ')}`).toEqual([]);
        },
      );

      it('never falls through to the raw key', () => {
        // English is the fallback, so a member missing there has nothing behind it and the
        // key itself reaches the screen. That is the failure this guard is named after.
        for (const member of members) {
          const label = TRANSLATIONS.en[`${prefix}.${member}`];

          expect(label, `en is missing ${prefix}.${member}`).toBeTruthy();
          expect(label).not.toContain(`${prefix}.`);
        }
      });
    });
  }
});
