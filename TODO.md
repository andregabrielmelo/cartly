# TODO

Open questions and follow-ups to review. Check an item off, or remove it, once it's decided.

- [ ] **Add a autocomplete for shopping list items when user is writing the name based on a catalog.**
- [ ] **Add the best patterns of this project back to its template AppTemplate**
- [ ] **Automate the Compose release.** `deploying.md` ("With Docker Compose") does it by hand: `aspire do push` and `aspire publish` where you build, then `docker compose pull && up -d` on the server.
    - CI builds and pushes `web` and `angular` on a release tag (with the commit as `Deployment__ImageTag`), and attaches the Compose file.
    - Migrations as an automated step before `up -d` (the bundle in a container on the Compose network).
    - A post-deployment check (the app, `/api/auth/antiforgery-token`) and a scripted rollback to the previous tag.
- **Improve the project tests, like frontend tests with playwright, and load tests**
- **Analyze more result pattern X throwing exceptions. Result pattern should be for users and exceptions for developers mostly**
- **There is no reason to return the whole DTO during Create and Delete use cases, save some exceptions. But currently the DTO is returned because the version is needed**
- **Implement Jobs for things like e-mail sending. A job is good to queue things and making sure some action is taken, like sending an e-mail again if it failed somehow**
