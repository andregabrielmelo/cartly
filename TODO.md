# TODO

Open questions and follow-ups to review. Check an item off, or remove it, once it's decided.

- [ ] **Add a autocomplete for shopping list items when user is writing the name based on a catalog.**
- [ ] **Replace Result Class with new Union types if it is worth it**
- [x] **Create github repositories to share reusable configs accross multiple project like prettier, eslint, editorconfig, etc. And also share reusable code like smart enums , value objects , and behaviors**
    - Done: one GitHub repository per package, each published: `Redakas.SharedKernel` 2.0.0, `Redakas.Results`, `Redakas.Enumerations`, `Redakas.ValueObjects`, `Redakas.Mediator` and `Redakas.EntityFrameworkCore` 1.0.0 on nuget.org, and `@redakas/prettier-config`, `@redakas/tsconfig` and `@redakas/eslint-config` 1.0.0 on npm; the reusable workflows and templates in the `workflows` repository. Cartly takes `Redakas.SharedKernel` 2.0.0 (ADR 041) and none of the others yet.
    - Left in those repositories: add each one's trusted publishing policy on nuget.org or npm, and allow GitHub Actions to create pull requests, so release-please can release the next versions.
- [ ] **Add the best patterns of this project back to its template AppTemplate**
- [ ] **Automate the Compose release.** `deploying.md` ("With Docker Compose") does it by hand: `aspire do push` and `aspire publish` where you build, then `docker compose pull && up -d` on the server.
    - CI builds and pushes `web` and `angular` on a release tag (with the commit as `Deployment__ImageTag`), and attaches the Compose file.
    - Migrations as an automated step before `up -d` (the bundle in a container on the Compose network).
    - A post-deployment check (the app, `/api/auth/antiforgery-token`) and a scripted rollback to the previous tag.
- **Improve the project tests, like frontend tests with playwright, and load tests**
- **Change how e-mail senders and e-mail templates work. Avoid multiple e-mail senders (one would be better), and there should be a better way to represent e-mails templates in HTML**
- **Result object to the new result union type**
- **Use domain events where it makes sense, like when creating a user and sending a conformation e-mail**
