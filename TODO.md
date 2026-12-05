# TODO

Open questions and follow-ups to review. Check an item off, or remove it, once it's decided.

- [ ] **Review how aggregates are shaped: return types, failures and child entities.**
  - **Today:**
    - aggregate actions return `Result` (a refusal a user can cause) or `void` (it can't fail), never `this`; `User` was changed to match;
    - programming errors throw (`Guard.Against`, mixed currencies in `EnsureCurrency`, an Owner passed to `AddMember`);
    - the domain keeps its own checks even when a request validator repeats them, and the use case names the field (`ResultFields.ForField`);
    - child entities (`ShoppingListItem`, `ShoppingListMember`) sit next to the root, with `internal` mutators.
  - **Questions:**
    - When should an aggregate return a `Result`, and when should it throw? Is "a user can cause it" the right line, or should every invariant that input can break be a `Result`?
    - Should an action ever return a value (the item it added, a copy), or should callers read it from the aggregate?
    - Is there a better home for invariants that validators repeat, so the duplication stays small?
    - How should children be separated from the root (folders, namespaces, `internal` mutators, value objects that belong to one child)?
    - When should a child become its own aggregate, as `ListInvitation` is?
    - Where do rules that span children live (the item and member limits)?
    - When does a parameter object (`ShoppingListItemChanges`) beat many arguments?
  - Compare ardalis/CleanArchitecture, jasontaylordev/CleanArchitecture, NimblePros/eShopOnWeb and Vaughn Vernon's aggregate design rules. Record the answer in `AGENTS.md` §5 and an ADR, then bring the aggregates in line.

- [ ] **Review how aggregates and their relations are structured in the use cases and endpoints.**
  - **Today:**
    - **UseCases:** one top-level folder per aggregate (`Users/`, `ShoppingLists/`, `Invitations/`), with the list's children nested under it (`ShoppingLists/Items/{Add,Update,Remove}`, `ShoppingLists/Members/{Leave,Remove}`).
    - **Web:** `Endpoints/ShoppingLists/Items/{Add,Update,Remove}` and `Endpoints/ShoppingLists/Members/{AddMember,RemoveMember}` follow the same nesting.
    - **Routes:** children are sub-resources of the list: `/shopping-lists/{id}/items/...`, `/shopping-lists/{id}/members/...`, `/shopping-lists/{id}/invitations`.
    - **Mismatches between the layers:**
      - leaving is `UseCases/ShoppingLists/Members/Leave` but `Web/Endpoints/ShoppingLists/Leave`;
      - accepting an invitation is `UseCases/Invitations/Accept` but `Web/Endpoints/ShoppingLists/Members/AddMember` (`POST /shopping-lists/{id}/members`);
      - invitations are their own aggregate and top-level in UseCases and Web, but their routes live under the list (`/shopping-lists/{id}/invitations`);
      - the children's folders are named differently (`Items/Add` against `Members/AddMember`).
    - **The DTOs:** `ShoppingListDto` is the list's properties and relations (items, members, the owner and the members' users as `UserDto`), with the users filled in only when the list is read.
  - **Questions:**
    - What decides a folder's place: the aggregate (Core), the use case's subject, or the route? Should all three layers always match, and which one wins when they can't?
    - How are children named and nested (`Items/Add` or `Items/AddItem`), and are they the same in UseCases and Web?
    - Where does an operation that touches two aggregates live (accepting an invitation uses it and adds a member to the list)?
    - Is an aggregate that only exists for another (`ListInvitation` for `ShoppingList`) nested under it in UseCases and Web, as its routes are, or top-level as an aggregate?
    - How do a DTO's relations to other aggregates look (ids only, a `UserDto`, a summary), when are they loaded, and who fills them in?
    - How do the frontend's features (`features/shopping-lists`, `features/invitations`) map to the same structure?
  - Settle it together with the aggregate shape task above. Compare ardalis/CleanArchitecture (folders by aggregate), jasontaylordev/CleanArchitecture (`TodoLists` and `TodoItems` side by side) and NimblePros/eShopOnWeb. Record the rule in `AGENTS.md`, `docs/content/guides/project-map.md` and an ADR, then move the folders that don't follow it.

- [ ] **Review the concurrency handling (ADR 020).**
  - **Today:**
    - each aggregate under optimistic locking (`IHasOptimisticLock`) has an `int` version that `OptimisticLockInterceptor` raises on every save that changes it, children included, and EF checks it as a concurrency token (ADR 024); the repository turns a lost race into `ConcurrencyConflictException`;
    - `Web/Middleware/ConcurrencyConflictMiddleware` answers it with 409;
    - a stale `If-Match` is checked by the use case before changing anything, and is 412;
    - nothing retries a lost race: every write saves once, and the client reloads and decides (ADR 024).
  - **Decided:** no retries, so no retry concept, pipeline behavior, `IPersistenceSession` or Polly. `ConcurrencyRetry` and `ItemWrite` were removed; revisit only if real use shows too many 409s for writes that would be safe to apply again.
  - **Questions:**
    - How do we keep 412 (the client's precondition failed) and 409 (a conflicting state, or a lost race) apart on every path?
  - Keep the race tests green: `ShoppingListItemPatch.ChecksTwoItemsAtTheSameTimeWithoutLosingAnUpdate`, `ShoppingListPatch.AnswersOnlyOkOrConflictWhenWritesRaceWithoutIfMatch` and `ShoppingListMembersPost.LetsOnlyOneOfTwoRacingPeopleUseASingleUseInvitation`.

- [ ] **Find a better home for `WebAppSettings`.**
  - **Today:**
    - `Infrastructure/Email/WebAppSettings` holds `WebApp:Url`, the web app's origin, and `Link(path)`, which builds an absolute link from it;
    - it's bound and validated at startup in `Web/Configurations/OptionConfigurations`, set by the AppHost (`WebApp__Url`, the Angular endpoint) and by the tests (`ClientUrl`);
    - it's read by `IdentityService` (the confirmation and reset links) and `EmailNotificationService` (the `/invite#t=` link). So it isn't only about email, but it lives in `Email/`.
  - **The rule that must survive:** the origin comes from configuration, never from the request. A client sets `Host` and `Origin`, so building links from them would let anyone send a reset email that points to another site.
  - **Questions:**
    - Is `Email/` the wrong folder? Should it move to a neutral place in Infrastructure (`Infrastructure/WebApp/` or `Configuration/`), since Identity uses it too?
    - Should link building move to the layer that already knows about the web app? For example, a UseCases port (`IAppLinks`: confirmation, reset and invitation links), implemented in Web, which already binds and validates `WebApp:Url`. Infrastructure would then ask for links instead of reading the setting.
    - Or do the links belong next to the routes they point to (`/auth/confirm-email`, `/auth/reset-password`, `/invite`), which are the Angular app's? Who owns those paths today, and should one place list them?
    - What changes for the tests (`ClientUrl` in the functional factory and the integration fixture), and for `OptionsRegistration`?
  - Keep `WebApp:Url` validated at startup, keep it out of the request, and record the choice in `CLAUDE.md`'s Email section.

- [ ] **Review how invitation tokens are made and stored (`InvitationTokens`).**
  - **Today:**
    - `UseCases/Invitations/InvitationTokens` is a static class (plain BCL, so not a port): `New()` makes 32 random bytes (`RandomNumberGenerator`), written as base64url (`System.Buffers.Text.Base64Url`), and `Hash(token)` is the SHA-256 of its UTF-8 bytes.
    - `CreateInvitationHandler` calls `New()` and stores only the hash (`ListInvitation.Create(byte[] tokenHash, ...)`, `token_hash`, unique index), and the token is returned once.
    - Preview and accept look the invitation up by `Hash(token)` (`ListInvitationByTokenHashSpecification`).
    - The link carries the token in the fragment (`/invite#t=`), so it never reaches a server log. The `invitations` rate limit and one 404 for every unusable token cover guessing.
    - Tests: `InvitationTokensNew` and `InvitationTokensHash` (unit), and the invitation endpoints (functional).
  - **Questions:**
    - **Primitives:** should the token and its hash be value objects (Vogen `InvitationToken`, `InvitationTokenHash`) instead of `string` and `byte[]`, so a raw token can't be stored by mistake or a hash passed where a token is expected?
    - **Where it lives:** should making the token belong to the aggregate (`ListInvitation.Create` makes it and hands it back once), stay a use-case helper, or become a port (`IInvitationTokenGenerator`) so tests can pick the token?
    - **Hashing:** is plain SHA-256 enough for a 256-bit random token (no salt needed, since a guess can't be precomputed)? Or should it be an HMAC with a server-side key, so a database leak alone can't be checked against links found elsewhere? What would rotating that key mean for open invitations?
    - **Format:** should tokens carry a recognizable prefix (as GitHub's `ghp_` does), so secret scanners and people spot a leaked link, and is 32 bytes the right length?
    - **Lookup:** a lookup by an indexed hash doesn't compare secrets in a way whose timing depends on them. Confirm that, and that every failure (unknown, expired, revoked, used up, another list) stays one indistinguishable 404.
    - **The same pattern elsewhere:** Identity's confirmation and reset codes are its own data-protected tokens. Should invitations share anything with them, or stay separate on purpose?
  - Record the answer in ADR 021 and `CLAUDE.md`'s Sharing paragraph. Keep the token out of URLs' paths and queries, out of logs, and returned only once.

- [ ] **Review `ResultFields`: how validation errors get their request field.**
  - **Today:**
    - `UseCases/ResultFields` has two extension methods on `Result` and `Result<T>`:
      - `ForField(field)` names every validation error that has no field;
      - `ForField(field, errorCode)` names only the unnamed errors carrying that code.
    - They build new `ValidationError`s (with the same message, code and severity) instead of changing the existing ones, because `AccountErrors`' results are shared `static readonly` instances.
    - The errors come without a field on purpose: `Money.Create` and `Quantity.Create` (Core) and the `AccountErrors` that Infrastructure translates Identity's codes into don't know which request field a value came from.
    - The use cases name the field after their command, 10 call sites in all:
      - adding and updating an item (`quantity`, `unitPrice`);
      - register (`password`);
      - reset password (`code`, `newPassword`);
      - change password (`currentPassword`, `newPassword`);
      - confirm email (`code`).
    - Tested once by `ResultFieldsForField`.
  - **Questions:**
    - Keep the helper, or inline the mapping into each use case? Inlining repeats 6–8 lines per call site, and each copy must not change the shared `AccountErrors` instances.
    - Is the use case the right place to name the field, or should the endpoint do it (it's the one that knows the request's shape), or a Mediator behavior keyed by the command?
    - Would the domain and `AccountErrors` be better off returning a semantic error (an error code alone) and leaving all field naming to Web, as the account errors already half do?
    - Should the request validators cover every case so the domain's `Invalid` never reaches a client, keeping `ResultFields` only as a safety net?
    - Do the field names belong in constants shared with the requests (`nameof` on the request's property), so renaming a request field can't leave a stale name behind?
  - Record the choice in `AGENTS.md` and `CLAUDE.md`'s value objects and account flows notes.

- [ ] **Review `EntityTags`: ETags and `If-Match`.**
  - **Today:**
    - `Web/Extensions/EntityTags` writes a list's version as a strong ETag (`SetETag`, `"7"`; GET, create and every write that returns the list).
    - `ExpectedVersion(ifMatch)` reads `If-Match` back into an `int?`:
      - `null` when it's absent or `*` (no precondition);
      - `Unmatchable` (0, since versions start at 1) when it's weak or malformed, so it's a 412 instead of being ignored;
      - otherwise the version.
    - Only list PATCH and DELETE read it. The use case compares it with the loaded version (`ConcurrencyResults.Matches`) and answers 412, separate from the 409 for a lost race at save time (ADRs 020 and 024).
    - `SetETag` was inlined into its callers (`CreateEndpoint`, `ShoppingListRecord.ToResponse`), so the `"<version>"` format is written in two places and parsed in a third.
  - **Questions:**
    - **Hand-rolled or ASP.NET Core's typed headers?** `Microsoft.Net.Http.Headers.EntityTagHeaderValue`, `Request.GetTypedHeaders().IfMatch` and `Response.GetTypedHeaders().ETag` parse quoting, weak tags, `*` and lists. Today a list (`If-Match: "6", "7"`) counts as unmatchable, although RFC 9110 allows one and asks for a match against any of them.
    - **One home for the format:** should the format (write) and the parsing (read) stay together, or is it fine for each endpoint to write it inline? If inline, what keeps them in step: a test that a GET's ETag is accepted by PATCH's `If-Match`?
    - **`Unmatchable`:** is a sentinel `0` the right way to say "malformed, never matches", or should parsing return a result (`None`, `Any`, `Tags`) the use case can't misread?
    - **Scope:** should item writes and member changes honor `If-Match` too, or keep relying on the 409 at save time? Should GET support `If-None-Match` with 304 for cheap reloads?
    - **Placement:** is the 412 check better in the use case (today) or in a reusable endpoint pre-processor, given it needs the loaded aggregate's version?
  - Keep strong comparison for `If-Match`, 412 and 409 distinct, and the functional tests green (`ShoppingListPatch`, `ShoppingListDelete`, the ETag assertions). Record the choice in ADR 020's update and `CLAUDE.md`.

- [ ] **Add items to a list from messages, emails and audio.**
  - Paste or forward a message ("milk, 2 kg rice, eggs"), send an email, or record a voice note, and the app turns it into items on a list.
  - **Questions:**
    - How to parse free text into items with quantities and units: rules, or a language model?
    - Speech to text: on the device, or a service? What happens to the audio afterwards (privacy)?
    - Does the user confirm the items before they're added?
    - Which channels: a share target in the app, an email address per list, a messaging bot?

- [ ] **Turn the store into a `Store` aggregate.**
  - Today a list has a free-text `StoreName`. Users should be able to register their supermarkets and link a list to one.
  - **Questions:**
    - Are stores per user, shared by a list's members, or global?
    - What happens to a list when its store is deleted?
    - How are the existing text values migrated?
    - Later: prices per store, together with the price history (roadmap Milestone 2).

- [ ] **A Cartly Discord bot.**
  - People ask the bot, in a Discord server or a direct message, to work with their lists:
    - list their shopping lists;
    - list a list's items, with its total;
    - add, change, check and remove items ("add 2 liters of milk to Groceries").
  - **In stages, the simplest first:**
    1. **Slash commands and text messages** (`/add milk 2 l`, `/items Groceries`), parsed by rules.
    2. **Voice messages:** the bot downloads the audio, turns it into text with speech to text, and handles it as a text command.
    3. **Voice channels, later:** the bot joins a channel and listens ("Hey Cartly, add milk"). This needs Discord voice connections, Opus decoding, voice activity detection, speech to text and, for spoken answers, text to speech. It's much more work for the same commands, so it comes last.
  - **Shape:** text, voice messages and voice channels all end in the same command interpretation, which calls Cartly's existing use cases. The bot adds no rules of its own, so access (`ShoppingListAccess`), concurrency (ADR 020) and validation stay where they are.
  - **Questions:**
    - **Where it runs:** a separate project (`Cartly.DiscordBot`, a worker in the AppHost) calling the API with a bearer token (ADR 018), or inside the API? A separate client of the API keeps the layers as they are.
    - **Linking accounts:** how does a Discord user prove they own a Cartly account (a one-time code shown in the app, or OAuth)? Where is the link kept, and how is it revoked? The bot must never act for an unlinked user.
    - **Which list:** a default list per user or per Discord channel, or always named in the command?
    - **Confirming:** speech to text and language models make mistakes ("six liters" for "two liters"). The bot should show what it understood, and ask before ambiguous or destructive changes (removing, or several items at once).
    - **Libraries and services to compare:** NetCord or Discord.Net for the bot (NetCord supports receiving voice); Whisper or another speech-to-text service, or one running locally; a language model with structured output, or rules, to interpret free text; FFmpeg for audio, Silero for voice activity detection.
    - **Privacy and cost:** what happens to the audio after it's transcribed, which data leaves Cartly for outside services, and rate limits per Discord user.
  - Shares the parsing and confirmation questions with the task above (items from messages, emails and audio): settle them once for both.

- [ ] **Money and Quantity: what Fowler's patterns have that Cartly deliberately doesn't.**
  - Not work to do now (YAGNI): a decision to revisit when a feature needs one of these. `Money` and `Quantity` follow Fowler's [Money](https://martinfowler.com/eaaCatalog/money.html), [Quantity](https://martinfowler.com/eaaDev/quantity.html) and [Value Object](https://martinfowler.com/bliki/ValueObject.html) where Cartly needs them: immutable, the amount with its currency or unit, `Add` refusing another currency, rounding to the currency's minor units.
  - **Left out, each with its reason:**
    - **Subtraction, comparison and conversions.** No `Subtract`, no `<`/`>` (budgets went away with the simple list), no conversion between currencies (a list has one, fixed when it's created) or between units, and no arithmetic on quantities (adding 500 g to 1 kg). Nothing needs them, and `ConvertTo` and `Dimension` were removed on purpose. Add one with the feature that needs it, with its own tests, for example comparison for a budget, or unit conversion for a price per kilogram.
    - **Printing and parsing inside `Money`.** Formatting is the reader's locale, so it belongs to the frontend (`Intl.NumberFormat`), and the API sends a decimal amount with the currency code. `Money.ToString` is for logs and tests only.
    - **Half-even (banker's) rounding.** Receipts round halves away from zero, and so does `Currency.Round` (documented on `Money`). Revisit only if Cartly ever has to match a system that rounds half to even.
  - **Already decided, for reference:** an amount more precise than the currency gets its own type, never a looser `Money` (backlog: unit prices more precise than the currency); splitting a cost uses `Money.Allocate(ratios)`, added with cost splitting (backlog).

- [ ] **Add a autocomplete for shopping list items when user is writing the name based on a catalog.**
- [ ] **Add frontend tests with playwright.**
- [ ] **Add load tests.**
- [ ] **Add turborepo or nx**
- [ ] **Replace Result Class with new Union types if it is worth it**
- [ ] **Create github repositories to share reusable configs accross multiple project like prettier, eslint, editorconfig, etc. And also share reusable code like smart enums , value objects , and behaviors**
- [ ] **Add the best patterns of this project back to its template AppTemplate**
- [ ] **Migrate the AppHost off the obsolete `Aspire.AppHost.Sdk` (ASPIRE012).** Aspire 17 replaces it with `Microsoft.NET.Sdk` plus `Aspire.Hosting.AppHost` (the API already uses `Aspire.Hosting.Dotnet`'s `AddDotnetProject`). The dashboard and DCP then come from the installed Aspire CLI bundle, so every machine and CI agent that builds the AppHost (the Aspire tests too) needs the Aspire CLI. The warning is suppressed with a reason until then (`Cartly.AppHost.csproj`). See https://aka.ms/aspire/diagnostics/aspire012.
- [ ] **Harden SSH config on web server. Maybe create a repo for the hardened SSH config so I do not need to keep repeating this step**
