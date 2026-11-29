import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { SharePanel } from './share-panel';
import { ShoppingList } from '../shopping-lists-model';
import { aList } from '../testing';

describe('SharePanel', () => {
  async function setup(list: ShoppingList) {
    TestBed.configureTestingModule({
      imports: [SharePanel],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(SharePanel);
    const httpMock = TestBed.inject(HttpTestingController);
    fixture.componentRef.setInput('list', list);
    TestBed.tick();
    httpMock.expectOne(`api/lists/${list.id}/invitations`).flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    const render = async () => {
      await fixture.whenStable();
      fixture.detectChanges();
    };
    return { fixture, httpMock, element: fixture.nativeElement as HTMLElement, render };
  }

  const shared = aList({
    people: [
      { userId: 1, name: 'Ada Lovelace', role: 'Owner' },
      { userId: 2, name: 'Grace Hopper', role: 'Viewer' },
    ],
  });

  it('lists the members, not the owner', async () => {
    const { element } = await setup(shared);

    expect(element.textContent).toContain('Grace Hopper');
    expect(element.querySelector('#role-1')).toBeNull();
    expect((element.querySelector('#role-2') as HTMLSelectElement).value).toBe('Viewer');
  });

  it('creates a link invitation and shows its link once', async () => {
    const { element, httpMock, render } = await setup(shared);

    (element.querySelector('form[aria-label="Invite"]') as HTMLFormElement).dispatchEvent(
      new Event('submit'),
    );
    const request = httpMock.expectOne('api/lists/list-1/invitations');
    expect(request.request.body).toEqual({ role: 'Editor', email: null, maxUses: 1 });
    request.flush({
      invitation: {
        id: 'inv-1',
        role: 'Editor',
        inviteeEmail: null,
        createdAtUtc: '2026-11-17T12:00:00Z',
        expiresAtUtc: '2026-11-24T12:00:00Z',
        maxUses: 1,
        uses: 0,
      },
      token: 'abc_DEF-123',
      emailSent: false,
    });
    // The open invitations are loaded again.
    TestBed.tick();
    httpMock.expectOne('api/lists/list-1/invitations').flush([]);
    await render();

    const link = (element.querySelector('#invitation-link') as HTMLInputElement).value;
    expect(link).toMatch(/\/invite#t=abc_DEF-123$/);
  });

  it('removes a member and hands the changed list back', async () => {
    const { fixture, element, httpMock } = await setup(shared);
    let changed: ShoppingList | undefined;
    fixture.componentInstance.changed.subscribe((list) => (changed = list));

    (
      element.querySelector('button[aria-label="Remove Grace Hopper"]') as HTMLButtonElement
    ).click();
    httpMock.expectOne('api/lists/list-1/members/2').flush(aList());

    expect(changed?.people).toHaveLength(1);
  });
});
