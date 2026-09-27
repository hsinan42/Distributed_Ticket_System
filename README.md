# Distributed Ticket System

A .NET 10 ticketing backend being developed as independently deployable microservices. The current foundation contains two services:

| Service | Owns |
| --- | --- |
| EventService | Event details and ticket catalog data such as seat and price |
| ReservationService | Ticket availability and, in the next stages, reservations |

Each service has one application project with `Domain`, `Business`, `Infrastructure`, and `Api` folders. The services do not reference each other's projects or share domain entities. Order and payment services, persistence, messaging, and reservation behavior are planned but are not implemented yet.

From the repository root, build both services with `dotnet build backend/DistributedTicketSystem.sln`. Each service currently exposes `/health` and has its own Dockerfile. To run them locally, use `dotnet run --project backend/EventService` and `dotnet run --project backend/ReservationService` in separate terminals.
