# Ports (local development)

| What | Port | URL |
|---|---|---|
| **API gateway** (the only address the apps use) | 5100 | http://localhost:5100 |
| Identity Service | 5101 | http://localhost:5101/swagger |
| Database migrator (`dbmigrator`) | none | runs once, then exits |
| Fleet Service | 5102 | http://localhost:5102/swagger |
| Trip Service | 5103 | http://localhost:5103/swagger |
| Booking Service | 5104 | http://localhost:5104/swagger |
| Payment Service | 5105 | http://localhost:5105/swagger |
| Tracking Service (SignalR) | 5106 | http://localhost:5106/swagger |
| Notification Service | 5107 | http://localhost:5107/swagger |
| Reporting Service | 5108 | http://localhost:5108/swagger |
| Aspire dashboard | 15100 / 17100 | http://localhost:15100 (login link is printed in the console) |
| SQL Server 2022 | 1433 | SSMS: `localhost,1433` |
| RabbitMQ (AMQP) | 5672 | `amqp://payani:<password>@localhost:5672` |
| RabbitMQ management UI | 15672 | http://localhost:15672 |
| Redis | 6379 | `localhost:6379` |
| Seq (logs) | 5341 | http://localhost:5341 |
| Angular customer site (Phase 7) | 4200 | http://localhost:4200 |
| Angular admin panel (Phase 3) | 4300 | http://localhost:4300 |
| Expo dev server, customer app (Phase 5) | 8081 | |
| Expo dev server, driver app (Phase 6) | 8082 | |

Inside docker-compose, every .NET container listens on 8080 and the gateway is published as 5100.
Services are added to the gateway, the AppHost and docker-compose in their phase.
