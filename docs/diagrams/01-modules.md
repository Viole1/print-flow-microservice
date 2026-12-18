# Вид 1. Модули (module view)

Как код разделён на проекты и слои и в какую сторону направлены зависимости.

## Проекты решения

```mermaid
flowchart BT
    Contracts["Contracts<br/>сообщения RabbitMQ"]
    BB["BuildingBlocks<br/>ошибки, JWT, MassTransit/RPC"]
    Identity[Identity]
    Catalog[Catalog]
    Orders[Orders]
    Documents[Documents]
    Notifications[Notifications]
    Gateway["Gateway<br/>YARP"]
    Web["Web<br/>Blazor"]

    BB --> Contracts
    Identity --> BB
    Identity --> Contracts
    Catalog --> BB
    Catalog --> Contracts
    Orders --> BB
    Orders --> Contracts
    Documents --> BB
    Documents --> Contracts
    Notifications --> BB
    Notifications --> Contracts
```

`Gateway` и `Web` не ссылаются ни на один проект репозитория (общаются по HTTP). Сервисы не ссылаются
друг на друга — это проверяют архитектурные тесты.

## Слои внутри каждого сервиса

```mermaid
flowchart BT
    Domain["Domain<br/>сущности, правила, состояния"]
    Application["Application<br/>сценарии, порты (интерфейсы)"]
    Infrastructure["Infrastructure<br/>EF Core, файлы, SMTP, адаптеры"]
    Controllers["Controllers<br/>HTTP"]
    Messaging["Messaging<br/>потребители RabbitMQ"]

    Application --> Domain
    Infrastructure --> Application
    Infrastructure --> Domain
    Controllers --> Application
    Messaging --> Application
```

Домен не зависит от фреймворков; приложение зависит только от портов; контроллеры и потребители
сообщений не обращаются к БД. Правила: `tests/PrintFlow.ArchitectureTests`
([ADR-0008](../adr/0008-layers-inside-services.md)).

## Модули сервисов

| Сервис | Domain | Application | Infrastructure | Controllers / Messaging |
|---|---|---|---|---|
| Catalog | продукты, варианты, услуги, цены, Builder, цепочка проверок, калькуляторы, скидки | `CatalogAppService`, `ConfigurationAppService`, `PricingAppService`, `OrderPricingService` | `CatalogDbContext`, `EfCatalogRepository`, сид | `CatalogController`, `PricingController`; `PriceOrderConsumer` |
| Orders | `Order` (агрегат, State), позиции, макеты, котировки, история, Observer | `OrderAppService`, `CheckoutFacade`, `OperatorOrderAppService`, команды, `PricingClient`, `IdempotencyGuard` | `OrdersDbContext`, `EfOrderRepository`, хранилище макетов | `OrdersController`, `OperatorController`; `GetOrderDocumentDataConsumer` |
| Documents | `OrderDocument` | `DocumentAppService`, Factory Method, дерево документа (Composite/Visitor) | `DocumentsDbContext`, QuestPDF-адаптер, хранилище файлов | `DocumentsController` |
| Notifications | `Notification`, `Recipient` | `NotificationAppService`, `NotificationRecorder`, `RecipientRegistrar`, порт `IEmailSender` | `NotificationsDbContext`, `SmtpEmailSender` | `NotificationsController`; `OrderStatusChangedConsumer`, `UserRegisteredConsumer` |
| Identity | — (учётные записи ASP.NET Identity) | `AccountService`, `JwtTokenService`, порт `IAccountGateway` | `IdentityServiceDbContext`, `IdentityAccountGateway`, сидер | `AuthController` |
