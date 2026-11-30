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

- [ ] **Review the concurrency handling (ADR 020).**
  - **Today:**
    - each aggregate under optimistic locking (`IOptimisticLock`) increases its own `int` version (`IncreaseVersion()`) on every real change, and EF checks it as a concurrency token (ADR 024); the repository turns a lost race into `ConcurrencyConflictException`;
    - `Web/Middleware/ConcurrencyConflictMiddleware` answers it with 409;
    - a stale `If-Match` is checked by the use case before changing anything, and is 412;
    - item intents retry through `ItemWrite` and `ConcurrencyRetry` (three attempts, discarding what was loaded, then the exception goes on to the middleware).
  - **Questions:**
    - Should "an action that is safe to retry" be its own concept? For example a marker interface on the command (`IRetryOnConcurrencyConflict`) and a Mediator pipeline behavior that retries it, in place of the `ItemWrite` and `ConcurrencyRetry` wrappers.
    - If so, where does that behavior live (UseCases or `Web/Behaviors`), and how does it discard the loaded data (`IPersistenceSession.DiscardChanges`)?
    - A hand-written loop or [Polly](https://www.pollydocs.org/)? Is a backoff with jitter worth it?
    - How do we keep 412 (the client's precondition failed) and 409 (a conflicting state, or a lost race) apart on every path?
  - Keep the race tests green: `ShoppingListItemPatch.ChecksTwoItemsAtTheSameTimeWithoutLosingEither` and `ShoppingListPatch.AnswersOnlyOkOrConflictWhenWritesRaceWithoutIfMatch`.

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
