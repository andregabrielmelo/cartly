import { TestBed } from '@angular/core/testing';
import { RevealToggle } from './reveal-toggle';

describe('RevealToggle', () => {
  async function render(subject?: string) {
    const fixture = TestBed.createComponent(RevealToggle);
    fixture.componentRef.setInput('controls', 'password');
    if (subject !== undefined) {
      fixture.componentRef.setInput('subject', subject);
    }
    await fixture.whenStable();
    const button = (fixture.nativeElement as HTMLElement).querySelector('button')!;
    return { fixture, button };
  }

  it('offers to show the password, for the input it controls', async () => {
    const { button } = await render();

    expect(button.getAttribute('aria-label')).toBe('Show password');
    expect(button.getAttribute('aria-pressed')).toBe('false');
    expect(button.getAttribute('aria-controls')).toBe('password');
    expect(button.type).toBe('button');
  });

  it('switches to hiding it when clicked', async () => {
    const { fixture, button } = await render();

    button.click();
    await fixture.whenStable();

    expect(fixture.componentInstance.revealed()).toBe(true);
    expect(button.getAttribute('aria-label')).toBe('Hide password');
    expect(button.getAttribute('aria-pressed')).toBe('true');
  });

  it('names what it hides', async () => {
    const { fixture, button } = await render('API key');
    expect(button.getAttribute('aria-label')).toBe('Show API key');

    button.click();
    await fixture.whenStable();

    expect(button.getAttribute('aria-label')).toBe('Hide API key');
  });
});
