import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { TranslationService } from '../../../core/i18n/translation.service';
import { DistributionChart } from '../../check-in/check-in.models';
import { DistributionCharts } from './distribution-charts';

const GENDER: DistributionChart = {
  metric: 'Gender',
  title: 'Gender',
  slices: [
    { key: 'Female', label: 'Female', count: 12 },
    { key: 'Male', label: 'Male', count: 8 },
  ],
};

const AGE: DistributionChart = {
  metric: 'Age',
  title: 'Age',
  slices: [{ key: 'Age25to34', label: '25–34', count: 5 }],
};

const NATIONALITY: DistributionChart = {
  metric: 'Nationality',
  title: 'Nationality',
  slices: [{ key: 'Turkiye', label: 'Türkiye', count: 3 }],
};

describe('DistributionCharts', () => {
  let fixture: ComponentFixture<DistributionCharts>;

  const text = (): string => (fixture.nativeElement.textContent ?? '').replace(/\s+/g, ' ');

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection()],
    });
    fixture = TestBed.createComponent(DistributionCharts);
    TestBed.inject(TranslationService).setLanguage('en');
  });

  it('draws nothing when there are no charts', async () => {
    fixture.componentRef.setInput('charts', []);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.dist')).toBeNull();
  });

  it('hides the pager when there is only one chart', async () => {
    fixture.componentRef.setInput('charts', [GENDER]);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(text()).toContain('Gender');
    expect(text()).toContain('Female');
    expect(fixture.nativeElement.querySelector('.dist__arrow')).toBeNull();
  });

  it('pages between charts and wraps', async () => {
    fixture.componentRef.setInput('charts', [GENDER, AGE, NATIONALITY]);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(text()).toContain('Gender');
    expect(text()).toContain('1 / 3');

    fixture.nativeElement.querySelector('[aria-label="Next chart"]').click();
    fixture.detectChanges();
    expect(text()).toContain('Age');
    expect(text()).toContain('25–34');

    fixture.nativeElement.querySelector('[aria-label="Next chart"]').click();
    fixture.nativeElement.querySelector('[aria-label="Next chart"]').click();
    fixture.detectChanges();
    expect(text()).toContain('Gender');
  });

  it('says so when a collected metric has nobody registered', async () => {
    fixture.componentRef.setInput('charts', [{ metric: 'Gender', title: 'Gender', slices: [] }]);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(text()).toContain('Nobody has registered yet.');
    expect(fixture.nativeElement.querySelector('.dist__pie')).toBeNull();
  });

  it('says the numbers are as of this page load', async () => {
    fixture.componentRef.setInput('charts', [GENDER]);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(text()).toContain('As of this page load');
  });

  it('labels the pie from the chosen language, not the English payload', async () => {
    fixture.componentRef.setInput('charts', [GENDER]);
    await TestBed.inject(TranslationService).setLanguage('tr');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(text()).toContain('Cinsiyet');
    expect(text()).toContain('Kadın');
    expect(text()).not.toContain('Gender');
  });
});
