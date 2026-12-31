# StroyPro — CLAUDE.md

## Кто пользователь и как с ним общаться
- Пользователь — студент курса C# Backend (Softclub.tj), пишет на таджикском (часто латиницей).
- **Отвечай пользователю на таджикском языке кириллицей**, простыми словами. Код, имена классов и команды — на английском.
- Делай **только тот этап, о котором просит пользователь** (см. «План» в конце). Следующий этап не начинай, пока пользователь не скажет.
- После каждого шага **сам** (не проси пользователя): `dotnet build` без ошибок и предупреждений по nullable, `dotnet test` зелёный (для фронтенда: `npm run build` и `npm test`). Если что-то упало — сам исправь и проверь снова. Только когда всё зелёное: **сам** `git add` + `git commit` (понятное сообщение на английском, Conventional Commits: `feat:`, `fix:`, `chore:`, `test:`) + `git push`. Если нет remote `origin` — предложи создать приватный репозиторий на GitHub (`gh repo create StroyPro --private --source . --push`, если `gh` есть и залогинен), иначе объясни пользователю, как его создать. Никогда не коммить секреты (проверь `git diff --cached` на пароли/ключи перед коммитом). Потом коротко объясни (по-таджикски), что сделано и как проверить в Swagger.
- Если в требованиях что-то непонятно или противоречит — **спроси**, не придумывай.
- Не меняй правила этого файла сам. Если правило мешает — скажи пользователю.

## Что за проект
**StroyPro** — система для **одного магазина стройматериалов в селе (район Тоҷикобод, Таджикистан)**. Владелец — брат пользователя («ака»), он смотрит всё с телефона из дома.
Цель двойная: 1) экзаменационный проект по C# .NET (показ **4 января 2027**), 2) **реальная работа в магазине** после экзамена. Поэтому **точность денег, склада и долгов важнее всего**: одна ошибка в цифрах = магазин не доверяет программе.

Факты о магазине:
- ~**2000 товаров**, 1 магазин, **4 сотрудника**, сейчас всё пишут **в тетради** и считают на калькуляторе.
- Валюта только **сомони (TJS)**. Штрихкодов **нет**.
- **Интернет в магазине не всегда** → продажа должна работать без сети (см. «Без интернета»).
- **Торг**: цена обсуждается с покупателем, продают дешевле прайса.
- Оплата: **наличные, переводы (Alif, DC и др.) и в долг** — часто вместе в одной продаже.
- Товар ака сам закупает **на базарах Душанбе** и привозит. Когда покупатель просит то, чего нет («краскаи ҷигарӣ»), это записывают в тетрадку и потом покупают в Душанбе.
- Бывают часы, когда покупателей очень много и все торопятся → экран продажи должен быть **очень быстрым**.
- Чек печатать **не нужно** (может быть позже).

## Стек (строго по лекциям курса Softclub + фронтенд как в VodiTaxi)
- **.NET 10**, ASP.NET Core Web API **с контроллерами** (не Minimal API)
- **PostgreSQL** (в Docker), **EF Core** + Npgsql, миграции, **Fluent API**
- **Dapper** — только для тяжёлых отчётов (read-only SQL, всегда с параметрами)
- ASP.NET Core **Identity** + **JWT Bearer**, роли
- **AutoMapper**, DTO
- `ILogger<T>` (структурированные логи), свой Middleware ошибок
- `IMemoryCache` (каталог товаров, справочники), инвалидация при каждой записи
- **Quartz.NET** (задачи по расписанию) и `BackgroundService`
- CORS, API versioning `/api/v1/...` (пакет Asp.Versioning)
- Swagger
- **xUnit** тесты
- Docker (multi-stage Dockerfile), docker-compose, деплой на **Railway**

Не добавляй другие библиотеки (MediatR, FluentValidation, SignalR, Hangfire, Serilog и т.п.) без согласия пользователя.

## Архитектура (Clean Architecture, как в лекции)
```
backend/                       весь .NET-код (Dockerfile, StroyPro.sln, Directory.Build.props, dotnet-tools.json)
├── src/Domain                 Entities, Enums, чистые правила без зависимостей (Money, StockRules)
├── src/Application            DTOs, Interfaces (ISaleService...), бизнес-правила без БД (SaleCalculator, AverageCost, ShoppingListBuilder), GenericResponse, PagedResponse
├── src/Infrastructure         AppDbContext, Configurations (Fluent API), Migrations, Services (реализации), Dapper-отчёты, Mapper profiles, Quartz Jobs, Seed
├── src/WebApi                 Controllers, Middleware, Program.cs, appsettings
└── tests/Tests                xUnit: деньги, склад, долги, продажа, офлайн-повтор
frontend/                      React (см. раздел Frontend)
docs/                          PROGRESS.md, api-check.sh
docker-compose.yml, .env.example, README.md, CLAUDE.md
```
Проекты и namespace — без префикса `StroyPro.` (`Domain`, `Application`, `Infrastructure`, `WebApi`, `Tests`). Команды .NET: из корня `dotnet build backend`, `dotnet test backend`, `dotnet run --project backend/src/WebApi`.
Ссылки: Application → Domain; Infrastructure → Application, Domain; WebApi → Application, Infrastructure.

## Правила кода (из лекций)
- Контроллеры тонкие: принимают DTO, вызывают сервис, возвращают результат. Логика — в сервисах.
- Сервисы через интерфейсы, регистрация в DI как `Scoped`. DbContext никогда не Singleton. В `BackgroundService` — только через `IServiceScopeFactory`.
- Наружу отдаём **только DTO**, никогда Entity. DTO: `CreateXDto`, `UpdateXDto`, `XDto`, `XListItemDto`.
- Все ответы в `GenericResponse<T>` (`Success`, `Data`, `Message`, `Errors`, `StatusCode`) со статическими `Ok(...)` и `Fail(...)`. Списки — `PagedResponse<T>` (`PageNumber`, `PageSize`, `TotalRecords`, `TotalPages`).
- Списки: фильтр (Where на IQueryable) → CountAsync → OrderBy → Skip/Take → ToListAsync → map. Никогда не ToList до фильтра. Чтение — `AsNoTracking()`.
- Всё асинхронно (`async/await`, `...Async`), `CancellationToken` пробрасывается.
- EF Core: один `IEntityTypeConfiguration<T>` на сущность, `ApplyConfigurationsFromAssembly`. Имена таблиц snake_case во множественном числе. Индексы на внешние ключи и поля поиска вручную.
- Пароли только через Identity. Секреты (JWT Key, пароль БД, пароль админа) — в `appsettings.Development.json` (в `.gitignore`) / user-secrets / переменных окружения. Никогда в git.
- Не логировать пароли, PIN, токены.
- Ошибки: глобальный `ExceptionHandlingMiddleware` → `GenericResponse.Fail` + 500 (без деталей наружу); бизнес-ошибки 400/404/409; нет логина 401; нет прав 403.
- `userId` берём из токена (`ClaimTypes.NameIdentifier`), никогда из тела запроса.
- Тексты ошибок для пользователя — **на таджикском** (кириллица).

## Правила точности (самое важное, нарушать нельзя)
1. **Деньги и количество — только `decimal`.** Никогда `double`/`float`. В БД: деньги `numeric(14,2)`, количество `numeric(14,3)` (гвозди в кг, провод в метрах: 2.5), себестоимость одной единицы (`Product.AverageCost`, `SaleItem.CostPrice`, `StockMovement.UnitCost`) `numeric(14,4)`: гайка стоит 0.135 сомони. Округление — `AwayFromZero` в одном месте: `Money.Round` (2 знака, все суммы) и `Money.RoundCost` (4 знака, только себестоимость единицы). Суммы и прибыль всегда до дирама.
2. **Склад = журнал движений** `StockMovement` (приход, продажа, возврат, отмена, корректировка). У `Product` есть поле `Quantity` (кэш), оно меняется **только в той же транзакции**, что и движение. Есть проверка/эндпоинт `admin/stock/verify`, который сверяет `Quantity` с суммой движений; тест это проверяет.
3. **Каждая операция с деньгами — одна транзакция БД** (`BeginTransactionAsync`): продажа = Sale + SaleItems + StockMovements + Payments + долг клиента. Ошибка в любом месте → откат всего.
4. **Защита от двойной записи:** у продажи, оплаты долга и закупки есть `ClientId (Guid)`, который создаёт клиент. Уникальный индекс. Повтор с тем же `ClientId` возвращает **ту же** запись, ничего не дублирует (нужно для офлайн-очереди и двойного нажатия).
5. **Конкурентность:** у `Product` — `xmin` как concurrency token (Npgsql). При конфликте — повтор операции (до 3 раз), не потеря данных.
6. **Себестоимость фиксируется в момент продажи:** в `SaleItem` копируется `CostPrice` (средняя закупочная на тот момент) и `ListPrice` (цена по прайсу). Прибыль всегда считается из этих копий, а не из текущих цен.
7. **Средняя закупочная цена** (`Product.AverageCost`) пересчитывается при приходе: если старый остаток > 0: `(oldQty*oldAvg + qty*cost) / (oldQty + qty)`, иначе `cost`. Отдельный чистый класс `AverageCost` + тесты.
   **При отмене прихода** цена не вычитается, а считается заново по всей истории движений товара без отменённых приходов (`AverageCost.Replay`): получается, как будто этого прихода не было. Поэтому она никогда не отрицательна, даже если товар уже продан. Среднюю меняют только `Purchase`, `Opening` и `CostChange`; остальные движения меняют лишь количество. Если другой закупочной цены в истории нет — остаётся последняя известная. `CostPrice` в прошлых продажах не меняется (правило 6).
8. **Ничего не удаляем физически** из денег и склада. Продажу **отменяют** (`Status = Voided`, причина, кто, когда) — создаются обратные движения склада и обратные записи долга/оплат. Товар/клиента — `IsActive = false`.
   Приход и расход тоже отменяют (`Status = Voided`, причина обязательна, аудит, повтор → 409). Исходная запись остаётся в своём дне, возврат денег — в день отмены, поэтому закрытая касса прошлых дней не меняется. В отчётах отменённые записи не считаются.
9. **Время:** в БД только UTC (`timestamp with time zone`, `DateTime.UtcNow`). «День» магазина = дата по **UTC+5 (Asia/Dushanbe)**. Граница дня для отчётов и закрытия кассы считается в одном месте (`ShopClock`). Тесты на продажу в 23:30 и 00:30 по местному времени.
10. **Остаток может уйти в минус** (тетрадь могла быть неточной, офлайн-продажи), продажу не блокируем, но показываем предупреждение и товар попадает в отчёт «Минус в складе».
11. **Аудит:** каждое изменение денег, цены, склада, долга, отмена продажи пишется в `AuditLog` (кто, когда, что, старое/новое значение JSON).
12. Тесты обязательны для: `SaleCalculator`, `AverageCost`, проверки минимальной цены, сумм оплат, долгов (баланс), отмены продажи, повтора с тем же `ClientId`, `ShopClock`, сверки склада.

## Роли
- `Admin` — ака (владелец): всё, отчёты, прибыль, себестоимость, пользователи, настройки.
- `Manager` — старший продавец: продажи, приход товара, долги, отмена продажи и расхода (отмена прихода и себестоимость — только Admin), подтверждение цены ниже минимальной.
- `Seller` — продавец: продажа, поиск, запись «нет в наличии», оплата долга, свои продажи за смену. **Не видит** закупочные цены, себестоимость и прибыль.
Вход: `UserName` = номер телефона `+992XXXXXXXXX` + пароль. У Manager/Admin есть ещё **PIN (4–6 цифр, хеш)** для подтверждения скидки на устройстве продавца. Admin создаётся seed-ом при старте (данные из конфигурации).

## Сущности (Domain)
- `AppUser` (Identity): FullName, Phone, PinHash?, IsActive, CreatedAt.
- `Category`: Name, SortOrder, IsActive.
- `Product`: Code (короткий внутренний код, уникальный, напр. `C-001`), Name, SearchName (нижний регистр, без лишних пробелов, для поиска), CategoryId, Unit (enum: Piece/Bag/Kg/Ton/Meter/SquareMeter/CubicMeter/Liter/Pack/Roll/Sheet), SalePrice, MinPrice, AverageCost, Quantity, MinStock, IsFavorite (быстрая кнопка), IsActive, CreatedAt, UpdatedAt, `xmin`.
- `PriceHistory`: ProductId, OldSalePrice, NewSalePrice, OldMinPrice, NewMinPrice, ChangedById, ChangedAt.
- `StockMovement`: ProductId, Type (Purchase/PurchaseVoid/Sale/SaleVoid/Return/Adjustment/Opening/CostChange), Quantity (± знак; у CostChange — 0, новая себестоимость в UnitCost), UnitCost, RefType+RefId, UserId, Note, CreatedAt.
- `PaymentAccount`: Name («Нақд», «Alif», «DC», «Дигар», «Пули ака»), IsCash, OutgoingOnly, IsActive, SortOrder. Seed. «Пули ака» (`IsCash=false`, `OutgoingOnly=true`) — деньги, которые ака уже взял из кассы (`CashMovement` Out) или принёс свои: ими платят за приход, поставщикам и расходы, но **не** принимают от покупателей (проверяет сервер). В рабочую базу счёт добавляется при старте.
- `Customer`: FullName, Phone?, Village?, Note?, IsActive. (Только для покупок в долг или постоянных клиентов.)
- `Sale`: ClientId (Guid, unique), Number (номер за день: 1, 2, 3…), ShopDate (дата по UTC+5), CustomerId?, SellerId, Subtotal (по прайсу), Discount, Total, PaidTotal, DebtAmount, Status (Completed/Voided), ApprovedById? (кто разрешил цену ниже минимальной), VoidReason?, VoidedById?, VoidedAt?, CreatedAt (время с устройства, проверенное), SyncedAt.
- `SaleItem`: SaleId, ProductId, ProductName (копия), Unit (копия), Quantity, ListPrice, UnitPrice (после торга), CostPrice (копия AverageCost), LineTotal.
- `SalePayment`: SaleId, PaymentAccountId, Amount.
- `CustomerLedgerEntry`: CustomerId, Type (Debt/Payment/Adjustment/DebtVoid), Amount (+ долг растёт, − уменьшается), SaleId?, PaymentAccountId?, DueDate?, ClientId?, Note, UserId, CreatedAt. Баланс клиента = сумма Amount.
- `Supplier`: Name, Phone?, Market? (базар в Душанбе), Note, IsActive.
- `Purchase` (приход товара): ClientId, SupplierId?, ShopDate, Total, PaidTotal, DebtAmount, Note, Status (Completed/Voided), VoidReason?, VoidedById?, VoidedAt?, UserId, CreatedAt.
- `PurchaseItem`: PurchaseId, ProductId, Quantity, UnitCost, LineTotal.
- `PurchasePayment`: PurchaseId, PaymentAccountId, Amount (− при отмене), ShopDate, CreatedAt.
- `SupplierLedgerEntry`: SupplierId, Type (Debt/Payment/Adjustment/DebtVoid), Amount, PurchaseId?, PaymentAccountId?, DueDate?, ClientId?, Note, UserId, CreatedAt. Баланс = сумма.
- `ExpenseCategory`: Name (Роҳкиро, Иҷора, Музд, Барқ, Дигар). Seed.
- `Expense`: ClientId, ExpenseCategoryId, PaymentAccountId, Amount, ShopDate, Note, Status (Completed/Voided), VoidReason?, VoidedById?, VoidedAt?, VoidShopDate?, UserId, CreatedAt.
- `ProductRequest` («нет в наличии», тетрадка): Text («краскаи ҷигарӣ»), ProductId? (если товар есть в каталоге, но кончился), AskCount, LastAskedAt, CustomerPhone?, Status (Open/InShoppingList/Bought/Rejected), CreatedById, CreatedAt.
- `ShoppingTrip` (поездка на базар): Title, PlannedDate, Status (Draft/InProgress/Done), CreatedById.
- `ShoppingTripItem`: TripId, ProductId?, ProductRequestId?, Text, SuggestedQuantity, Unit, IsBought, BoughtQuantity?, Note.
- `DayClose` (закрытие кассы): ShopDate (unique), OpeningCash, ExpectedCash, CountedCash, Difference, Note, ClosedById, ClosedAt.
- `CashMovement` (ака взял деньги из кассы / положил в кассу): ClientId, Type (In/Out), Amount, ShopDate, Note (обязательно), UserId, CreatedAt.
- `AuditLog`: UserId, Action, EntityType, EntityId, OldValues (jsonb), NewValues (jsonb), CreatedAt.

## Бизнес-правила
### Продажа (`POST sales`)
- Вход: ClientId, CustomerId?, items [{productId, quantity, unitPrice}], discount, payments [{paymentAccountId, amount}], debt {amount, dueDate?}, approverPin?, createdAt (с устройства).
- `quantity > 0`, `unitPrice >= 0`. `Subtotal = Σ quantity × ListPrice`, `Total = Σ quantity × unitPrice − discount`, `Total >= 0`.
- **Минимальная цена:** если `Total < Σ quantity × MinPrice` — нужен `approverPin` Manager/Admin (проверяется хеш, `ApprovedById` сохраняется). Без него 400 «Нарх аз ҳадди ақал паст аст, иҷозати мудир лозим». Продавец Manager/Admin сам себе разрешает.
- **Сумма оплат + долг должна точно равняться Total** (до дирама), иначе 400. Долг > 0 → `CustomerId` обязателен.
- `createdAt` с устройства принимаем, если не в будущем (+5 мин) и не старше 7 дней, иначе берём серверное время; `ShopDate` считает `ShopClock`.
- Номер продажи за день выдаётся в транзакции (без дублей при параллельных продажах).
- Отмена (`POST sales/{id}/void`, Manager/Admin, причина обязательна): обратные движения склада, `DebtVoid` в журнал клиента, статус Voided. Повторная отмена → 409.
### Долги клиентов
- `GET customers?search=&hasDebt=` с балансом. `GET customers/{id}/ledger`. `POST customers/{id}/payments` (ClientId, accountId, amount > 0, не больше долга без подтверждения).
- Список должников: баланс, дата последнего долга, просрочка по DueDate, ссылка WhatsApp `https://wa.me/992...` с готовым текстом на таджикском.
### Долги магазина поставщикам — так же, через `SupplierLedgerEntry`.
### Приход товара (`POST purchases`)
- Items с ценой закупки, оплаты по счетам + остаток в долг поставщику (тогда SupplierId обязателен). В одной транзакции: Purchase, движения склада, пересчёт AverageCost, оплаты, долг. Можно привязать к `ShoppingTrip` (отметить купленное).
- Можно сразу создать **новый товар** прямо из прихода.
- Отмена (`POST purchases/{id}/void`, только Admin, причина обязательна): в одной транзакции обратные движения склада (`PurchaseVoid`), `DebtVoid` в журнал поставщика, обратные оплаты и пересчёт себестоимости (правило 7). Деньги возвращаются на тот же счёт сегодняшним днём; в кассу — только то, что платили из кассы («Нақд»).
  - Долг уже оплачен → баланс поставщика уходит в минус (он должен нам), следующий приход в долг его гасит; ответ содержит предупреждение.
  - Товар уже продан → отмену не блокируем, остаток может уйти в минус (правило 10) с предупреждением.
  - Отметки поездки на базар и новые товары, созданные из этого прихода, остаются.
### «Нет в наличии» и список для базара
- `POST product-requests` — продавец одной кнопкой: текст или товар из каталога. Если такой открытый запрос уже есть (тот же ProductId или похожий текст) — `AskCount++`.
- `GET shopping-list/suggest` (Admin/Manager): открытые запросы (по AskCount) + товары с `Quantity <= MinStock` + быстрые товары: `рекомендуемое количество = max(0, ceil(средние продажи в день за 30 дней × 14 − остаток))`. Чистый класс `ShoppingListBuilder` + тесты.
- `POST shopping-trips` из подсказки, на телефоне ака отмечает купленное.
### Расходы — `POST expenses`, список с фильтром по дате/категории/статусу. Отмена `POST expenses/{id}/void` (Admin/Manager, причина обязательна).
### Закрытие кассы (`POST day-close`)
`ExpectedCash = OpeningCash + наличные продаж − наличные отмен + наличные оплаты долгов − наличные закупки + наличные отменённых закупок − наличные оплаты поставщикам − наличные расходы + наличные отменённых расходов + внесено в кассу − взято из кассы (CashMovement)` за ShopDate (только счета с IsCash). `OpeningCash` = `CountedCash` предыдущего дня. Чтобы деньги не вычлись дважды: ака взял 20 000 из кассы (`Out`) и купил на них товар → приход оплачивается с «Пули ака», а не с «Нақд». «Нақд» в приходе — только если платили прямо из кассы. Пользователь вводит пересчитанную сумму → разница. Один раз в день (повтор → 409, исправление только Admin).
### Отчёты (Dapper, только Admin; Manager — без прибыли)
- Сегодня/период: выручка (Total), получено деньгами по счетам (нақд / Alif / DC…), новые долги, оплаты долгов, расходы, **валовая прибыль** `Σ(UnitPrice − CostPrice) × qty − Σ discount` и **чистая** (минус расходы), количество продаж, средний чек.
- Товары: топ продаваемых (кол-во, сумма, прибыль), медленные (нет продаж 30/60 дней), кончаются, в минусе, «нет в наличии» по частоте, **«без себестоимости»** (остаток есть, `AverageCost = 0` → прибыль завышена; только Admin). Admin указывает себестоимость через `PUT products/{id}/cost` (аудит, движение `CostChange`); прошлые продажи не меняются (правило 6).
- Продавцы: продажи по каждому сотруднику за день/период.
- Графики: продажи по дням (30 дней), по часам (когда больше покупателей), по категориям.

## Фоновые задачи
- Quartz `NightlyReportJob` (каждый день 22:00 UTC+5): итоги дня в таблицу `DailySummary` (для быстрого дашборда).
- Quartz `LowStockJob` (каждое утро 07:00 UTC+5): список кончающихся товаров → уведомления в приложении (`Notification`: Title, Body, ForRole, IsRead, CreatedAt).
- Quartz `DebtDueJob` (каждое утро): просроченные долги клиентов и наши долги поставщикам → уведомления.
- `BackgroundService` `CacheWarmupService`: при старте прогревает кэш каталога.

## Без интернета (фронтенд + сервер)
- Каталог товаров (id, код, имя, цена, мин. цена, единица, остаток, избранное) хранится на устройстве (IndexedDB или localStorage), обновляется `GET products/catalog?since=` (только изменённые).
- Продажа без сети сохраняется в очередь на устройстве и показывается как «⏳ дар навбат». Отправка по порядку при появлении сети / раз в 15 с / при возврате в приложение. Сервер благодаря `ClientId` не дублирует.
- Индикатор вверху: «✅ ҳама фиристода шуд» / «⏳ 3 фурӯш дар навбат» / «Интернет нест».

## API (версия 1, `/api/v1`)
auth (login, me, change-password, set-pin) · users (Admin) · categories · products (поиск `?q=` по коду и имени, фильтры, `catalog?since=`, избранные, price history) · stock (movements, adjust с причиной, verify) · payment-accounts · customers (+ledger, +payments) · suppliers (+ledger, +payments) · sales (create, get, list, void, my-shift) · purchases (+void) · expenses (+void) · cash-movements · product-requests · shopping-list/suggest · shopping-trips · day-close · reports (dashboard, period, products, sellers, charts) · notifications · audit (Admin).

## Frontend (React)
Папка `frontend/`, одно приложение (Vite + React + TypeScript), PWA. Лекции только про C#, поэтому React простой и аккуратный.
Разрешены пакеты: react, react-dom, react-router-dom, tailwindcss (+ `@tailwindcss/vite`), motion, recharts, lucide-react, @fontsource/manrope, vite-plugin-pwa, vitest, @testing-library/react, @testing-library/jest-dom, jsdom, playwright (dev). Другие — только с согласия пользователя.
- **Дизайн премиум-уровня** (как современный стартап): светлая и тёмная тема, цвета через CSS-переменные, фирменный оранжевый/янтарный + графит, шрифт Manrope, мягкие тени, анимации только `transform/opacity`, `prefers-reduced-motion`. Свои компоненты в `src/ui` (Button, Input, Card, Modal, Sheet, Badge, Skeleton, EmptyState, AnimatedNumber, Toast).
- Язык интерфейса — **таджикский (кириллица)**. Деньги «1 250 сомонӣ», даты по UTC+5.
- **Экран продажи (главное):** для планшета и телефона, крупные кнопки (≥ 48px), поиск сверху с мгновенным результатом по коду/имени (работает офлайн из локального каталога), сетка «избранных» товаров, корзина, изменение количества и цены в один тап, итог крупно, оплата: кнопки «Нақд / Alif / DC / Қарз» и разделение суммы, «Нигоҳ доштан» (отложить продажу), «Нест» (записать «нет в наличии»). Продажа должна оформляться за **5–10 секунд**.
- **Панель ака:** дашборд (сегодня: выручка, прибыль, нақд/перевод, долги; графики), товары, приход, долги клиентов, наши долги, «нет в наличии» и список для базара (удобно на телефоне в базаре), расходы, закрытие кассы, отчёты, сотрудники.
- Адрес API: `VITE_API_BASE_URL`. JWT в `localStorage`. Любой 401 = выход. `ApiClient` разворачивает `GenericResponse`.
- Тесты: vitest + Testing Library; e2e Playwright для продажи (онлайн и офлайн).

## Docker и запуск
- `docker-compose.yml`: `db` (postgres, volume, порт хоста **5435**), `api` (порт 5211 → 8080), `web` (nginx, порт 5310).
- Локально API: `http://localhost:5211`, Swagger `/swagger`. Фронтенд dev: `http://localhost:5310`.
- Строка подключения из переменной окружения; на Railway — `DATABASE_URL`.

## План: сначала ВЕСЬ backend, потом frontend
Пользователь всегда делает так: **сначала полностью backend, потом frontend**. Пока backend не готов и не проверен, папку `frontend/` не создавать.

**Этап 1 — BACKEND (одна большая задача).** Пользователь даёт одну команду «сделай backend». Делай части строго по порядку; **после каждой части** сам: build → test → исправить → commit → push, и только потом следующая часть. Если часть не получается — остановись и объясни, не переходи дальше с ошибкой.
1.1. Solution + 4 проекта + Tests, ссылки, пакеты, docker-compose с PostgreSQL, `GenericResponse`/`PagedResponse`, `ExceptionHandlingMiddleware`, Swagger (с кнопкой Authorize для JWT), versioning, CORS, health.
1.2. Все сущности + Fluent API + индексы + первая миграция + seed (счета, категории расходов, категории товаров).
1.3. Identity + JWT + роли + seed Admin + PIN + users.
1.4. Категории и товары: CRUD, поиск, `catalog?since`, кэш, история цен.
1.5. Приход товара, склад, AverageCost, корректировка, verify. Тесты.
1.6. **Продажа**: транзакция, торг, мин. цена + PIN, смешанная оплата, долг, номер за день, ClientId, отмена. Тесты.
1.7. Долги клиентов и поставщикам: журналы, оплаты, должники, WhatsApp. Тесты.
1.8. «Нет в наличии», подсказка списка для базара, поездки. Тесты.
1.9. Расходы, закрытие кассы, отчёты (Dapper), Quartz-задачи, уведомления, аудит.
1.10. Демо-данные (seed только в Development по флагу `Seed:Demo=true`): ~2000 реальных товаров стройматериалов с таджикскими/русскими названиями, 4 пользователя, продажи за 60 дней, долги, закупки. Затем **полная проверка**: все тесты, скрипт `docs/api-check.http` (или `.sh`), который проходит весь путь в API (вход → приход → продажа со смешанной оплатой и долгом → оплата долга → отмена → закрытие кассы → отчёт) и сверяет цифры; `stock/verify` = 0 расхождений. Итоговый отчёт пользователю на таджикском: что готово, список эндпоинтов, как проверить в Swagger.

**Этап 2 — FRONTEND (только после того, как пользователь проверил backend и сказал начинать).**
2.1. Дизайн-система, вход, экран продажи (онлайн).
2.2. Товары, приход, долги, «нет в наличии», список для базара, расходы, касса.
2.3. Дашборд и отчёты с графиками, PWA, офлайн-очередь продаж.
2.4. Полная проверка (vitest + Playwright), деплой на Railway (api + web + postgres).
2.5. Подготовка к показу: сценарий демонстрации на 5 минут.
