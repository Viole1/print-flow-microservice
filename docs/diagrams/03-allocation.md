# Вид 3. Размещение (allocation / deployment)

Где выполняется каждая часть системы.

```mermaid
flowchart TB
    browser([Браузер])
    dev(["Разработчик / CI"])

    subgraph host["Docker-хост (docker compose)"]
        direction TB
        subgraph edge["Доступны с хоста"]
            web["web :8081"]
            gateway["gateway :8080"]
            mailui["mailpit UI :8025"]
            mgmt["rabbitmq UI :15672"]
        end
        subgraph internal["Внутренняя сеть Compose"]
            identity["identity :8080"]
            catalog["catalog :8080"]
            orders["orders :8080"]
            documents["documents :8080"]
            notifications["notifications :8080"]
            rabbit["rabbitmq :5672"]
            mailpit["mailpit SMTP :1025"]
            pg[("postgres :5432<br/>5 баз данных")]
        end
        vA[/"том printflow-artworks"/]
        vD[/"том printflow-documents"/]
        vR[/"том printflow-rabbitmq-data"/]
        vP[/"том printflow-postgres-data"/]
    end

    browser --> web
    web --> gateway
    gateway --> identity & catalog & orders & documents & notifications
    identity & catalog & orders & documents & notifications --> pg
    identity & catalog & orders & documents & notifications --> rabbit
    notifications --> mailpit
    orders --- vA
    documents --- vD
    rabbit --- vR
    pg --- vP
    dev -->|"docker compose up"| host
```

## Контейнеры

| Контейнер | Образ | Порт | Состояние |
|---|---|---|---|
| web | `PrintFlow.Web` (сборка из `src/PrintFlow.Web/Dockerfile`) | 8081 → хост | без состояния |
| gateway | `PrintFlow.Gateway` | 8080 → хост | без состояния |
| identity, catalog, orders, documents, notifications | собственные Dockerfile в `src/PrintFlow.<Сервис>` | 8080 (внутри) | БД + при необходимости том |
| postgres | `postgres:16-alpine` | 5432 | том `printflow-postgres-data` |
| rabbitmq | `rabbitmq:3.13-management-alpine` | 5672 / 15672 | том `printflow-rabbitmq-data` |
| mailpit | `axllent/mailpit` | 1025 (SMTP) / 8025 (веб-ящик) | в памяти |

## Конфигурация и секреты

Все секреты (пароли БД и RabbitMQ, ключ JWT, пароль оператора, учётные данные SMTP) передаются
переменными окружения из `.env` (шаблон `.env.example`, `.env` не коммитится). Порты хоста
переопределяются переменными `WEB_PORT`, `GATEWAY_PORT`, `POSTGRES_PORT`, `RABBITMQ_*`, `MAILPIT_UI_PORT`.

## Непрерывная интеграция

`.github/workflows/ci.yml`: сборка решения, все тесты (unit, архитектурные, интеграционные на
Testcontainers) и сборка Docker-образов по `docker-compose.yml`.

## Облако

Облачное развёртывание не выполнено (необязательное требование). Каждый сервис — отдельный образ без
привязки к хосту, поэтому те же контейнеры переносятся в любой оркестратор: PostgreSQL и RabbitMQ
заменяются управляемыми сервисами, SMTP — почтовым провайдером.
