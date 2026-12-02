import { TestBed } from '@angular/core/testing';
import { DataTableHost } from '../../testing/data-table-host/data-table-host';
import { button, menuItem, option } from '../../testing/overlay';

describe('DataTable', () => {
  async function render(
    options: {
      selectable?: boolean;
      filterPlaceholder?: string;
      columnToggle?: boolean;
      paginated?: boolean;
    } = {},
  ) {
    const fixture = TestBed.createComponent(DataTableHost);
    for (const [name, value] of Object.entries(options)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const names = () =>
      [...element.querySelectorAll('tbody tr')].map((row) =>
        [...row.querySelectorAll('td')]
          .map((cell) => cell.textContent.trim())
          .find(
            (text) => text.startsWith('Fruit') || text === 'No fruit.' || text.startsWith('No '),
          ),
      );
    const headers = () => [...element.querySelectorAll('th')].map((th) => th.textContent.trim());
    return { fixture, element, names, headers };
  }

  it('shows every row, and no toolbar or footer, with no options', async () => {
    const { element, names } = await render();

    expect(names()).toHaveLength(12);
    expect(element.querySelector('input[type="search"]')).toBeNull();
    expect(button(element, 'Columns')).toBeUndefined();
    expect(button(element, 'Next')).toBeUndefined();
  });

  it('filters the rows with its filter', async () => {
    const { fixture, element, names } = await render({ filterPlaceholder: 'Filter fruits…' });
    const filter = element.querySelector<HTMLInputElement>('input[aria-label="Filter fruits"]')!;

    filter.value = 'Fruit 1';
    filter.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(names()).toEqual(['Fruit 1', 'Fruit 10', 'Fruit 11', 'Fruit 12']);

    filter.value = 'banana';
    filter.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(names()).toEqual(['No results match the filter.']);
  });

  it('hides a column from the Columns menu', async () => {
    const { fixture, element, headers } = await render({ columnToggle: true });

    button(element, 'Columns')!.click();
    await fixture.whenStable();
    menuItem('Price')!.click();
    await fixture.whenStable();

    expect(headers()).toEqual(['Name']);
  });

  it('pages the rows, ten at a time by default', async () => {
    const { fixture, element, names } = await render({ paginated: true });
    expect(names()).toHaveLength(10);
    expect(element.textContent).toContain('Page 1 of 2');
    expect(button(element, 'Previous')!.disabled).toBe(true);

    button(element, 'Next')!.click();
    await fixture.whenStable();

    expect(names()).toEqual(['Fruit 11', 'Fruit 12']);
    expect(button(element, 'Next')!.disabled).toBe(true);
  });

  it('shows more rows per page when asked', async () => {
    const { fixture, element, names } = await render({ paginated: true });

    const pageSize = element.querySelector('label[for^="data-table-page-size"]')!;
    element.querySelector<HTMLButtonElement>(`#${pageSize.getAttribute('for')}`)!.click();
    await fixture.whenStable();
    option('20')!.click();
    await fixture.whenStable();

    expect(names()).toHaveLength(12);
    expect(element.textContent).toContain('Page 1 of 1');
  });

  it('counts the selected rows, and selects the whole page from the header', async () => {
    const { fixture, element } = await render({ selectable: true, paginated: true });
    expect(element.textContent).toContain('0 of 12 row(s) selected');

    element.querySelector<HTMLElement>('[aria-label="Select all rows on this page"]')!.click();
    await fixture.whenStable();

    expect(element.textContent).toContain('10 of 12 row(s) selected');
    expect(element.querySelectorAll('tr[data-state="selected"]')).toHaveLength(10);
  });
});
