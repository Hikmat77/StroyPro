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
- [x] 1.10 Демо-данные, полная проверка

**Дальше:** пользователь проверяет backend. Этап 2 (frontend) — только когда он скажет начинать, с пункта 2.1.

## Как запустить

```
docker compose up -d --wait db                          # рабочая база, порт 5435
docker compose --profile test up -d --wait db-test      # база для тестов, порт 5436 (в памяти)
dotnet run --project backend/src/WebApi                 # http://localhost:5211/swagger
dotnet test backend
```

Секреты: `.env` (docker) и `backend/src/WebApi/appsettings.Development.json` (локально). Оба в `.gitignore`.
Миграции (в папке `backend`): `dotnet tool restore`, `dotnet ef migrations add <Name> -p src/Infrastructure -s src/WebApi -o Migrations`.

## Проверка

- `dotnet test backend` — все тесты на настоящем PostgreSQL.
- `bash docs/api-check.sh` — весь путь по живому API со сверкой цифр до дирама. Создаёт записи и **закрывает кассу за сегодня**
  (открыть её снова нельзя, только исправить от Admin), только localhost.
- `Support/Reconciliation.cs` — 12 независимых SQL-сверок базы (склад, суммы, оплаты, долги, номера, касса).

## Демо-данные

При первом старте в Development с `Seed:Demo=true` создаются за ~1 минуту: 1987 товаров, 4 пользователя, 60 дней продаж.
Логины и PIN: `docs/DEMO-LOGINS.local.md` (не в git). Повторный старт ничего не меняет.
Начать заново (**удаляет всю рабочую базу на этом компьютере**): остановить API, затем
`docker exec stroypro-db dropdb --force -U stroypro stroypro`, `docker exec stroypro-db createdb -U stroypro stroypro`, запустить API.
Для настоящего магазина: `Seed:Demo=false` и пустая база.

## Решения
- Касса: `OpeningCash` = `CountedCash` предыдущего закрытия + наличные незакрытых дней между ними. Поздняя офлайн-продажа видна
  как `LateCash`; исправление Admin пересчитывает этот день и начало следующего.
- `DailySummary` — только кэш: любая денежная операция дня удаляет его итоги под той же блокировкой дня.
- Порядок блокировок везде: DayClose → ShopDay → ProductRequest → Customer/Supplier → ProductCreate → строки товаров → номер дня.
- Возврат денег при отмене — отрицательная `SalePayment` в день отмены; выручка исправляется в день продажи.
- Прибыль по товарам и категориям не учитывает скидку на всю продажу; общая прибыль учитывает.
- Тесты запускают настоящий API и настоящий PostgreSQL; каждый тест получает новую базу. Дополнительные библиотеки не нужны.
- Push — обычным `git push` (без `gh`).
