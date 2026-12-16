# TODO

Open questions and follow-ups to review. Check an item off, or remove it, once it's decided.

- [ ] **Add a autocomplete for shopping list items when user is writing the name based on a catalog.**
- [ ] **Add the best patterns of this project back to its template AppTemplate**
- [ ] **Automate the Compose release.** `deploying.md` ("With Docker Compose") does it by hand: `aspire do push` and `aspire publish` where you build, then `docker compose pull && up -d` on the server.
    - CI builds and pushes `web` and `angular` on a release tag (with the commit as `Deployment__ImageTag`), and attaches the Compose file.
    - Migrations as an automated step before `up -d` (the bundle in a container on the Compose network).
    - A post-deployment check (the app, `/api/auth/antiforgery-token`) and a scripted rollback to the previous tag.
- **Improve the project tests, like frontend tests with playwright, and load tests**
- [ ] **Review whether `EmailAddress` needs a `JsonConverter`.** `System.Text.Json` writes it as an object (`LocalPart`, `Domain` and `Address`) and reads it back through its private `[JsonConstructor]`, which checks nothing. Only the cached current user (`GetCurrentUserQuery`) depends on that today; API responses send `Address` as a string.
    - A converter would write one string and read it through `EmailAddress.Create`, so an invalid value is refused. Add one if an `EmailAddress` is ever read from JSON we didn't write, such as a request body or a message.
    - It changes the cached shape, so it needs a new `GetCurrentUserQuery` cache key (now `v2`).
