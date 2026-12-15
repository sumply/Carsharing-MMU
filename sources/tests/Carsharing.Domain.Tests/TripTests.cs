// <copyright file="TripTests.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain.Tests
{
    using System;
    using System.Collections.Generic;
    using NUnit.Framework;

    /// <summary>Проверки поездок, начислений и выручки.</summary>
    [TestFixture]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class TripTests
    {
        private static readonly DateTimeOffset Start = new DateTimeOffset(2026, 12, 8, 11, 0, 0, TimeSpan.Zero);

        private readonly Fleet fleet = new Fleet();
        private readonly Car car = new Car(new Guid("00000000-0000-0000-0000-000000000001"), "А123ВС77");
        private readonly Car second = new Car(new Guid("00000000-0000-0000-0000-000000000002"), "В456ЕК77");
        private readonly Customer owner = new Customer(new Guid("00000000-0000-0000-0000-000000000003"), "Ирина");
        private readonly Customer guest = new Customer(new Guid("00000000-0000-0000-0000-000000000004"), "Олег");
        private readonly Tariff tariff = new Tariff(new Guid("00000000-0000-0000-0000-000000000005"), "Поминутный", 10m);

        private RentalService Rentals => this.fleet.Rentals;

        /// <summary>Подготавливает отдельный парк для каждого сценария.</summary>
        [SetUp]
        public void AddCars()
        {
            this.fleet.Add(this.car);
            this.fleet.Add(this.second);
        }

        /// <summary>Начисляет одну ставку за каждую начатую минуту.</summary>
        /// <param name="seconds">Секунды поездки.</param>
        /// <param name="rubles">Ожидаемая сумма в рублях.</param>
        [TestCase(1, 10)]
        [TestCase(59, 10)]
        [TestCase(60, 10)]
        [TestCase(61, 20)]
        [TestCase(120, 20)]
        [TestCase(121, 30)]
        public void FinishTrip_BillingBoundaries_ChargesStartedMinutes(int seconds, int rubles)
        {
            var trip = this.Begin(this.owner, this.car, Start);
            var end = Start.AddSeconds(seconds);

            this.Rentals.FinishTrip(this.owner, trip.Id, end.ToOffset(TimeSpan.FromHours(3)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(trip.Amount, Is.EqualTo((decimal)rubles));
                Assert.That(trip.EndedAt, Is.EqualTo(end));
                Assert.That(trip.EndedAt!.Value.Offset, Is.EqualTo(TimeSpan.Zero));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Available));
            }
        }

        /// <summary>Отказ по времени сохраняет активную поездку.</summary>
        /// <param name="seconds">Смещение от старта в секундах.</param>
        [TestCase(-1)]
        [TestCase(0)]
        public void FinishTrip_AtOrBeforeStart_RejectsTime(int seconds)
        {
            var trip = this.Begin(this.owner, this.car, Start);

            var error = Assert.Throws<ArgumentOutOfRangeException>(() => this.Rentals.FinishTrip(this.owner, trip.Id, Start.AddSeconds(seconds)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(error!.ParamName, Is.EqualTo("now"));
                Assert.That(trip.Amount, Is.Null);
                Assert.That(trip.EndedAt, Is.Null);
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.InUse));
            }
        }

        /// <summary>Старт владельца синхронизирует поездку, бронь и авто.</summary>
        /// <param name="seconds">Секунды от создания брони.</param>
        [TestCase(0)]
        [TestCase(899)]
        public void StartTrip_WithinInterval_ConvertsBooking(int seconds)
        {
            var booking = this.Rentals.Reserve(this.owner, this.car.Id, Start);
            var now = Start.AddSeconds(seconds);

            var trip = this.Rentals.StartTrip(this.owner, booking.Id, this.tariff, now.ToOffset(TimeSpan.FromHours(3)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(trip.Id, Is.Not.EqualTo(Guid.Empty));
                Assert.That(trip.Booking, Is.SameAs(booking));
                Assert.That(trip.Tariff, Is.SameAs(this.tariff));
                Assert.That(trip.RateAtStart, Is.EqualTo(10m));
                Assert.That(trip.StartedAt, Is.EqualTo(now));
                Assert.That(trip.StartedAt.Offset, Is.EqualTo(TimeSpan.Zero));
                Assert.That(trip.EndedAt, Is.Null);
                Assert.That(trip.Amount, Is.Null);
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Converted));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.InUse));
                Assert.That(this.Rentals.Trips, Is.EqualTo(new[] { trip }));
            }
        }

        /// <summary>Старт до создания отклоняется без перехода состояния.</summary>
        /// <param name="ticksBefore">Число тактов до создания брони.</param>
        [TestCase(1)]
        [TestCase(TimeSpan.TicksPerSecond)]
        public void StartTrip_BeforeBooking_RejectsTime(long ticksBefore)
        {
            var booking = this.Rentals.Reserve(this.owner, this.car.Id, Start);

            var error = Assert.Throws<ArgumentOutOfRangeException>(() => this.Rentals.StartTrip(this.owner, booking.Id, this.tariff, Start.AddTicks(-ticksBefore)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(error!.ParamName, Is.EqualTo("now"));
                Assert.That(this.Rentals.Trips, Is.Empty);
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Active));
            }
        }

        /// <summary>На сроке и после срока поездка не создаётся.</summary>
        /// <param name="seconds">Секунды от создания брони.</param>
        [TestCase(900)]
        [TestCase(901)]
        public void StartTrip_AtOrAfterExpiry_RejectsStart(int seconds)
        {
            var booking = this.Rentals.Reserve(this.owner, this.car.Id, Start);

            Assert.Throws<DomainConflictException>(() => this.Rentals.StartTrip(this.owner, booking.Id, this.tariff, Start.AddSeconds(seconds)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Expired));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Available));
                Assert.That(this.Rentals.Trips, Is.Empty);
            }
        }

        /// <summary>Чужой клиент не может использовать действующую бронь.</summary>
        [Test]
        public void StartTrip_OtherCustomer_LeavesBookingActive()
        {
            var booking = this.Rentals.Reserve(this.owner, this.car.Id, Start);

            Assert.Throws<DomainConflictException>(() => this.Rentals.StartTrip(this.guest, booking.Id, this.tariff, Start));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Active));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Reserved));
                Assert.That(this.Rentals.Trips, Is.Empty);
            }
        }

        /// <summary>Переход из отменённой брони отклоняется.</summary>
        [Test]
        public void StartTrip_CancelledBooking_PreservesHistory()
        {
            var booking = this.Rentals.Reserve(this.owner, this.car.Id, Start);
            this.Rentals.Cancel(this.owner, booking.Id, Start);

            Assert.Throws<DomainConflictException>(() => this.Rentals.StartTrip(this.owner, booking.Id, this.tariff, Start));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Cancelled));
                Assert.That(this.Rentals.Trips, Is.Empty);
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Available));
            }
        }

        /// <summary>Повторный старт сохраняет единственную исходную поездку.</summary>
        [Test]
        public void StartTrip_ConvertedBooking_KeepsFirstTrip()
        {
            var trip = this.Begin(this.owner, this.car, Start);

            Assert.Throws<DomainConflictException>(() => this.Rentals.StartTrip(this.owner, trip.Booking.Id, this.tariff, Start));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.Rentals.Trips, Is.EqualTo(new[] { trip }));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.InUse));
            }
        }

        /// <summary>Клиент с активной поездкой не бронирует другое авто.</summary>
        [Test]
        public void Reserve_CustomerInTrip_LeavesSecondCarAvailable()
        {
            var trip = this.Begin(this.owner, this.car, Start);
            var sameCustomer = new Customer(this.owner.Id, "Ирина");

            Assert.Throws<DomainConflictException>(() => this.Rentals.Reserve(sameCustomer, this.second.Id, Start.AddMinutes(16)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.second.Status, Is.EqualTo(CarStatus.Available));
                Assert.That(this.Rentals.Bookings, Is.EqualTo(new[] { trip.Booking }));
            }
        }

        /// <summary>Машина в поездке недоступна даже после исходного срока брони.</summary>
        [Test]
        public void FindAvailableCars_TripPastBookingDeadline_ExcludesCar()
        {
            var trip = this.Begin(this.owner, this.car, Start);

            var found = this.Rentals.FindAvailableCars(trip.Booking.ExpiresAt);

            Assert.That(found, Is.EqualTo(new[] { this.second }));
        }

        /// <summary>Машина в поездке не переходит на обслуживание.</summary>
        [Test]
        public void SendToMaintenance_InUse_PreservesTrip()
        {
            var trip = this.Begin(this.owner, this.car, Start);

            Assert.Throws<DomainConflictException>(() => this.car.SendToMaintenance(Start));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.InUse));
                Assert.That(trip.EndedAt, Is.Null);
            }
        }

        /// <summary>Копейка за минуту сохраняет точное начисление.</summary>
        [Test]
        public void FinishTrip_OneKopeckPerMinute_ChargesTwoKopecks()
        {
            this.tariff.ChangeRate(0.01m);
            var trip = this.Begin(this.owner, this.car, Start);

            this.Rentals.FinishTrip(this.owner, trip.Id, Start.AddSeconds(61));

            Assert.That(trip.Amount, Is.EqualTo(0.02m));
        }

        /// <summary>При окончании поездки действует ставка на момент её старта.</summary>
        [Test]
        public void FinishTrip_ChangedTariff_UsesRateAtStart()
        {
            var first = this.Begin(this.owner, this.car, Start);
            this.tariff.ChangeRate(15m);
            var next = this.Begin(this.guest, this.second, Start);

            this.Rentals.FinishTrip(this.owner, first.Id, Start.AddSeconds(61));
            this.Rentals.FinishTrip(this.guest, next.Id, Start.AddSeconds(61));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.Amount, Is.EqualTo(20m));
                Assert.That(next.Amount, Is.EqualTo(30m));
            }
        }

        /// <summary>Чужое завершение оставляет машину занятой.</summary>
        [Test]
        public void FinishTrip_OtherCustomer_PreservesActiveTrip()
        {
            var trip = this.Begin(this.owner, this.car, Start);

            Assert.Throws<DomainConflictException>(() => this.Rentals.FinishTrip(this.guest, trip.Id, Start.AddMinutes(1)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.InUse));
                Assert.That(trip.EndedAt, Is.Null);
                Assert.That(trip.Amount, Is.Null);
            }
        }

        /// <summary>После завершения машину можно забронировать, а повтор не снимает новую бронь.</summary>
        [Test]
        public void FinishTrip_RepeatAfterRebooking_PreservesRevenueAndNewBooking()
        {
            var trip = this.Begin(this.owner, this.car, Start);
            var end = Start.AddSeconds(61);
            this.Rentals.FinishTrip(this.owner, trip.Id, end);
            var next = this.Rentals.Reserve(this.guest, this.car.Id, end);

            Assert.Throws<DomainConflictException>(() => this.Rentals.FinishTrip(this.owner, trip.Id, end.AddMinutes(1)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(trip.EndedAt, Is.EqualTo(end));
                Assert.That(trip.Amount, Is.EqualTo(20m));
                Assert.That(next.Status, Is.EqualTo(BookingStatus.Active));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Reserved));
                Assert.That(this.Rentals.GetRevenue(Start, end.AddMinutes(2)), Is.EqualTo((1, 20m)));
            }
        }

        /// <summary>Отчёт учитывает только время завершения и сравнивает абсолютные моменты.</summary>
        [Test]
        public void GetRevenue_HalfOpenPeriod_CountsOnlyEligibleCompletions()
        {
            var from = Start.AddMinutes(1);
            var to = Start.AddMinutes(4);
            var first = this.Begin(this.owner, this.car, Start);
            this.Rentals.FinishTrip(this.owner, first.Id, from);
            var middle = this.Begin(this.owner, this.car, Start.AddSeconds(90));
            this.Rentals.FinishTrip(this.owner, middle.Id, Start.AddSeconds(151));
            var last = this.Begin(this.owner, this.car, Start.AddMinutes(3));
            this.Rentals.FinishTrip(this.owner, last.Id, to);
            this.Begin(this.guest, this.second, Start.AddMinutes(3));

            var report = this.Rentals.GetRevenue(from.ToOffset(TimeSpan.FromHours(3)), to);

            Assert.That(report, Is.EqualTo((2, 30m)));
        }

        /// <summary>Поездка, начавшаяся до периода и завершившаяся внутри, учитывается.</summary>
        [Test]
        public void GetRevenue_TripCrossingPeriodStart_IncludesCharge()
        {
            var trip = this.Begin(this.owner, this.car, Start);
            this.Rentals.FinishTrip(this.owner, trip.Id, Start.AddSeconds(61));

            var report = this.Rentals.GetRevenue(Start.AddMinutes(1), Start.AddMinutes(2));

            Assert.That(report, Is.EqualTo((1, 20m)));
        }

        /// <summary>В пустом периоде количество и сумма равны нулю.</summary>
        [Test]
        public void GetRevenue_EmptyPeriod_ReturnsZeros()
        {
            Assert.That(this.Rentals.GetRevenue(Start, Start.AddMinutes(1)), Is.EqualTo((0, 0m)));
        }

        /// <summary>Конец периода должен следовать за началом.</summary>
        /// <param name="seconds">Смещение конца от начала.</param>
        [TestCase(0)]
        [TestCase(-1)]
        public void GetRevenue_InvalidPeriod_RejectsEnd(int seconds)
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => this.Rentals.GetRevenue(Start, Start.AddSeconds(seconds)));

            Assert.That(error!.ParamName, Is.EqualTo("to"));
        }

        /// <summary>Старт требует ссылок на клиента и тариф.</summary>
        /// <param name="parameter">Отсутствующий аргумент.</param>
        [TestCase("customer")]
        [TestCase("tariff")]
        public void StartTrip_RequiredReferenceMissing_PreservesBooking(string parameter)
        {
            var booking = this.Rentals.Reserve(this.owner, this.car.Id, Start);
            var error = Assert.Throws<ArgumentNullException>(() => this.Rentals.StartTrip(
                string.Equals(parameter, "customer", StringComparison.Ordinal) ? null! : this.owner,
                booking.Id,
                string.Equals(parameter, "tariff", StringComparison.Ordinal) ? null! : this.tariff,
                Start));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(error!.ParamName, Is.EqualTo(parameter));
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Active));
                Assert.That(this.Rentals.Trips, Is.Empty);
            }
        }

        /// <summary>Завершение требует ссылку на клиента.</summary>
        [Test]
        public void FinishTrip_NullCustomer_PreservesTrip()
        {
            var trip = this.Begin(this.owner, this.car, Start);

            var error = Assert.Throws<ArgumentNullException>(() => this.Rentals.FinishTrip(null!, trip.Id, Start.AddMinutes(1)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(error!.ParamName, Is.EqualTo("customer"));
                Assert.That(trip.EndedAt, Is.Null);
            }
        }

        /// <summary>Старт по неизвестной брони отклоняется.</summary>
        [Test]
        public void StartTrip_UnknownBooking_RejectsId()
        {
            Assert.Throws<KeyNotFoundException>(() => this.Rentals.StartTrip(this.owner, Guid.Empty, this.tariff, Start));

            Assert.That(this.Rentals.Trips, Is.Empty);
        }

        /// <summary>Завершение неизвестной поездки отклоняется.</summary>
        [Test]
        public void FinishTrip_UnknownTrip_RejectsId()
        {
            var trip = this.Begin(this.owner, this.car, Start);

            Assert.Throws<KeyNotFoundException>(() => this.Rentals.FinishTrip(this.owner, Guid.Empty, Start.AddMinutes(1)));

            Assert.That(trip.EndedAt, Is.Null);
        }

        /// <summary>Один такт сверх полной минуты открывает следующий расчётный интервал.</summary>
        [Test]
        public void FinishTrip_TickAfterFullMinute_ChargesSecondMinute()
        {
            var trip = this.Begin(this.owner, this.car, Start);

            this.Rentals.FinishTrip(this.owner, trip.Id, Start.AddMinutes(1).AddTicks(1));

            Assert.That(trip.Amount, Is.EqualTo(20m));
        }

        /// <summary>Переполнение суммы оставляет поездку активной.</summary>
        [Test]
        public void FinishTrip_AmountOverflow_PreservesTripAndCar()
        {
            this.tariff.ChangeRate(decimal.MaxValue);
            var trip = this.Begin(this.owner, this.car, Start);

            Assert.Throws<OverflowException>(() => this.Rentals.FinishTrip(this.owner, trip.Id, Start.AddSeconds(61)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(trip.EndedAt, Is.Null);
                Assert.That(trip.Amount, Is.Null);
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.InUse));
            }
        }

        /// <summary>Обработка срока использованной брони сохраняет текущую поездку.</summary>
        [Test]
        public void Expire_ConvertedBooking_PreservesTrip()
        {
            var trip = this.Begin(this.owner, this.car, Start);

            this.Rentals.Expire(trip.Booking.Id, trip.Booking.ExpiresAt);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(trip.Booking.Status, Is.EqualTo(BookingStatus.Converted));
                Assert.That(trip.EndedAt, Is.Null);
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.InUse));
            }
        }

        /// <summary>Поиск в смешанном парке возвращает только свободную машину.</summary>
        [Test]
        public void FindAvailableCars_AllCarStates_ReturnsOnlyAvailableCar()
        {
            var reserved = new Car(new Guid("00000000-0000-0000-0000-000000000006"), "С789КА77");
            var maintenance = new Car(new Guid("00000000-0000-0000-0000-000000000007"), "Е124МО77");
            var thirdCustomer = new Customer(new Guid("00000000-0000-0000-0000-000000000008"), "Мария");
            this.fleet.Add(reserved);
            this.fleet.Add(maintenance);
            maintenance.SendToMaintenance();
            this.Begin(this.owner, this.car, Start);
            this.Rentals.Reserve(thirdCustomer, reserved.Id, Start);

            var found = this.Rentals.FindAvailableCars(Start.AddSeconds(1));

            Assert.That(found, Is.EqualTo(new[] { this.second }));
        }

        /// <summary>Свободный клиент не может забронировать машину в активной поездке.</summary>
        [Test]
        public void Reserve_CarInTrip_LeavesTripAndHistoryIntact()
        {
            var trip = this.Begin(this.owner, this.car, Start);

            Assert.Throws<DomainConflictException>(() => this.Rentals.Reserve(this.guest, this.car.Id, trip.Booking.ExpiresAt));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.InUse));
                Assert.That(trip.EndedAt, Is.Null);
                Assert.That(this.Rentals.Bookings, Is.EqualTo(new[] { trip.Booking }));
                Assert.That(this.Rentals.Trips, Is.EqualTo(new[] { trip }));
            }
        }

        private Trip Begin(Customer customer, Car car, DateTimeOffset now)
        {
            var booking = this.Rentals.Reserve(customer, car.Id, now);
            return this.Rentals.StartTrip(customer, booking.Id, this.tariff, now);
        }
    }
}
