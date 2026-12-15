# Modelo C4 — Nivel 3: Diagrama de Componentes

## 1. Propósito

Este nivel abre el contenedor **api** (ASP.NET Core 8) y muestra sus componentes: los 7 módulos de negocio, los coordinadores del Host que unen módulos en una sola transacción, y los adaptadores hacia la infraestructura y los sistemas externos. Los nombres son los del código en `src/backend`.

---

## 2. Diagrama de componentes

![Diagrama de componentes (C4, nivel 3)](../../img/c4/componentes.png)

*Figura 1. Componentes del contenedor api (C4, nivel 3). Fuente Mermaid: [`img/c4/componentes.mmd`](../../img/c4/componentes.mmd). Todos los módulos persisten en PostgreSQL con su propio esquema; el diagrama solo dibuja esa flecha para Reservations para no saturarlo.*

---

## 3. Módulos

| ID | Módulo (`src/backend/Modules/…`) | Entrada (Presentation) | Casos de uso principales (Application) | Infraestructura y adaptadores |
|---|---|---|---|---|
| **MI01** | **IdentityAccess** | `AuthController`, `StaffAccountsController`, `StaffAgenciesController` | `Login`, `RegisterPassenger`, `ChangePassword`, `CreateStaffAccount` | `JwtAccessTokenService` (claims `role`, `company_id`, `agency_ids`), `AgencyScopeAuthorizationHandler` |
| **MI02** | **CompaniesAgencies** | `PlatformCompaniesController` | `SaveCompany`, `SaveAgency`, `SetActive` | Repositorio EF Core, esquema `companies_agencies` |
| **MI03** | **TransportScheduling** | `AgencyCatalogAdminController`, `PlatformVehicleModelsController` | `SaveRoute`, `SaveFare`, `SaveVehicle`, `SaveVehicleModel`, `ScheduleTrip`, `ScheduleTripsBatch`, `RepriceFutureTrips` | `EfAgencyCatalogRepository`, `TripFareRepricingPolicy` |
| **MI04** | **Reservations** | `ReservationsEndpoints` (minimal API) | `CreateReservationHold`, `GetTripSeatMap`, `UpdateReservationCheckout`, `ReleaseReservationHold`, `ExpireReservationHolds` | `EfReservationRepository` (`SELECT … FOR UPDATE`), `ReservationHoldExpirationWorker` |
| **MI05** | **SalesPayments** | `OnlinePaymentsController`, `MercadoPagoWebhookController`, `CounterSalesController` | `StartOnlinePayment`, `ReconcileOnlinePayment`, `ReconcileMercadoPagoWebhook`, `RefundLateOnlinePayment`, `CreateCounterSale`, `GetReservationTicketsPdf`, `GetPassengerReservations` | `MercadoPagoPaymentAdapter` / `FakePaymentGateway`, `MercadoPagoWebhookSignatureValidator`, `QuestTicketPdfGenerator`, `OutboxDispatchWorker`, `RabbitMqOutboxEventPublisher` |
| **MI06** | **QueriesReports** | `TripSearchController`, `TravelAssistantController`, `AgencyDashboardController` | `SearchTrips`, `AskTravelAssistant`, `GetAgencyDashboard` | `RedisTripSearchCache`, `ClaudeTravelAssistantGateway` / `FakeTravelAssistantGateway` |
| **MI07** | **AuditNotifications** | (sin HTTP; consumidor de mensajes) | `ProcessOnlineSaleConfirmed` (procesa también las solicitudes de ventanilla) | `RabbitMqNotificationConsumer`, `WhatsAppNotificationAdapter` / `FakeNotificationGateway` |

**Host** (`src/backend/Host`): `Program.cs` compone los módulos; además contiene la autorización por políticas (`SuperAdmin`, `AgencyCatalogAdminScope`, etc.), el rate limiting en Redis (`RedisRateLimitPolicies`), el `PostgresAdvisoryLock` de las migraciones y los coordinadores transaccionales (`OnlinePaymentApprovalCoordinator`, `OnlinePaymentTransactionCoordinator`, `CounterSaleTransactionCoordinator`, `EfTripReservationGuard`).

---

## 4. Relaciones entre módulos

Los módulos no se referencian entre sí: se comunican mediante contratos públicos en `Shared/TransportPlatform.Shared.Contracts/Modules` (`ICompaniesAgenciesApi`, `ITransportSchedulingApi`, `IReservationsApi`, `IReservationsOnlinePaymentsApi`, `IReservationsCounterSalesApi`, etc.).

1. **IdentityAccess → CompaniesAgencies:** al autorizar una ruta con `{agencyId}`, verifica que la agencia existe, está activa y pertenece a la empresa del usuario (`ICompaniesAgenciesApi`).
2. **Reservations → TransportScheduling:** usa los asientos del viaje (`TripSeat`) generados a partir del plano del vehículo; antes de retener o vender, `EfTripReservationGuard` bloquea la fila del viaje y exige que siga `Scheduled` y con salida futura.
3. **SalesPayments → Reservations:** al aprobarse un pago, `OnlinePaymentApprovalCoordinator` confirma la reserva y los asientos mediante `IReservationsOnlinePaymentsApi` y crea la venta, los pasajes y el mensaje de outbox en la **misma transacción**. La ventanilla hace lo mismo con `CounterSaleTransactionCoordinator`.
4. **SalesPayments → AuditNotifications:** asíncrono. Los eventos `OnlineSaleConfirmed` (compra en línea) y `CounterSaleWhatsappRequested` (ventanilla) salen del outbox a RabbitMQ y el consumidor envía el WhatsApp solo si hubo consentimiento.
5. **QueriesReports → TransportScheduling / Reservations:** lee viajes y disponibilidad para la búsqueda pública y el tablero de agencia; la búsqueda se guarda 60 s en Redis.

---

## 5. Reglas de diseño

1. **Un despliegue:** todos los módulos se compilan en un solo contenedor api, escalado a 3 réplicas sin estado.
2. **Persistencia aislada:** cada módulo tiene su esquema y su DbContext; otro módulo solo accede mediante los contratos de `Shared.Contracts`.
3. **Clean Architecture por módulo:** Domain ← Application ← Infrastructure / Presentation. Los contratos de integración (`IPaymentGateway`, `INotificationGateway`, `ITravelAssistantGateway`, `IReservationRepository`, `ISeatAvailabilityService`) están en Application; sus implementaciones, en Infrastructure. Las pruebas de arquitectura (NetArchTest) fallan si una capa depende de otra indebida.
4. **Sustitución por configuración:** `PAYMENTS_PROVIDER`, `WHATSAPP_PROVIDER` y `ASSISTANT_PROVIDER` eligen la implementación real o la falsa sin tocar el código de negocio. En producción la API no arranca con los proveedores falsos de pago y WhatsApp.

El detalle de clases de Reservations y SalesPayments está en el [Nivel 4](Nivel4-DiagramadeCodigo.md).
