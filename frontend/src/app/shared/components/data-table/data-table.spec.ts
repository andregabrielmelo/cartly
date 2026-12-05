import { TestBed } from '@angular/core/testing';
import { SearchDelayMs } from './data-table';
import { DataTableHost, type Fruit } from '../../testing/data-table-host/data-table-host';
import { button, menuItem, option } from '../../testing/overlay';

describe('DataTable', () => {
  async function render(
    options: {
      selectable?: boolean;
      filterPlaceholder?: string;
      columnToggle?: boolean;
      paginated?: boolean;
      loading?: boolean;
      error?: string | null;
      serverSide?: boolean;
      data?: Fruit[];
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
    const filter = () => element.querySelector<HTMLInputElement>('input[type="search"]')!;
    const type = async (text: string) => {
      filter().value = text;
      filter().dispatchEvent(new Event('input'));
      await fixture.whenStable();
    };
    const body = () => element.querySelector('tbody')!.textContent.replace(/\s+/g, ' ').trim();
    return { fixture, element, names, headers, filter, type, body };
  }

  it('shows every row, and no toolbar or footer, with no options', async () => {
    const { element, names } = await render();

    expect(names()).toHaveLength(12);
    expect(element.querySelector('input[type="search"]')).toBeNull();
    expect(button(element, 'Columns')).toBeUndefined();
    expect(button(element, 'Next')).toBeUndefined();
  });

  it('searches the rows, and says when nothing matches', async () => {
    const { element, names, type, body } = await render({ filterPlaceholder: 'Search fruits…' });
    expect(element.querySelector('input[aria-label="Search fruits"]')).not.toBeNull();

    await type('Fruit 1');
    expect(names()).toEqual(['Fruit 1', 'Fruit 10', 'Fruit 11', 'Fruit 12']);

    await type('banana');
    expect(body()).toBe('No results match your search. Clear search');
  });

  it('searches ignoring case and accents', async () => {
    const { names, type } = await render({
      filterPlaceholder: 'Search fruits…',
      data: [
        { id: 'apple', name: 'Fruit Maçã', price: 1 },
        { id: 'acai', name: 'Fruit Açaí', price: 2 },
      ],
    });

    await type('ACAI');

    expect(names()).toEqual(['Fruit Açaí']);
  });

  it('clears the search from the search box or the empty row', async () => {
    const { fixture, element, names, filter, type } = await render({
      filterPlaceholder: 'Search fruits…',
    });
    expect(button(element, 'Clear search')).toBeUndefined();

    await type('Fruit 12');
    expect(names()).toEqual(['Fruit 12']);
    button(element, 'Clear search')!.click();
    await fixture.whenStable();
    expect(filter().value).toBe('');
    expect(names()).toHaveLength(12);

    await type('banana');
    button(element.querySelector('tbody')!, 'Clear search')!.click();
    await fixture.whenStable();
    expect(names()).toHaveLength(12);
  });

  it('says the collection is empty when nothing is searched', async () => {
    const { body } = await render({ filterPlaceholder: 'Search fruits…', data: [] });

    expect(body()).toBe('No fruit.');
  });

  it('shows placeholder rows while loading, and no rows or empty message', async () => {
    const { element, body } = await render({ loading: true });

    expect(element.querySelector('table')!.getAttribute('aria-busy')).toBe('true');
    expect(element.querySelectorAll('tbody .animate-pulse').length).toBeGreaterThan(0);
    expect(body()).toBe('Loading…');
  });

  it('shows the error instead of the rows or the empty message', async () => {
    const { element, body } = await render({ error: 'Could not load the fruit.', data: [] });

    expect(element.querySelector('tbody [role="alert"]')?.textContent.trim()).toBe(
      'Could not load the fruit.',
    );
    expect(body()).toBe('Could not load the fruit.');
  });

  it('right-aligns and hides columns on small screens as their meta says', async () => {
    const { element } = await render();

    const priceHeader = [...element.querySelectorAll('th')].find(
      (th) => th.textContent.trim() === 'Price',
    )!;
    expect(priceHeader.getAttribute('data-align')).toBe('end');
    expect(priceHeader.getAttribute('data-hide-below')).toBe('sm');
    const priceCell = element.querySelector('tbody tr')!.querySelectorAll('td')[1];
    expect(priceCell.getAttribute('data-align')).toBe('end');
    expect(element.querySelector('th')!.getAttribute('data-align')).toBeNull();
  });

  it('names the table and its sort in a caption', async () => {
    const { fixture, element } = await render();
    const caption = () => element.querySelector('caption')!.textContent.trim();
    expect(caption()).toBe('Fruits');

    button(element, 'Price')!.click();
    await fixture.whenStable();

    expect(caption()).toMatch(/^Fruits, sorted by Price, (ascending|descending)$/);
  });

  it('pages a server-side table by its row count and counts the page selection', async () => {
    const { element, names } = await render({
      serverSide: true,
      paginated: true,
      selectable: true,
    });

    expect(names()).toHaveLength(10);
    expect(element.textContent).toContain('Page 1 of 3');
    expect(element.textContent).toContain('0 of 10 row(s) on this page selected');
  });

  it('asks a server-side table to search after a pause, not on each keystroke', async () => {
    const { fixture, names, type } = await render({
      serverSide: true,
      filterPlaceholder: 'Search fruits…',
    });
    const searched = () => fixture.componentInstance.table.atoms.globalFilter.get() as unknown;

    await type('Fruit 1');
    expect(searched()).toBeUndefined();
    await new Promise((resolve) => setTimeout(resolve, SearchDelayMs + 50));
    await fixture.whenStable();

    expect(searched()).toBe('Fruit 1');
    // The API searches: the table shows the rows it's given.
    expect(names()).toHaveLength(10);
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
