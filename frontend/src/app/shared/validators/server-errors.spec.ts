import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { form } from '@angular/forms/signals';
import { fieldErrorsFrom } from './server-errors';

describe('fieldErrorsFrom', () => {
  function signUp() {
    return TestBed.runInInjectionContext(() => form(signal({ email: '', password: '' })));
  }

  const badRequest = (errors: Record<string, string[]>) =>
    new HttpErrorResponse({ status: 400, error: { errors } });

  it('gives every message of every field the form shows, on that field', () => {
    const signup = signUp();

    const errors = fieldErrorsFrom(
      badRequest({ password: ['Use a digit.', 'Use an uppercase letter.'], email: ['Taken.'] }),
      { email: signup.email, password: signup.password },
    );

    expect(errors.map((error) => [error.fieldTree, error.message])).toEqual([
      [signup.password, 'Use a digit.'],
      [signup.password, 'Use an uppercase letter.'],
      [signup.email, 'Taken.'],
    ]);
  });

  it('leaves out fields the form does not show', () => {
    const signup = signUp();

    expect(fieldErrorsFrom(badRequest({ code: ['Invalid.'] }), { email: signup.email })).toEqual(
      [],
    );
  });

  it('puts the messages of an error code on the field the form ties it to', () => {
    const signup = signUp();

    const errors = fieldErrorsFrom(
      new HttpErrorResponse({
        status: 400,
        error: { errors: {}, codes: { 'Account.PasswordRejected': ['Too short.'] } },
      }),
      { email: signup.email },
      { 'Account.PasswordRejected': signup.password },
    );

    expect(errors.map((error) => [error.fieldTree, error.message])).toEqual([
      [signup.password, 'Too short.'],
    ]);
  });

  it('leaves out error codes the form does not tie to a field', () => {
    const signup = signUp();

    expect(
      fieldErrorsFrom(
        new HttpErrorResponse({
          status: 400,
          error: { codes: { 'Account.InvalidCode': ['Bad code.'] } },
        }),
        { email: signup.email },
        { 'Account.PasswordRejected': signup.password },
      ),
    ).toEqual([]);
  });

  it('gives nothing for anything but a 400', () => {
    const signup = signUp();

    expect(
      fieldErrorsFrom(new HttpErrorResponse({ status: 409, error: { detail: 'Taken.' } }), {
        email: signup.email,
      }),
    ).toEqual([]);
  });
});
