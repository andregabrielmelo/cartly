import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ShoppingListShareDialog } from './shopping-list-share-dialog';
import { Permission } from '../../../../core/enums/permissions';
import { CurrentUserService } from '../../../../core/services/current-user-service';
import type { Invitation, ShoppingList } from '../../types/shopping-lists-model';
import { aList } from '../../testing/shopping-lists-testing';
import { button, dialog, option } from '../../../../shared/testing/overlay';
import { settle } from '../../../../shared/testing/settle';
import { clearToasts, toastTitles } from '../../../../shared/testing/toasts';

function anInvitation(overrides: Partial<Invitation> = {}): Invitation {
  return {
    id: 'inv-1',
    inviteeEmail: null,
    createdAtUtc: '2026-11-17T12:00:00Z',
    expiresAtUtc: '2026-11-24T12:00:00Z',
    maxUses: 5,
    uses: 1,
    ...overrides,
  };
}

const created = (invitation: Invitation) => ({
  invitation,
  token: 'abc_DEF-123',
});

describe('ShoppingListShareDialog', () => {
  afterEach(() => clearToasts());

  const invitationsUrl = 'api/shopping-lists/list-1/invitations';

  async function setup(
    list: ShoppingList,
    invitations: Invitation[] = [],
    permissions: string[] = [Permission.InvitationsEmail],
  ) {
    TestBed.configureTestingModule({
      imports: [ShoppingListShareDialog],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: CurrentUserService,
          useValue: { hasPermission: (permission: string) => permissions.includes(permission) },
        },
      ],
    });
    const fixture = TestBed.createComponent(ShoppingListShareDialog);
    const httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    fixture.componentInstance.open(list);
    fixture.detectChanges();
    TestBed.tick();
    httpMock.expectOne(invitationsUrl).flush(invitations);
    await fixture.whenStable();
    // The dialog renders in the overlay, outside the fixture.
    const element = dialog(`Share ${list.name}`)!;
    const render = () => fixture.whenStable();
    const people = () =>
      [...element.querySelectorAll('section[aria-labelledby="people-heading"] li')].map((li) =>
        li.textContent.replace(/\s+/g, ' ').trim(),
      );
    const typeEmail = (value: string) => {
      const input = element.querySelector<HTMLInputElement>('#invite-email')!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    };
    const submitEmail = () =>
      element
        .querySelector('form[aria-label="Invite by email"]')!
        .dispatchEvent(new Event('submit'));
    /** The open invitations are loaded again after a change. */
    const reloadInvitations = async (invitations: Invitation[] = []) => {
      await settle();
      TestBed.tick();
      httpMock.expectOne(invitationsUrl).flush(invitations);
      await render();
    };
    return {
      fixture,
      httpMock,
      element,
      render,
      people,
      typeEmail,
      submitEmail,
      reloadInvitations,
    };
  }

  const shared = aList({
    members: [
      { userId: 2, joinedAtUtc: '2026-11-17T12:00:00Z', user: { id: 2, name: 'Grace Hopper' } },
    ],
  });

  it('lists the owner first, then the members', async () => {
    const { element, people } = await setup(shared);

    expect(people()).toHaveLength(2);
    expect(people()[0]).toMatch(/^Ada Lovelace \(you\)\s*Owner$/);
    expect(people()[1]).toMatch(/^Grace Hopper\s*Member\s*Remove$/);
    expect(element.querySelector('[aria-label="Remove Grace Hopper"]')).not.toBeNull();
    expect(element.querySelector('[aria-label="Remove Ada Lovelace"]')).toBeNull();
  });

  describe('inviting by email', () => {
    it('sends an invitation for that address only', async () => {
      const { httpMock, typeEmail, submitEmail, reloadInvitations } = await setup(shared);

      typeEmail('grace@example.com');
      submitEmail();
      const request = httpMock.expectOne({ method: 'POST', url: invitationsUrl });
      expect(request.request.body).toEqual({
        email: 'grace@example.com',
        maxUses: null,
        expiresInDays: null,
      });
      request.flush(created(anInvitation({ inviteeEmail: 'grace@example.com' })));
      await reloadInvitations();

      expect(toastTitles()).toEqual(['Invited grace@example.com']);
    });

    it('asks for an address before sending anything', async () => {
      const { element, httpMock, render, submitEmail } = await setup(shared);

      submitEmail();
      await render();

      httpMock.expectNone({ method: 'POST', url: invitationsUrl });
      expect(element.querySelector('#invite-email-errors')?.textContent).toContain(
        'Enter an email address.',
      );
    });

    it("offers the invite link to copy in case the email doesn't arrive", async () => {
      const { element, httpMock, typeEmail, submitEmail, reloadInvitations } = await setup(shared);

      typeEmail('grace@example.com');
      submitEmail();
      httpMock
        .expectOne({ method: 'POST', url: invitationsUrl })
        .flush(created(anInvitation({ inviteeEmail: 'grace@example.com' })));
      await reloadInvitations();

      expect(element.textContent).toContain("If the email doesn't reach grace@example.com");
      expect(element.querySelector<HTMLInputElement>('#emailed-link')?.value).toMatch(
        /\/invite#t=abc_DEF-123$/,
      );
      expect(button(element, 'Copy invite link')).toBeDefined();
    });

    it("drops the emailed invite's link once it's cancelled", async () => {
      const { element, httpMock, typeEmail, submitEmail, reloadInvitations } = await setup(shared);
      const pending = anInvitation({ id: 'inv-9', inviteeEmail: 'grace@example.com' });
      typeEmail('grace@example.com');
      submitEmail();
      httpMock.expectOne({ method: 'POST', url: invitationsUrl }).flush(created(pending));
      await reloadInvitations([pending]);

      button(element, 'Cancel the invite to grace@example.com')!.click();
      httpMock
        .expectOne({ method: 'DELETE', url: `${invitationsUrl}/inv-9` })
        .flush(null, { status: 204, statusText: 'No Content' });
      await reloadInvitations();

      expect(element.querySelector('#emailed-link')).toBeNull();
    });

    it("doesn't show one list's invite link when sharing another", async () => {
      const { fixture, httpMock, element, render, typeEmail, submitEmail, reloadInvitations } =
        await setup(shared);
      typeEmail('grace@example.com');
      submitEmail();
      httpMock
        .expectOne({ method: 'POST', url: invitationsUrl })
        .flush(created(anInvitation({ inviteeEmail: 'grace@example.com' })));
      await reloadInvitations();

      fixture.componentInstance.open(shared);
      await render();

      expect(element.querySelector('#emailed-link')).toBeNull();
    });

    it('lists a pending invite, which can be cancelled', async () => {
      const pending = anInvitation({ id: 'inv-9', inviteeEmail: 'grace@example.com', maxUses: 1 });
      const { element, httpMock, people, reloadInvitations } = await setup(aList(), [pending]);

      expect(people()[1]).toContain('grace@example.com');
      expect(people()[1]).toContain('Pending invite');
      button(element, 'Cancel the invite to grace@example.com')!.click();
      httpMock
        .expectOne({ method: 'DELETE', url: `${invitationsUrl}/inv-9` })
        .flush(null, { status: 204, statusText: 'No Content' });
      await reloadInvitations();

      expect(toastTitles()).toEqual(['Cancelled the invite to grace@example.com']);
    });
  });

  describe('the invite link', () => {
    it('creates a link for 5 people for 7 days by default, and shows it once', async () => {
      const { element, httpMock, reloadInvitations } = await setup(shared);

      button(element, 'Create link')!.click();
      const request = httpMock.expectOne({ method: 'POST', url: invitationsUrl });
      expect(request.request.body).toEqual({ email: null, maxUses: 5, expiresInDays: 7 });
      request.flush(created(anInvitation()));
      await reloadInvitations([anInvitation()]);

      expect(element.querySelector<HTMLInputElement>('#invitation-link')?.value).toMatch(
        /\/invite#t=abc_DEF-123$/,
      );
      expect(element.textContent).toContain("it's shown only once");
      expect(element.querySelector('ul[aria-label="Open invite links"]')?.textContent).toContain(
        'used 1 of 5',
      );
    });

    it('says what the link will do, with each choice written out', async () => {
      const { element } = await setup(shared);

      expect(element.querySelector('#link-uses')?.textContent.trim()).toBe('5 people');
      expect(element.querySelector('#link-days')?.textContent.trim()).toBe('7 days');
      expect(element.textContent).toContain('The link lets up to 5 people join until');
    });

    it('creates a link with the chosen limits', async () => {
      const { fixture, element, httpMock } = await setup(shared);

      element.querySelector<HTMLButtonElement>('#link-uses')!.click();
      await fixture.whenStable();
      option('20 people')!.click();
      element.querySelector<HTMLButtonElement>('#link-days')!.click();
      await fixture.whenStable();
      option('30 days')!.click();
      await fixture.whenStable();

      expect(element.querySelector('#link-uses')?.textContent.trim()).toBe('20 people');
      expect(element.querySelector('#link-days')?.textContent.trim()).toBe('30 days');
      const until = new Date(Date.now() + 30 * 24 * 60 * 60 * 1000).toLocaleDateString();
      expect(element.textContent).toContain(`The link lets up to 20 people join until ${until}.`);
      button(element, 'Create link')!.click();
      expect(httpMock.expectOne({ method: 'POST', url: invitationsUrl }).request.body).toEqual({
        email: null,
        maxUses: 20,
        expiresInDays: 30,
      });
    });

    it('revokes an open link', async () => {
      const link = anInvitation({ id: 'inv-3' });
      const { element, httpMock, reloadInvitations } = await setup(aList(), [link]);

      button(element, 'Revoke')!.click();
      httpMock
        .expectOne({ method: 'DELETE', url: `${invitationsUrl}/inv-3` })
        .flush(null, { status: 204, statusText: 'No Content' });
      await reloadInvitations();

      expect(toastTitles()).toEqual(['Revoked the link']);
      expect(element.querySelector('ul[aria-label="Open invite links"]')).toBeNull();
    });
  });

  it('offers a guest only an invite link, since guests cannot send email', async () => {
    const { element } = await setup(aList(), [], []);

    expect(element.querySelector('form[aria-label="Invite by email"]')).toBeNull();
    expect(element.textContent).toContain("Guest accounts can't invite people by email.");
    expect(button(element, 'Create link')).toBeDefined();
  });

  it('removes a member once confirmed and hands the changed list back', async () => {
    const { fixture, element, httpMock, render } = await setup(shared);
    let changed: ShoppingList | undefined;
    fixture.componentInstance.changed.subscribe((list) => (changed = list));

    element.querySelector<HTMLButtonElement>('button[aria-label="Remove Grace Hopper"]')!.click();
    await render();
    httpMock.expectNone('api/shopping-lists/list-1/members/2');
    const confirm = dialog('Remove Grace Hopper?');
    expect(confirm).toBeDefined();

    button(confirm!, 'Remove')!.click();
    httpMock.expectOne('api/shopping-lists/list-1/members/2').flush(aList());
    await render();

    expect(changed?.members).toHaveLength(0);
    expect(toastTitles()).toEqual(['Removed Grace Hopper']);
    expect(dialog('Remove Grace Hopper?')).toBeUndefined();
  });
});
