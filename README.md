# AuthApp

AuthApp is a multi-project .NET 10 demo that splits authentication and business operations across a web UI, an API boundary, and a backend authority. It demonstrates:

- ASP.NET Core Identity-backed sign-in for the web app
- Personal access token (PAT) creation and rotation
- PAT-to-JWT exchange through a service boundary
- Role-based authorization across web and API surfaces
- A small end-to-end demo flow for manager and reports actions

## Solution structure

| Project | Purpose |
| --- | --- |
| `AuthApp.Web` | Main Blazor Server web app with sign-in, admin pages, and token self-service |
| `AuthApp.Api` | API boundary that exchanges PATs for JWTs and exposes role-protected endpoints |
| `AuthApp.Service` | Backend authority that owns token issuance and demo business operations |
| `AuthApp.Client` | Demo client for exchanging PATs and calling the API |
| `AuthApp.Data` | Persistence model and database access layer |
| `AuthApp.Common` | Shared auth constants and helpers |
| `AuthApp.Contracts` | Shared service contracts |

## Architecture

This repository should be read as a **reference implementation of the flow**, not as a prescription for a specific stack.

The current sample uses:

- ASP.NET Core and Blazor for the web and client-facing apps
- SQLite and EF Core for persistence
- REST between the client and API
- gRPC between the API and backend service

Those are replaceable implementation choices. The same design would work with:

- PostgreSQL, SQL Server, MySQL, MongoDB, or another persistence store
- REST, gRPC, messaging, or another service-to-service communication layer
- a different identity system, backend framework, or business application

What matters is the responsibility split:

1. A **user-facing application** signs users in and lets them manage long-lived credentials such as PATs.
2. A **client application** presents a PAT when it needs API access.
3. An **API boundary** accepts that PAT, asks a trusted backend to validate it, and receives short-lived JWTs in return.
4. The API boundary authorizes incoming JWTs for protected endpoints.
5. A **backend authority** owns the rules for token issuance, token refresh, and privileged business operations.

### Architecture diagram

```mermaid
flowchart LR
    User[User or operator]
    Web[User-facing application<br/>AuthApp.Web]
    Client[Client application<br/>AuthApp.Client]
    Api[API boundary<br/>AuthApp.Api]
    Service[Backend authority<br/>AuthApp.Service]
    Data[(Persistence layer<br/>AuthApp.Data)]
    Shared[Shared contracts and helpers<br/>AuthApp.Contracts + AuthApp.Common]

    User --> Web
    User --> Client
    Web --> Data
    Client --> Api
    Api --> Service
    Service --> Data
    Web -. shared models and auth constants .-> Shared
    Client -. shared models and auth constants .-> Shared
    Api -. shared models and auth constants .-> Shared
    Service -. shared models and auth constants .-> Shared
```

## Implementation overview

### 1. User-facing application

`AuthApp.Web` represents the operator or end-user experience.

Its responsibilities are:

- authenticating the human user
- exposing pages to inspect roles and permissions
- creating, rotating, and revoking personal access tokens
- providing admin surfaces for managing which roles a user or token can hold

In another system, this could be a SPA, server-rendered app, desktop admin tool, or internal portal. The key idea is that humans manage durable credentials here, not in the machine-to-machine client.

### 2. Client application

`AuthApp.Client` represents an external consumer or companion app.

Its responsibilities are:

- collecting a PAT from the user or another secure source
- exchanging that PAT for a short-lived access token and refresh token
- attaching the access token to downstream API calls
- refreshing the access token when needed
- presenting success or authorization failures back to the user

The current sample is a simple UI, but this role could also be played by a mobile app, CLI tool, background worker, partner integration, or browser SPA.

### 3. API boundary

`AuthApp.Api` is the public-facing boundary for protected machine calls.

Its responsibilities are:

- exposing stable HTTP endpoints to clients
- exchanging PATs for JWTs through the backend authority
- validating JWTs on later requests
- enforcing authorization policies close to the public endpoint surface
- translating backend failures into client-facing HTTP responses

This layer is useful even when the backend could theoretically be called directly, because it gives you one place for transport concerns, public contracts, rate limiting, auditing, response shaping, and policy enforcement.

### 4. Backend authority

`AuthApp.Service` is the source of truth for security-sensitive decisions.

Its responsibilities are:

- validating PATs
- deciding which roles are granted to a token at exchange time
- issuing short-lived JWT access tokens
- issuing and rotating refresh tokens
- serving protected business operations once the caller is trusted

This separation means the API boundary does not invent security facts on its own. It delegates trust decisions to the backend authority that owns the underlying rules and data.

### 5. Persistence layer

`AuthApp.Data` stores the durable state needed by the rest of the system.

In this sample that includes:

- users
- roles
- personal access tokens
- refresh tokens
- trusted API client registrations

The important architectural idea is not the specific database product. It is that persistent identity and token state live in a durable store that the authority layer can query consistently.

### 6. Shared contracts and helpers

`AuthApp.Contracts` and `AuthApp.Common` keep the different processes aligned.

They provide:

- shared request and response contracts
- role and policy names
- token-related helpers
- auth constants used across multiple projects

In other stacks this could be shared schema files, generated API clients, protobuf/OpenAPI definitions, a common package, or carefully versioned interface documents.

## Responsibility map

```mermaid
flowchart LR
    Web[User-facing application]
    Client[Client application]
    Api[API boundary]
    Service[Backend authority]
    Data[Persistence layer]

    Web --> Web1[Human sign-in]
    Web --> Web2[PAT management]
    Web --> Web3[Admin and role management]

    Client --> Client1[PAT collection]
    Client --> Client2[Token exchange]
    Client --> Client3[Access token usage]
    Client --> Client4[Refresh handling]

    Api --> Api1[Public endpoints]
    Api --> Api2[JWT validation]
    Api --> Api3[Authorization policies]
    Api --> Api4[Response translation]

    Service --> Service1[PAT validation]
    Service --> Service2[JWT issuance]
    Service --> Service3[Refresh rotation]
    Service --> Service4[Business operations]

    Data --> Data1[Users and roles]
    Data --> Data2[Personal access tokens]
    Data --> Data3[Refresh tokens]
    Data --> Data4[Trusted clients]
```

## End-to-end token flow

The current implementation follows this sequence:

1. A user signs in to `AuthApp.Web`.
2. The user creates or uses a PAT.
3. `AuthApp.Client` sends the PAT to `AuthApp.Api`.
4. `AuthApp.Api` calls `AuthApp.Service` to validate the PAT and issue JWTs.
5. `AuthApp.Service` checks the persisted token and role data in `AuthApp.Data`.
6. `AuthApp.Api` returns the issued access token and refresh token to the client.
7. `AuthApp.Client` calls protected endpoints with the access token.
8. `AuthApp.Api` authorizes the JWT and forwards approved work to `AuthApp.Service`.
9. `AuthApp.Client` uses the refresh token to obtain a new access token when the old one expires.

### Token exchange sequence

```mermaid
sequenceDiagram
    actor U as User
    participant W as User-facing application
    participant C as Client application
    participant A as API boundary
    participant S as Backend authority
    participant D as Persistence layer

    U->>W: Sign in
    U->>W: Create or copy PAT
    U->>C: Provide PAT
    C->>A: Exchange PAT for tokens
    A->>S: Validate PAT and request JWTs
    S->>D: Load token, roles, and client data
    D-->>S: Token and authorization state
    S-->>A: Access token + refresh token
    A-->>C: Token response
    C->>A: Call protected endpoint with access token
    A->>A: Validate JWT and enforce policy
    A->>S: Forward authorized operation
    S-->>A: Business response
    A-->>C: API response
    C->>A: Refresh access token when needed
    A->>S: Validate refresh token and rotate
    S->>D: Persist refresh token changes
    S-->>A: Replacement token pair
    A-->>C: Refreshed access token
```

## Why the pieces are split this way

This design is meant to show a reusable pattern:

- **The web app owns human workflows.**
- **The client owns machine-facing token usage.**
- **The API owns public endpoint behavior.**
- **The backend authority owns trust decisions and business rules.**
- **The persistence layer owns durable security state.**

You can swap out the storage engine, transport protocol, or application framework without changing that responsibility model.

## Prerequisites

- .NET 10 SDK
- A trusted local ASP.NET Core HTTPS development certificate

If needed:

```bash
dotnet dev-certs https --trust
```

## Run the solution

Build everything:

```bash
dotnet build AuthApp.slnx
```

Run the projects in separate terminals:

```bash
dotnet run --project AuthApp.Service
dotnet run --project AuthApp.Api
dotnet run --project AuthApp.Web
dotnet run --project AuthApp.Client
```

Default development URLs:

| Project | URL |
| --- | --- |
| `AuthApp.Service` | `https://localhost:7178` |
| `AuthApp.Api` | `https://localhost:7181` |
| `AuthApp.Web` | `https://localhost:7194` |
| `AuthApp.Client` | `https://localhost:7092` |

## Seeded demo accounts

These users are created automatically by the web app and service:

| User | Password | Roles |
| --- | --- | --- |
| `admin@authapp.demo` | `Passw0rd!` | `Admin`, `ApiAccess` |
| `manager@authapp.demo` | `Passw0rd!` | `Manager`, `ApiAccess` |
| `reports@authapp.demo` | `Passw0rd!` | `Reports`, `ApiAccess` |
| `user@authapp.demo` | `Passw0rd!` | none |

Seeded PATs:

- `demo-admin-token`
- `demo-manager-token`
- `demo-reports-token`

## Demo walkthrough

### Web app

Open `AuthApp.Web` to:

- sign in with a seeded user
- review the authenticated user and roles
- create, rotate, and revoke personal access tokens
- manage demo role assignments from the admin pages

### API demo client

Open `AuthApp.Client` to:

1. exchange a PAT for JWTs
2. call `/me`
3. create a manager-only demo job
4. submit a manager review decision
5. fetch a reports-only demo report

## API endpoints

`AuthApp.Api` exposes these main endpoints:

| Method | Route | Notes |
| --- | --- | --- |
| `POST` | `/auth/pat-login` | Exchange a PAT for an access token and refresh token; PAT can be sent in the body or `X-Personal-Access-Token` |
| `POST` | `/auth/refresh` | Refresh an access token |
| `GET` | `/me` | Requires authentication |
| `POST` | `/demo/jobs` | Requires `Manager` and `ApiAccess` |
| `POST` | `/demo/requests/{requestId}/decision` | Requires `Manager` and `ApiAccess` |
| `GET` | `/demo/reports/{reportName}` | Requires `Reports` and `ApiAccess` |

In development, Swagger UI is available at:

```text
https://localhost:7181/swagger
```

The generated Swagger document is available at:

```text
https://localhost:7181/swagger/v1/swagger.json
```

Use the **Authorize** button in Swagger UI with either:

- a PAT in `X-Personal-Access-Token` for `/auth/pat-login`
- a bearer token returned by `/auth/pat-login` or `/auth/refresh` for protected endpoints

After a successful `/auth/pat-login` call in Swagger UI, the returned access token is automatically applied to the `Bearer` security definition.

## Notes

- `AuthApp.Api` is configured to trust the local gRPC service at `https://localhost:7178`.
- `AuthApp.Client` is configured to call the API at `https://localhost:7181`.
- The web app is the easiest place to inspect roles and manage PATs.
