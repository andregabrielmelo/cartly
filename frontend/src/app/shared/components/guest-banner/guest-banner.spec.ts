import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { vi } from 'vitest';
import { GuestBanner } from './guest-banner';
import { AuthService } from '../../../core/services/auth-service';
import type { CurrentUser } from '../../../core/services/current-user-service';
import { CurrentUserService } from '../../../core/services/current-user-service';
import { button } from '../../testing/overlay';

describe('GuestBanner', () => {
  const logout = vi.fn();

  function render(guestExpiresAt: string | null) {
    logout.mockClear();
    const profile: CurrentUser = {
      id: 7,
      name: 'Guest',
      email: 'guest@guest.invalid',
      permissions: [],
      guestExpiresAt,
    };
    TestBed.configureTestingModule({
      imports: [GuestBanner],
      providers: [
        { provide: AuthService, useValue: { logout } },
        { provide: CurrentUserService, useValue: { profile: signal(profile) } },
      ],
    });
    const fixture = TestBed.createComponent(GuestBanner);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('says when a guest account is deleted', () => {
    const element = render('2026-12-21T15:30:00Z');

    const banner = element.querySelector('aside[aria-label="Guest account"]');
    expect(banner?.textContent).toContain("You're trying Cartly as a guest.");
    expect(banner?.textContent).toMatch(/deleted on Dec 2[12]/);
  });

  it('signs a guest out to create an account', () => {
    const element = render('2026-12-21T15:30:00Z');

    button(element, 'Sign out and create an account')!.click();

    expect(logout).toHaveBeenCalledWith('/auth/register');
  });

  it('shows nothing for a registered user', () => {
    const element = render(null);

    expect(element.querySelector('aside')).toBeNull();
  });
});
