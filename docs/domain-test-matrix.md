<!-- cspell:words каршеринга Rebooking slnx vstest vswhere -->

# Проверка правил каршеринга тестами NUnit

Матрица связывает правила R01–R09 с кейсами плана T01–T28 и тестами проекта `Carsharing.Domain.Tests`. В таблице указаны классы и методы. Для параметризованных методов один запуск создаёт отдельный результат на каждый набор данных.

| Кейс | Правила | Тесты | Что проверяется |
| --- | --- | --- | --- |
| T01 | R01 | `CarTests.Constructor_ValidPlate_CreatesAvailableCar`, `BookingTests.FindAvailableCars_EmptyFleet_ReturnsEmpty` | Сохраняется ID, номер очищается и приводится к верхнему регистру, машина доступна. У нового парка пустая история. |
| T02 | R01 | `CarTests.Constructor_NullPlate_ThrowsArgumentNullException`, `CarTests.Constructor_BlankPlate_ThrowsArgumentException`, `CustomerTests.Constructor_NullName_ThrowsArgumentNullException`, `CustomerTests.Constructor_BlankName_ThrowsArgumentException` | Отдельные случаи для отсутствующего, пустого и пробельного текста. Проверяются точный тип исключения и имя параметра. |
| T03 | R01 | `FleetTests.Add_ConflictingCar_PreservesOriginal` | Повтор номера после нормализации или повтор ID оставляет в парке исходную машину. |
| T04 | R01 | `CarTests.Equals_SameTypeAndId_HasEqualHash`, `CarTests.Equals_DifferentIdOrType_IsUnequal`, `CarTests.SendToMaintenance_AvailableCar_RemainsInHashSet` | Равенство и хеш сохраняются по типу и ID. Машина находится в множестве после перехода на обслуживание. |
| T05 | R06 | `TariffTests.Constructor_WholeKopecks_PreservesRate`, `TariffTests.Constructor_InvalidRate_ThrowsArgumentOutOfRangeException` | Ставки 0,01 и 10,00 ₽ принимаются. Ноль, отрицательное значение и доля копейки отклоняются. |
| T06 | R02 | `TripTests.FindAvailableCars_AllCarStates_ReturnsOnlyAvailableCar`, `BookingTests.FindAvailableCars_EmptyFleet_ReturnsEmpty` | Из четырёх состояний в выдачу входит только `Available`. Пустой парк даёт пустой результат. |
| T07 | R03, R04 | `BookingTests.Reserve_FreeCarAndCustomer_RecordsBooking` | Одна бронь связывает клиента и машину на 15 минут. |
| T08 | R03, R09 | `BookingTests.Reserve_OccupiedCar_PreservesFirstBooking`, `BookingTests.Reserve_ConcurrentCustomers_RecordsOneWinner`, `TripTests.Reserve_CarInTrip_LeavesTripAndHistoryIntact` | Вторая заявка не меняет исходную бронь или поездку. При одновременных заявках на машину действительна одна бронь. |
| T09 | R03 | `BookingTests.Reserve_BusyCustomer_LeavesSecondCarAvailable`, `TripTests.Reserve_CustomerInTrip_LeavesSecondCarAvailable` | Клиент с бронью или поездкой не занимает вторую машину. |
| T10 | R04 | `TripTests.StartTrip_BeforeBooking_RejectsTime`, `TripTests.StartTrip_WithinInterval_ConvertsBooking`, `TripTests.StartTrip_AtOrAfterExpiry_RejectsStart` | Смещения −1, 0, 899, 900 и 901 с дают соответственно отказ, два успешных старта и два отказа. |
| T11 | R04, R09 | `BookingTests.Expire_AroundDeadline_UpdatesMatchingBooking`, `BookingTests.Expire_OldBookingAfterReassignment_PreservesNewReservation` | Обработка на границе переводит бронь в `Expired`. При повторе сохраняются история и текущая занятость. |
| T12 | R05 | `BookingTests.Cancel_CurrentOwner_ReleasesCar`, `BookingTests.Cancel_AlreadyCancelled_RejectsRepeat` | Отмена владельцем освобождает машину. Повтор отклоняется. |
| T13 | R05, R09 | `BookingTests.Cancel_OtherCustomer_LeavesOwnerAndCarUnchanged`, `TripTests.StartTrip_OtherCustomer_LeavesBookingActive` | Чужие команды сохраняют владельца и действующую бронь. |
| T14 | R05 | `TripTests.StartTrip_WithinInterval_ConvertsBooking` | Возникает одна поездка с исходной бронью, временем и ставкой. Статусы меняются на `InUse` и `Converted`. |
| T15 | R05, R09 | `TripTests.StartTrip_CancelledBooking_PreservesHistory`, `TripTests.StartTrip_AtOrAfterExpiry_RejectsStart`, `TripTests.StartTrip_ConvertedBooking_KeepsFirstTrip` | Отменённая, истёкшая и использованная бронь не создают новую поездку. |
| T16 | R09 | `BookingTests.Expire_OldBookingAfterReassignment_PreservesNewReservation` | Повторная обработка по прежнему ID сохраняет новую бронь и историю. |
| T17 | R06 | `TripTests.FinishTrip_AtOrBeforeStart_RejectsTime` | При длительности −1 с или 0 с поездка остаётся активной без начисления. |
| T18 | R06 | `TripTests.FinishTrip_BillingBoundaries_ChargesStartedMinutes`, `TripTests.FinishTrip_OneKopeckPerMinute_ChargesTwoKopecks`, `TripTests.FinishTrip_TickAfterFullMinute_ChargesSecondMinute` | За 1, 59, 60, 61, 120 и 121 с начисляются 10, 10, 10, 20, 20 и 30 ₽ при ставке 10 ₽/мин. При ставке 0,01 ₽/мин за 61 с начисляются 0,02 ₽. |
| T19 | R06 | `TripTests.FinishTrip_ChangedTariff_UsesRateAtStart` | Две поездки по 61 с стоят 20 и 30 ₽ по ставкам 10 и 15 ₽/мин на момент старта каждой. |
| T20 | R05, R09 | `TripTests.FinishTrip_OtherCustomer_PreservesActiveTrip` | Чужая команда оставляет поездку активной, машину занятой, время и сумму пустыми. |
| T21 | R06, R09 | `TripTests.FinishTrip_RepeatAfterRebooking_PreservesRevenueAndNewBooking` | Повтор сохраняет первую сумму и время, счётчик выручки и бронь нового клиента. |
| T22 | R07 | `TripTests.GetRevenue_HalfOpenPeriod_CountsOnlyEligibleCompletions`, `TripTests.GetRevenue_TripCrossingPeriodStart_IncludesCharge` | Левая граница включена, правая исключена. Учитывается момент завершения. |
| T23 | R07 | `TripTests.GetRevenue_EmptyPeriod_ReturnsZeros`, `TripTests.GetRevenue_InvalidPeriod_RejectsEnd` | Для пустого периода возвращаются нули. Равные и обратные границы отклоняются. |
| T24 | R08 | `BookingTests.FindAvailableCars_BookingAndMaintenance_ReturnsEligibleCars`, `BookingTests.FindAvailableCars_AfterMaintenance_IncludesReturnedCar`, `BookingTests.SendToMaintenance_ReservedCar_PreservesBooking`, `TripTests.SendToMaintenance_InUse_PreservesTrip` | Обслуживание исключает машину из поиска, возврат восстанавливает доступность. Занятую машину перевести на обслуживание нельзя. |
| T25 | R02, R08 | `BookingTests.Reserve_CarInMaintenance_PreservesStatusAndHistory` | Бронирование на обслуживании отклоняется, машина и история сохраняются. |
| T26 | R04, R09 | `BookingTests.FindAvailableCars_BookingAndMaintenance_ReturnsEligibleCars`, `BookingTests.Reserve_CarAtExpiry_ReassignsCarAndRetainsHistory` | Поиск и новая заявка учитывают истечение точно на границе срока. |
| T27 | R05, R09 | `BookingTests.Reserve_NullCustomer_PreservesFleet`, `BookingTests.Cancel_NullCustomer_PreservesBooking`, `TripTests.StartTrip_RequiredReferenceMissing_PreservesBooking`, `TripTests.FinishTrip_NullCustomer_PreservesTrip`, `BookingTests.Reserve_UnknownCar_PreservesHistory`, `BookingTests.Cancel_UnknownBooking_PreservesReservation`, `BookingTests.Expire_UnknownBooking_PreservesReservation`, `TripTests.StartTrip_UnknownBooking_RejectsId`, `TripTests.FinishTrip_UnknownTrip_RejectsId` | Для обязательной ссылки проверяется исключение с именем параметра, для неизвестного ID — ошибка поиска. Состояние сохраняется. |
| T28 | R01, R05 | `TripTests.StartTrip_WithinInterval_ConvertsBooking`, `TripTests.StartTrip_ConvertedBooking_KeepsFirstTrip`, `BookingTests.Cancel_CurrentOwner_ReleasesCar`, `TripTests.FinishTrip_RepeatAfterRebooking_PreservesRevenueAndNewBooking` | Публичная навигация из поездки ведёт к исходной брони, из брони к машине и клиенту. Текущая связь на машине проверяется через доступность, повторный старт и успешную новую бронь. |

## Проверка выполнения

Из корня репозитория запустите команды с SDK .NET 10.

```powershell
dotnet --version
dotnet tool restore
dotnet restore sources/Carsharing.slnx
dotnet format sources/Carsharing.slnx --verify-no-changes --no-restore
dotnet build sources/Carsharing.slnx -c Release --no-restore
dotnet test sources/tests/Carsharing.Domain.Tests -c Release --no-build --list-tests
dotnet test sources/Carsharing.slnx -c Release --no-build --logger "trx;LogFileName=verification.trx"
dotnet test sources/tests/Carsharing.Domain.Tests -c Release --no-build --filter "Name~FinishTrip_BillingBoundaries_ChargesStartedMinutes&Name~61"
```

В отчёте каждого проекта в папке `TestResults` сравните `total`, `executed` и `passed`. Они должны совпадать, а `failed` и `notExecuted` должны быть равны нулю. Для сверки с Visual Studio можно выполнить те же сборки Release из PowerShell. Если SDK .NET 10 установлен отдельно, переменная `DOTNET_ROOT` должна указывать на его каталог.

```powershell
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vsRoot = & $vswhere -latest -products '*' -property installationPath
$runner = Join-Path $vsRoot 'Common7\IDE\Extensions\TestPlatform\vstest.console.exe'

foreach ($project in 'Carsharing.Domain.Tests', 'Carsharing.Integration.Tests') {
    $bin = (Resolve-Path "sources/tests/$project/bin/Release/net10.0").Path
    & $runner "$bin/$project.dll" "/TestAdapterPath:$bin" /ListTests
    & $runner "$bin/$project.dll" "/TestAdapterPath:$bin" "/Logger:trx;LogFileName=vs-$project.trx"
}

$bin = (Resolve-Path 'sources/tests/Carsharing.Domain.Tests/bin/Release/net10.0').Path
& $runner "$bin/Carsharing.Domain.Tests.dll" "/TestAdapterPath:$bin" `
    '/TestCaseFilter:Name~FinishTrip_BillingBoundaries_ChargesStartedMinutes&Name~61'
```

В отчётах обеих платформ сравните имена выполненных кейсов, включая значения параметров. У одиночного запуска проверки стоимости за 61 секунду должен быть один пройденный кейс.
