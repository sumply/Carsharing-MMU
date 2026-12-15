// <copyright file="BookingTests.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using NUnit.Framework;

    /// <summary>Проверки интервала действия, регистрации и конфликтов бронирования.</summary>
    [TestFixture]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class BookingTests
    {
        private static readonly DateTimeOffset Start = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

        private readonly Customer owner = new Customer(new Guid("00000000-0000-0000-0000-000000000001"), "Ирина");
        private readonly Customer guest = new Customer(new Guid("00000000-0000-0000-0000-000000000002"), "Олег");
        private readonly Car car = new Car(new Guid("00000000-0000-0000-0000-000000000003"), "А123ВС77");
        private readonly Car second = new Car(new Guid("00000000-0000-0000-0000-000000000004"), "В456ЕК77");
        private readonly Fleet fleet = new Fleet();

        /// <summary>Регистрирует машины отдельного парка для каждого теста.</summary>
        [SetUp]
        public void AddCars()
        {
            this.fleet.Add(this.car);
            this.fleet.Add(this.second);
        }

        /// <summary>На границе срока обслуживание завершает бронь.</summary>
        [Test]
        public void SendToMaintenance_AtExpiry_ExpiresBooking()
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);
            Assert.Throws<DomainConflictException>(() => this.car.SendToMaintenance(booking.ExpiresAt.AddTicks(-1)));
            this.car.SendToMaintenance(booking.ExpiresAt);
            Assert.That(booking.Status, Is.EqualTo(BookingStatus.Expired));
            Assert.That(this.car.Status, Is.EqualTo(CarStatus.Maintenance));
        }

        /// <summary>Новая бронь защищает машину от обслуживания.</summary>
        [Test]
        public void SendToMaintenance_AfterRebooking_ProtectsNewBooking()
        {
            var previous = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);
            var current = this.fleet.Rentals.Reserve(this.guest, this.car.Id, previous.ExpiresAt);
            Assert.Throws<DomainConflictException>(() => this.car.SendToMaintenance(previous.ExpiresAt));
            Assert.That(current.Status, Is.EqualTo(BookingStatus.Active));
        }

        /// <summary>Проверка интервала учитывает обе границы по абсолютному времени.</summary>
        /// <param name="seconds">Смещение от момента создания в секундах.</param>
        /// <param name="expected">Ожидаемая действительность брони.</param>
        [TestCase(-1, false)]
        [TestCase(0, true)]
        [TestCase(899, true)]
        [TestCase(900, false)]
        [TestCase(901, false)]
        public void IsActiveAt_BoundaryInstant_UsesHalfOpenInterval(int seconds, bool expected)
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            var active = booking.IsActiveAt(Start.AddSeconds(seconds).ToOffset(TimeSpan.FromHours(3)));

            Assert.That(active, Is.EqualTo(expected));
        }

        /// <summary>Бронь связывает одну машину и клиента на пятнадцать минут.</summary>
        [Test]
        public void Reserve_FreeCarAndCustomer_RecordsBooking()
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(booking.Id, Is.Not.EqualTo(Guid.Empty));
                Assert.That(booking.Customer, Is.SameAs(this.owner));
                Assert.That(booking.Car, Is.SameAs(this.car));
                Assert.That(booking.CreatedAt, Is.EqualTo(Start));
                Assert.That(booking.ExpiresAt, Is.EqualTo(Start.AddMinutes(15)));
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Active));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Reserved));
                Assert.That(this.fleet.Rentals.Bookings, Is.EqualTo(new[] { booking }));
            }
        }

        /// <summary>Занятую машину нельзя закрепить за вторым клиентом.</summary>
        [Test]
        public void Reserve_OccupiedCar_PreservesFirstBooking()
        {
            var original = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            Assert.Throws<DomainConflictException>(() => this.fleet.Rentals.Reserve(this.guest, this.car.Id, Start));

            Assert.That(this.fleet.Rentals.Bookings, Is.EqualTo(new[] { original }));
        }

        /// <summary>Второй экземпляр клиента с тем же ID сохраняет ограничение одной брони.</summary>
        [Test]
        public void Reserve_BusyCustomer_LeavesSecondCarAvailable()
        {
            var original = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);
            var sameCustomer = new Customer(this.owner.Id, "Ирина");

            Assert.Throws<DomainConflictException>(() => this.fleet.Rentals.Reserve(sameCustomer, this.second.Id, Start));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.second.Status, Is.EqualTo(CarStatus.Available));
                Assert.That(this.fleet.Rentals.Bookings, Is.EqualTo(new[] { original }));
            }
        }

        /// <summary>Пустой парк предоставляет пустую историю и выдачу.</summary>
        [Test]
        public void FindAvailableCars_EmptyFleet_ReturnsEmpty()
        {
            var empty = new Fleet();
            var rentals = empty.Rentals;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(empty.Cars, Is.Empty);
                Assert.That(rentals.Trips, Is.Empty);
                Assert.That(rentals.Bookings, Is.Empty);
                Assert.That(rentals.FindAvailableCars(Start), Is.Empty);
            }
        }

        /// <summary>Поиск учитывает обслуживание и срок без фоновой обработки.</summary>
        /// <param name="seconds">Секунды от создания брони.</param>
        /// <param name="available">Должна ли забронированная машина появиться в выдаче.</param>
        [TestCase(899, false)]
        [TestCase(900, true)]
        [TestCase(901, true)]
        public void FindAvailableCars_BookingAndMaintenance_ReturnsEligibleCars(int seconds, bool available)
        {
            this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);
            this.second.SendToMaintenance();

            var found = this.fleet.Rentals.FindAvailableCars(Start.AddSeconds(seconds));

            Assert.That(found, Is.EqualTo(available ? new[] { this.car } : Array.Empty<Car>()));
        }

        /// <summary>После обслуживания свободная машина вновь попадает в выдачу.</summary>
        [Test]
        public void FindAvailableCars_AfterMaintenance_IncludesReturnedCar()
        {
            this.car.SendToMaintenance();
            this.car.ReturnFromMaintenance();
            this.fleet.Rentals.Reserve(this.guest, this.second.Id, Start);

            var found = this.fleet.Rentals.FindAvailableCars(Start);

            Assert.That(found, Is.EqualTo(new[] { this.car }));
        }

        /// <summary>На обслуживании машина недоступна для бронирования.</summary>
        [Test]
        public void Reserve_CarInMaintenance_PreservesStatusAndHistory()
        {
            this.car.SendToMaintenance();

            Assert.Throws<DomainConflictException>(() => this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Maintenance));
                Assert.That(this.fleet.Rentals.Bookings, Is.Empty);
            }
        }

        /// <summary>Занятую машину нельзя перевести на обслуживание.</summary>
        [Test]
        public void SendToMaintenance_ReservedCar_PreservesBooking()
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            Assert.Throws<DomainConflictException>(() => this.car.SendToMaintenance(Start));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Reserved));
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Active));
            }
        }

        /// <summary>Срок освобождает клиента при бронировании другой машины.</summary>
        [Test]
        public void Reserve_PreviousCustomerBookingDue_ReleasesPreviousCar()
        {
            var first = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            var next = this.fleet.Rentals.Reserve(this.owner, this.second.Id, first.ExpiresAt);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.Status, Is.EqualTo(BookingStatus.Expired));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Available));
                Assert.That(next.Status, Is.EqualTo(BookingStatus.Active));
                Assert.That(this.second.Status, Is.EqualTo(CarStatus.Reserved));
                Assert.That(this.fleet.Rentals.Bookings, Is.EqualTo(new[] { first, next }));
            }
        }

        /// <summary>Новая бронь ровно в срок завершает предыдущую запись и закрепляет машину за новым клиентом.</summary>
        [Test]
        public void Reserve_CarAtExpiry_ReassignsCarAndRetainsHistory()
        {
            var first = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            var next = this.fleet.Rentals.Reserve(this.guest, this.car.Id, first.ExpiresAt);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.Status, Is.EqualTo(BookingStatus.Expired));
                Assert.That(next.Id, Is.Not.EqualTo(first.Id));
                Assert.That(next.Customer, Is.SameAs(this.guest));
                Assert.That(next.Car, Is.SameAs(this.car));
                Assert.That(next.Status, Is.EqualTo(BookingStatus.Active));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Reserved));
                Assert.That(this.fleet.Rentals.Bookings, Is.EqualTo(new[] { first, next }));
            }
        }

        /// <summary>Отмена владельцем до срока освобождает машину и сохраняет запись.</summary>
        [Test]
        public void Cancel_CurrentOwner_ReleasesCar()
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);
            var sameOwner = new Customer(this.owner.Id, "Ирина");

            this.fleet.Rentals.Cancel(sameOwner, booking.Id, booking.ExpiresAt.AddTicks(-1));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Cancelled));
                Assert.That(booking.IsActiveAt(Start), Is.False);
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Available));
                Assert.That(this.fleet.Rentals.Bookings, Is.EqualTo(new[] { booking }));
            }
        }

        /// <summary>Повторная отмена сохраняет состояние после первой.</summary>
        [Test]
        public void Cancel_AlreadyCancelled_RejectsRepeat()
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);
            this.fleet.Rentals.Cancel(this.owner, booking.Id, Start);

            Assert.Throws<DomainConflictException>(() => this.fleet.Rentals.Cancel(this.owner, booking.Id, Start));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Cancelled));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Available));
            }
        }

        /// <summary>Чужая отмена сохраняет исходную бронь.</summary>
        [Test]
        public void Cancel_OtherCustomer_LeavesOwnerAndCarUnchanged()
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            Assert.Throws<DomainConflictException>(() => this.fleet.Rentals.Cancel(this.guest, booking.Id, Start));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(booking.Customer, Is.SameAs(this.owner));
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Active));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Reserved));
            }
        }

        /// <summary>До создания временной аргумент отмены недопустим.</summary>
        [Test]
        public void Cancel_BeforeCreation_RejectsTimeAndPreservesBooking()
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            var error = Assert.Throws<ArgumentOutOfRangeException>(() => this.fleet.Rentals.Cancel(this.owner, booking.Id, Start.AddTicks(-1)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(error!.ParamName, Is.EqualTo("now"));
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Active));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Reserved));
            }
        }

        /// <summary>Отмена на границе срока фиксирует естественное истечение.</summary>
        [Test]
        public void Cancel_AtExpiry_ExpiresBookingAndRejectsCancellation()
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            Assert.Throws<DomainConflictException>(() => this.fleet.Rentals.Cancel(this.owner, booking.Id, booking.ExpiresAt));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Expired));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Available));
            }
        }

        /// <summary>Обработка срока действует начиная с последнего момента интервала.</summary>
        /// <param name="seconds">Секунды от создания брони.</param>
        /// <param name="status">Ожидаемое состояние записи.</param>
        /// <param name="carStatus">Ожидаемое состояние автомобиля.</param>
        [TestCase(899, BookingStatus.Active, CarStatus.Reserved)]
        [TestCase(900, BookingStatus.Expired, CarStatus.Available)]
        [TestCase(901, BookingStatus.Expired, CarStatus.Available)]
        public void Expire_AroundDeadline_UpdatesMatchingBooking(int seconds, BookingStatus status, CarStatus carStatus)
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            this.fleet.Rentals.Expire(booking.Id, Start.AddSeconds(seconds));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(booking.Status, Is.EqualTo(status));
                Assert.That(this.car.Status, Is.EqualTo(carStatus));
                Assert.That(this.fleet.Rentals.Bookings, Is.EqualTo(new[] { booking }));
            }
        }

        /// <summary>Повторная обработка старой брони сохраняет новую бронь другого клиента.</summary>
        [Test]
        public void Expire_OldBookingAfterReassignment_PreservesNewReservation()
        {
            var first = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);
            this.fleet.Rentals.Expire(first.Id, first.ExpiresAt);
            var next = this.fleet.Rentals.Reserve(this.guest, this.car.Id, first.ExpiresAt);

            this.fleet.Rentals.Expire(first.Id, first.ExpiresAt.AddSeconds(1));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.Status, Is.EqualTo(BookingStatus.Expired));
                Assert.That(next.Status, Is.EqualTo(BookingStatus.Active));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Reserved));
                Assert.That(this.fleet.Rentals.Bookings, Is.EqualTo(new[] { first, next }));
            }
        }

        /// <summary>Поздняя отмена по прежнему ID не затрагивает нынешнего владельца.</summary>
        [Test]
        public void Cancel_OldBookingAfterReassignment_PreservesNewReservation()
        {
            var first = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);
            var next = this.fleet.Rentals.Reserve(this.guest, this.car.Id, first.ExpiresAt);

            Assert.Throws<DomainConflictException>(() => this.fleet.Rentals.Cancel(this.owner, first.Id, next.CreatedAt));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.Status, Is.EqualTo(BookingStatus.Expired));
                Assert.That(next.Status, Is.EqualTo(BookingStatus.Active));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Reserved));
            }
        }

        /// <summary>После отмены истечение сохраняет причину завершения брони.</summary>
        [Test]
        public void Expire_CancelledBooking_KeepsCancelledStatus()
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);
            this.fleet.Rentals.Cancel(this.owner, booking.Id, Start);

            this.fleet.Rentals.Expire(booking.Id, booking.ExpiresAt);

            Assert.That(booking.Status, Is.EqualTo(BookingStatus.Cancelled));
        }

        /// <summary>Бронь без клиента отклоняется до изменений.</summary>
        [Test]
        public void Reserve_NullCustomer_PreservesFleet()
        {
            var error = Assert.Throws<ArgumentNullException>(() => this.fleet.Rentals.Reserve(null!, this.car.Id, Start));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(error!.ParamName, Is.EqualTo("customer"));
                Assert.That(this.fleet.Rentals.Bookings, Is.Empty);
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Available));
            }
        }

        /// <summary>Отмена без клиента сохраняет исходную бронь.</summary>
        [Test]
        public void Cancel_NullCustomer_PreservesBooking()
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            var error = Assert.Throws<ArgumentNullException>(() => this.fleet.Rentals.Cancel(null!, booking.Id, Start));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(error!.ParamName, Is.EqualTo("customer"));
                Assert.That(booking.Status, Is.EqualTo(BookingStatus.Active));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Reserved));
            }
        }

        /// <summary>Идентификаторы проверяются в пределах ответственного парка.</summary>
        [Test]
        public void Reserve_UnknownCar_PreservesHistory()
        {
            Assert.Throws<KeyNotFoundException>(() => this.fleet.Rentals.Reserve(this.owner, Guid.Empty, Start));

            Assert.That(this.fleet.Rentals.Bookings, Is.Empty);
        }

        /// <summary>Отмена неизвестной брони сохраняет существующую запись.</summary>
        [Test]
        public void Cancel_UnknownBooking_PreservesReservation()
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            Assert.Throws<KeyNotFoundException>(() => this.fleet.Rentals.Cancel(this.owner, Guid.Empty, Start));

            Assert.That(booking.Status, Is.EqualTo(BookingStatus.Active));
        }

        /// <summary>Обработка неизвестной записи сохраняет существующую бронь.</summary>
        [Test]
        public void Expire_UnknownBooking_PreservesReservation()
        {
            var booking = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            Assert.Throws<KeyNotFoundException>(() => this.fleet.Rentals.Expire(Guid.Empty, booking.ExpiresAt));

            Assert.That(this.car.Status, Is.EqualTo(CarStatus.Reserved));
        }

        /// <summary>Переполнение срока отклоняется до изменения связанных записей.</summary>
        [Test]
        public void Reserve_ExpiryOutsideDateRange_PreservesState()
        {
            var first = this.fleet.Rentals.Reserve(this.owner, this.car.Id, Start);

            var error = Assert.Throws<ArgumentOutOfRangeException>(() => this.fleet.Rentals.Reserve(this.guest, this.car.Id, DateTimeOffset.MaxValue));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(error!.ParamName, Is.EqualTo("now"));
                Assert.That(first.Status, Is.EqualTo(BookingStatus.Active));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Reserved));
                Assert.That(this.fleet.Rentals.Bookings, Is.EqualTo(new[] { first }));
            }
        }

        /// <summary>Одновременные заявки двух клиентов дают единственную успешную бронь.</summary>
        [Test]
        public void Reserve_ConcurrentCustomers_RecordsOneWinner()
        {
            var customers = new[] { this.owner, this.guest };
            var attempts = new Booking?[customers.Length];
            Parallel.For(0, customers.Length, i =>
            {
                try
                {
                    attempts[i] = this.fleet.Rentals.Reserve(customers[i], this.car.Id, Start);
                }
                catch (DomainConflictException)
                {
                    attempts[i] = null;
                }
            });

            Assert.That(this.fleet.Rentals.Bookings, Has.Count.EqualTo(1));
            var winner = this.fleet.Rentals.Bookings[0];
            using (Assert.EnterMultipleScope())
            {
                Assert.That(attempts, Has.Exactly(1).Null);
                Assert.That(attempts, Does.Contain(winner));
                Assert.That(this.car.Status, Is.EqualTo(CarStatus.Reserved));
            }
        }
    }
}
