import { takeFragmentParams } from './fragment-params';

describe('takeFragmentParams', () => {
  afterEach(() => {
    history.replaceState(null, '', '/');
  });

  it('returns the fragment parameters and clears the fragment', () => {
    history.replaceState(null, '', '/auth/reset-password?x=1#email=ada%40example.com&code=a-b_c');

    const params = takeFragmentParams();

    expect(params.get('email')).toBe('ada@example.com');
    expect(params.get('code')).toBe('a-b_c');
    expect(window.location.hash).toBe('');
    expect(window.location.pathname + window.location.search).toBe('/auth/reset-password?x=1');
  });

  it('returns nothing when there is no fragment', () => {
    history.replaceState(null, '', '/auth/confirm-email');

    expect([...takeFragmentParams()]).toEqual([]);
    expect(window.location.pathname).toBe('/auth/confirm-email');
  });
});
