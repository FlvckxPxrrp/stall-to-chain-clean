# План реализации StallToChain

**Основание:** [SPECS/stall-to-chain.md](SPECS/stall-to-chain.md). Это шаг 3 — план к ревью. Код ещё не написан.

**Границы:** делаем ровно прототип из спеки. Четыре сущности данных, один товар в строке журнала, детерминированная логика, без npm и внешних сервисов. Всё, что не описано ниже или в спеке, в объём не входит.

## 1. Файлы и их назначение

### 1.1. Корень репозитория

| Файл | Назначение |
| --- | --- |
| `.gitignore` | Уже есть: `bin/`, `obj/`, `*.db`. Не расширяем без необходимости. |
| `global.json` | Фиксирует SDK `9.0.302`: `{ "sdk": { "version": "9.0.302" } }`. |
| `StallToChain.sln` | Решение с проектами `StallToChain` и `StallToChain.Tests`. |
| `SPECS/stall-to-chain.md` | Утверждённые требования и игровые решения. Не меняется при реализации. |
| `PLAN.md` | Этот план. |
| `README.md` | Пользовательская документация по разделам из части 6. |
| `AI_HISTORY.md` | Читаемая история работы с AI: сообщения пользователя и ответы инструмента, по порядку, без ключей и личных данных. |
| `docs/screenshots/` | Финальные скриншоты из части 5. |

### 1.2. Основной проект `StallToChain/`

| Файл | Назначение |
| --- | --- |
| `StallToChain.csproj` | `Microsoft.NET.Sdk.Web`, `net9.0`, nullable enabled, implicit usings. Пакет `Microsoft.EntityFrameworkCore.Sqlite` `9.0.2`. |
| `Program.cs` | Сборка приложения: DI, путь к SQLite, инициализация БД, middleware ошибок, статика, `/api`-маршруты, запуск. В конце — `public partial class Program {}` для интеграционных тестов. |
| `Properties/launchSettings.json` | Профиль `http`: `http://localhost:5080`, без HTTPS-редиректа и без автозапуска браузера. |
| `Data/AppDbContext.cs` | Контекст EF Core, наборы сущностей, настройки таблиц, связей, строковые enum-коды и точность денег. |
| `Data/DbInitializer.cs` | `EnsureCreatedAsync`, первичное заполнение: 6 товаров, 1 магазин, `GameState`, операция `InitialCapital`. Повторный запуск не дублирует данные. |
| `Data/Entities/Product.cs` | Товар: цена закупки, базовая и текущая цена, базовый спрос, категория, минимальный этап, эластичность, последний сигнал эластичности. |
| `Data/Entities/Store.cs` | Магазин: `Id`, `Name`. На старте один, в сети три. |
| `Data/Entities/Operation.cs` | Строка журнала: день, тип, магазин, товар, количество, цена, `CashDelta`, `StockDelta`, источник. |
| `Data/Entities/GameState.cs` | Одна строка состояния: день, этап, день начала этапа, маркетинг, автозакупка, целевой запас, порог `K`, веса категорий, последние сигналы. |
| `Domain/GameRules.cs` | Все константы: стартовый капитал, аренда, маркетинг, этапы, условия, диапазоны, лимиты, каталог seed, названия этапов и тексты открытий. |
| `Domain/GameEnums.cs` | `Stage`, `OperationType`, `OperationSource`, `CategoryCode`. Для API преобразуются в строковые коды. |
| `Domain/DemandCalculator.cs` | Чистые расчёты: `priceFactor`, ожидаемый спрос, округление спроса, `thresholdUnits`, `targetUnits`. Не обращается к БД. |
| `Domain/Ledger.cs` | Чтение журнала: деньги, остатки, выручка этапа, P&L за день/всё время, доступно к выводу, страница операций с фильтрами. Все денежные итоги считаются в памяти. |
| `Domain/AdaptationEngine.cs` | Правила обновления весов, эластичности и порога `K`, формирование сигналов. |
| `Domain/GameService.cs` | Все команды: закупка, цена, маркетинг, настройки автозакупки, вывод, закрытие дня, генератор, переход этапа, сброс адаптации, выдача состояния и отчёта. Один `SaveChangesAsync` на команду. |
| `Domain/GameException.cs` | Исключение с HTTP-статусом, кодом, сообщением и `details` для бизнес- и валидационных ошибок. |
| `Api/ApiContracts.cs` | DTO запросов/ответов: `StateDto`, `ReportDto`, `OperationsPageDto`, `DaySummaryDto` и вложенные типы. |
| `Api/StateMapper.cs` | Сборка `StateDto`: активные товары, остатки по магазинам, прогресс этапа, метрики, веса, пороги, сигналы. |
| `Api/ApiExceptionMiddleware.cs` | Преобразование `GameException`, ошибок разбора JSON, 404/405 и необработанных исключений в единый конверт ошибок. Заголовок `Cache-Control: no-store` для `/api`. |
| `Api/GameApi.cs` | Маршруты `/api` и разбор query-параметров. Бизнес-логики внутри нет. |
| `wwwroot/index.html` | Единственная страница: статический каркас с ID из части 5. |
| `wwwroot/style.css` | Вся вёрстка, тема, сетка, адаптивность, таблицы, сцена магазина. |
| `wwwroot/app.js` | Состояние клиента, запросы, рендер, обработчики, фильтры, ошибки, форматирование. Без модулей и сборки. |

`appsettings.json` не нужен: путь к базе детерминированно строится от `ContentRootPath` — `StallToChain/stalltochain.db`. Секретов и внешних настроек нет.

### 1.3. Тестовый проект `StallToChain.Tests/`

| Файл | Назначение |
| --- | --- |
| `StallToChain.Tests.csproj` | `net9.0`, `IsTestProject=true`; ссылка на основной проект; `FrameworkReference Microsoft.AspNetCore.App`. Пакеты: `Microsoft.AspNetCore.Mvc.Testing` `9.0.2`, `Microsoft.NET.Test.Sdk` `17.12.0`, `xunit` `2.9.3`, `xunit.runner.visualstudio` `3.0.2`. |
| `TestInfrastructure/TestAppFactory.cs` | `WebApplicationFactory<Program>`: подменяет `AppDbContext` на SQLite in-memory с отдельным открытым соединением на тест; при старте выполняется обычный seed. |
| `TestInfrastructure/TestApp.cs` | Обёртка одного теста: `HttpClient`, доступ к scope с `GameService` и `AppDbContext`, освобождение ресурсов. |
| `SeedTests.cs` | Проверка первичного состояния: товары, магазин, `GameState`, `InitialCapital`. |
| `DemandCalculatorTests.cs` | Чистые расчёты спроса, округлений, порогов и целей. |
| `GameServiceTests.cs` | Числовые сценарии игры через сервис: закупки, дни, P&L, вывод, автозакупка, адаптация, этапы, генератор, сброс. |
| `ApiTests.cs` | HTTP-контракт: коды ответов, конверт ошибок, фильтры и пагинация операций, отчёты. |
| `PersistenceTests.cs` | Сохранение и восстановление состояния на временном файле SQLite двумя независимыми экземплярами сервисов. |

### 1.4. Команды, порт, хранение

- Команда запуска из корня: `dotnet run --project StallToChain`. Приложение слушает `http://localhost:5080`, открывается в браузере вручную.
- Тесты: `dotnet test StallToChain.sln`.
- Проверка версии SDK: `dotnet --version` должен показать `9.0.302` благодаря `global.json`.
- База: `StallToChain/stalltochain.db`, создаётся через `EnsureCreated` при старте. Миграций нет; при изменении модели базу удаляют.
- Полный сброс игры: остановить приложение, удалить `StallToChain/stalltochain.db`, запустить снова. В интерфейсе кнопки полного сброса нет.
- Если порт 5080 занят, использовать `dotnet run --project StallToChain --urls http://localhost:5081`; для этого плана и скриншотов зафиксирован 5080.

## 2. API

### 2.1. Общие соглашения

- Префикс `/api`, без версии, без аутентификации и CORS. Страница и API на одном origin.
- Формат — JSON. Запросы с телом: `Content-Type: application/json; charset=utf-8`. Успешные ответы — `200 OK`, других успешных статусов нет.
- Имена свойств — camelCase. Денежные значения — JSON-числа, в домене `decimal` с двумя знаками; UI форматирует как рубли.
- Строковые коды:
  - `type`: `initialCapital`, `purchase`, `sale`, `rent`, `marketing`, `withdrawal`.
  - `source`: `initial`, `manual`, `automation`, `system`.
  - `stage.code`: `stall`, `shop`, `network`.
  - `category`: `drinks`, `snacks`, `home`.
- Все ответы `/api` имеют `Cache-Control: no-store`; `Content-Type: application/json; charset=utf-8`.
- `GET /api/state`, `GET /api/report`, `GET /api/operations` возвращают DTO напрямую.
- Команды без результата дня возвращают `{ "state": StateDto }`.
- Команды `POST /api/days/close` и `POST /api/days/generate` возвращают `{ "state": StateDto, "summary": DaySummaryDto }`.
- Ошибки — только в конверте из 2.2. Тело успешного ответа при ошибке не возвращается.
- Неизвестные поля JSON игнорируются. Неизвестный путь `/api/...` — 404 в конверте. Неподдерживаемый метод на существующем пути — 405 в конверте. Некорректный JSON и ошибки привязки — 400 в конверте.

### 2.2. Формат ошибок

```json
{
  "error": {
    "code": "insufficient_funds",
    "message": "Недостаточно денег для закупки: нужно 10 025,00 ₽, доступно 10 000,00 ₽.",
    "details": { "required": 10025.00, "available": 10000.00 }
  }
}
```

- `error` присутствует всегда. `code` и `message` — строки. `details` — всегда объект, может быть пустым.
- HTTP-статус определяется кодом ошибки; поле `status` в тело не добавляется.

| HTTP | Код | Когда | `details` |
| ---: | --- | --- | --- |
| 400 | `validation_error` | Некорректный JSON, отсутствует обязательное поле, неверный формат/диапазон, недопустимый query-параметр | `field` и границы/причина, либо `{}` |
| 404 | `not_found` | Нет товара, магазина или API-пути | `entity`, `id` для сущностей |
| 405 | `method_not_allowed` | Метод не поддерживается для пути | `{}` |
| 409 | `insufficient_funds` | Не хватает денег на ручную закупку | `required`, `available` |
| 409 | `marketing_unaffordable` | При закрытии дня `M > 0` и денег меньше `M` | `required`, `available` |
| 409 | `withdrawal_exceeds_available` | Сумма вывода больше доступной | `requested`, `available` |
| 409 | `stage_not_available` | Условия перехода не выполнены или следующего этапа нет | Для невыполненных условий: `requiredStageRevenue`, `requiredCash`, `stageRevenue`, `cash`; на финальном этапе: `{}` |
| 409 | `product_unavailable` | Товар ещё не доступен на текущем этапе | `productId` |
| 500 | `internal_error` | Необработанное исключение | `{}` |

- Тексты `message` — по-русски; код и HTTP-статус — часть контракта. Для 500 стек и подробности исключения клиенту не отдаются, только пишутся в лог.
- Ошибка валидации: минимум `details.field`; значения и границы передаются в `details`, если применимо. Например: `{"field":"price","min":25.01,"max":80.00}`.
- Для `insufficient_funds`: `required` и `available` — денежные значения. Для `marketing_unaffordable` — то же. Для `stage_not_available` — четыре числа. Для `product_unavailable` — только `productId`.

### 2.3. Эндпоинты

| Метод и путь | Тело / query | Успех 200 | Возможные ошибки |
| --- | --- | --- | --- |
| `GET /api/state` | — | `StateDto` | 500 |
| `GET /api/report` | query `day` (необязательно, int) | `ReportDto` | 400, 500 |
| `GET /api/operations` | query-фильтры из 2.6 | `OperationsPageDto` | 400, 500 |
| `POST /api/purchases` | `{ storeId, productId, quantity }` | `{ state }` | 400, 404, 409 (`insufficient_funds`, `product_unavailable`), 500 |
| `PUT /api/products/{id}/price` | `{ price }` | `{ state }` | 400, 404, 409 (`product_unavailable`), 500 |
| `PUT /api/settings/marketing` | `{ amount }` | `{ state }` | 400, 500 |
| `PUT /api/settings/automation` | `{ enabled, targetStockDays }` | `{ state }` | 400, 500 |
| `POST /api/withdrawals` | `{ amount }` | `{ state }` | 400, 409 (`withdrawal_exceeds_available`), 500 |
| `POST /api/days/close` | — | `{ state, summary }` | 409 (`marketing_unaffordable`), 500 |
| `POST /api/days/generate` | `{ days }` | `{ state, summary }` | 400, 500 |
| `POST /api/stage/advance` | — | `{ state }` | 409 (`stage_not_available`), 500 |
| `POST /api/adaptation/reset` | — | `{ state }` | 500 |

- `POST /api/days/close` всегда возвращает `summary.daysRequested = 1`; при успехе `daysProcessed = 1`.
- `POST /api/days/generate` возвращает 200 и при ранней остановке из-за маркетинга: `daysProcessed < daysRequested`, `stopped = true`, `stopMessage` заполнен. Ранее обработанные дни сохранены. Это не ошибочный ответ.
- При `POST /api/days/close` с недостатком денег на маркетинг возвращается 409; день не меняется, операции не создаются.
- `POST /api/stage/advance` не принимает тело. Переход бесплатный, операция в журнале не создаётся.
- `POST /api/adaptation/reset` не принимает тело. После сброса текущие значения и сигналы меняются, журнал и настройки — нет.
- Тела запросов:

| Тело | Поля | Ограничения |
| --- | --- | --- |
| `PurchaseRequest` | `storeId` int, `productId` int, `quantity` int | `storeId ≥ 1`, `productId ≥ 1`, `quantity ≥ 1` |
| `PriceRequest` | `price` decimal | Не более 2 знаков после запятой; `[закупка + 0,01; базовая цена × 2,00]` для этого товара |
| `MarketingRequest` | `amount` decimal | `0.00–1000.00`, не более 2 знаков; деньги на момент установки не проверяются |
| `AutomationRequest` | `enabled` bool, `targetStockDays` decimal | `targetStockDays` `2.00–7.00`, не более 2 знаков |
| `WithdrawalRequest` | `amount` decimal | `0.01–available`, не более 2 знаков; лимит проверяется в момент запроса |
| `GenerateRequest` | `days` int | `1–60` |

- Query для `GET /api/report`: `day` отсутствует — всё время; `day` — целое `1..CurrentDay`. Иначе 400 `validation_error` (`field: "day"`).
- Query для `GET /api/operations`:

| Параметр | Значение |
| --- | --- |
| `page` | int ≥ 1, по умолчанию 1; если больше `totalPages`, сервер возвращает последнюю страницу |
| `pageSize` | int 1–100, по умолчанию 25; UI всегда использует 25 |
| `type` | один из кодов типа; отсутствует — все |
| `storeId` | отсутствует — все; `0` — только операции «Весь бизнес»; положительный id — конкретный магазин |
| `productId` | положительный id; отсутствует — все |
| `day` | 0 — старт (день 0), 1..CurrentDay; отсутствует — все |
| `source` | один из кодов источника; отсутствует — все |
| `q` | строка; поиск без учёта регистра по названию товара и названию магазина; `null`-названия не совпадают |
| `sort` | Не поддерживается. Всегда `gameDay` по убыванию, затем `id` по убыванию |

- Неизвестные значения `type`/`source`, отрицательный `storeId`, `productId < 1`, `page < 1`, `pageSize` вне 1–100, `day` вне 0..CurrentDay — 400 `validation_error`. Несуществующий положительный `storeId`/`productId` в фильтре даёт пустой результат, не 404.
- Для пустого результата: `total = 0`, `items = []`, `page = 1`, `totalPages = 1`. Для непустого `totalPages = ceil(total / pageSize)`.
- Эндпоинты `GET /api/operations` и `GET /api/report` не меняют состояние.

### 2.4. `StateDto`

Сокращённый пример (показаны не все элементы массивов; полный набор полей — в таблицах ниже):

```json
{
  "game": {
    "day": 1,
    "stage": {
      "code": "stall",
      "name": "Ларёк",
      "storeCount": 1,
      "rentPerDay": 150.00,
      "trafficMultiplier": 1.00
    },
    "stageStartDay": 1,
    "stageRevenue": 0.00,
    "marketingBudget": 0.00,
    "marketingBudgetMax": 1000.00,
    "generatorMaxDays": 60,
    "nextStage": {
      "code": "shop",
      "name": "Магазин",
      "unlocks": [
        "3 новых товара: Лимонад 0,5 л, Шоколадный батончик, Батарейки AA, 2 шт.",
        "Множитель спроса 1,5",
        "Аренда 500,00 ₽ в день"
      ],
      "requirements": { "stageRevenue": 8000.00, "cash": 12000.00 },
      "ready": false
    }
  },
  "stores": [
    { "id": 1, "name": "Ларёк" }
  ],
  "products": [
    {
      "id": 1,
      "name": "Вода 0,5 л",
      "category": "drinks",
      "categoryName": "Напитки",
      "purchasePrice": 25.00,
      "basePrice": 40.00,
      "currentPrice": 40.00,
      "minPrice": 25.01,
      "maxPrice": 80.00,
      "baseDemand": 12,
      "elasticity": 1.20,
      "lastElasticitySignal": null,
      "stockByStore": [
        { "storeId": 1, "quantity": 0, "expectedUnits": 12, "thresholdUnits": 12, "targetUnits": 24 }
      ]
    }
  ],
  "metrics": {
    "initialCapital": 10000.00,
    "cash": 10000.00,
    "revenue": 0.00,
    "purchases": 0.00,
    "rent": 0.00,
    "marketing": 0.00,
    "profit": 0.00,
    "withdrawn": 0.00,
    "available": 0.00
  },
  "adaptation": {
    "categoryWeights": [
      { "category": "drinks", "name": "Напитки", "weight": 1.00, "initial": 1.00, "min": 0.70, "max": 1.30 }
    ],
    "weightsLastSignal": null,
    "elasticity": { "initial": 1.20, "min": 0.60, "max": 2.00 },
    "thresholdDays": 1.00,
    "thresholdInitialDays": 1.00,
    "thresholdMinDays": 0.50,
    "thresholdMaxDays": 2.00,
    "thresholdLastSignal": null
  },
  "automation": {
    "enabled": false,
    "targetStockDays": 2.00,
    "targetStockMinDays": 2.00,
    "targetStockMaxDays": 7.00,
    "lastRun": null
  }
}
```

- В `products` возвращаются только товары, доступные на текущем этапе. В начале это id 1, 3 и 5. На этапе «Магазин» и «Сеть» — все шесть. `game.stage.storeCount` — фактическое число магазинов.
- В `stockByStore` возвращаются все текущие магазины. `expectedUnits` — округлённый спрос текущего дня при текущих цене, весах, эластичности, маркетинге и этапе. `thresholdUnits = ceil(K × expectedRaw)`, `targetUnits = ceil(targetStockDays × expectedRaw)`; `expectedRaw` — тот же спрос до округления. Эти три значения рассчитываются всегда, даже при выключенной автозакупке.
- `lastElasticitySignal`, `weightsLastSignal` и `thresholdLastSignal` имеют вид `{ "day": 3, "text": "..." }` или `null`. Текст формирует сервер; он содержит исходные данные сигнала. UI выводит текст как есть. После сброса адаптации сигнал имеет `day = CurrentDay` и текст `"Сброшено вручную"`.
- `game.nextStage` равен `null` на финальном этапе. На этапе «Торговая сеть» следующих условий нет.
- `unlocks` для перехода «Ларёк → Магазин»: три товара из списка выше, «Множитель спроса 1,5», «Аренда 500,00 ₽ в день». Для перехода «Магазин → Сеть»: «Ещё 2 магазина (всего 3)», «Аренда 1 200,00 ₽ в день».
- `metrics` — всегда за всё время. Для периода используется `GET /api/report`.
- `game.marketingBudgetMax` сообщает UI предел ввода. `game.generatorMaxDays` сообщает предел поля генератора.
- `automation.lastRun` — `null` или объект `{ "day": N, "ordersPlaced": X, "ordersSkipped": Y, "message": string|null }`. Обновляется после каждого обработанного дня, в котором автозакупка была включена на начало обработки. `message` содержит причины пропусков этого дня; `null`, если пропусков не было. При выключенной автозакупке `lastRun` не меняется.

**`ProductDto`**

| Поле | Тип | Смысл |
| --- | --- | --- |
| `id` | int | id товара из seed |
| `name` | string | Название |
| `category`, `categoryName` | string | Код и русское название категории |
| `purchasePrice` | decimal | Закупочная цена |
| `basePrice` | decimal | Базовая цена для эластичности |
| `currentPrice` | decimal | Текущая цена продажи |
| `minPrice`, `maxPrice` | decimal | Допустимый диапазон цены |
| `baseDemand` | int | Базовый спрос в шт./день на магазин |
| `elasticity` | decimal | Текущая эластичность товара |
| `lastElasticitySignal` | object/null | Последний сигнал изменения эластичности |
| `stockByStore` | array | Остаток и расчётные величины по каждому магазину |

**`StockByStoreDto`**

| Поле | Тип | Смысл |
| --- | --- | --- |
| `storeId` | int | Магазин |
| `quantity` | int | Текущий остаток |
| `expectedUnits` | int | Ожидаемый спрос на следующий обрабатываемый день |
| `thresholdUnits` | int | Порог автозакупки в штуках |
| `targetUnits` | int | Целевой остаток в штуках |

### 2.5. `ReportDto`

```json
{
  "day": 1,
  "label": "День 1",
  "revenue": 1220.00,
  "purchases": 740.00,
  "rent": 150.00,
  "marketing": 0.00,
  "profit": 330.00,
  "withdrawn": 0.00
}
```

- `day = null` и `label = "Всё время"` для всего времени; иначе `day` — число, `label = "День N"`.
- Все суммы — за выбранный период. `withdrawn` — выводы игроку за период; он не входит в `profit`.
- `InitialCapital` в `revenue` и `profit` не входит.
- Если операций за период нет, все суммы — `0.00`.

### 2.6. `OperationsPageDto` и `OperationDto`

```json
{
  "items": [
    {
      "id": 7,
      "gameDay": 1,
      "type": "sale",
      "storeId": 1,
      "storeName": "Ларёк",
      "productId": 1,
      "productName": "Вода 0,5 л",
      "quantity": 12,
      "unitPrice": 40.00,
      "cashDelta": 480.00,
      "stockDelta": -12,
      "source": "system"
    }
  ],
  "page": 1,
  "pageSize": 25,
  "total": 8,
  "totalPages": 1,
  "totals": { "cashDelta": 10330.00, "stockDelta": 0 }
}
```

| Поле | Тип | Смысл |
| --- | --- | --- |
| `items[].id` | long | id операции |
| `items[].gameDay` | int | Игровой день; 0 у стартового капитала |
| `items[].type` | string | Код типа |
| `items[].storeId`, `storeName` | int?/string? | Для `initialCapital`, `rent`, `marketing`, `withdrawal` оба `null`; UI пишет «Весь бизнес» |
| `items[].productId`, `productName` | int?/string? | Для нетоварных операций оба `null` |
| `items[].quantity` | int | Абсолютное количество; 0 у нетоварных |
| `items[].unitPrice` | decimal? | Цена закупки/продажи на момент операции; у нетоварных `null` |
| `items[].cashDelta` | decimal | Со знаком |
| `items[].stockDelta` | int | Со знаком |
| `items[].source` | string | Код источника |

- `totals` считается по всем строкам, подходящим под фильтр, а не только по текущей странице.
- `totalPages = max(1, ceil(total / pageSize))`. `page` — фактически отданная страница.
- `q` и остальные фильтры сервер применяет до пагинации; `totals` и `total` — после фильтров.

### 2.7. `DaySummaryDto`

```json
{
  "daysRequested": 1,
  "daysProcessed": 1,
  "fromDay": 1,
  "toDay": 1,
  "stopped": false,
  "stopMessage": null,
  "servedCustomers": 24,
  "lostCustomers": 0,
  "autoOrdersPlaced": 0,
  "autoOrdersSkipped": 0,
  "autoOrderMessage": null,
  "lines": [
    {
      "storeId": 1,
      "storeName": "Ларёк",
      "productId": 1,
      "productName": "Вода 0,5 л",
      "demandUnits": 12,
      "soldUnits": 12,
      "lostUnits": 0,
      "revenue": 480.00
    }
  ]
}
```

- `fromDay`/`toDay` — первый и последний обработанный день; при `daysProcessed = 0` оба `null`.
- `servedCustomers` — сумма проданных единиц; `lostCustomers` — сумма неудовлетворённого спроса. Для одного дня и для прогона — итог по всем обработанным дням.
- `autoOrdersPlaced`/`autoOrdersSkipped` — итог по всем обработанным дням.
- `autoOrderMessage` — последнее непустое сообщение о пропуске автозакупки среди обработанных дней; `null`, если пропусков не было. Причина пропуска формируется движком.
- `stopMessage` заполнен только при ранней остановке генератора из-за маркетинга; для `close` всегда `stopped = false`, `stopMessage = null`.
- `lines` — агрегат по магазину и товару за обработанные дни; сортировка по `storeId`, затем `productId`. При `daysProcessed = 0` — пустой массив. В одной строке — только фактические продажи и потери; закупки и аренда в `lines` не входят.

### 2.8. Коды сущностей и валидация

- Категории: `drinks` — «Напитки», `snacks` — «Снеки», `home` — «Товары для дома».
- Этапы: `stall` — «Ларёк», `shop` — «Магазин», `network` — «Торговая сеть».
- Типы операций: `initialCapital`, `purchase`, `sale`, `rent`, `marketing`, `withdrawal`.
- Источники: `initial`, `manual`, `automation`, `system`.
- Денежные и дробные поля (`price`, `amount`, `targetStockDays`) с более чем двумя знаками после запятой отклоняются как `validation_error`. Значение `48.000` эквивалентно `48.00` и допустимо.
- Валидация выполняется в `GameService`/`Ledger` (и при разборе query), а не атрибутами DTO. Поэтому все ошибки имеют единый конверт.
- При успешной команде изменения сохраняются одним `SaveChangesAsync`. В случае исключения до сохранения изменения не фиксируются.
- Серверной блокировки от одновременных запросов нет: UI отключает кнопки на время запроса. Это ограничение прототипа.

## 3. Порядок работ и проверки

Шаги выполняются строго по порядку. Следующий шаг начинается только после прохождения проверки предыдущего.

### Шаг 1. Каркас и сборка

- Создать `global.json`, `StallToChain.sln`, оба проекта, `Properties/launchSettings.json`, ссылки на пакеты, пустой каркас `Program.cs`, `appsettings` не создавать.
- Проверка: `dotnet --version` → `9.0.302`; `dotnet build StallToChain.sln` без ошибок.

### Шаг 2. Данные и seed

- Реализовать enum-ы, `GameRules`, четыре сущности, `AppDbContext`, `DbInitializer`.
- Seed: товары с id 1..6, магазин id 1, `GameState` id 1, операция `InitialCapital` за день 0. Начальный запас — 0.
- Проверка: `dotnet test StallToChain.sln --filter "FullyQualifiedName~SeedTests"`; тест T-02 зелёный. Дополнительно убедиться, что повторный запуск инициализации не создаёт дублей.

### Шаг 3. Расчёты, журнал и DTO

- `ApiContracts` (DTO-контракты), `DemandCalculator`, чтение журнала в `Ledger`, расчёт денег/остатков/P&L/отчёта, страница операций с фильтрами. На этом шаге команды ещё не реализуются.
- Проверка: `dotnet test StallToChain.sln --filter "FullyQualifiedName~DemandCalculatorTests"`; T-01 зелёный. Сборка без предупреждений об ошибках nullable.

### Шаг 4. Команды и игровой цикл

- `GameService`: закупка, цена, маркетинг, настройки автозакупки, вывод, закрытие дня, генератор, переход этапа, сброс адаптации; `StateMapper`; `GameException`.
- `AdaptationEngine`: веса, эластичность, порог, сигналы, сброс.
- Проверка: тесты T-03…T-16 и T-20 зелёные. Все денежные суммы в тестах сверяются до копейки; после теста T-13 проверяется отсутствие лишних магазинов/товаров.
- Проверить, что после закрытия дня через сервис состояние сохраняется при новом scope на той же базе (это же покрывает T-20 на файле).

### Шаг 5. API и ошибки

- HTTP-маршруты `GameApi`, разбор query-параметров, `ApiExceptionMiddleware`, no-store, JSON-конверты.
- Проверка: T-17…T-19 зелёные; полный `dotnet test StallToChain.sln`.
- Ручной smoke-тест на чистой базе:
  1. Запустить `dotnet run --project StallToChain`.
  2. `GET http://localhost:5080/api/state` → день 1, этап `stall`, деньги 10 000,00.
  3. Купить 12 воды, 8 чипсов, 4 салфетки через `POST /api/purchases`; проверить деньги 9 260,00.
  4. `POST /api/days/close` → деньги 10 330,00, прибыль 330,00 в состоянии/отчёте.
  5. `GET /api/report?day=1` → `profit = 330.00`.
  6. Остановить приложение, удалить `StallToChain/stalltochain.db`.

### Шаг 6. UI: каркас, чтение и фильтры

- Создать `index.html`, `style.css`, `app.js`: загрузка `GET /api/state`, рендер сцены, метрик, этапа, товаров, адаптации, автоматизации, P&L, операций; клиентские фильтры товаров; серверные фильтры операций и пагинация; переключатель периода P&L. Команды пока не подключены.
- Проверка в браузере на `http://localhost:5080`: начальные значения совпадают с seed, сцена/покупатели видны, таблица операций показывает `InitialCapital`, фильтры и страницы работают, переключатель P&L меняет запрос и цифры при наличии операций. Проверить через DevTools, что нет ошибок JS и лишних горизонтальных прокруток страницы.

### Шаг 7. UI: команды, автоматизация и генератор

- Подключить закупку, цену, маркетинг, вывод, «Завершить день», переход этапа, настройки автоматизации и генератор.
- Показ итога дня/прогона: summary-панель, остановка генератора, пропуски автозакупки.
- Проверка: браузерный сценарий T-03 (закупка и закрытие дня), T-17 (ошибка недостатка денег), T-10 (автозакупка), T-14 (остановка генератора). После каждого действия обновляются состояние и дата; выводы не попадают в P&L.

### Шаг 8. UI: сброс адаптации и полный сценарий

- Подключить сброс адаптации и убедиться, что после него обновляются значения, сигналы и единицы порога; проверить фильтры операций после больших прогонов.
- Проверка: пройти вручную сценарий из раздела 5.2 `SPECS/stall-to-chain.md` с чистой базы, включая:
  - день 1: закупка 12/8/4 → продажи 24, деньги 10 330,00, прибыль 330,00;
  - день 2 без запаса → 24 потерянных покупателя, деньги 10 180,00;
  - цена воды 48 → эластичность 1,22, веса 0,98/1,02/1,00;
  - автозакупка: порог `K` 1,00 → 0,99, три автозаказа;
  - вывод, сброс адаптации, переходы этапов, генератор;
  - 390×844 и 1440×900.
- Проверить все видимые ошибки: недостаток денег, недоступный товар, неверная цена, остановка генератора.

### Шаг 9. Визуальная часть и скриншоты

- Довести CSS-сцену, тему, сетку, мобильную вёрстку, фокусы и контраст. Проверить отсутствие горизонтальной прокрутки страницы на 390×844; таблицы прокручиваются только внутри своих контейнеров.
- Сделать и сохранить скриншоты по списку из 5.10.
- Проверка: визуальная приёмка по VR-01…VR-09; повторный проход шагов 6–8 на узком экране.

### Шаг 10. Документация и финальная приёмка

- Написать `README.md` по частям 6, вставить скриншоты, заполнить `AI_HISTORY.md`, удалить временные файлы и БД из рабочей копии.
- Проверка: `dotnet test StallToChain.sln`; запуск на чистой базе; прохождение сценария из спеки; проверка всех K-01…K-10; отсутствие `bin/`, `obj/`, `*.db` в `git status`; в README нет ключей и личных данных.

## 4. Тесты

### 4.1. Инфраструктура

- Каждый тест создаёт свой `TestApp` с отдельной SQLite in-memory базой и получает начальное состояние из обычного `DbInitializer`; тесты не зависят от `StallToChain/stalltochain.db`.
- Сервисные тесты работают через scope из `TestApp.Services`; HTTP-тесты — через `TestApp.Client`.
- T-20 дополнительно использует временный файл SQLite и два независимых построения сервисов.
- Для T-12 тестовый фикстур может записать `GameState.ThresholdDays = 0.90` и начальные остатки напрямую: через API значение `K` не задаётся. Это единственное исключение из «только через API».
- Запуск: `dotnet test StallToChain.sln`. Тесты должны быть детерминированными, без случайности и реального времени.

### 4.2. Базовое состояние

Если в тесте написано «База», это только что созданное тестовое приложение с seed из T-02. Если в тесте сказано «после базового дня», имеется в виду T-03.

### 4.3. Конкретные тесты

| ID | Где | Вход и подготовка | Что ждём |
| --- | --- | --- | --- |
| T-01 | `DemandCalculatorTests` | Вода, базовая цена 40, `E=1.20`, цена 48, `W=1`, `M=0`, этап «Ларёк» | `priceFactor=0.76`, ожидаемый спрос `9.12`, единиц `9` |
| T-01 | `DemandCalculatorTests` | Вода, цена 48, `E=1.22`, `W=0.98`, остальные параметры базовые | Ожидаемый спрос `8.89056`, единиц `9`; при `K=1.00` порог `9`, при цели `2.00` цель `18` |
| T-01 | `DemandCalculatorTests` | Вода, базовая цена, `E=1.20`, `M=1000`, этап «Магазин» (`T=1.5`), `W=1` | Множитель маркетинга `1.3`, ожидаемый спрос `23.4`, единиц `23` |
| T-01 | `DemandCalculatorTests` | Вода, `E=2.00`, цена 100 при базовой 40, `W=1`, `M=0`, этап «Ларёк» | `priceFactor` ограничен `0.20`, ожидаемый спрос `2.4`, единиц `2` |
| T-02 | `SeedTests` | Пустая тестовая база, запуск инициализации | 6 товаров: id 1 = 25/40/12, id 3 = 45/75/8, id 5 = 20/35/4 (активны); id 2 = 38/60/8, id 4 = 30/50/6, id 6 = 80/130/2; `E=1.20` у всех. Магазин id 1 «Ларёк». `GameState`: день 1, этап 1 (stall), `StageStartDay=1`, маркетинг 0, автозакупка выкл., target 2.00, `K=1.00`, веса 1.00. Операция: `InitialCapital`, день 0, магазин/товар `null`, qty 0, `UnitPrice null`, `CashDelta=10000.00`, `StockDelta=0`, `Source=initial` |
| T-03 | `GameServiceTests` | База; закупка 12 воды, 8 чипсов, 4 салфеток; закрытие дня при базовых ценах, `M=0`, автозакупка выкл. | День 2; `cash=10330.00`, `revenue=1220.00`, `purchases=740.00`, `rent=150.00`, `marketing=0.00`, `profit=330.00`, `withdrawn=0.00`, `available=330.00`; остатки активных товаров 0; summary: served 24, lost 0; 8 операций (InitialCapital + 3 Purchase + 3 Sale + Rent); `K=1.00`, веса 1.00, `E` 1.20 |
| T-04 | `GameServiceTests` | После T-03 (день 2); закрытие дня без закупки | День 3; `cash=10180.00`, накопленные `revenue=1220.00`, `purchases=740.00`, `rent=300.00`, `profit=180.00`, доступно `180.00`; новых Sale нет; summary: served 0, lost 24; `report(day=2)`: revenue 0, purchases 0, rent 150, marketing 0, profit −150.00 |
| T-05 | `GameServiceTests` | База; закупка 12/8/4; цена воды 48.00; закрытие дня (`M=0`, автозакупка выкл.) | Продажи 9 воды, 8 чипсов, 4 салфеток; `revenue=1172.00`, `profit=282.00`, `cash=10282.00`; остаток воды 3; `E` воды 1.22, остальных активных 1.20; веса: drinks 0.98, snacks 1.02, home 1.00; `K=1.00`; summary: served 21, lost 0 |
| T-06 | `GameServiceTests` | После T-03 (день 2, прибыль 330); вывод 330.00; затем попытка вывести 0.01 | После успеха: `cash=10000.00`, `withdrawn=330.00`, `profit=330.00`, `available=0.00`; операция `Withdrawal` на 330.00, `GameDay=2`, `StoreId=null`, `Source=manual`; P&L не изменился. Вторая попытка → `withdrawal_exceeds_available`, `requested=0.01`, `available=0.00`, операций не добавилось |
| T-07 | `GameServiceTests` | База; ручная закупка 401 воды (10 025.00) | `insufficient_funds`; `required=10025.00`, `available=10000.00`; `cash=10000.00`, остаток 0, операций не добавилось |
| T-08 | `GameServiceTests` | База; маркетинг 500.00; закупка 14 воды, 9 чипсов, 5 салфеток; закрытие дня | Продано 28 единиц; `revenue=1410.00`, `purchases=855.00`, `rent=150.00`, `marketing=500.00`, `profit=−95.00`, `cash=9905.00`; served 28, lost 0; веса не меняются (отклонения долей 0; −1.19; +1.19 п.п.); `E` не меняется; `K=1.00` |
| T-09 | `GameServiceTests` | База; закупка 380 воды (9500.00); маркетинг 1000.00; закрытие дня | `marketing_unaffordable`; `required=1000.00`, `available=500.00`; день остаётся 1, `cash=500.00`, `marketingBudget=1000.00`; новых операций нет, `Sale`, `Rent`, `Marketing` не созданы |
| T-10 | `GameServiceTests` | База; закупка 12/8/4; автозакупка вкл., target 2.00; закрытие дня | Автозаказы: 12 воды, 8 чипсов, 4 салфеток, стоимость 740.00; `cash=9590.00`, `revenue=1220.00`, `purchases=1480.00`, `rent=150.00`, `profit=−410.00`; остатки 12/8/4; `K=0.99`; `lastRun`: day 1, placed 3, skipped 0, message `null`; summary: autoOrdersPlaced 3, autoOrdersSkipped 0; операций 11 |
| T-11 | `GameServiceTests` | База; закупка 397 воды (9925.00); автозакупка вкл., target 2.00; закрытие дня | Автозаказы: placed 0, skipped 2 (чипсы 16 шт. за 720.00 и салфетки 8 шт. за 160.00 — обоим не хватило 75.00); `cash=405.00`, `revenue=480.00`, `purchases=9925.00`, `profit=−9595.00`; served 12, lost 12; остатки: вода 385, чипсы 0, салфетки 0; `K=0.99`; веса drinks 1.02, snacks 0.98, home 0.98; `autoOrderMessage` не `null` |
| T-12 | `GameServiceTests` | База; тестовый фикстур ставит `K=0.90`; цена воды 32.00; закупка 15 воды, 100 чипсов, 100 салфеток; автозакупка вкл., target 2.00; закрытие дня | Порог воды `ceil(0.90×14.88)=14`, остаток 15 > 14 → автозаказа нет; продано 15 воды, 8 чипсов, 4 салфеток; остаток воды 0 → `K=1.00`; `cash=4195.00`; served 27, lost 0; веса drinks 1.02, snacks 0.98, home 1.00; эластичность воды не меняется (цена ниже базовой) |
| T-13 | `GameServiceTests` | База; 7 дней подряд покупать 12/8/4 и закрывать при базовых ценах, `M=0`, автозакупка выкл.; проверить условия и перейти в «Магазин». Затем 5 дней покупать 18 воды, 12 лимонада, 12 чипсов, 9 шоколада, 6 салфеток, 3 батарейки и закрывать. Проверить условия и перейти в «Сеть» | После 7 дней: день 8, `cash=12310.00`, `stageRevenue=8540.00`, `nextStage.ready=true`; переход → этап `shop`, магазин «Магазин», день 8, `stageRevenue=0.00`, товаров 6, аренда 500.00, `nextStage.ready=false`. После 5 дней: день 13, `cash=16380.00`, `stageRevenue=16950.00`, ready; переход → `network`, магазинов 3, имена «Магазин №1», «Магазин №2», «Магазин №3», новые магазины с остатком 0, аренда 1200.00, `nextStage=null`; cash не изменился |
| T-14 | `GameServiceTests` | База; маркетинг 1000.00; без закупок; автозакупка выкл.; `POST generate` на 10 дней | Обработано 8 дней (1–8), день 9, `stopped=true`, `stopMessage` не пуст; `cash=800.00`, `revenue=0`, `purchases=0`, `rent=1200.00`, `marketing=8000.00`, `profit=−9200.00`; served 0, lost 192; операции: 8 Marketing + 8 Rent + InitialCapital; `K=1.00`; веса и `E` не изменились |
| T-15 | `GameServiceTests` | После 7 базовых дней (подготовка как в T-13, но без перехода; день 8, условия «Магазина» выполнены); `M=0`, автозакупка выкл., запаса нет; `POST generate` на 2 дня | Обработано 2 дня (8–9), день 10; этап остался `stall`, `cash=12010.00`, `stageRevenue=8540.00`, `nextStage.ready=true`; summary: served 0, lost 48; генератор не перешёл этап |
| T-16 | `GameServiceTests` | После T-05 (день 2, цена воды 48, веса 0.98/1.02/1.00, `E` воды 1.22, `K=1.00`); вызвать сброс адаптации | Веса все 1.00, `E` всех товаров 1.20, `K=1.00`; цена воды осталась 48.00; `cash=10282.00`, остаток воды 3, операции и день 2 не изменились; сигналы весов/порога и эластичности каждого товара: `day=2`, текст «Сброшено вручную»; `automation.lastRun` остался `null` |
| T-17 | `ApiTests` | База; HTTP-запросы: `POST /api/purchases` с `quantity=0`; с `productId=999`; с `productId=1, quantity=401`; `PUT /api/products/1/price` с 80.01; `PUT /api/products/2/price` с 60.00; `POST /api/stage/advance`; запрос с телом `{` | 400 `validation_error` (`details.field=quantity`); 404 `not_found` (`entity=product`, `id=999`); 409 `insufficient_funds` (`required=10025.00`, `available=10000.00`); 400 `validation_error` (`field=price`, `min=25.01`, `max=80.00`); 409 `product_unavailable` (`productId=2`); 409 `stage_not_available` (`requiredStageRevenue=8000.00`, `requiredCash=12000.00`, `stageRevenue=0.00`, `cash=10000.00`); 400 `validation_error` на некорректный JSON. После всех ошибок `cash=10000.00`, остаток 0, операций не прибавилось |
| T-18 | `ApiTests` | Подготовить базовый день (T-03) через HTTP; запросы `GET /api/operations` | Все операции: total 8, `totals.cashDelta=10330.00`, `stockDelta=0`; `type=sale`: total 3, cashDelta 1220.00, stockDelta −24; `type=purchase&page=1&pageSize=2`: items 2, total 3, totalPages 2, cashDelta −740.00, stockDelta 24; `storeId=0`: total 2 (InitialCapital и Rent), cashDelta 9850.00, stockDelta 0; `q=вода`: total 2, cashDelta 180.00, stockDelta 0; `type=unknown`: 400 `validation_error`; `page=0`: 400 |
| T-19 | `ApiTests` | Подготовить базовый день через HTTP; `POST /api/withdrawals` на 100.00; запросить state и report | State: `cash=10230.00`, `profit=330.00`, `withdrawn=100.00`, `available=230.00`. Report без дня: profit 330.00, withdrawn 100.00. Report `day=1`: profit 330.00, withdrawn 0.00. Report `day=2`: revenue 0, purchases 0, rent 0, marketing 0, profit 0, withdrawn 100.00. `day=0` и `day=3` → 400 `validation_error` |
| T-20 | `PersistenceTests` | Временный файл SQLite; база; цена воды 48.00; закупка 12 воды; закрытие дня. Закрыть сервисы и открыть новый экземпляр на том же файле | После закрытия: день 2, `cash=9982.00`, `profit=−18.00`, остаток воды 3, цена воды 48.00, `E` воды 1.22, веса 1.02/0.98/0.98, операций 4. После повторного открытия все эти значения, операция `InitialCapital` в единственном экземпляре и журнал сохраняются; повторный seed не появился |

### 4.4. Что автоматическими тестами не покрывается

- Внешний вид, компоновка, доступность с клавиатуры и адаптивность проверяются вручную в браузере. Playwright/Selenium/Node не добавляем.
- «Ощущение» баланса и достижимость этапов за разумное число дней проверяются сценарием и плейтестом; T-13 задаёт механику, но не требование к «интересности» чисел.
- Сценарий UI из раздела 5.2 спеки проходится вручную на шагах 8–9.

## 5. UI

### 5.1. Каркас страницы и порядок блоков

Одна страница `index.html`, один `<script src="app.js" defer>`. DOM-порядок:

1. `#loading-overlay` — загрузка/ошибка первичной загрузки, кнопка `#btn-retry-load`.
2. `#app-header` — заголовок, `#stage-badge`, `#day-counter`.
3. `#app-main`:
   - `#stage-panel` — этап, аренда, магазины, множитель трафика, выручка этапа, условия и прогресс, кнопка перехода.
   - `#game-panel` — `#shop-scene` и `#metrics-panel`.
   - `#products-panel` — фильтры и таблица товаров с редактированием цены.
   - `#action-row` — `#purchases-panel`, `#withdrawal-panel`, `#day-panel`.
   - `#adaptation-row` — `#adaptation-panel`, `#automation-panel`.
   - `#pnl-panel`.
   - `#operations-panel`.
4. `#toast-container` — уведомления, `aria-live="polite"`.

### 5.2. Блоки, ID и запросы

| Блок | ID контейнера и ключевые дочерние ID | Запросы и действия |
| --- | --- | --- |
| Загрузка | `#loading-overlay`, `#btn-retry-load` | Первичный `GET /api/state`; при ошибке показать текст и кнопку повтора |
| Шапка | `#app-header`, `#stage-badge`, `#day-counter` | Только рендер из `state` |
| Этап | `#stage-panel`: `#stage-current-name`, `#stage-rent`, `#stage-store-count`, `#stage-traffic`, `#stage-revenue-current`, `#stage-revenue-required`, `#stage-revenue-progress`, `#stage-cash-current`, `#stage-cash-required`, `#stage-cash-progress`, `#stage-next-block`, `#stage-next-name`, `#stage-next-unlocks`, `#btn-advance-stage`, `#stage-final-label` | `POST /api/stage/advance`. Кнопка скрыта, если `nextStage === null` или `ready === false`; при `nextStage.ready` текст «Открыть этап «{name}»»; обновление состояния |
| Игровая сцена | `#game-panel` → `#shop-scene`: `#select-store`, `#scene-store-name`, `#scene-customers`, `#scene-expected`, `#scene-shelf` | Запросов нет; выбор магазина — клиентское состояние. Сцена и покупатели строятся из `state.products[].stockByStore` для выбранного магазина |
| Показатели | `#metrics-panel`: `#metric-cash`, `#metric-revenue`, `#metric-purchases`, `#metric-rent`, `#metric-marketing`, `#metric-profit`, `#metric-withdrawn`, `#metric-available` | Рендер из `state.metrics` (всё время) |
| Товары | `#products-panel`: `#product-search`, `#product-category-filter`, `#product-stock-filter`, `#products-table`, `#products-body`; строки `#product-row-{id}`, поля `#price-input-{id}`, кнопки `#price-save-{id}` | Клиентская фильтрация; сохранение цены — `PUT /api/products/{id}/price`. После успеха — новый `state` |
| Закупка | `#purchases-panel`: `#purchase-store-name`, `#purchase-product`, `#purchase-quantity`, `#purchase-cost`, `#btn-purchase` | `POST /api/purchases`; магазин берётся из `#select-store`; после успеха очистить количество и обновить state/report/operations |
| Вывод | `#withdrawal-panel`: `#withdraw-available`, `#withdraw-amount`, `#btn-withdraw` | `POST /api/withdrawals`; после успеха очистить сумму и обновить state/report/operations |
| День | `#day-panel`: `#marketing-budget`, `#btn-save-marketing`, `#btn-end-day`, `#generator-days`, `#btn-generate` | `PUT /api/settings/marketing`, `POST /api/days/close`, `POST /api/days/generate` |
| Итог дня | `#day-summary-panel`: `#summary-title`, `#summary-served`, `#summary-lost`, `#summary-auto-placed`, `#summary-auto-skipped`, `#summary-auto-message`, `#summary-stop`, `#summary-lines-body` | Рендер из `summary` ответа close/generate; при загрузке страницы скрыт |
| Адаптация | `#adaptation-panel`: `#category-weights-body`, `#weights-signal`, `#elasticity-body`, `#elasticity-initial-range`, `#threshold-days`, `#threshold-initial`, `#threshold-signal`, `#threshold-units-body`, `#btn-reset-adaptation` | Рендер из `state.adaptation`/`state.products`; сброс — `POST /api/adaptation/reset`. Единицы порога — для выбранного магазина |
| Автоматизация | `#automation-panel`: `#automation-enabled`, `#automation-target-days`, `#automation-threshold-days`, `#btn-save-automation`, `#automation-last-run`, `#automation-message` | `PUT /api/settings/automation` с обоими полями; после успеха — новый `state` |
| P&L | `#pnl-panel`: `#pnl-period`, `#pnl-revenue`, `#pnl-purchases`, `#pnl-rent`, `#pnl-marketing`, `#pnl-profit`, `#pnl-withdrawn`, `#pnl-formula` | `GET /api/report` или `GET /api/report?day=N`; смена периода — запрос |
| Операции | `#operations-panel`: `#operation-search`, `#operation-type-filter`, `#operation-store-filter`, `#operation-product-filter`, `#operation-day-filter`, `#operation-source-filter`, `#btn-apply-operation-filters`, `#btn-reset-operation-filters`, `#operations-table`, `#operations-body`, `#operations-total`, `#operations-cash-total`, `#operations-stock-total`, `#operations-prev`, `#operations-next`, `#operations-page-info`; строки `#operation-row-{id}` | `GET /api/operations` с query; изменяющие запросы не нужны |

### 5.3. Загрузка и обновление данных

- Первичная загрузка: показать `#loading-overlay`, выполнить `GET /api/state`. При успехе скрыть overlay, отрисовать все блоки, затем параллельно загрузить `GET /api/report` (всё время) и `GET /api/operations?page=1&pageSize=25`. При ошибке state — overlay остаётся с текстом и кнопкой повтора; обработчик повтора запускает загрузку снова.
- P&L по умолчанию: `pnlPeriod = "all"`. При смене `#pnl-period` на день N вызывать `GET /api/report?day=N` и перерисовать только P&L. Опции селекта: «Всё время» и дни `1..state.game.day`.
- После успешной команды: взять `state` из ответа, заменить клиентское состояние, перерисовать все блоки. Значения фильтров товаров, выбранный магазин и фильтры операций сохраняются; селекты, зависящие от этапа/дня, перестраиваются.
- После `purchase`, `withdrawal`, `days/close`, `days/generate`:
  1. обновить `state` из ответа;
  2. загрузить `GET /api/report` для текущего периода;
  3. загрузить `GET /api/operations` с текущими фильтрами, но с `page=1`;
  4. при `close`/`generate` показать summary из ответа.
- После `price`, `marketing`, `automation`, `adaptation/reset`, `stage/advance`:
  - обновить `state`; P&L и журнал не перезапрашивать, так как эти действия не меняют операции. Для `stage/advance` перестроить списки магазинов/товаров и фильтры, сохранив выбранный магазин.
- После `stage/advance` или изменения `state.game.day` перестроить опции `#pnl-period`, `#operation-day-filter`, `#operation-product-filter`; выбранные значения сохранить, если они ещё допустимы, иначе сбросить на «всё/все».
- Ошибки API: состояние не менять, показать `error.message` из конверта в `#toast-container`; для 409 с недостатком денег сообщение уже содержит сумму. Сетевые ошибки — сообщение «Не удалось связаться с сервером.». Во время изменяющего запроса блокировать эту кнопку/форму; не отправлять повторный запрос.

### 5.4. Состояние клиента

`state`, `report`, `operations`, `selectedStoreId` (по умолчанию id первого магазина), `pnlPeriod` (`all` или число), `productFilters` (поиск, категория, наличие), `operationFilters` (поиск, type, storeId, productId, day, source), `operationPage`, `daySummary` (только в памяти), `busy`. В `localStorage` ничего не сохраняется.

### 5.5. Товары, цены и магазин

- `#select-store` заполняется из `state.stores`; при одном магазине селект отключён, но показывает его имя. Смена селекта не делает запрос: меняет `selectedStoreId`, сцену, остаток в строках таблицы товаров, список единиц порога.
- Таблица товаров: колонки «Товар», «Категория», «Закупка», «Базовая цена», «Текущая цена», «Остаток в магазине», «Ожидается покупателей». В колонке цены — `input[type=number]` с `step=0.01`, `min=minPrice`, `max=maxPrice` и отдельная кнопка сохранения. Товар без остатка в выбранном магазине отображается, но фильтр «в наличии» его скрывает.
- Фильтр `#product-stock-filter`: `all` — все, `in` — количество в выбранном магазине больше 0, `out` — равно 0. Поиск и категория — клиентские. При отсутствии результатов в `#products-body` одна строка `colspan=7` с текстом «Ничего не найдено».
- Сцена: `#select-store`; название магазина; ряд покупателей, построенный по сумме `expectedUnits` (не более 12 иконок и текст «и ещё N»); полки с эмодзи товаров, тусклые при нулевом остатке в выбранном магазине. Состав эмодзи: 💧, 🍋, 🍿, 🍫, 🧻, 🔋 по id 1..6.
- После смены магазина пересчитываются только зависимые блоки; запросов нет.

### 5.6. Команды и формы

- Закупка: магазин — выбранный в `#select-store`; товар — `#purchase-product` (только активные товары); количество — `#purchase-quantity`. Превью стоимости `#purchase-cost` обновляется при вводе и показывает `purchasePrice × quantity` в рублях или «—» при пустом/некорректном вводе. После успеха количество очищается, товар остаётся выбранным; после ошибки ввод сохраняется.
- Цена: `PUT` отправляется по кнопке строки с `{ "price": number }`. После успеха поля цены всех строк перерисовываются из нового state. `min`/`max` обновляются вместе с состоянием.
- Маркетинг: `#marketing-budget` отправляется по `#btn-save-marketing`; деньги сразу не списываются. После успеха значение остаётся из state. Ошибка диапазона/точности приходит от сервера.
- Вывод: `#withdraw-available` — `metrics.available`; кнопка отправляет `{ "amount": number }`. После успеха сумма очищается.
- Завершение дня: `#btn-end-day` без тела. При 409 `marketing_unaffordable` summary не показывается, state не меняется. При успехе summary показывается в `#day-summary-panel`.
- Генератор: `#generator-days` (1–60), `#btn-generate`. При 200 с `summary.stopped=true` показать `stopMessage` и warning-тост, но не считать это ошибкой API; state и summary применить.
- Этап: кнопка скрыта, если `nextStage === null` или не `ready`; при клике — `POST /api/stage/advance`, без подтверждения.
- Сброс адаптации: `POST /api/adaptation/reset`, без подтверждения; после успеха показать тост «Адаптация сброшена».
- Автоматизация: `#automation-enabled` и `#automation-target-days` отправляются вместе по `#btn-save-automation`. Чекбокс сам по себе запрос не отправляет. После успеха обновляются `state`, `#automation-threshold-days`, `lastRun`, сообщение и единицы порога.
- Итог дня: summary-панель остаётся на экране до следующего close/generate или перезагрузки. Заголовок: для `fromDay==toDay` — «Итог дня N», иначе «Итог дней A–B». Строка `autoOrderMessage` выводится, только если не null. Строка `stopMessage` — только для `stopped`.
- День 0 в журнале и фильтрах отображается как «Старт»; дни 1+ — «День N». Нетоварные операции: товар «—», магазин «Весь бизнес». Числовые поля операции — с двумя знаками и знаками `+`/`−` для изменений.

### 5.7. Фильтры операций и пагинация

- Опции:
  - type: «Все типы», «Стартовый капитал», «Закупка», «Продажа», «Аренда», «Маркетинг», «Вывод игроку».
  - source: «Все источники», «Старт», «Вручную», «Автозакупка», «Система».
  - store: «Все магазины», «Весь бизнес» (`storeId=0`), затем магазины из `state.stores`.
  - product: «Все товары» плюс активные товары.
  - day: «Все дни», «Старт (день 0)» и дни 1..CurrentDay.
- Фильтр применяется по кнопке «Применить» (submit формы) или Enter в поиске: собрать query, сбросить `operationPage=1`, выполнить `GET /api/operations`. Кнопка «Сбросить» очищает все поля и делает запрос `page=1&pageSize=25`.
- Пагинация: фиксированный `pageSize=25`; кнопки `#operations-prev`/`#operations-next` шагают по текущему набору фильтров; на границах disabled. `#operations-page-info` — «Страница X из Y».
- `#operations-total`, `#operations-cash-total`, `#operations-stock-total` берутся из `total` и `totals`.
- Пустой результат: одна строка `colspan=9` «Операций не найдено».
- Успешные команды, меняющие журнал, сохраняют текущие фильтры и сбрасывают страницу на 1 (см. 5.3).

### 5.8. Отображение и форматирование

- Деньги: `Intl.NumberFormat('ru-RU', { style: 'currency', currency: 'RUB', minimumFractionDigits: 2, maximumFractionDigits: 2 })`.
- Количества: целое число + «шт.»; изменения — со знаком.
- Дневник/журнал: типы и источники — русские подписи из 5.7; в API остаются английские коды.
- Даты: только игровые дни; реальные даты и время не показываются.
- Значения `elasticity`, `weight`, `thresholdDays`, `targetStockDays` — два знака после запятой.
- Эластичность и веса не редактируются в UI; цены — редактируются; порог `K` — только отображается и сбрасывается.
- Сцена и покупатели — визуальная часть; они не являются отдельным API-объектом.

### 5.9. Визуальная тема и адаптивность

- Тема «тёплый магазин у дома», без внешних изображений и шрифтовых сервисов:
  - фон `#F3EDE2`, панели `#FFFDF8`, текст `#1F2D27`, приглушённый текст `#66736D`, основной зелёный `#234D3C`, тёмно-зелёный `#173A2D`, акцент `#D97706`, опасность `#B42318`, успех `#2D6A4F`, граница `#E1D6C5`.
  - системный шрифт: `-apple-system, "Segoe UI", Roboto, Arial, sans-serif`; фон и панели — скругление 12px, лёгкая тень, рамка 1px.
  - кнопки: основная — зелёная с белым текстом; вторичная — светлая с рамкой; сброс адаптации — контурная с красной рамкой/текстом.
- Сетка:
  - контейнер до 1440px, боковые отступы 24px; на 390px — 12px.
  - `#game-panel` при ширине ≥1100px: две колонки `1.35fr 1fr`; ниже — одна.
  - `#action-row` при ≥1100px: три равные колонки; ниже — одна.
  - `#adaptation-row` при ≥1100px: две равные колонки; ниже — одна.
  - `#products-panel`, `#pnl-panel`, `#operations-panel` — на всю ширину.
  - все таблицы обёрнуты в контейнер с `overflow-x: auto`; горизонтальная прокрутка только внутри таблицы.
- Шапка липкая сверху, тёмно-зелёная, с белым текстом. На узком экране допускается перенос бейджей.
- Сцена: CSS-фасад с навесом (полосатый `repeating-linear-gradient`), вывеской, полками и рядом покупателей. Для этапов используется `data-stage` на `#shop-scene`: разные цвета навеса/вывески (`stall` — янтарный, `shop` — зелёный, `network` — тёмно-зелёный с золотым). Никаких растровых картинок в UI.
- Без кастомных keyframes; только CSS-переходы `transition` 120–150 мс на hover/focus и появление/скрытие toast. Покупатели и полки статичны до обновления состояния.
- Фокус: видимая обводка `2px` акцентом; все инпуты имеют `label`, у иконочных кнопок — текст или `aria-label`. `#toast-container` — `aria-live="polite"`.
- На 390×844: `#app-header` не ломает страницу, таблицы скроллятся внутри, кнопки не перекрывают текст, горизонтальной прокрутки `body` нет.

### 5.10. Скриншоты

В `docs/screenshots/`:

| Файл | Что на нём |
| --- | --- |
| `01-initial.png` | Чистый старт, 1440×900: сцена, метрики, этап, товары, пустые доли |
| `02-day-result.png` | После первого дня: summary, продажи, деньги/прибыль |
| `03-adaptation.png` | После изменения цены воды: панели адаптации/автоматизации с сигналами |
| `04-journal-pnl.png` | Журнал с фильтрами/пагинацией и P&L за период |
| `05-network.png` | Этап «Торговая сеть»: три магазина, выбор точки |
| `06-mobile-390.png` | Узкий экран 390×844 с основными показателями и действиями |

## 6. Разделы README

`README.md` пишется по-русски и содержит ровно эти разделы:

1. **О проекте** — что это, стек, ссылка на `SPECS/stall-to-chain.md` и `PLAN.md`; один главный скриншот.
2. **Запуск** — требования (.NET SDK 9.0.302 из `global.json`), `dotnet run --project StallToChain`, адрес `http://localhost:5080`, `dotnet test StallToChain.sln`, где лежит БД, как удалить БД для сброса, что делать при занятом порте.
3. **Как играть** — день, закупка, цена, маркетинг, завершение дня, покупатели, вывод, автозакупка, этапы; предупреждение, что продажа происходит при завершении дня.
4. **Проверка** — `dotnet test`; ручной сценарий с конкретными числами (краткая версия раздела 5.2 спеки) и ссылка на полный сценарий.
5. **Экономика и этапы** — старт, каталог, цены, спрос, аренда, маркетинг, таблица этапов, условия и открытия, множители; формулы спроса и порогов.
6. **Адаптация** — веса, эластичность, порог: начальные значения, сигналы, формулы/шаги, диапазоны, где видно в UI, что делает сброс, что не меняется.
7. **P&L, деньги и вывод** — формула, кассовый метод, состав расходов, исключение `InitialCapital` и вывода, доступно к выводу, тождества сверки, отрицательные деньги.
8. **Журнал операций** — типы, источники, поля, `StoreId=null`, один товар в строке, главный источник денег/остатков; отсутствие отмены/редактирования.
9. **Данные и хранение** — 4 сущности, SQLite-файл, `EnsureCreated`, отсутствие миграций, где состояние и как его сбросить.
10. **API** — таблица 12 эндпоинтов, формат ошибок, `Cache-Control: no-store`, ссылка на `PLAN.md`.
11. **Внешние сервисы** — не используются; нет ключей/API; всё работает локально.
12. **Ключевые решения** — четыре сущности, продажи при закрытии дня, кассовый P&L, редактируемая цена для эластичности, общий кошелёк/общие цены, ручные переходы этапов, детерминированная адаптация.
13. **Ограничения** — список из D-SCOPE-01 спеки, отсутствие миграций, однопользовательский режим, серверной блокировки нет, объём журнала ограничен разумным использованием, адаптация — эвристика.
14. **Скриншоты** — встроенные изображения из `docs/screenshots/` с подписями.
15. **История работы с AI** — ссылка на `AI_HISTORY.md`; указать порядок диалогов и недоступные части, если они есть.

## 7. Допущения

1. `.NET SDK 9.0.302` установлен (проверено: версия есть в окружении) и `global.json` выберет именно его.
2. Пакеты `Microsoft.EntityFrameworkCore.Sqlite` `9.0.2`, `Microsoft.AspNetCore.Mvc.Testing` `9.0.2`, `Microsoft.NET.Test.Sdk` `17.12.0`, `xunit` `2.9.3`, `xunit.runner.visualstudio` `3.0.2` доступны для восстановления; чужой код и платные сервисы не требуются.
3. Прототип однопользовательский и локальный: один экземпляр приложения, одна БД, без авторизации, без конкурентных сессий и без серверной блокировки команд.
4. Все вычисления по деньгам ведутся в памяти из полного журнала: SQLite-провайдер не используется для SQL-агрегатов `decimal`; объём операций типичного прохождения (в том числе прогон 60 дней) укладывается в память и приемлемое время отклика.
5. SQLite-файл создаётся с нуля через `EnsureCreated`; миграции и совместимость со старыми БД не поддерживаются.
6. Порт `5080` свободен во время проверок; при занятости используется `--urls` из README.
7. Браузер — современный Chrome/Edge/Firefox с поддержкой ES2020, CSS Grid, `fetch` и системных эмодзи; фронтенд без сборки и внешних ассетов.
8. Тесты используют SQLite in-memory; тест сохранения — временный файл SQLite. Параллельные тесты независимы за счёт собственного экземпляра приложения/БД на тест.
9. Seed выполняется при пустой БД; при существующей БД с товарами повторный seed не запускается. Product id 1..6 и Store id 1 стабильны.
10. UI-проверки ручные; автоматизированных браузерных тестов нет. Скриншоты делаются после финальной стилизации.
11. Значения из спеки не меняются в процессе реализации; при необходимости меняются только константы в `GameRules` и затем синхронно README/спека.
12. `AI_HISTORY.md` включает текущую переписку и историю инструментов; если часть истории недоступна, это явно помечается в файле.

## 8. Риски

1. **Объём не помещается в 1–2 вечера.** Три магазина, генератор, три адаптивных параметра, P&L, журнал с фильтрами и адаптивная вёрстка — большой объём. Митигация: строго следовать D-SCOPE-01, не добавлять сущности и экраны, сначала закрывать основной сценарий.
2. **Баланс и кассовый метод.** Числа могут оказаться скучными или слишком быстрыми; прибыль может быть отрицательной в дни закупки, аренда — уводить в минус. Митигация: сценарные тесты и плейтест, менять только константы; формулы и инварианты не трогать.
3. **Эвристическая адаптация.** Веса, эластичность и порог — простые правила, могут упираться в границы и зависеть от дефицита/цен. Митигация: малые шаги, явные диапазоны, показ последних сигналов, сброс, тесты.
4. **Зависимость от загрузки всего журнала в память.** Нет SQL-агрегатов `decimal`; производительность деградирует при десятках тысяч операций. Митигация: прототип рассчитан на демонстрационный объём; в README указать ограничение; при необходимости позже ввести кэш/проекции.
5. **Нет серверной блокировки.** Двойные запросы из двух вкладок могут создать конкурирующие изменения. Митигация: UI блокирует кнопки на время запроса; риск принят для локального однопользовательского прототипа.
6. **Нет миграций.** После изменения модели старая БД не обновится. Митигация: удалить `stalltochain.db` и перезапустить; это описано в README.
7. **UI не покрыт автоматическими тестами.** Регрессии в вёрстке и обработчиках возможны. Митигация: ручной сценарий на каждом UI-шаге, проверка 1440×900 и 390×844, финальные скриншоты.
8. **Конфликт порта 5080.** Запуск может не стартовать. Митигация: запасная команда с `--urls` в README; для скриншотов используется 5080.
