import { TestBed } from '@angular/core/testing';
import { PaginationComponent } from './pagination.component';

describe('PaginationComponent', () => {
  it('renders summary, page indicator, and emits page/pageSize changes', () => {
    const fixture = TestBed.createComponent(PaginationComponent);
    fixture.componentRef.setInput('page', 2);
    fixture.componentRef.setInput('pageSize', 10);
    fixture.componentRef.setInput('totalCount', 27);
    fixture.componentRef.setInput('itemLabel', 'user(s)');
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    expect(host.querySelector('.page-summary')?.textContent?.trim()).toBe(
      'Showing 11–20 of 27 user(s)'
    );
    expect(host.querySelector('.page-indicator')?.textContent?.trim()).toBe('Page 2 of 3');

    const emittedPages: number[] = [];
    const emittedSizes: number[] = [];
    fixture.componentInstance.pageChange.subscribe((p) => emittedPages.push(p));
    fixture.componentInstance.pageSizeChange.subscribe((s) => emittedSizes.push(s));

    const buttons = Array.from(host.querySelectorAll('button'));
    const prevBtn = buttons.find((b) => b.textContent?.trim() === 'Previous')!;
    const nextBtn = buttons.find((b) => b.textContent?.trim() === 'Next')!;
    expect(prevBtn.disabled).toBe(false);
    expect(nextBtn.disabled).toBe(false);

    prevBtn.click();
    nextBtn.click();
    expect(emittedPages).toEqual([1, 3]);

    const select = host.querySelector('select')!;
    select.value = '1: 20';
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(emittedSizes).toEqual([20]);
  });

  it('disables Previous on first page and shows 0–0 when empty', () => {
    const fixture = TestBed.createComponent(PaginationComponent);
    fixture.componentRef.setInput('page', 1);
    fixture.componentRef.setInput('pageSize', 10);
    fixture.componentRef.setInput('totalCount', 0);
    fixture.componentRef.setInput('itemLabel', 'ticket(s)');
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    expect(host.querySelector('.page-summary')?.textContent?.trim()).toBe(
      'Showing 0–0 of 0 ticket(s)'
    );
    expect(host.querySelector('.page-indicator')?.textContent?.trim()).toBe('Page 1 of 1');

    const buttons = Array.from(host.querySelectorAll('button'));
    expect(buttons[0].disabled).toBe(true);
    expect(buttons[1].disabled).toBe(true);
  });
});
