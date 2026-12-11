---
title: "Identity and authentication"
weight: 35
---

# Identity and authentication

## Overview
[ASP.NET Core Identity](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity) manages accounts: password hashes, email confirmation, reset codes, lockout, roles, and the security stamp that invalidates sessions. On top of it, ASP.NET Core's **authentication** handlers turn each request's cookie or bearer token into a user, **authorization** decides what that user may do, and **Data Protection** encrypts and signs what the server hands out (cookies, antiforgery tokens, emailed codes) with keys the server keeps.

This page explains those pieces as one design, because each one exists to cover a gap another leaves.

## Why Cartly uses it
Identity is the framework's own, well-reviewed implementation of accounts. Writing password storage, lockout and reset codes by hand would be riskier and not simpler ([ADR 013]({{< relref "architecture-decisions/adr-013-user-management-aspnetcore-identity" >}})).

For sessions, the Angular app is served from the same origin as the API, so the simplest secure option is Identity's own cookie ([ADR 015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}})). Bearer tokens exist only for clients that aren't browsers ([ADR 018]({{< relref "architecture-decisions/adr-018-bearer-tokens-for-non-browser-clients" >}})). Permissions are smart enums mapped from roles ([ADR 011]({{< relref "architecture-decisions/adr-011-role-based-permissions" >}})).

## Configuration
- **Identity, the cookie, the bearer scheme and Data Protection:** `backend/src/Cartly.Infrastructure/InfrastructureServiceExtensions.cs`.
- **Antiforgery:** `backend/src/Cartly.Web/Configurations/AntiforgeryConfigurations.cs`.
- **Authorization and `ICurrentUser`:** `backend/src/Cartly.Web/Configurations/AuthenticationConfigurations.cs`.
- **Rate limits:** `backend/src/Cartly.Web/Configurations/RateLimitingConfigurations.cs`.
- **Middleware order:** `backend/src/Cartly.Web/Configurations/MiddlewareConfigurations.cs`. The order is authentication, then the user's log scope, the rate limiter, the antiforgery check, authorization and the endpoints.
- **Accounts:** `Infrastructure/Identity/`. `ApplicationUser` is Identity's user. It points at the domain's `User` profile (`ProfileId`), whose `UserId` the rest of the app uses. `IdentityService` is the only way UseCases reach Identity, through `IIdentityService`.

## Usage in Cartly: how the pieces fit

### 1. The session is an HttpOnly cookie
After `POST /auth/login` checks the password, Identity sets its application cookie. The browser sends it with every same-origin request, and nothing in the page can read it: the Angular app holds no token, so a script injected into the page has no token to steal.

The cookie is also `SameSite=Strict`, so the browser never sends it on a request started by another site, and `Secure`, so it never travels over plain HTTP. Every request is HTTPS, development included.

`backend/src/Cartly.Infrastructure/InfrastructureServiceExtensions.cs`:
```csharp
// Never sent on a cross-site request; with no CORS, this is the CSRF defense (ADR 015).
options.Cookie.SameSite = SameSiteMode.Strict;
// Every request is HTTPS, development included (ADR 016).
options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
```

Its path is set to `/` explicitly (`options.Cookie.Path`), as the antiforgery cookie's is: behind the `/api` prefix the API's `PathBase` is `/api`, and a cookie scoped to it would never reach the app's own pages.

### 2. Cookies are sent automatically, so unsafe requests need an antiforgery token
A cookie proves which browser sent a request, not that the user meant to send it. That's the opening for cross-site request forgery. Cartly closes it in three layers:
- **`SameSite=Strict`** keeps the cookie off cross-site requests.
- **No CORS:** the API allows no other origin to read its responses.
- **Antiforgery tokens:** every unsafe request (anything but GET, HEAD, OPTIONS and TRACE) from a signed-in session must carry one.

`GET /auth/antiforgery-token` sets a readable `XSRF-TOKEN` cookie, and Angular's HttpClient copies it into the `X-XSRF-TOKEN` header on its own. Tokens are bound to the user, so the app fetches a new one at startup and after signing in.

### 3. A policy scheme serves browsers and other clients
Non-browser clients can't use cookies comfortably, so `POST /auth/token` issues a short-lived JWT, 15 minutes by default, signed with the `Authentication:Jwt:SigningKey`.

The default authentication scheme is a policy scheme that looks at each request. A request with `Authorization: Bearer` goes to JwtBearer, and everything else goes to the cookie.

`backend/src/Cartly.Infrastructure/InfrastructureServiceExtensions.cs`:
```csharp
options.ForwardDefaultSelector = context =>
    context.Request.Headers.Authorization.ToString() is var header
    && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
        ? JwtBearerDefaults.AuthenticationScheme
        : IdentityConstants.ApplicationScheme
```

Bearer requests skip the antiforgery check. A browser never attaches an `Authorization` header by itself, so a forged request can't carry one.

### 4. Data Protection keys sign the cookie, the antiforgery tokens and the codes
The session cookie, the antiforgery tokens, and the confirmation and reset codes are all protected with Data Protection's key ring. Cartly persists the keys in Postgres (the `data_protection_keys` table), so:
- sessions survive a restart;
- every instance of the API can read every other instance's cookies.

With keys kept only in memory, every deployment would sign everyone out.

`backend/src/Cartly.Infrastructure/InfrastructureServiceExtensions.cs`:
```csharp
.Services.AddDataProtection()
.SetApplicationName("Cartly")
.PersistKeysToDbContext<ApplicationDatabaseContext>();
```

### 5. Claims carry the user's id and permissions
`ApplicationClaimsPrincipalFactory` adds two kinds of claims to the ones Identity writes:
- `user_id`, the profile's id;
- one `permissions` claim per permission of the user's roles.

The cookie and the JWT carry the same claims, so the rest of the app can't tell them apart. `ICurrentUser` reads them, and FastEndpoints' `Permissions(...)` checks the `permissions` claims.

`backend/src/Cartly.Infrastructure/Identity/ApplicationClaimsPrincipalFactory.cs`:
```csharp
var roles = await UserManager.GetRolesAsync(user);
foreach (var permission in Role.PermissionsFor(roles))
{
    identity.AddClaim(new Claim(AppClaimTypes.Permission, permission.Value));
}
```

### 6. The security stamp ends sessions
Every 30 minutes (Identity's default), `SecurityStampValidator` compares a cookie's stamp with the account's and rebuilds its claims. A password change or reset changes the stamp, so it ends the other sessions within that interval. A role change reaches them the same way.

Bearer tokens aren't checked against the stamp. They stay valid until they expire, which is why they're short-lived.

### 7. Guessing is slowed and capped
- **Lockout:** after 5 failed passwords an account locks for 5 minutes (Identity's defaults). A locked account and bad credentials get the same 401.
- **Rate limits:** login, registration, the token endpoint and the anonymous account endpoints share the `authentication` policy, 5 requests a minute per address. Creating, previewing and accepting invitations share the `invitations` policy, 20 a minute per signed-in user, so tokens can't be guessed at speed.
- **Timing:** an unknown email is refused at once, without hashing a password, so a sign-in's timing can reveal whether an account exists; the rate limit is what slows anyone trying. Hash a dummy password on that path if this matters to you.
- **Unconfirmed accounts:** a right password on an unconfirmed email is a 403, told only to someone who knows the password.

### 8. Authorization happens in two places
- **Endpoints** check coarse permissions in `Configure()` before anything else runs.
- **Use cases** check rules that depend on the resource ("the list's owner", "your own profile, or anyone's with `users:write`") with `ICurrentUser`, and return `Forbidden`, or `NotFound` when even the resource's existence is private, as with shopping lists.

The frontend hides what a user can't do, but the API always enforces it itself.

## Project conventions
- **Endpoints are authenticated by default.** Mark a public one with `AllowAnonymous()`, give it a rate-limit policy, and add it to the list in `EndpointAuthorization` (a functional test).
- **Web never references `Microsoft.AspNetCore.Identity`** (`LayerDependencyTests`). Account work goes through `IIdentityService`.
- **A new permission** is a `Permission` value, mapped to roles in `Role`. The [Cookbook]({{< relref "guides/cookbook#add-a-permission-and-protect-an-endpoint" >}}) has the recipe.
- **Never log** passwords, tokens, codes or emailed links. Log the user's profile id, never the email.
- **Emailed links are built from `WebApp:Url`,** never from the request's `Host` or `Origin`, which a client controls.
- **Codes go in the link's fragment,** `/auth/confirm-email#userId=…&code=…` and `/auth/reset-password#email=…&code=…` (`WebAppSettings.LinkWithFragment`), never its query string: browsers never send the fragment, so the code stays out of access logs, proxies and `Referer`. The page reads it with `takeFragmentParams` (`frontend/src/app/core/router/fragment-params.ts`), which also takes it out of the address.
- **A failed send never fails the request.** Registration, resend-confirmation and forgot-password log it (the user id, never the address) and answer as usual; the user asks for another link.

## Gotchas and limitations
> [!WARNING]
> **The Data Protection keys are stored unencrypted** in Postgres. Anyone who can read the `data_protection_keys` table can forge session cookies and antiforgery tokens. Protect database access and backups accordingly, or add key encryption at rest (`ProtectKeysWith...`) before handling sensitive data.

> [!WARNING]
> **Signing out doesn't revoke a copied cookie.** `POST /auth/logout` deletes the cookie in that browser, but a copy stays valid until it expires (14 days, sliding) or the security stamp changes. Bearer tokens can't be revoked at all before they expire. Changing the password is the way to end every session.

- **Account existence isn't fully hidden.** Registration answers 409 for a taken email, and a sign-in for an unknown email is refused without checking any password, so response times can differ.
- **Tokens and the cookie don't mix.** The Angular app never uses bearer tokens, and a bearer client gets no antiforgery protection because it needs none.
- **Tests that move the clock** (`factory.Time`) affect the cookie's expiry and the stamp validator. They get their own factory, as `SessionStampValidation` does.
- **Not supported:** two-factor sign-in, external providers and email changes. Identity supports them all; see ADR 013 before adding one.

## Further reading
- [Introduction to Identity](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity), [Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/introduction), [antiforgery](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery), [policy schemes](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/policyschemes), [rate limiting](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit) on Microsoft Learn.
- [OWASP Cross-Site Request Forgery Prevention Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Cross-Site_Request_Forgery_Prevention_Cheat_Sheet.html).
- [CORS and the single origin]({{< relref "guides/frontend#reaching-the-api" >}}) and [Best practices]({{< relref "architecture/best-practices" >}}).
