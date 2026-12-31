# StroyPro — ҷараёни кор / прогресс

Файл для продолжения работы в новой сессии. Правила — в `CLAUDE.md`.

## Этап 1 — BACKEND

- [x] 1.1 Solution, docker-compose, GenericResponse, middleware, Swagger, versioning, CORS, health
- [x] 1.2 Сущности, Fluent API, миграция, seed
- [x] 1.3 Identity, JWT, роли, PIN, users
- [x] 1.4 Категории и товары
- [x] 1.5 Приход, склад, AverageCost
- [x] 1.6 Продажа
- [x] 1.7 Долги
- [x] 1.8 «Нет в наличии», список для базара
- [x] 1.9 Расходы, касса, отчёты, задачи, уведомления, аудит
- [ ] 1.10 Демо-данные, полная проверка

**Дальше:** 1.10

## Как запустить

```
docker compose up -d --wait db                          # рабочая база, порт 5435
docker compose --profile test up -d --wait db-test      # база для тестов, порт 5436 (в памяти)
dotnet run --project src/StroyPro.WebApi                # http://localhost:5211/swagger
dotnet test
```

Секреты: `.env` (docker) и `src/StroyPro.WebApi/appsettings.Development.json` (локально). Оба в `.gitignore`.
Миграции: `dotnet ef migrations add <Name> -p src/StroyPro.Infrastructure -s src/StroyPro.WebApi -o Migrations`.

## Решения
- Тесты запускают настоящий API и настоящий PostgreSQL; каждый тест получает новую базу. Дополнительные библиотеки не нужны.
- Push — обычным `git push` (без `gh`).
