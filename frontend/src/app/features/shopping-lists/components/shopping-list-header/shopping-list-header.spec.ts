import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ShoppingListHeader } from './shopping-list-header';
import { aList } from '../../testing/shopping-lists-testing';
import { button, menuItem, menuItemNames } from '../../../../shared/testing/overlay';

describe('ShoppingListHeader', () => {
  async function render(isOwner: boolean) {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(ShoppingListHeader);
    fixture.componentRef.setInput('list', aList({ store: 'Market' }));
    fixture.componentRef.setInput('isOwner', isOwner);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const asked: string[] = [];
    const header = fixture.componentInstance;
    header.share.subscribe(() => asked.push('share'));
    header.settings.subscribe(() => asked.push('settings'));
    header.delete.subscribe(() => asked.push('delete'));
    header.leave.subscribe(() => asked.push('leave'));
    return { fixture, element, asked };
  }

  it('lets the owner share the list, change its settings or delete it', async () => {
    const { fixture, element, asked } = await render(true);

    button(element, 'Share')!.click();
    button(element, 'More list actions')!.click();
    await fixture.whenStable();
    expect(menuItemNames()).toEqual(['List settings', 'Delete list']);
    menuItem('Delete list')!.click();

    expect(asked).toEqual(['share', 'delete']);
    expect(button(element, 'Leave list')).toBeUndefined();
  });

  it('lets a member leave, and says who shared the list', async () => {
    const { element, asked } = await render(false);

    expect(element.textContent).toContain('Shared by Ada Lovelace');
    expect(element.textContent).toContain('Market');
    button(element, 'Leave list')!.click();

    expect(asked).toEqual(['leave']);
    expect(button(element, 'Share')).toBeUndefined();
  });
});
