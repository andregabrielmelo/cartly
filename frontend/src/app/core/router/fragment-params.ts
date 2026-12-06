/**
 * Reads the parameters in the address's fragment (`#code=…&email=…`) and takes the fragment out
 * of the address, so the address bar and history no longer show it. Links that carry a code or
 * token put it there because browsers never send the fragment to a server: it stays out of
 * access logs, proxies and `Referer`.
 */
export function takeFragmentParams(): URLSearchParams {
  const params = new URLSearchParams(window.location.hash.slice(1));
  if (window.location.hash) {
    history.replaceState(history.state, '', window.location.pathname + window.location.search);
  }
  return params;
}
