# TODO

Open questions and follow-ups to review. Check an item off, or remove it, once it's decided.

- [ ] **Add a autocomplete for shopping list items when user is writing the name based on a catalog.**
- [ ] **Replace Result Class with new Union types if it is worth it**
- [ ] **Create github repositories to share reusable configs accross multiple project like prettier, eslint, editorconfig, etc. And also share reusable code like smart enums , value objects , and behaviors**
- [ ] **Add the best patterns of this project back to its template AppTemplate**
- [ ] **Automate the Compose release.** `deploying.md` ("With Docker Compose") does it by hand: `aspire do push` and `aspire publish` where you build, then `docker compose pull && up -d` on the server.
    - CI builds and pushes `web` and `angular` on a release tag (with the commit as `Deployment__ImageTag`), and attaches the Compose file.
    - Migrations as an automated step before `up -d` (the bundle in a container on the Compose network).
    - A post-deployment check (the app, `/api/auth/antiforgery-token`) and a scripted rollback to the previous tag.
- **Improve the project tests, like frontend tests with playwright, and load tests**
- **Change how e-mail senders and e-mail templates work. Avoid multiple e-mail senders (one would be better), and there should be a better way to represent e-mails templates in HTML**
- **Result object to the new result union type**
- **Use domain events where it makes sense, like when creating a user and sending a conformation e-mail**
