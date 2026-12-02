import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { AppHeader, initialsOf } from './app-header';
import { AuthService } from '../../../core/services/auth-service';
import { CurrentUserService } from '../../../core/services/current-user-service';
import { Permission } from '../../../core/enums/permissions';
import { menuItem, menuItemNames } from '../../testing/overlay';

describe('AppHeader', () => {
  const logout = vi.fn();

  async function render(permissions: string[] = []) {
    logout.mockClear();
    TestBed.configureTestingModule({
      imports: [AppHeader],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { logout } },
        {
          provide: CurrentUserService,
          useValue: {
            profile: signal({ id: 7, name: 'Ada Lovelace', email: 'ada@example.com', permissions }),
            hasPermission: (p: string) => permissions.includes(p),
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(AppHeader);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const links = () => [...element.querySelectorAll('nav a')].map((a) => a.textContent.trim());
    const openMenu = async () => {
      element.querySelector<HTMLButtonElement>('button[aria-label="Open account menu"]')!.click();
      await fixture.whenStable();
    };
    return { element, links, openMenu };
  }

  it('links the logo home and the lists', async () => {
    const { element, links } = await render();

    expect(links()).toEqual(['Cartly', 'Lists']);
    expect(element.querySelector('a[href="/home"]')).not.toBeNull();
    expect(element.querySelector('a[href="/lists"]')).not.toBeNull();
  });

  it('links the users only with users:read', async () => {
    const { links } = await render([Permission.UsersRead]);

    expect(links()).toContain('Users');
  });

  it('shows the initials and who is signed in in the account menu', async () => {
    const { element, openMenu } = await render();
    expect(element.textContent).toContain('AL');

    await openMenu();

    expect(document.body.textContent).toContain('Signed in as');
    expect(document.body.textContent).toContain('Ada Lovelace');
    expect(menuItemNames()).toEqual(['Edit profile', 'Sign out']);
  });

  it('offers user management in the menu only with users:read', async () => {
    const { openMenu } = await render([Permission.UsersRead]);

    await openMenu();

    expect(menuItemNames()).toEqual(['Edit profile', 'Manage users', 'Sign out']);
  });

  it('signs out through the auth service', async () => {
    const { openMenu } = await render();
    await openMenu();

    menuItem('Sign out')!.click();

    expect(logout).toHaveBeenCalled();
  });

  it('opens the account menu from a plain avatar button with a tooltip', async () => {
    const { element } = await render();

    const trigger = element.querySelector('button[aria-label="Open account menu"]')!;
    expect(trigger.getAttribute('hlmtooltip')).toBe('Open account menu');
    expect(trigger.getAttribute('data-slot')).not.toBe('button');
  });

  it('shows the signed-in name in bold', async () => {
    const { openMenu } = await render();

    await openMenu();

    const name = [...document.querySelectorAll('[role="menu"] span')].find(
      (span) => span.textContent.trim() === 'Ada Lovelace',
    );
    expect(name?.classList).toContain('font-bold');
  });

  it('has the theme toggle', async () => {
    const { element } = await render();

    expect(element.querySelector('button[aria-label^="Switch to"]')).not.toBeNull();
  });
});

describe('initialsOf', () => {
  it('takes the first and last word of the name', () => {
    expect(initialsOf('ada king lovelace', 'ada@example.com')).toBe('AL');
  });

  it('takes one letter of a one-word name', () => {
    expect(initialsOf('Ada', null)).toBe('A');
  });

  it('falls back to the email, then a question mark', () => {
    expect(initialsOf('  ', 'ada@example.com')).toBe('A');
    expect(initialsOf(null, null)).toBe('?');
  });
});
