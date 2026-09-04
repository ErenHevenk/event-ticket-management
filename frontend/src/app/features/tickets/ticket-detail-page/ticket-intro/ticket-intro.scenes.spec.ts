import { describe, expect, it } from 'vitest';
import { sceneFor } from './ticket-intro.scenes';

describe('sceneFor', () => {
  it.each([
    ['Music', 'music'],
    ['Live Music', 'music'],
    ['music', 'music'],
    ['Theatre', 'theatre'],
    ['Theater', 'theatre'],
    ['Drama Club', 'theatre'],
    ['Sports', 'sports'],
    ['Esports', 'sports'],
    ['Business', 'business'],
    ['Finance', 'business'],
    ['Conference', 'business'],
    ['Software', 'software'],
    ['Tech Talks', 'software'],
    ['Developer Meetup', 'software'],
  ] as const)('matches "%s" to the %s scene', (categoryName, expectedSceneId) => {
    expect(sceneFor(categoryName).id).toBe(expectedSceneId);
  });

  it('falls back to celebration for a category nothing else matches', () => {
    expect(sceneFor('Cooking').id).toBe('celebration');
  });

  it('ignores surrounding whitespace', () => {
    expect(sceneFor('  Music  ').id).toBe('music');
  });

  it('gives every scene its own caption', () => {
    const captions = new Set(
      ['Music', 'Theatre', 'Sports', 'Business', 'Software', 'Cooking'].map(
        (name) => sceneFor(name).caption,
      ),
    );

    expect(captions.size).toBe(6);
  });
});
