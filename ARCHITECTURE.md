# Архитектура PrintFlow (микросервисы + RabbitMQ)

PrintFlow — монорепозиторий из шести .NET-сервисов, Blazor-клиента и общих библиотек. Раньше это
было монолитное API с четырьмя слоями (`Domain → Application → Infrastructure → Api`) и одной
базой данных. Теперь каждая предметная область — отдельный сервис со своей базой данных, а
сервисы общаются **через RabbitMQ** (MassTransit): событиями и запросами-ответами. Снаружи виден
только `gateway`, поэтому контракт `/api/v1/*` и поведение Web-клиента не изменились.

- [1. Обзор системы](#1-обзор-системы)
- [2. Сервисы и владение данными](#2-сервисы-и-владение-данными)
- [3. Взаимодействие через RabbitMQ](#3-взаимодействие-через-rabbitmq)
- [4. Ключевые сценарии](#4-ключевые-сценарии)
- [5. Аутентификация и авторизация](#5-аутентификация-и-авторизация)
- [6. Жизненный цикл заказа](#6-жизненный-цикл-заказа)
- [7. Структура монорепозитория](#7-структура-монорепозитория)
- [8. Развёртывание (Docker Compose)](#8-развёртывание-docker-compose)
- [9. Согласованность и отказоустойчивость](#9-согласованность-и-отказоустойчивость)
- [10. Паттерны проектирования](#10-паттерны-проектирования)
- [11. Тестирование](#11-тестирование)
- [12. Что изменилось относительно монолита](#12-что-изменилось-относительно-монолита)
- [13. Принятые решения и ограничения](#13-принятые-решения-и-ограничения)

## 1. Обзор системы

```mermaid
flowchart LR
    user([Пользователь<br/>браузер]) -->|HTTP| web

    subgraph edge[Периметр]
        web["PrintFlow.Web<br/>Blazor Server :8081"]
        gw["PrintFlow.Gateway<br/>YARP :8080"]
    end

    web -->|"/api/v1/*<br/>cookie PrintFlow.Auth"| gw

    subgraph services[Сервисы]
        identity["Identity<br/>пользователи, роли, JWT"]
        catalog["Catalog<br/>каталог, расчёт цены"]
        orders["Orders<br/>заказы, макеты, оператор"]
        documents["Documents<br/>HTML / PDF / TXT"]
        notifications["Notifications<br/>уведомления клиента"]
    end

    gw --> identity
    gw --> catalog
    gw --> orders
    gw --> documents
    gw --> notifications

    mq{{"RabbitMQ"}}

    orders <-->|"запрос-ответ:<br/>PriceOrderRequest"| mq
    mq <--> catalog
    documents <-->|"запрос-ответ:<br/>GetOrderDocumentData"| mq
    mq <--> orders
    orders -->|"событие:<br/>OrderStatusChanged"| mq
    identity -->|"событие:<br/>UserRegistered"| mq
    mq --> notifications
    notifications -->|"SMTP"| smtp(["SMTP-сервер<br/>(Mailpit / почтовый провайдер)"])

    identity --- dbI[("printflow_identity")]
    catalog --- dbC[("printflow_catalog")]
    orders --- dbO[("printflow_orders")]
    documents --- dbD[("printflow_documents")]
    notifications --- dbN[("printflow_notifications")]
    orders --- fsA[/"том artworks"/]
    documents --- fsD[/"том documents"/]
```

Принципы:

1. **Один сервис — одна предметная область и одна база данных.** Чужие таблицы не читаются;
   ссылки между сервисами — только по идентификаторам (без внешних ключей между базами).
2. **Сервисы не вызывают друг друга по HTTP.** Любое межсервисное взаимодействие идёт через
   RabbitMQ. HTTP остаётся только на границе: клиент → gateway → владелец ресурса.
3. **Общего кода предметной области нет.** Общие проекты содержат только контракты сообщений
   (`Contracts`) и техническую «инфраструктуру» (`BuildingBlocks`).

## 2. Сервисы и владение данными

| Сервис | Ответственность | HTTP-маршруты (через gateway) | База данных | Сообщения |
|--------|-----------------|-------------------------------|-------------|-----------|
| **Gateway** | Единая точка входа, маршрутизация на сервисы | `/api/v1/**` → сервис-владелец | — | — |
| **Identity** | Регистрация, вход, роли `Customer`/`Operator`, выпуск JWT, сидинг оператора | `/api/v1/auth/*` | `printflow_identity` | публикует `UserRegistered` (через outbox) |
| **Catalog** | Каталог (продукты, материалы, форматы, услуги), настройки цен, промокоды, **расчёт цены**, валидация конфигурации | `/api/v1/catalog/*`, `/api/v1/pricing/*` | `printflow_catalog` | отвечает на `PriceOrderRequest` |
| **Orders** | Черновик, позиции, макеты (файлы), котировки, отправка, отмена, повтор, операторский процесс, история, идемпотентность | `/api/v1/orders/**`, `/api/v1/operator/**` | `printflow_orders` + том `artworks` | публикует `OrderStatusChanged`; отвечает на `GetOrderDocumentData`; шлёт `PriceOrderRequest` |
| **Documents** | Документ подтверждения заказа (HTML/PDF/TXT), кэш готовых файлов | `/api/v1/orders/{id}/documents/{format}`, `/api/v1/operator/orders/{id}/documents/{format}` | `printflow_documents` + том `documents` | шлёт `GetOrderDocumentData` |
| **Notifications** | Уведомления клиента о смене статуса заказа, «прочитано», **e-mail-копия по SMTP** (внешняя интеграция); хранит локальный список адресатов | `/api/v1/notifications/*` | `printflow_notifications` | потребляет `OrderStatusChanged` и `UserRegistered` |
| **Web** | Blazor Interactive Server UI; ходит только в gateway | — | — | — |

Границы данных (стрелки — ссылка только по `Guid`, без внешнего ключа):

```mermaid
erDiagram
    %% Identity
    users ||--o{ user_roles : has
    roles ||--o{ user_roles : grants

    %% Catalog
    products ||--o{ product_variants : has
    materials ||--o{ product_variants : "used by"
    formats ||--o{ product_variants : "used by"
    products ||--o{ product_services : offers
    service_options ||--o{ product_services : "offered via"
    pricing_settings {
        int Version
        string Currency
    }
    promo_codes {
        string Code
    }

    %% Orders
    orders ||--o{ order_items : contains
    order_items ||--o{ order_item_services : selects
    order_items ||--o{ artworks : uploads
    orders ||--o{ quotes : has
    orders ||--o{ price_lines : fixes
    orders ||--o{ order_history : audits
    idempotency_records {
        string Operation
        string Key
    }
    OutboxMessage {
        string MessageType
    }

    %% Documents
    order_documents {
        guid OrderId
        string Format
    }

    %% Notifications
    notifications {
        guid UserId
        guid OrderId
    }
```

Связи между доменами, которые **не** являются внешними ключами:

| Откуда | Поле | Куда |
|--------|------|------|
| `orders.CustomerId`, `order_history.ActorId`, `artworks.UploadedBy` | `Guid` | `Identity.users.Id` |
| `order_items.VariantId`, `order_item_services.ServiceOptionId` | `Guid` | `Catalog.product_variants.Id` / `service_options.Id` |
| `orders.PricingVersion`, `quotes.PricingVersion` | `int` | `Catalog.pricing_settings.Version` |
| `order_documents.OrderId` | `Guid` | `Orders.orders.Id` |
| `notifications.OrderId`, `notifications.UserId` | `Guid` | `Orders.orders.Id` / `Identity.users.Id` |

Цены и описание позиций фиксируются в `orders` при отправке (снимки), поэтому изменение каталога
не меняет уже отправленный заказ и его документ.

### Маршрутизация в Gateway

Правила лежат в `src/PrintFlow.Gateway/appsettings.json` (YARP). Более конкретный маршрут
документов имеет приоритет (`Order: 0`) над общим маршрутом заказов (`Order: 10`).

```mermaid
flowchart LR
    req(["/api/v1/..."]) --> r1{путь}
    r1 -->|"auth/*"| identity[Identity]
    r1 -->|"catalog/*, pricing/*"| catalog[Catalog]
    r1 -->|"orders/{id}/documents/{format}<br/>operator/orders/{id}/documents/{format}"| documents[Documents]
    r1 -->|"orders/*, operator/*"| orders[Orders]
    r1 -->|"notifications/*"| notifications[Notifications]
```

## 3. Взаимодействие через RabbitMQ

Используется MassTransit 8 (Apache-2.0) поверх RabbitMQ. Контракты сообщений — проект
`PrintFlow.Contracts` (неизменяемые `record`). На каждый тип сообщения MassTransit создаёт
exchange `PrintFlow.Contracts:<Имя>`; каждый потребитель получает свою очередь (kebab-case от имени
класса без суффикса `Consumer`).

| Сообщение | Вид | Отправитель → получатель | Очередь | Назначение |
|-----------|-----|--------------------------|---------|------------|
| `PriceOrderRequest` → `PriceOrderResponse` / `ServiceProblem` | запрос-ответ | Orders → Catalog | `price-order` | Проверить позиции по каталогу и вернуть цены позиций и итоги заказа (скидка, срочность, доставка, версия цен) |
| `GetOrderDocumentData` → `OrderDocumentData` / `ServiceProblem` | запрос-ответ | Documents → Orders | `get-order-document-data` | Получить зафиксированные данные заказа (и заодно проверить, что заказ принадлежит клиенту) |
| `OrderStatusChanged` | событие (publish/subscribe) | Orders → Notifications | `order-status-changed` | Сообщить о каждом переходе статуса |
| `UserRegistered` | событие (publish/subscribe) | Identity → Notifications | `user-registered` | Передать адрес e-mail нового клиента (Notifications не обращается к Identity) |

```mermaid
flowchart LR
    subgraph Orders
        o_pc[PricingClient]
        o_cons[GetOrderDocumentDataConsumer]
        o_pub[OrderStatusChangedPublisher<br/>через outbox]
    end
    subgraph Catalog
        c_cons[PriceOrderConsumer]
    end
    subgraph Documents
        d_cli[DocumentAppService]
    end
    subgraph Notifications
        n_cons[OrderStatusChangedConsumer]
    end

    o_pc -. "PriceOrderRequest" .-> q1[["price-order"]]
    q1 --> c_cons
    c_cons -. "PriceOrderResponse / ServiceProblem" .-> o_pc

    d_cli -. "GetOrderDocumentData" .-> q2[["get-order-document-data"]]
    q2 --> o_cons
    o_cons -. "OrderDocumentData / ServiceProblem" .-> d_cli

    o_pub ==>|"OrderStatusChanged"| q3[["order-status-changed"]]
    q3 ==> n_cons
```

Пунктир — запрос-ответ (ответ идёт во временную очередь отправителя), жирная стрелка — событие.

**Ошибки через границу сервисов.** Ожидаемые отказы (неизвестный вариант, несовместимые опции,
заказ не найден…) потребитель возвращает как `ServiceProblem(StatusCode, Code, Message, Errors)`.
`IRpcClient` (`BuildingBlocks`) превращает его обратно в `ProblemException`, поэтому клиент API
получает тот же `application/problem+json` с тем же `code`, что и в монолите. Если сервис не ответил
за 30 с — клиенту уходит 503 `SERVICE_UNAVAILABLE`.

## 4. Ключевые сценарии

### 4.1 Добавление позиции в черновик (запрос-ответ Orders → Catalog)

```mermaid
sequenceDiagram
    actor C as Клиент (Web)
    participant G as Gateway
    participant O as Orders
    participant MQ as RabbitMQ
    participant K as Catalog

    C->>G: POST /api/v1/orders/{id}/items (cookie)
    G->>O: проксирование запроса
    O->>O: проверка JWT, владельца, EnsureEditable, CheckVersion
    O->>MQ: PriceOrderRequest (все позиции черновика)
    MQ->>K: очередь price-order
    K->>K: Builder + цепочка валидации + калькуляторы + скидки
    alt позиция допустима
        K-->>MQ: PriceOrderResponse
        MQ-->>O: итоги и цены позиций
        O->>O: записать цены, Touch() (Version++), SaveChanges
        O-->>C: 201 OrderDto
    else ошибка валидации
        K-->>MQ: ServiceProblem(400, INVALID_CONFIGURATION, ...)
        MQ-->>O: ответ
        O-->>C: 400 problem+json (ничего не сохранено)
    end
```

Тот же вызов используется при изменении позиции/параметров заказа, создании котировки,
отправке и повторе заказа — расчёт цены существует в одном месте (Catalog).

### 4.2 Отправка заказа и уведомление (transactional outbox)

```mermaid
sequenceDiagram
    actor C as Клиент
    participant O as Orders
    participant K as Catalog
    participant DB as printflow_orders
    participant MQ as RabbitMQ
    participant N as Notifications
    participant NDB as printflow_notifications

    C->>O: POST /orders/{id}/submit (Idempotency-Key)
    O->>DB: поиск IdempotencyRecord
    O->>K: PriceOrderRequest (требовать макеты, снимки)
    K-->>O: PriceOrderResponse (цены, снимки каталога)
    O->>O: проверка котировки: срок, версия заказа, версия цен, сумма
    O->>O: снимки позиций, номер PF-xxxxxx, Order.MarkSubmitted
    O->>O: наблюдатели: OrderHistory + OrderStatusChanged
    O->>DB: SaveChanges: заказ + история + запись идемпотентности + OutboxMessage (одна транзакция)
    O-->>C: 200 OrderDto
    Note over O,MQ: фоновая доставка outbox
    O->>MQ: OrderStatusChanged
    MQ->>N: очередь order-status-changed
    N->>NDB: Notification (Id = EventId, повтор игнорируется)
```

Событие попадает в outbox в той же транзакции, что и смена статуса, поэтому оно не потеряется,
даже если RabbitMQ недоступен в момент ответа. Уведомление появляется с небольшой задержкой
(eventual consistency).

### 4.3 Документ подтверждения (запрос-ответ Documents → Orders)

```mermaid
sequenceDiagram
    actor C as Клиент / Оператор
    participant G as Gateway
    participant D as Documents
    participant MQ as RabbitMQ
    participant O as Orders
    participant DDB as printflow_documents

    C->>G: GET /api/v1/orders/{id}/documents/pdf
    G->>D: маршрут документов
    D->>MQ: GetOrderDocumentData(orderId, customerId или null для оператора)
    MQ->>O: очередь get-order-document-data
    alt заказ найден, принадлежит клиенту, уже отправлен
        O-->>D: OrderDocumentData (зафиксированные данные)
        D->>DDB: есть файл (orderId, format, templateVersion)?
        alt файла нет
            D->>D: дерево документа, проверка обязательных полей, рендер
            D->>DDB: сохранить order_documents + файл в томе documents
        end
        D-->>C: файл документа
    else нет заказа / чужой / черновик
        O-->>D: ServiceProblem(404 NOT_FOUND или 400 DOCUMENT_NOT_AVAILABLE)
        D-->>C: problem+json
    end
```

## 5. Аутентификация и авторизация

Сессия — **stateless JWT** в HttpOnly-cookie `PrintFlow.Auth`. Identity подписывает токен общим
симметричным ключом (`Jwt__SigningKey`); каждый сервис проверяет его сам, без обращения к Identity.
Gateway токен не разбирает — он просто пробрасывает cookie, поэтому Web-клиент (у него свой
`CookieContainer` на каждую Blazor-цепочку) работает без изменений.

```mermaid
sequenceDiagram
    actor U as Клиент (Web)
    participant G as Gateway
    participant I as Identity
    participant O as Orders

    U->>G: POST /api/v1/auth/login
    G->>I: проксирование
    I->>I: проверка пароля (lockout), роли
    I-->>G: 200 + Set-Cookie PrintFlow.Auth = JWT (sub, email, name, role)
    G-->>U: ответ с cookie
    U->>G: GET /api/v1/orders (Cookie: PrintFlow.Auth)
    G->>O: Cookie пробрасывается как есть
    O->>O: JwtBearer берёт токен из cookie, проверяет подпись/срок/роль
    O-->>U: 200
```

- Роли: `Customer` (ставится при регистрации), `Operator` (только сидинг:
  `Seed__Operator__Email` / `Seed__Operator__Password`).
- `[Authorize(Roles = ...)]` на контроллерах Orders/Documents/Notifications работает на основании
  роли из токена; чужой заказ, как и раньше, даёт 404, а не 403.
- Выход удаляет cookie. Выданный токен остаётся валидным до истечения (7 суток), пока не
  подключён список отзыва (см. ограничения).

## 6. Жизненный цикл заказа

Принадлежит Orders (паттерн State). Каждый переход фиксируется в `order_history` и порождает событие
`OrderStatusChanged`.

```mermaid
stateDiagram-v2
    [*] --> Draft: POST /orders/draft
    Draft --> Submitted: submit (по актуальной котировке, макеты на всех позициях)
    Draft --> Cancelled: cancel
    Submitted --> Accepted: accept (оператор)
    Submitted --> RequiresChanges: request-changes (комментарий обязателен)
    Submitted --> Cancelled: cancel
    RequiresChanges --> Submitted: resubmit (после нового макета)
    RequiresChanges --> Cancelled: cancel
    Accepted --> InProduction: start-production
    InProduction --> Ready: mark-ready
    Ready --> Completed: complete
    Completed --> [*]
    Cancelled --> [*]
```

## 7. Структура монорепозитория

```text
src/
  PrintFlow.Contracts/       # сообщения RabbitMQ (records), без зависимостей
  PrintFlow.BuildingBlocks/  # ProblemException, middleware ошибок, JWT-аутентификация, MassTransit/RPC
  PrintFlow.Gateway/         # YARP reverse proxy
  PrintFlow.Identity/        # ASP.NET Identity + выпуск JWT
  PrintFlow.Catalog/         # каталог, конфигуратор, расчёт цены (потребитель PriceOrderRequest)
  PrintFlow.Orders/          # заказы, макеты, котировки, оператор, outbox
  PrintFlow.Documents/       # рендеринг документов (HTML/PDF/TXT)
  PrintFlow.Notifications/   # уведомления (потребитель OrderStatusChanged)
  PrintFlow.Web/             # Blazor Web App, ходит только в Gateway
tests/
  PrintFlow.Catalog.Tests/       # конфигурация, цепочка проверок, расчёт цены, скидки
  PrintFlow.Orders.Tests/        # домен заказа: состояния, версии, повтор, наблюдатели
  PrintFlow.Documents.Tests/     # дерево документа (Composite/Visitor)
  PrintFlow.Web.Tests/           # Memento конфигуратора
  PrintFlow.Notifications.Tests/ # NotificationRecorder: e-mail, идемпотентность, отказ SMTP
  PrintFlow.ArchitectureTests/   # NetArchTest: правила зависимостей слоёв и сервисов
  PrintFlow.IntegrationTests/    # вся система: Postgres + RabbitMQ + SMTP + 5 сервисов + gateway
```

Внутри каждого сервиса папки заменяют бывшие слои: `Domain/`, `Application/`, `Infrastructure/`
(EF Core, хранилища, миграции), `Controllers/`, `Messaging/` (потребители). Миграции EF у каждого
сервиса свои (`Infrastructure/Migrations`, `InitialCreate`).

Зависимости проектов (стрелка «ссылается на»):

```mermaid
flowchart BT
    Contracts[Contracts]
    BB[BuildingBlocks]
    Identity[Identity]
    Catalog[Catalog]
    Orders[Orders]
    Documents[Documents]
    Notifications[Notifications]
    Gateway[Gateway]
    Web[Web]

    BB --> Contracts
    Identity --> BB
    Catalog --> BB
    Catalog --> Contracts
    Orders --> BB
    Orders --> Contracts
    Documents --> BB
    Documents --> Contracts
    Notifications --> BB
    Notifications --> Contracts
```

`Gateway` и `Web` не ссылаются ни на один проект репозитория: общаются с сервисами только по HTTP.
Сервисы не ссылаются друг на друга — только на `Contracts` и `BuildingBlocks`.

## 8. Развёртывание (Docker Compose)

```mermaid
flowchart TB
    browser([Браузер])
    browser -->|"localhost:8081"| web

    subgraph compose[docker compose]
        web["web :8081"]
        gateway["gateway :8080"]
        identity["identity :8080"]
        catalog["catalog :8080"]
        orders["orders :8080"]
        documents["documents :8080"]
        notifications["notifications :8080"]
        rabbit["rabbitmq :5672 / :15672"]
        mailpit["mailpit :1025 / :8025<br/>SMTP + веб-ящик"]
        pg[("postgres :5432<br/>5 баз данных")]
        vA[/"printflow-artworks"/]
        vD[/"printflow-documents"/]
        vR[/"printflow-rabbitmq-data"/]
        vP[/"printflow-postgres-data"/]
    end

    web --> gateway
    gateway --> identity & catalog & orders & documents & notifications
    identity & catalog & orders & documents & notifications --> pg
    identity & catalog & orders & documents & notifications --> rabbit
    notifications -->|SMTP| mailpit
    orders --- vA
    documents --- vD
    rabbit --- vR
    pg --- vP
```

| Что | Адрес по умолчанию | Переопределение |
|-----|--------------------|-----------------|
| Web | `http://localhost:8081` | `WEB_PORT` |
| Gateway (API) | `http://localhost:8080` | `GATEWAY_PORT` |
| RabbitMQ (AMQP / панель) | `5672` / `http://localhost:15672` (логин/пароль из `.env`) | `RABBITMQ_AMQP_PORT`, `RABBITMQ_MANAGEMENT_PORT` |
| PostgreSQL | `5432` (логин/пароль из `.env`) | `POSTGRES_PORT` |
| Mailpit (ящик с отправленными письмами) | `http://localhost:8025` | `MAILPIT_UI_PORT` |

Порядок старта: `postgres` и `rabbitmq` проходят healthcheck → сервисы → `gateway` → `web`.
Базы создаёт скрипт `docker/postgres/init-databases.sql` при первом старте тома; каждый сервис при
старте применяет свои миграции; Identity дополнительно сидит роли и оператора.

**Секреты.** В репозитории нет паролей и ключей: `docker-compose.yml` берёт их из переменных
окружения (файл `.env`, шаблон — `.env.example`, `.env` в `.gitignore`). Без `.env` Compose
останавливается с понятным сообщением. SMTP по умолчанию — контейнер Mailpit; чтобы отправлять
настоящую почту, задайте `SMTP_HOST/PORT/USERNAME/PASSWORD` и `SMTP_START_TLS=true`.

Локально без Docker: `docker compose up postgres rabbitmq mailpit`, задайте переменные окружения из
`.env.example` (`Jwt__SigningKey`, `ConnectionStrings__Default`, `RabbitMq__Username/Password`, для Identity —
`Seed__Operator__*`), затем `dotnet run --project src/PrintFlow.<Сервис>`
для Identity (5100), Catalog (5101), Orders (5102), Documents (5103), Notifications (5104),
Gateway (5084) и Web.

## 9. Согласованность и отказоустойчивость

| Тема | Решение |
|------|---------|
| Атомарность «статус + событие» | MassTransit EF Core **bus outbox** в `printflow_orders`: `OrderStatusChanged` пишется в `OutboxMessage` в той же транзакции, что и заказ; фоновая служба доставляет в RabbitMQ |
| Повторная доставка событий | Потребитель Notifications идемпотентен: `Notification.Id = EventId`, уже обработанное событие пропускается |
| Повторы запросов клиента | `Idempotency-Key` + `IdempotencyRecord` в Orders (submit, resubmit, cancel, repeat, действия оператора), запись в той же транзакции |
| Конкурентные изменения | Явный `Version` заказа (`X-Order-Version` / `expectedVersion`) + токен конкурентности EF; конфликт → 409 `ORDER_VERSION_CONFLICT` |
| Устаревшая цена | Котировка фиксирует версию заказа и версию цен; при отправке цена пересчитывается в Catalog и сверяется (409 `PRICE_CHANGED`) |
| Недоступность Catalog/Orders при RPC | Таймаут 30 с → 503 `SERVICE_UNAVAILABLE`; ничего не сохраняется, запрос можно повторить. Сообщения в очереди переживают перезапуск потребителя |
| Кратковременные сбои обработчика | `UseMessageRetry` (100 / 500 / 1000 мс) на всех конечных точках |
| Файлы | Макеты — том Orders, документы — том Documents; запись в БД и файл согласуются как раньше (компенсирующее удаление при ошибке сохранения) |

Пока Notifications остановлен, события копятся в очереди `order-status-changed` и будут
обработаны после запуска. Пока остановлен Catalog, заказы читаются, но изменение/расчёт/отправка
возвращают 503.

## 10. Паттерны проектирования

Паттерны, заданные спецификацией, остались и переехали в сервис, которому принадлежит их
предметная область. Не пришлось убирать ни одного; изменился только Observer.

| Паттерн | Сервис | Где |
|---------|--------|-----|
| Builder | Catalog | `Domain/Configuration/PrintItemConfigurationBuilder` |
| Chain of Responsibility | Catalog | `Domain/Configuration/PrintItemValidationChain` |
| Template Method | Catalog | `Domain/Pricing/ProductPriceCalculatorBase` и калькуляторы |
| Decorator | Catalog | `Domain/Pricing/ServiceChargeDecorators` |
| Strategy | Catalog | `Domain/Pricing/DiscountStrategies` |
| State | Orders | `Domain/States/OrderState` |
| Command | Orders | `Application/Commands/*` |
| Facade | Orders | `Application/CheckoutFacade` |
| Prototype | Orders | `Order.CreateRepeatDraft`, `OrderItem.CloneForRepeat` |
| **Observer** | Orders | `Order.Subscribe/Notify`; подписчики `OrderHistoryObserver` и `OrderStatusChangedPublisher` — второй вместо записи уведомления **публикует событие** `OrderStatusChanged` |
| Factory Method | Documents | `Application/DocumentExportService` и наследники |
| Adapter | Documents | `Infrastructure/DocumentRendererAdapter` (QuestPDF) |
| Composite, Visitor | Documents | `Application/DocumentTree.cs` |
| Memento | Web | `Services/ItemConfigurationMemento.cs` |

Из-за разделения изменилась связка Orders ↔ Catalog: `OrderAppService`, `CheckoutFacade` и команды
больше не собирают конфигурацию и не считают цену сами, а вызывают `PricingClient` (запрос в
Catalog). Это убрало дублирование расчёта скидки, которое раньше было в `OrderAppService.RecalculateAsync`
и в `OrderPriceCalculator`: теперь работает только `OrderPriceCalculator` (Strategy).

## 11. Тестирование

```powershell
dotnet test tests/PrintFlow.Catalog.Tests      # 41 тест: конфигурация, цепочка проверок, цены, скидки
dotnet test tests/PrintFlow.Orders.Tests       # 49 тестов: домен заказа
dotnet test tests/PrintFlow.Documents.Tests    # 6 тестов: Composite/Visitor
dotnet test tests/PrintFlow.Web.Tests          # 6 тестов: Memento
dotnet test tests/PrintFlow.Notifications.Tests # 6 тестов: e-mail, идемпотентность, отказ SMTP
dotnet test tests/PrintFlow.ArchitectureTests  # 31 правило: зависимости слоёв и сервисов (NetArchTest)
dotnet test tests/PrintFlow.IntegrationTests   # 15 сквозных тестов, нужен Docker
```

**Архитектурные тесты** автоматически проверяют: домен не зависит от EF/ASP.NET/MassTransit и внешних
слоёв; приложение не зависит от инфраструктуры и фреймворков; контроллеры не работают с БД напрямую;
потребители сообщений идут через слой приложения; сервисы не ссылаются друг на друга (только на
`Contracts`); `Contracts` не зависят от фреймворков; gateway не содержит бизнес-кода. Отдельный тест
проверяет, что правила действительно «видят» нарушения.

Интеграционные тесты поднимают контейнеры PostgreSQL, RabbitMQ и SMTP-сервера Mailpit (Testcontainers),
все пять сервисов
в одном процессе (каждый со своей базой, обмен — через настоящий брокер) и gateway, у которого
HTTP-переходы к сервисам заменены на in-memory. Тесты ходят в gateway как обычный клиент и проходят
тот же набор сценариев, что и раньше (полный жизненный цикл, идемпотентность, версии, устаревшая
котировка, доступ к чужим заказам, повтор заказа, неизменность отправленного заказа после изменения
каталога…). Уведомления создаются асинхронно, поэтому тест ждёт их появления; отдельный тест проверяет
всю цепочку «отправка заказа → outbox → RabbitMQ → Notifications → письмо на SMTP-сервере».

## 12. Что изменилось относительно монолита

| Было | Стало |
|------|-------|
| `PrintFlow.Domain` | Доменные типы разнесены: каталог/конфигурация/цены → `Catalog/Domain`; заказ/состояния/история → `Orders/Domain`; `DomainValidationException`, `Roles` → `BuildingBlocks` |
| `PrintFlow.Application` | Сценарии по сервисам: `Catalog/Application`, `Orders/Application`, `Documents/Application`, `Notifications/Application` |
| `PrintFlow.Infrastructure` | `Infrastructure/` внутри каждого сервиса (свой `DbContext`, репозитории, хранилища, миграции) |
| `PrintFlow.Api` (все контроллеры) | Контроллеры в сервисах-владельцах; единая точка входа — `PrintFlow.Gateway` |
| Одна БД `printflow` | Пять баз: `printflow_identity`, `_catalog`, `_orders`, `_documents`, `_notifications` |
| Cookie ASP.NET Identity | JWT в HttpOnly-cookie `PrintFlow.Auth`, проверяется каждым сервисом |
| Уведомление пишется в той же транзакции | Событие `OrderStatusChanged` через outbox → Notifications |
| Расчёт цены в процессе API | Расчёт в Catalog, Orders обращается по RabbitMQ |
| Документы строились из БД заказов | Documents запрашивает данные у Orders по RabbitMQ и кэширует результат у себя |
| `PrintFlow.Domain.Tests` / `PrintFlow.Application.Tests` | `Catalog.Tests`, `Orders.Tests`, `Documents.Tests`, `Web.Tests` |
| Контракт `/api/v1/*` | Без изменений (тот же путь через gateway) |

## 13. Принятые решения и ограничения

- **RPC поверх RabbitMQ для расчёта цены и документов.** Orders нужен расчёт цены сразу, в ходе
  HTTP-запроса, поэтому используется запрос-ответ, а не события. Цена: Orders зависит от
  доступности Catalog во время изменений (отказ — 503, а не неверные данные). Альтернатива —
  локальная реплика каталога в Orders, наполняемая событиями, но она потребовала бы дублировать
  алгоритм расчёта.
- **Общий ключ JWT** вместо опроса Identity: проще и быстрее, но смена ключа/состава ролей
  вступает в силу не мгновенно. Для продакшена ключ нужно хранить в секретах и ротировать.
- **Выход не отзывает токен** (нет списка отзыва); срок жизни токена — 7 суток.
- **Данные старого монолита не переносятся.** Новые базы создаются пустыми с миграцией
  `InitialCreate`; прежняя база `printflow` не используется. При необходимости перенесите данные
  вручную (пользователи → Identity, заказы → Orders).
- **Нет распределённых транзакций и саг.** Единственный межсервисный побочный эффект — событие
  о смене статуса — защищён outbox; остальные межсервисные вызовы только читают.
- **Одна инстанция PostgreSQL** хранит все базы ради простоты Compose; в продакшене базы можно
  разнести по разным серверам без изменения кода (меняются только строки подключения).
- Закреплена версия **MassTransit 8.5.x** (Apache-2.0); версия 9 лицензируется иначе.
- **E-mail — «at least once»:** письмо уходит после сохранения уведомления; при сбое SMTP событие
  повторяется (retry, затем `_error`-очередь), повторная доставка не создаёт дубль уведомления.
  Если адрес клиента ещё не дошёл до Notifications (событие `UserRegistered` отстаёт), письмо
  пропускается и фиксируется в логе — внутреннее уведомление при этом создаётся.
- Решения оформлены как ADR в [docs/adr](docs/adr), сценарии качества — в
  [docs/quality-attribute-scenarios.md](docs/quality-attribute-scenarios.md), три вида архитектуры —
  в [docs/diagrams](docs/diagrams).
