import { HttpErrorResponse } from '@angular/common/http';
import { problemMessage, readProblem } from './problem';

const failure = (status: number, body: unknown) =>
  new HttpErrorResponse({ status, statusText: 'Failed', error: body });

describe('readProblem', () => {
  it('reads problem details', () => {
    const problem = readProblem(
      failure(409, { title: 'Conflict', status: 409, detail: 'The list changed.' }),
    );

    expect(problem).toEqual({
      status: 409,
      title: 'Conflict',
      detail: 'The list changed.',
      code: null,
      errors: {},
    });
  });

  it("reads the API's error code", () => {
    const problem = readProblem(
      failure(400, { status: 400, code: 'Account.InvalidCode', detail: 'Ask for a new link.' }),
    );

    expect(problem.code).toBe('Account.InvalidCode');
  });

  it("reads a validation problem's messages by field", () => {
    const problem = readProblem(
      failure(400, { title: 'Bad Request', errors: { name: ['Required.', 'Too short.'] } }),
    );

    expect(problem.errors).toEqual({ name: ['Required.', 'Too short.'] });
  });

  it("reads FastEndpoints' validation response the same way", () => {
    const problem = readProblem(
      failure(400, {
        statusCode: 400,
        message: 'One or more errors occurred!',
        errors: { email: ['Enter a valid email.'] },
      }),
    );

    expect(problem.errors).toEqual({ email: ['Enter a valid email.'] });
    expect(problem.detail).toBeNull();
  });

  it('leaves out members of the wrong type', () => {
    const problem = readProblem(
      failure(400, {
        title: 42,
        detail: { text: 'no' },
        errors: { name: 'Required.', age: [1, 'Too old.'] },
      }),
    );

    expect(problem).toEqual({
      status: 400,
      title: null,
      detail: null,
      code: null,
      errors: { age: ['Too old.'] },
    });
  });

  it('gives just the status for a body that is not an error body', () => {
    expect(readProblem(failure(502, '<html>Bad gateway</html>'))).toEqual({
      status: 502,
      title: null,
      detail: null,
      code: null,
      errors: {},
    });
  });

  it('gives status 0 when nothing came back', () => {
    expect(readProblem(new Error('offline')).status).toBe(0);
    expect(readProblem(failure(0, new ProgressEvent('error'))).status).toBe(0);
  });
});

describe('problemMessage', () => {
  it("shows the API's message", () => {
    expect(problemMessage(failure(403, { detail: 'Only the owner can.' }), 'Could not.')).toBe(
      'Only the owner can.',
    );
  });

  it('falls back to the message written where the request is made', () => {
    expect(problemMessage(failure(500, null), 'Could not save.')).toBe('Could not save.');
    expect(problemMessage(failure(404, { detail: '   ' }), 'Could not save.')).toBe(
      'Could not save.',
    );
  });
});
