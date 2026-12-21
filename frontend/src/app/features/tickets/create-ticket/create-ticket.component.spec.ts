import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { CreateTicketComponent } from './create-ticket.component';

describe('CreateTicketComponent', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      imports: [CreateTicketComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });
  });

  afterEach(() => {
    TestBed.inject(HttpTestingController).verify();
    sessionStorage.clear();
  });

  it('restores and clears a ticket draft through refresh lifecycle', () => {
    sessionStorage.setItem(
      'helpdesk.ticket-create-draft',
      JSON.stringify({
        title: 'Restored draft title',
        description: 'Restored draft description',
        category: 'Software',
        priority: 'High'
      })
    );

    const fixture = TestBed.createComponent(CreateTicketComponent);
    fixture.detectChanges();

    const title = fixture.nativeElement.querySelector('#title') as HTMLInputElement;
    const description = fixture.nativeElement.querySelector('#description') as HTMLTextAreaElement;
    const category = fixture.nativeElement.querySelector('#category') as HTMLSelectElement;
    const priority = fixture.nativeElement.querySelector('#priority') as HTMLSelectElement;

    expect(title.value).toBe('Restored draft title');
    expect(description.value).toBe('Restored draft description');
    expect(category.value).toBe('Software');
    expect(priority.value).toBe('High');

    title.value = 'Updated draft title';
    title.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(JSON.parse(sessionStorage.getItem('helpdesk.ticket-create-draft') ?? '{}').title)
      .toBe('Updated draft title');
  });

  it('selects the category passed from the dashboard support category link', () => {
    TestBed.overrideProvider(ActivatedRoute, {
      useValue: {
        queryParamMap: of(convertToParamMap({ category: 'Network' }))
      }
    });

    const fixture = TestBed.createComponent(CreateTicketComponent);
    fixture.detectChanges();

    const category = fixture.nativeElement.querySelector('#category') as HTMLSelectElement;
    expect(category.value).toBe('Network');
  });

  it('shows actionable copy and preserves form values after an interrupted request', () => {
    const fixture = TestBed.createComponent(CreateTicketComponent);
    fixture.detectChanges();

    const title = fixture.nativeElement.querySelector('#title') as HTMLInputElement;
    const description = fixture.nativeElement.querySelector('#description') as HTMLTextAreaElement;
    const category = fixture.nativeElement.querySelector('#category') as HTMLSelectElement;

    title.value = 'Interrupted submission';
    title.dispatchEvent(new Event('input'));
    description.value = 'This draft remains after a network interruption.';
    description.dispatchEvent(new Event('input'));
    category.value = 'Network';
    category.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    fixture.nativeElement.querySelector('form').dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    const request = TestBed.inject(HttpTestingController).expectOne(`${environment.apiBaseUrl}/tickets`);
    request.error(new ProgressEvent('error'), { status: 0, statusText: 'Unknown Error' });
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Connection interrupted');
    expect(title.value).toBe('Interrupted submission');
    expect(description.value).toBe('This draft remains after a network interruption.');
  });
});
