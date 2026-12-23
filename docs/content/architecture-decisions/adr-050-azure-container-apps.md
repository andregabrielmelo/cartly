---
title: "ADR 050: Azure Container Apps as a second deployment target"
weight: 500
---

# ADR 050: Azure Container Apps as a second deployment target

## Status
Accepted. Decided on 2026-12-23. Amends [ADR 033]({{< relref "architecture-decisions/adr-033-compose-deployment" >}}) (the AppHost can publish to Azure too; the server's Compose deployment doesn't change).

## Context
Cartly runs on one server, from the Compose file the AppHost publishes. ADR 033 set Azure Container Apps aside as more parts and cost than one small app needs, and for the live site that still holds. But the app should also run on a cloud platform, with a managed database, and Aspire can describe that from the same `AppHost.cs`.

Alternatives considered:
- **AWS.** Aspire's own packages cover Azure; on AWS more of the setup would be written and kept by hand.
- **Azure App Service.** The API and the site fit it, but Redis and RabbitMQ would each need another service.
- **Azure Service Bus and Azure Managed Redis** in place of the containers. More managed, but Service Bus would need a second implementation of the email queue ([ADR 049]({{< relref "architecture-decisions/adr-049-emails-through-rabbitmq" >}})), and both add cost.
- **Hand-written Bicep.** A second description of the topology, to keep in step with `AppHost.cs`.

## Decision
**`Deployment:Target=azure` makes the AppHost publish to Azure; without it, it publishes the Compose file as before.** Running locally is the same for both. What only Azure needs is in `AppHost/Extensions/AzureExtensions.cs`.
- **Containers:** `gateway`, `web`, `angular`, `cache` and `messaging` run in one Container Apps environment, each with 0.25 vCPU, 0.5 GiB and one replica at most. Only `gateway` is public, and Azure terminates TLS for it.
- **Scale to zero:** `gateway`, `web` and `angular` stop while nobody uses them. `cache` and `messaging` stay on.
- **Database:** Azure Database for PostgreSQL Flexible Server, on its smallest size (B1ms, 32 GB), with a password kept in Azure Key Vault, so the API connects as it does everywhere else.
- **Migrations:** the API applies them when it starts (`Database:ApplyMigrationsOnStartup`). Container Apps restarts a container that exits, so the Compose file's `migrations` service doesn't fit there.
- **No volumes:** on Container Apps they are network file shares, which neither Redis nor RabbitMQ is made for.
- **Forwarded headers:** the API trusts `100.100.0.0/16`, which covers the ranges Azure reserves in a Container Apps environment.

## Consequences
- One topology, two targets. The published Compose file is the same as before this change.
- The first visit after a quiet spell waits for three containers to start.
- Emails still in the queue are lost when Azure replaces the RabbitMQ container, and a failed one is tried again only while the API is awake. The live site doesn't have either limit.
- `cache`, `messaging`, the database, the image registry and the logs are billed even when nobody visits.
- The database's firewall accepts connections from any Azure address (Aspire's default), so its password is what protects it. A private network would close that, at a higher cost.
- The templates compile, but this target hasn't run on a real Azure subscription yet. [Deploying to Azure]({{< relref "guides/deploying#with-azure-container-apps" >}}) lists what to check the first time.
