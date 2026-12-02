import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { HomePage } from './home-page';
import { CurrentUserService } from '../../../../core/services/current-user-service';

describe('HomePage', () => {
  async function render() {
    TestBed.configureTestingModule({
      imports: [HomePage],
      providers: [
        provideRouter([]),
        {
          provide: CurrentUserService,
          useValue: {
            profile: signal({ id: 7, name: 'Ada Lovelace', email: 'ada@example.com' }),
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(HomePage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('welcomes the user by name', async () => {
    const element = await render();

    expect(element.querySelector('h1')?.textContent).toContain('Welcome, Ada Lovelace!');
    expect(element.textContent).toContain('Signed in as ada@example.com');
  });

  it('links to the lists', async () => {
    const element = await render();

    const link = element.querySelector<HTMLAnchorElement>('a[href="/lists"]');
    expect(link?.textContent).toContain('Go to lists');
  });

  it('leaves the account actions to the top bar', async () => {
    const element = await render();

    expect(element.textContent).not.toContain('Log out');
    expect(element.textContent).not.toContain('Edit profile');
  });
});
