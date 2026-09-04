import { ComponentFixture, TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { EventStatus } from '../events.models';
import { EventStatusBadge } from './event-status-badge';

describe('EventStatusBadge', () => {
  let fixture: ComponentFixture<EventStatusBadge>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [EventStatusBadge] }).compileComponents();

    fixture = TestBed.createComponent(EventStatusBadge);
  });

  function render(status: EventStatus): HTMLElement {
    fixture.componentRef.setInput('status', status);
    fixture.detectChanges();

    return fixture.nativeElement.querySelector('.badge') as HTMLElement;
  }

  it.each([
    ['Draft', 'Draft'],
    ['PendingApproval', 'Pending approval'],
    ['Published', 'Published'],
    ['Completed', 'Completed'],
    ['Cancelled', 'Cancelled'],
  ] as [EventStatus, string][])('shows %s as "%s"', (status, expected) => {
    expect(render(status).textContent?.trim()).toBe(expected);
  });

  it('splits RegistrationClosed into words', () => {
    // "RegistrationClosed" is the wire value, not something to put in front of a person.
    expect(render('RegistrationClosed').textContent?.trim()).toBe('Registration Closed');
  });

  it.each([
    ['Draft', 'badge--draft'],
    ['RegistrationClosed', 'badge--registrationclosed'],
    ['Cancelled', 'badge--cancelled'],
  ] as [EventStatus, string][])('gives %s the class %s', (status, expected) => {
    expect(render(status).classList).toContain(expected);
  });
});
