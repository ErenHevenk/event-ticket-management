import { describe, expect, it } from 'vitest';
import {
  EventStatus,
  allowedTransitions,
  holdsTheVenue,
  isEditable,
  organizerActions,
  overlaps,
} from './events.models';

/**
 * These functions are mirrors of EventRules on the server. They exist so the form can
 * warn while somebody is typing; the API decides for real.
 *
 * A mirror that drifts is worse than no mirror at all - it warns about the wrong thing, or
 * stays quiet about the right one - so they are tested against the same cases as the C#
 * rules they copy. If one of these fails, check EventRules first: the server is right and
 * this file is wrong.
 */
describe('events.models', () => {
  const at = (hour: number) => `2026-10-15T${String(hour).padStart(2, '0')}:00:00Z`;

  describe('overlaps', () => {
    it('reports the same hours as a clash', () => {
      expect(overlaps(at(10), at(14), at(10), at(14))).toBe(true);
    });

    it('reports one event wholly inside another', () => {
      expect(overlaps(at(9), at(18), at(12), at(13))).toBe(true);
    });

    it('reports a partial tail', () => {
      expect(overlaps(at(10), at(14), at(13), at(16))).toBe(true);
    });

    it('leaves back-to-back bookings alone', () => {
      // Half-open, [start, end). A workshop ending at 12:00 and a talk starting at 12:00
      // are how a room is actually used, and the server allows them.
      expect(overlaps(at(10), at(12), at(12), at(14))).toBe(false);
      expect(overlaps(at(12), at(14), at(10), at(12))).toBe(false);
    });

    it('leaves separate hours alone', () => {
      expect(overlaps(at(9), at(11), at(15), at(17))).toBe(false);
    });

    it('does not care which range comes first', () => {
      expect(overlaps(at(10), at(14), at(13), at(16))).toBe(
        overlaps(at(13), at(16), at(10), at(14)),
      );
    });
  });

  describe('holdsTheVenue', () => {
    it.each([
      ['Draft', false],
      ['Cancelled', false],
      // The load-bearing one: submitting is what claims the room (ADR-0206), so a submitted
      // event blocks another for the same hours.
      ['PendingApproval', true],
      ['Published', true],
      ['RegistrationClosed', true],
      ['Completed', true],
    ] as [EventStatus, boolean][])('%s holds the room: %s', (status, expected) => {
      expect(holdsTheVenue(status)).toBe(expected);
    });
  });

  describe('allowedTransitions', () => {
    it('sends a draft for approval, or calls it off', () => {
      // Not straight to Published. Nothing reaches the public without an Admin - ADR-0016.
      expect(allowedTransitions('Draft')).toEqual(['PendingApproval', 'Cancelled']);
    });

    it('never lets a draft go straight to Published', () => {
      expect(allowedTransitions('Draft')).not.toContain('Published');
    });

    it('lets a published event close, complete or cancel', () => {
      expect(allowedTransitions('Published')).toEqual([
        'RegistrationClosed',
        'Completed',
        'Cancelled',
      ]);
    });

    it('offers nothing once an event is over or called off', () => {
      // Terminal. A screen that offered a button here would only earn a 409.
      expect(allowedTransitions('Completed')).toEqual([]);
      expect(allowedTransitions('Cancelled')).toEqual([]);
    });

    it('offers exactly one way back to Draft, and it is a rejected submission', () => {
      // This used to assert that nothing returns to Draft. An Admin sending a submission
      // back is now the one exception, and it is the only one - a published event has been
      // seen by participants and still cannot go back.
      const backToDraft = (
        [
          'Draft',
          'PendingApproval',
          'Published',
          'RegistrationClosed',
          'Completed',
          'Cancelled',
        ] as EventStatus[]
      ).filter((status) => allowedTransitions(status).includes('Draft'));

      expect(backToDraft).toEqual(['PendingApproval']);
    });
  });

  describe('organizerActions', () => {
    it('offers a draft the submission, not the publication', () => {
      expect(organizerActions('Draft')).toEqual(['PendingApproval', 'Cancelled']);
    });

    it('offers a submitted event only the way out', () => {
      // Approving and sending back are an Admin's, on the approvals screen. Drawing them
      // here would offer an organizer two buttons that answer 403.
      expect(organizerActions('PendingApproval')).toEqual(['Cancelled']);
    });

    it('never offers an organizer a move the lifecycle does not allow', () => {
      const statuses = [
        'Draft',
        'PendingApproval',
        'Published',
        'RegistrationClosed',
        'Completed',
        'Cancelled',
      ] as EventStatus[];

      for (const status of statuses) {
        for (const target of organizerActions(status)) {
          expect(allowedTransitions(status)).toContain(target);
        }
      }
    });
  });

  describe('isEditable', () => {
    it.each([
      ['Draft', true],
      // An Admin is reading it in order to decide about it; moving the date underneath them
      // would mean approving something that no longer exists.
      ['PendingApproval', false],
      ['Published', true],
      ['RegistrationClosed', true],
      ['Completed', false],
      ['Cancelled', false],
    ] as [EventStatus, boolean][])('%s is editable: %s', (status, expected) => {
      expect(isEditable(status)).toBe(expected);
    });
  });
});
