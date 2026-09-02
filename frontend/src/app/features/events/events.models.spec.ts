import { describe, expect, it } from 'vitest';
import {
  EventStatus,
  allowedTransitions,
  holdsTheVenue,
  isEditable,
  overlaps,
} from './events.models';

/**
 * These four functions are mirrors of EventRules on the server. They exist so the form can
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
      ['Published', true],
      ['RegistrationClosed', true],
      ['Completed', true],
    ] as [EventStatus, boolean][])('%s holds the room: %s', (status, expected) => {
      expect(holdsTheVenue(status)).toBe(expected);
    });
  });

  describe('allowedTransitions', () => {
    it('lets a draft be published or called off', () => {
      expect(allowedTransitions('Draft')).toEqual(['Published', 'Cancelled']);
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

    it('never offers a way back to Draft', () => {
      const everyTarget = (
        ['Draft', 'Published', 'RegistrationClosed', 'Completed', 'Cancelled'] as EventStatus[]
      ).flatMap((status) => allowedTransitions(status));

      expect(everyTarget).not.toContain('Draft');
    });
  });

  describe('isEditable', () => {
    it.each([
      ['Draft', true],
      ['Published', true],
      ['RegistrationClosed', true],
      ['Completed', false],
      ['Cancelled', false],
    ] as [EventStatus, boolean][])('%s is editable: %s', (status, expected) => {
      expect(isEditable(status)).toBe(expected);
    });
  });
});
