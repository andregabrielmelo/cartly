---
title: "Guides"
weight: 30
---

# Guides

How to work in this codebase, step by step. They're written for people and coding agents alike.

- **[How the project fits together]({{< relref "guides/project-map" >}})**: read it first. Where everything lives, what happens to a request on its way through, the vocabulary (endpoint, command, query, handler, specification, query service...) and where to look when you need to change something.
- **[Adding a feature, step by step]({{< relref "guides/adding-a-feature" >}})**: builds a complete `Project` feature, from the domain model to the Angular page and the tests, the way the shopping lists are built. Follow it whenever you add something that has its own data.
- **[Designing the API]({{< relref "guides/api-design" >}})**: read it before adding or changing an endpoint. Resources over actions, which method and status code to use, sorting and searching, and the exceptions Cartly makes on purpose. It follows the Zalando guidelines and Vinay Sahni's pragmatic guide.
- **[The frontend]({{< relref "guides/frontend" >}})**: the UI kit and theme, a table and a dialog, how the app reaches the API with no per-environment URL, and how to show the errors it returns.
- **[Common tasks]({{< relref "guides/cookbook" >}})**: short recipes. Add a permission, make an endpoint public, sort and search a list, send an email, react to a domain event, add a setting, version an aggregate, and more.
- **[Deploying to production]({{< relref "guides/deploying" >}})**: the Docker Compose deployment the AppHost publishes, setting up a server, settings and secrets, migrations, probes, telemetry and backups.

The tools these guides build on each have a page in [The stack]({{< relref "stack" >}}).

The guides show *how*. The rules they follow live in [`AGENTS.md`](https://github.com/andregabrielmelo/cartly/blob/main/AGENTS.md), and the reasons behind them in [Goals & Design Decisions]({{< relref "architecture/design-decisions" >}}) and the [Architecture Decisions]({{< relref "architecture-decisions" >}}). When a guide and a rule disagree, the rule wins, and the guide is the one to fix.
