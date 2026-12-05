import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { form, maxLength, minLength, pattern } from '@angular/forms/signals';
import { FieldErrors } from './field-errors';

describe('FieldErrors', () => {
  async function render() {
    const model = signal({ code: 'x' });
    const codeForm = TestBed.runInInjectionContext(() =>
      form(model, (path) => {
        minLength(path.code, 3, { message: 'Use at least 3 characters.' });
        pattern(path.code, /^[0-9]+$/, { message: 'Use only digits.' });
        maxLength(path.code, 10, { message: 'Use at most 10 characters.' });
      }),
    );
    const fixture = TestBed.createComponent(FieldErrors<string>);
    fixture.componentRef.setInput('field', codeForm.code);
    fixture.componentRef.setInput('for', 'code');
    await fixture.whenStable();
    const messages = () =>
      [...(fixture.nativeElement as HTMLElement).querySelectorAll('#code-errors li')].map((li) =>
        li.textContent.trim(),
      );
    return { fixture, model, codeForm, messages };
  }

  it('shows nothing until the field is touched', async () => {
    const { messages } = await render();

    expect(messages()).toEqual([]);
  });

  it('lists every error of a touched field', async () => {
    const { fixture, codeForm, messages } = await render();

    codeForm.code().markAsTouched();
    await fixture.whenStable();

    expect(messages()).toEqual(['Use at least 3 characters.', 'Use only digits.']);
  });

  it('goes away once the field is valid', async () => {
    const { fixture, model, codeForm, messages } = await render();
    codeForm.code().markAsTouched();

    model.set({ code: '12345' });
    await fixture.whenStable();

    expect(messages()).toEqual([]);
  });
});
