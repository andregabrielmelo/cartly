import { TestBed } from '@angular/core/testing';
import { ShoppingListItemQuickAdd } from './shopping-list-item-quick-add';
import { button } from '../../../../shared/testing/overlay';

describe('ShoppingListItemQuickAdd', () => {
  async function render() {
    const fixture = TestBed.createComponent(ShoppingListItemQuickAdd);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const input = element.querySelector<HTMLInputElement>('#new-item-name')!;
    const added: string[] = [];
    const details: string[] = [];
    fixture.componentInstance.add.subscribe((name) => added.push(name));
    fixture.componentInstance.details.subscribe((name) => details.push(name));
    const type = (value: string) => {
      input.value = value;
      input.dispatchEvent(new Event('input'));
    };
    const enter = async () => {
      element.querySelector('form')!.dispatchEvent(new Event('submit'));
      await fixture.whenStable();
    };
    return { fixture, element, input, added, details, type, enter };
  }

  it('adds the trimmed name on Enter, then empties the field and keeps focus', async () => {
    const { input, added, type, enter } = await render();
    input.focus();

    type('  Bread ');
    await enter();

    expect(added).toEqual(['Bread']);
    expect(input.value).toBe('');
    expect(document.activeElement).toBe(input);
  });

  it('adds nothing for a blank name', async () => {
    const { added, type, enter } = await render();

    type('   ');
    await enter();

    expect(added).toEqual([]);
  });

  it('hands the name over for more details', async () => {
    const { fixture, element, details, type } = await render();

    type('Coffee');
    button(element, 'Add with details')!.click();
    await fixture.whenStable();

    expect(details).toEqual(['Coffee']);
  });
});
