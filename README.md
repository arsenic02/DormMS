<div align="center">

# 🏢 DormMS – Dormitory Management & Services System

<p align="center">
  <b>A modern web application for managing application contests, room allocations, student ranking, and daily dormitory services.</b>
</p>

[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![React](https://img.shields.io/badge/React-19-61DAFB?logo=react)](https://react.dev/)
[![PostgreSQL](https://img.shields.io/badge/PostgreSQL-18-4169E1?logo=postgresql)](https://www.postgresql.org/)
[![AI](https://img.shields.io/badge/AI-Powered_Semantic_Search-7C3AED)](#ai-powered-semantic-search)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

</div>

> 🤖 **AI-Powered Semantic Search** — DormMS ships a **self-hosted semantic search engine**:
> student questions are turned into vector embeddings by a local **Ollama** model
> (`qwen3-embedding:0.6b`) and matched against a **PostgreSQL + `pgvector`** knowledge base using
> **cosine similarity** — no external LLM API, no API keys. **→ [Read more](#ai-powered-semantic-search)**

---

## 📋 Table of Contents

- [About The Project](#-about-the-project)
- [Tech Stack](#tech-stack)
- [Architecture](#-architecture)
   - [Backend Architecture](#-backend-architecture)
- [Core Modules & Features](#-core-modules--features)
  - [1. Admissions & Room Allocation](#1-admissions--room-allocation)
  - [2. Daily Dormitory Services](#2-daily-dormitory-services)
- [🤖 AI-Powered Semantic Search](#ai-powered-semantic-search)
- [Getting Started](#-getting-started)
- [Prerequisites](#prerequisites)
- [Environment Variables](#-environment-variables)
- [Running with Docker](#-running-with-docker)
- [Local Development](#-local-development)
- [Testing](#-testing)
- [License](#-license)

---

## 📖 About The Project

**DormMS** (Dormitory Management System) is a comprehensive software solution built to digitize and automate the entire lifecycle of student accommodation. It handles the complete admission process—from application contests and automated student ranking to room assignment—as well as daily resident services such as laundry machine booking, room swaps, and check-outs.

---

## Tech Stack

### **Backend**
* **C# / .NET 10 Web API** – RESTful web service architecture
* **Entity Framework Core** – Object-Relational Mapping (ORM)
* **PostgreSQL 18** – Relational database with `pgvector` extension support

### **AI / Semantic Search**
* **Ollama** – local embedding model `qwen3-embedding:0.6b` (via `OllamaSharp`)
* **PostgreSQL + `pgvector`** – vector storage and cosine-similarity search

### **Frontend**
* **React 19** – Component-based UI framework (powered by Vite)
* **CSS Modules** – Responsive and modern styling

---

## 🏗 Architecture

The project is structured as a 3-tier application divided into distinct modules:

1. **Frontend (`DormMS/Client/DormMSClient`)**: React SPA handling user interfaces, application forms, and service booking dashboards.
2. **Backend (`DormMS/Server`)**: ASP.NET Core REST API providing endpoints for rankings, room management, and student service operations.
3. **Database (`DormMS/Server/Models/AppDbContext.cs`)**: Entity Framework Core data context, schema migrations, and vector storage.

---

## 🧱 Backend Architecture

The backend follows a layered **Controller → Service → Repository** structure. Each layer has a single responsibility and depends only on the layer directly below it, through interfaces registered in the DI container.

<p align="center">
  <img src="docs/architecture.svg" alt="DormMS backend architecture: React SPA to Controllers to Services to Repositories to PostgreSQL" width="900">
</p>

| Layer | Responsibility |
|-------|----------------|
| **Controllers** | Thin HTTP layer: routing, role-based authorization (`Student` / `Admin` / `DormManager`), reading the current user from the JWT, mapping service results to HTTP responses. No business logic. |
| **Services** | Business rules and orchestration: contest validation, ranking and quota distribution, room assignment, laundry slot rules, room swap approval flow. Return explicit result objects instead of throwing for expected failures. |
| **Repositories** | Data access only: EF Core queries, filtering, pagination and DTO projections. Services never touch `DbContext` directly. |

### Conventions

* **Result pattern** – expected business failures (e.g. an invalid application) are returned as result records, not exceptions.
* **DTOs** – entities are never exposed through the API; lists are returned as `PagedResultDto<T>`.
* **Read vs. write queries** – read-only methods use `AsNoTracking` or `Select()` projections, while write paths use tracked queries (`GetByIdAsync` vs. `GetByIdTrackedAsync`).
* **Authentication** – stateless JWT bearer tokens.

### Request flow example – submitting an application

1. `CompetitionController` validates the request and extracts the user ID from the JWT.
2. `CompetitionService.ApplyAsync` checks the contest type, deadlines and eligibility, then returns an `ApplyResult`.
3. `CompetitionRepository` persists the application through EF Core.
4. The controller maps the result to `200 OK`, `400 Bad Request` or `ProblemDetails`.

---

## ✨ Core Modules & Features

### 1. Admissions & Room Allocation
* 📢 **Contest & Application Management** – Creation and administration of dormitory placement contests with online student applications.
* 📊 **Student Ranking System** – Automated calculation of points and ranking lists based on academic success and student criteria.
* 🔑 **Room Allocation** – Transparent room assignment and capacity tracking based on placement results.

### 2. Daily Dormitory Services
* 🧺 **Laundry Room Booking** – Scheduling system for reserving washing machines.
* 🔄 **Room Swaps** – Managed workflow for students to request and execute room exchanges.
* 🚪 **Check-out / Departure** – Streamlined process for student departures and room clearance.
* 🤖 **AI-Powered Semantic Search** – Embedding-based retrieval: questions are embedded with a local Ollama model and matched to the closest knowledge-base answers by cosine similarity in `pgvector`. See [details](#ai-powered-semantic-search).

---

## AI-Powered Semantic Search

DormMS ships a **self-hosted semantic search engine** that answers student questions about
dormitory procedures by retrieving the closest matching entries from a curated knowledge base.
It runs **entirely locally** — no external LLM API, no API keys — combining an **Ollama**
embedding model with vector search inside **PostgreSQL**.

> 🔎 This is **retrieval-only** (semantic search): the response is the best-matching curated Q&A
> answer, not text generated by an LLM — nothing is fabricated at query time.

```text
Student question
       │
       ▼
 [ Ollama · qwen3-embedding:0.6b ]  ──►  query embedding (float[])
       │
       ▼
 [ pgvector · cosine distance  <=>  ]  ──►  top-N knowledge-base entries
       │
       ▼
 [ filter: similarity >= 0.5 ]  ──►  ranked answers (question, answer, score)
```

**Pipeline**

1. **Embeddings** — `EmbeddingService` calls the local Ollama model `qwen3-embedding:0.6b`
   (via `OllamaSharp`) to convert text into a vector.
2. **Vector store** — each Q&A pair is stored in `KnowledgeBaseEntry` with a `pgvector` `Vector`
   column, created through EF Core migrations.
3. **Similarity search** — `KnowledgeBaseRepository` orders rows by `Embedding.CosineDistance(query)`
   (the `pgvector` `<=>` operator) and returns the top-N matches.
4. **Ranking & threshold** — `KnowledgeBaseService` recomputes the cosine similarity and discards
   results below `0.5`, returning the best answers together with their score.
5. **Knowledge base** — seeded with real dormitory Q&A (registration, contests, documents, deadlines, …).

**Try it:** `POST /api/chatbot/ask` with `{ "question": "Kako da se prijavim na konkurs za smeštaj?" }`

> ℹ️ The assistant is optional. It requires a running [Ollama](https://ollama.com/) instance with the
> model pulled: `ollama pull qwen3-embedding:0.6b`. The rest of the system works without it.

---

## 🚀 Getting Started

### Prerequisites

Make sure you have the following installed on your machine:
* [.NET 10.0 SDK](https://dotnet.microsoft.com/download)
* [Node.js](https://nodejs.org/) (v18 or higher)
* [PostgreSQL 18](https://www.postgresql.org/download/) with the [`pgvector`](https://github.com/pgvector/pgvector) extension
* *(optional)* [Docker Desktop](https://www.docker.com/products/docker-desktop/) to run everything in containers
* *(optional)* [Ollama](https://ollama.com/) if you want the chatbot / vector search features

---

### 🔑 Environment Variables

Docker Compose reads its secrets from `DormMS/.env` (the file is git-ignored). Copy the template and fill it in:

```bash
cd DormMS
cp .env.example .env
```

```env
POSTGRES_DB=dormms_db
POSTGRES_USER=postgres
POSTGRES_PASSWORD=password
JWT_SECRET_KEY=jwt-secret-key-1234567890
ADMIN_SEED_PASSWORD=Admin123!
```

| Variable | Used by | Description |
|----------|---------|-------------|
| `POSTGRES_DB` / `POSTGRES_USER` / `POSTGRES_PASSWORD` | postgres, backend | Database name, user and password |
| `JWT_SECRET_KEY` | backend | Signing key for JWT tokens |
| `ADMIN_SEED_PASSWORD` | backend | Password of the initial seeded admin account |

---

### 🐳 Running with Docker

All three components (PostgreSQL + pgvector, .NET API and React/Nginx) run with a single command:

```bash
cd DormMS
docker compose up --build
```

| Service | URL |
|---------|-----|
| Frontend (SPA) | http://localhost:3000 |
| Backend (API) | http://localhost:8080 |
| PostgreSQL | `localhost:5432` |

Notes:
* Database migrations are applied automatically on API startup.
* Uploaded documents are kept in the `uploads_data` volume, so they survive container rebuilds (`docker compose down -v` deletes them together with the database).
* Demo data is seeded because compose sets `Seed__DemoData=true`.
* The chatbot calls a host-side Ollama instance (`host.docker.internal:11434`). It is optional — everything else works without it.

---

### 💻 Local Development

**1. Database** — run PostgreSQL with `pgvector`, or just the DB container:

```bash
docker compose up -d postgres
```

**2. Backend:**

```bash
cd DormMS
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=dormms_db;Username=postgres;Password=postgres"
dotnet user-secrets set "JwtSettings:Key" "<tajni-kljuc-min-32-znaka>"
dotnet user-secrets set "AdminSeed:Password" "Admin123!"
dotnet run
```
* API: http://localhost:5153/api
* Scalar (OpenAPI UI): http://localhost:5153/scalar/v1

**3. Frontend:**

```bash
cd DormMS/Client/DormMSClient
npm install
npm run dev
```
* SPA: http://localhost:5173 (the Vite dev server proxies `/api` and `/uploads` to the backend on `:5153`)

---

## 🧪 Testing

Unit tests live in `DormMS.Tests` (xUnit + FluentAssertions + Moq) and cover the core business logic without a database — repositories and services are mocked.

```bash
cd DormMS
dotnet test DormMS.Tests/DormMS.Tests.csproj

# with code coverage
dotnet test DormMS.Tests/DormMS.Tests.csproj --collect:"XPlat Code Coverage"
```

Covered areas:

| Test class | Scope |
|------------|-------|
| `StudentPointsCalculatorTests` | Points for freshmen and senior students, ESPB / social bonus thresholds, rounding |
| `FacultyQuotaCalculatorTests` | Proportional quota distribution, remainder allocation, invariants |
| `DormServiceTests` | Room generation, gender split, room numbering, input validation |
| `RoomSwapRequestServiceTests` | Creating a room-swap request, the receiver's response, rejection by the dorm manager |
| `JmbgValidatorTests` | JMBG format, control digit, birth date extraction |

### Integration tests

`DormMS.IntegrationTests` starts the whole API in memory (`WebApplicationFactory`) and sends real HTTP requests to it. The database is a real PostgreSQL with pgvector in a temporary Docker container (Testcontainers), so migrations, queries and transactions are tested too. **Docker must be running**; Ollama is not needed, because the embedding service is replaced with a fake.

```bash
dotnet test DormMS.IntegrationTests/DormMS.IntegrationTests.csproj
```

| Test class | Scope |
|------------|-------|
| `AuthTests` | Registration, login, 401 / 403 responses |
| `StudentAccessTests` | Student management endpoints are available only to admins and dorm managers |
| `CompetitionTests` | Editing a contest, application eligibility rules |
| `AssignmentTests` | Ranking by faculty quota, room assignment by gender, points and free capacity |
| `RoomChangeTests` | Room swap and move-out flows, up to the dorm manager's approval |
| `LaundryTests` | Reservations, overlapping slots, daily limit |

---

## 📜 License

Distributed under the MIT License. See [LICENSE](LICENSE) for more information.
