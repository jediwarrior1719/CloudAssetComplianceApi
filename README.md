# CloudAssetComplianceApi

A lightweight, thread-safe RESTful Web API built with **C# and ASP.NET Core (.NET)** to track cloud server inventory, monitor service health, and audit compliance status across regulated environments (such as Azure Government and GCC High).
NOTE: Hosted on Azure App Service Free F1 tier- please allow 15-20 seconds for initial cold start wake-up. 

## Architecture & Engineering Highlights

* **RESTful API Design:** Implements standard HTTP verbs (`GET`, `POST`, `PATCH`) with explicit status codes (`200 OK`, `201 Created`, `400 Bad Request`, `404 Not Found`) and query-parameter filtering (`?onlyNonCompliant=true`).
* **Thread-Safe Data Layer:** Uses `ConcurrentDictionary<int, CloudAsset>` and `Interlocked` atomic counters to prevent race conditions under concurrent API requests, paired with immutable C# `record` types.
* **Dependency Injection (DI):** Decouples the HTTP routing layer from the `AssetRepository` data store, allowing seamless migration from in-memory storage to **Azure SQL Database** or **Entity Framework Core**.
* **Cloud-Native Security & DevSecOps:**
  * **Zero Hardcoded Secrets:** Reads sensitive configuration values via `IConfiguration` backed by **Azure Key Vault** and a system-assigned **Managed Identity** (RBAC least-privilege access).
  * **Transport Security:** Enforces HTTPS redirection (`UseHttpsRedirection`) to meet baseline encryption standards.
  * **Operational Telemetry:** Includes a `/health` diagnostic endpoint for Azure App Service health probes and **Application Insights** monitoring.
  * **Production Hardening Note:** Interactive Swagger UI is enabled in this demo build for reviewer testing; in production deployments, it is gated behind `app.Environment.IsDevelopment()` to minimize attack surface.

## API Endpoints

| Method | Endpoint | Description |
| :--- | :--- | :--- |
| `GET` | `/health` | Returns service health status, environment name, Key Vault connection check, and UTC timestamp. |
| `GET` | `/api/assets` | Lists all tracked cloud assets. Supports optional `?onlyNonCompliant=true` query filter. |
| `GET` | `/api/assets/{id}` | Retrieves a single asset by numeric ID (returns `404` if not found). |
| `POST` | `/api/assets` | Registers a new cloud asset with input validation (returns `201 Created`). |
| `PATCH` | `/api/assets/{id}/compliance` | Updates an asset's compliance status (`?isCmmcCompliant=true` or `false`) and refreshes `LastPatchedUtc` upon remediation. |


## Tech Stack
* **Language & Framework:** C#, ASP.NET Core Minimal APIs (.NET)
* **Cloud & Security:** Microsoft Azure App Service, Azure Key Vault, Managed Identity (RBAC), Application Insights
* **CI/CD & Tooling:** Git, GitHub Actions, OpenAPI / Swagger
