# ИС «Каршеринг»

REST API для краткосрочной аренды автомобилей. Клиент находит свободную машину, бронирует её, начинает поездку и получает итоговую стоимость. Администратор регистрирует клиентов, управляет машинами и тарифами, отправляет автомобили на обслуживание и смотрит начисления за период.

Курсовой проект по дисциплине «Проектирование информационных систем». В учебной версии один автопарк. Проверка водительских документов, управление замками, GPS и списание денег находятся за пределами проекта.

[Пояснительная записка (Word)](kr-docs/Carsharing.docx) · [Структура решения](docs/images/project-structure.png) · [Схема базы](docs/images/database-schema.png) · [Модель предметной области](docs/mmd/domain-model.mmd)

## Границы первой версии

Сервис учитывает машины, клиентов, брони, поездки, тарифы и начисления. Администратор также отправляет автомобиль на обслуживание. Для клиента действует одна активная бронь или поездка. Оплата рассчитывается за каждую начатую минуту по ставке на момент старта.

В [исходном плане](https://github.com/sumply/Carsharing-MMU/issues/16) предусмотрены классы и модели машин, парковочные зоны, почасовые и суточные тарифы, история поездок для клиента и скидки за лояльность. Эти функции остаются в плане развития. Текущие [сценарии и правила](docs/domain-analysis.md) связаны с [проверками](docs/domain-test-matrix.md).

## Сборка и тесты

Установите .NET SDK 10 по [global.json](global.json). Выполните команды из корня репозитория в PowerShell 7. Стандартный прогон использует SQLite, для него достаточно SDK.

```powershell
dotnet tool restore
dotnet restore sources/Carsharing.slnx
dotnet build sources/Carsharing.slnx -c Release
dotnet test sources/Carsharing.slnx -c Release --no-build
```

## Локальный запуск API

Подготовьте PostgreSQL 18 и пустую базу `carsharing`. Роли приложения нужны подключение и право создавать таблицы в выбранной схеме. [Инструкция по подготовке базы](docs/database-setup.md) описывает миграции и повторный запуск.

Введите строку подключения в формате `Host=localhost;Database=carsharing;Username=...;Password=...`. Команда скроет ввод. Сохраните сгенерированный ключ администратора для работы со Swagger. Переменные действуют в текущем сеансе.

```powershell
$env:ConnectionStrings__Carsharing = Read-Host "Строка подключения" -MaskInput
$env:AdminKey = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$env:AdminKey
dotnet ef database update --project sources/Carsharing.Api --configuration Release --no-build
dotnet run --project sources/Carsharing.Api -c Release --no-build --launch-profile http
```

После применения миграции база пуста. Первые данные создаются через API. При перезапуске с той же базой история сохраняется. Повторная генерация `AdminKey` заменит ключ администратора при следующем запуске. Не добавляйте ключи и пароли в Git. Профиль HTTP предназначен для локальной демонстрации. Для передачи ключей по сети используйте HTTPS.

В режиме Development доступны [Swagger UI](http://localhost:5261/swagger/index.html) и [OpenAPI](http://localhost:5261/openapi/v1.json).

## Первая поездка в Swagger

В **Authorize** вставьте ключ администратора без префикса. API принимает ключ в заголовке `X-Api-Key`. Для смены роли нажмите **Logout** в окне авторизации и введите другой ключ.

| Шаг | Метод и путь | Тело запроса или результат |
|---|---|---|
| 1. Администратор создаёт машину | `POST /api/cars` | `{"plate":"А123ВС77"}` → сохраните `id` машины |
| 2. Создаёт тариф | `POST /api/tariffs` | `{"name":"Поминутный","ratePerMinute":10}` → сохраните `id` тарифа |
| 3. Регистрирует клиента | `POST /api/customers` | `{"name":"Анна"}` → скопируйте `apiKey`, он выдаётся один раз |
| 4. Переключитесь на ключ клиента | `GET /api/cars?available=true` | В списке есть созданная машина |
| 5. Клиент бронирует машину | `POST /api/bookings` | `{"carId":"<id машины>"}` → сохраните `id` брони |
| 6. Начинает поездку | `POST /api/bookings/{id брони}/trips` | `{"tariffId":"<id тарифа>"}` → сохраните `id` поездки |
| 7. Завершает поездку | `POST /api/trips/{id поездки}/finish` | Без тела. В ответе появятся `endedAt` и `amount` |
| 8. Вернитесь к ключу администратора | `GET /api/revenue?from=2026-01-01T00:00:00Z&to=2030-01-01T00:00:00Z` | Укажите период, включающий завершение. В ответе будут `tripCount` и `revenue` |

Для REST Client в VS Code есть [последовательность запросов](sources/Carsharing.Api/Carsharing.Api.http). Запустите редактор из сеанса с заданным `AdminKey`. Для повторного прогона используйте другой номер машины.

## Правила и команды

- Бронь действует 15 минут. В момент истечения машину уже можно забронировать или отправить на обслуживание. Отмена доступна владельцу через `POST /api/bookings/{id}/cancel`. Состояние своих операций можно прочитать через `GET /api/bookings/{id}` и `GET /api/trips/{id}`.
- Сервер определяет клиента по ключу, а время по своим часам. Ставка фиксируется при старте. При 10 ₽/мин поездки в 60 и 61 секунду стоят 10 и 20 ₽. Выручка учитывает завершённые поездки по UTC в интервале `[from, to)`.
- Для машин и тарифов доступны GET списка и записи по ID, POST, PUT и DELETE. Изменение номера разрешено для свободной машины. Записи с историей удалить нельзя. Для отправки на обслуживание и возврата используются POST и DELETE по пути `/api/cars/{id}/maintenance`.
- Ошибки возвращаются в формате Problem Details. Код 400 означает ошибку данных, 401 — отсутствие действующего ключа, 403 — недостаточные права, 404 — неизвестную или чужую запись, 409 — конфликт состояния.

## Устройство и проверка

[Carsharing.Domain](sources/Carsharing.Domain) содержит сущности и правила аренды. [Carsharing.Api](sources/Carsharing.Api) содержит контроллеры, DTO, обработчик ошибок, EF Core и [миграции](sources/Carsharing.Api/Migrations). В памяти историю ведёт `RentalService`. В API контроллеры выбирают записи через EF Core и вызывают те же методы `Booking`, `Car` и `Trip`.

[Подготовка базы и проверка ограничений](docs/database-setup.md)

В PostgreSQL время хранится в тиках UTC, суммы в рублях. Команды записи сериализованы транзакционной блокировкой одного парка. Это упрощает защиту от двойной брони и ограничивает пропускную способность при большом числе записей.

[Доменные тесты](docs/domain-test-matrix.md) проверяют правила R01–R09. [HTTP-тесты](sources/tests/Carsharing.Integration.Tests/ApiTests.cs) по умолчанию используют SQLite в памяти. Каждый запрос открывает своё соединение с общей базой одного теста. Проверяются одновременные заявки на одну машину, две заявки одного клиента и одновременные старт и отмена. Для проверки миграции и тех же сценариев через PostgreSQL задайте строку подключения **к отдельной тестовой базе**. Прогон добавляет записи в эту базу.

```powershell
$env:CARSHARING_TEST_POSTGRES = Read-Host "Тестовая база PostgreSQL" -MaskInput
dotnet test sources/tests/Carsharing.Integration.Tests -c Release
Remove-Item Env:CARSHARING_TEST_POSTGRES
dotnet format sources/Carsharing.slnx --verify-no-changes --no-restore
```

В [GitHub Actions](https://github.com/sumply/Carsharing-MMU/actions/workflows/dotnet.yml) шаг `Verify domain and SQLite test execution` сверяет число обнаруженных, выполненных и успешных тестов в обоих проектах. Отчёты TRX доступны в артефакте `test-results` запуска.

[Правила проекта](CONVENTIONS.md) · [Особенности переноса](docs/conventions.md) · [Сопоставление ГОСТ](kr-docs/01-standards.docx) · [Проверка среды и Swagger](kr-docs/02-environment.docx) · [Сценарии](kr-docs/03-domain-analysis.docx) · [Модель и контракты](kr-docs/04-domain-model.docx)

Для проверки орфографии и генерации документации используются Node.js 22, npm, cspell, Mermaid и Doxygen. После `npm install` можно запустить `npx cspell lint --config .cspell.json --no-progress`. Команда `dotnet husky install` включает локальные проверки перед коммитом. GitHub Actions собирает решение, запускает тесты и сохраняет документацию как артефакт.

Основа проекта — [шаблон Марины Палей](https://github.com/MarinaPaley/CSharp-Template/tree/8d711022ee98c4d5e1d860daec1bde83a16adbfd). Условия использования приведены в [LICENSE](LICENSE).
