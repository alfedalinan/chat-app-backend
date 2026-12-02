# ChatApp Backend Solution (.NET 11)

This repository contains the backend solution structure for the Chat Application built with **.NET 11**.

## Solution Structure

```
├── src/
│   ├── ChatApp.Api/             # ASP.NET Core Web API, Controllers, Hubs, Middleware
│   ├── ChatApp.Application/     # Application business logic, CQRS/handlers, DTOs, interfaces
│   ├── ChatApp.Domain/          # Domain models, entities, value objects, rules, enums
│   └── ChatApp.Infrastructure/  # Persistence, Identity, EF Core, Repositories, external services
├── tests/
│   ├── ChatApp.Domain.Tests/
│   ├── ChatApp.Application.Tests/
│   └── ChatApp.Api.IntegrationTests/
├── docker-compose.yml           # PostgreSQL & Redis services
└── README.md
```

## Getting Started

1. **Prerequisites**: [.NET 11 SDK](https://dotnet.microsoft.com/) and Docker Desktop.
2. **Run Infrastructure**:
   ```bash
   docker compose up -d
   ```
3. **Build Solution**:
   ```bash
   dotnet build ChatApp.slnx
   ```
4. **Run Tests**:
   ```bash
   dotnet test ChatApp.slnx
   ```
