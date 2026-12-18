# Вид 2. Компоненты и коннекторы (runtime)

Какие компоненты работают во время выполнения и как они соединены.

```mermaid
flowchart LR
    user([Пользователь]) -->|HTTP| web["Web<br/>Blazor Server"]
    web -->|"HTTP + cookie JWT"| gw["Gateway<br/>YARP"]

    gw -->|HTTP| identity[Identity]
    gw -->|HTTP| catalog[Catalog]
    gw -->|HTTP| orders[Orders]
    gw -->|HTTP| documents[Documents]
    gw -->|HTTP| notifications[Notifications]

    mq{{RabbitMQ}}
    orders -. "AMQP запрос-ответ<br/>PriceOrderRequest" .-> mq
    mq -. "price-order" .-> catalog
    documents -. "AMQP запрос-ответ<br/>GetOrderDocumentData" .-> mq
    mq -. "get-order-document-data" .-> orders
    orders ==>|"AMQP событие<br/>OrderStatusChanged (outbox)"| mq
    identity ==>|"AMQP событие<br/>UserRegistered (outbox)"| mq
    mq ==>|"order-status-changed<br/>user-registered"| notifications

    notifications -->|SMTP| smtp(["SMTP-сервер<br/>внешняя система"])

    identity -->|SQL| dbI[("printflow_identity")]
    catalog -->|SQL| dbC[("printflow_catalog")]
    orders -->|SQL| dbO[("printflow_orders")]
    documents -->|SQL| dbD[("printflow_documents")]
    notifications -->|SQL| dbN[("printflow_notifications")]
    orders -->|файлы| fsA[/"макеты"/]
    documents -->|файлы| fsD[/"документы"/]
```

## Коннекторы

| Коннектор | Протокол | Между | Свойства |
|---|---|---|---|
| Клиентский HTTP | HTTP/JSON, cookie `PrintFlow.Auth` | Web → Gateway → сервис | синхронный; контракт `/api/v1/*` |
| Запрос-ответ | AMQP (MassTransit request client) | Orders → Catalog, Documents → Orders | синхронный по смыслу, таймаут 30 с; ошибка — `ServiceProblem` |
| Событие | AMQP publish/subscribe | Orders → Notifications, Identity → Notifications | асинхронный; outbox + идемпотентный потребитель |
| Почта | SMTP (MailKit) | Notifications → SMTP-сервер | внешняя интеграция; повтор при сбое |
| Доступ к данным | SQL (Npgsql/EF Core) | сервис → своя БД | только своя база |
| Файлы | файловая система (том) | Orders, Documents | макеты и документы |

## Сквозной поток «отправка заказа»

```mermaid
sequenceDiagram
    actor C as Клиент
    participant G as Gateway
    participant O as Orders
    participant MQ as RabbitMQ
    participant K as Catalog
    participant N as Notifications
    participant S as SMTP-сервер

    C->>G: POST /orders/{id}/submit
    G->>O: HTTP
    O->>MQ: PriceOrderRequest
    MQ->>K: price-order
    K-->>O: PriceOrderResponse
    O->>O: заказ + история + outbox (одна транзакция)
    O-->>C: 200 OK
    O->>MQ: OrderStatusChanged
    MQ->>N: order-status-changed
    N->>N: уведомление (идемпотентно)
    N->>S: письмо по SMTP
```
