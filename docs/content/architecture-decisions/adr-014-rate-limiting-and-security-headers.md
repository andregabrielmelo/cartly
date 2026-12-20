---
title: "ADR 014: Rate limiting"
weight: 140
---

# ADR 014: Rate limiting

## Status
Accepted. The file name still says "security headers": an earlier version of this decision also had the API send response headers, and that part was dropped (see Consequences). Amended by [ADR 048]({{< relref "architecture-decisions/adr-048-guest-accounts" >}}): a `guests` policy limits guest accounts per client address and hour.

**Update (2026-12-07, FastEndpoints 9.0):** `/_test_url_cache_`, listed under Consequences, is no longer mapped: FastEndpoints 9.0 maps it only when `FastEndpoints:ExposeTestUrlCache` is `true`, which Cartly never sets ([ADR 012]({{< relref "adr-012-jwt-authentication-fastendpoints" >}})'s update).

## Context
The API had no request limits. Identity's lockout protects one account at a time, but nothing stopped one client from guessing passwords across many accounts, registering in bulk, or making the account endpoints send email over and over.

## Decision
- **ASP.NET Core's rate limiter** (`AddRateLimiter`, `Web/Configurations/RateLimitingConfigurations`), not FastEndpoints' `Throttle`, which partitions by the raw `X-Forwarded-For` header a client can rotate.
  - **A global limiter** covers every request, in fixed one-minute windows (`RateLimiting` settings, `RateLimitSettings`). A signed-in caller counts against `user:{user_id}` (600 requests); an anonymous one against `ip:{address}` (120). An IPv6 address counts by its /64 prefix (`RateLimitingConfigurations.AddressPartition`), since one subscriber usually gets a whole /64 and could otherwise rotate addresses within it; IPv4, and IPv4 mapped into IPv6, count by the full address.
  - **The `authentication` policy** (`RateLimitingConfigurations.AuthenticationPolicy`, 5 attempts per address, or IPv6 /64, and minute) adds a stricter limit on top. It covers login, register, confirm-email, resend-confirmation, forgot-password and reset-password, applied with `Options(x => x.RequireRateLimiting(...))`.
  - **A rejection** is a 429 problem details response with `Retry-After`.
  - **Partitions never come from a header a client picks.** `user_id` is read from the validated session (`UseRateLimiter` runs after `UseAuthentication`).
  - **The address comes from `X-Forwarded-For`** only when the connection comes from a proxy in `ForwardedHeaders:KnownProxies`, or from a network in `ForwardedHeaders:KnownNetworks` (CIDRs, added for the Compose deployment's former host nginx, which connected from the Compose network's gateway; the YARP gateway that replaced it connects from the same network, `COMPOSE_SUBNET`). The API lists loopback in development (the `ForwardedHeaders:KnownProxies` array in `Cartly.Web/appsettings.Development.json`), for the Angular dev server's proxy (which sends `X-Forwarded-For`). Elsewhere both lists are empty until a deployment names its proxy.
  - **With no known proxy, nothing is forwarded at all** (`ForwardedHeaders.None`). ASP.NET Core's middleware otherwise trusts every peer when both of its lists are empty, which would let any client choose its own partition. A functional test pins this.

## Consequences
- **Abuse is bounded per client, not stopped:**
  - A distributed attack from many addresses stays under the per-address limits. Lockout still protects each account, and an edge service (WAF, CDN) is the next step for real attack traffic.
  - The limiter is in memory, so per instance; with several instances, each counts separately. A distributed limiter (Redis) is the upgrade.
- **Deployments must list their proxies** in `ForwardedHeaders:KnownProxies` or `ForwardedHeaders:KnownNetworks`. Otherwise every client behind the proxy shares one anonymous partition (the proxy's address), and `X-Forwarded-Proto` is ignored.
- **Tests set their own limits.** The functional tests sign in many times from one address, so their factory raises the limits; `RateLimiting*` tests use a low-limit factory.
- **New sensitive endpoints** (anonymous forms, anything that sends email or is expensive) get the `authentication` policy or a named policy of its own.
- **No API security headers.** The API sets no response headers of its own (no CSP, `nosniff` or frame options). The host that serves the app and `/api` in production sends them (best-practices.md, Production deployment). HSTS stays (`UseHsts` outside Development).
- **`/_test_url_cache_`** (FastEndpoints 8.3, see ADR 012) is rate limited too, but still anonymous.
