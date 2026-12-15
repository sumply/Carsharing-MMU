// <copyright file="FleetStorageTests.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Integration.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using Carsharing.Api.Data;
    using Carsharing.Domain;
    using Microsoft.Data.Sqlite;
    using Microsoft.EntityFrameworkCore;
    using NUnit.Framework;

    /// <summary>Проверяет модель EF Core без предварительных проверок контроллера.</summary>
    [TestFixture]
    public sealed class FleetStorageTests
    {
        private const string Plate = "А123ВС77";
        private static readonly Guid CarId = Guid.Parse("00000000-0000-0000-0000-000000000001");

        /// <summary>Проверяет чтение сохранённого автомобиля из нового контекста.</summary>
        [Test]
        public void InsertCar_NewPlate_ReadsSamePlate()
        {
            using var connection = new SqliteConnection("Data Source=:memory:");
            var options = CreateFleet(connection);

            using var db = new CarsharingDb(options);
            var car = db.Set<Car>().Single();
            using (Assert.EnterMultipleScope())
            {
                Assert.That(car.Id, Is.EqualTo(CarId));
                Assert.That(car.Plate, Is.EqualTo(Plate));
                Assert.That(car.Status, Is.EqualTo(CarStatus.Available));
            }
        }

        /// <summary>Индекс отклоняет тот же номер у другой машины и сохраняет исходную запись.</summary>
        [Test]
        public void InsertCar_DuplicatePlate_KeepsSingleCar()
        {
            using var connection = new SqliteConnection("Data Source=:memory:");
            var options = CreateFleet(connection);
            using (var db = new CarsharingDb(options))
            {
                db.Add(new Car(Guid.Parse("00000000-0000-0000-0000-000000000002"), " а123вс77 "));
                var error = Assert.Throws<DbUpdateException>(() => db.SaveChanges());

                // SQLITE_CONSTRAINT_UNIQUE отличает конфликт номера от ошибки первичного ключа.
                Assert.That(error!.InnerException, Is.TypeOf<SqliteException>()
                    .With.Property(nameof(SqliteException.SqliteExtendedErrorCode)).EqualTo(2067));
            }

            using var reader = new CarsharingDb(options);
            Assert.That(reader.Set<Car>().Single().Id, Is.EqualTo(CarId));
        }

        /// <summary>Повторная инициализация SQLite сохраняет ранее записанные данные.</summary>
        [Test]
        public void EnsureCreated_ExistingDatabase_PreservesData()
        {
            using var connection = new SqliteConnection("Data Source=:memory:");
            using var db = new CarsharingDb(CreateFleet(connection));
            Assert.That(db.Database.EnsureCreated(), Is.False);
            Assert.That(db.Set<Car>().Single().Id, Is.EqualTo(CarId));
        }

        /// <summary>Оба частичных индекса защищают активные брони даже при прямой записи.</summary>
        /// <param name="sameCar">Повторяется машина или клиент.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void InsertBooking_ActiveConflict_RejectsSecondBooking(bool sameCar)
        {
            using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
            using var db = new CarsharingDb(CreateFleet(connection));
            var (_, first) = SeedBooking(db);
            var otherCar = new Car(Guid.NewGuid(), "В456ЕК77");
            var otherCustomer = new Customer(Guid.NewGuid(), "Олег");
            db.Add(otherCar);
            db.Add(otherCustomer).Property("KeyHash").CurrentValue = "second";
            db.SaveChanges();

            var carId = sameCar ? first.Car.Id : otherCar.Id;
            var customerId = sameCar ? otherCustomer.Id : first.Customer.Id;
            var error = Assert.Throws<SqliteException>(() => db.Database.ExecuteSql($"""
                INSERT INTO Bookings (Id, CarId, CustomerId, CreatedAt, ExpiresAt, Status)
                VALUES ({Guid.NewGuid()}, {carId}, {customerId}, {first.CreatedAt.UtcTicks}, {first.ExpiresAt.UtcTicks}, 'Active')
                """));
            Assert.That(error!.SqliteExtendedErrorCode, Is.EqualTo(2067));
            Assert.That(db.Set<Booking>().Single().Id, Is.EqualTo(first.Id));
        }

        /// <summary>База отклоняет вторую поездку по брони и ссылку на неизвестную бронь.</summary>
        /// <param name="missing">Проверить внешний ключ вместо уникальности.</param>
        /// <param name="code">Ожидаемый код ошибки SQLite.</param>
        [TestCase(false, 2067)]
        [TestCase(true, 787)]
        public void InsertTrip_InvalidBooking_RejectsChange(bool missing, int code)
        {
            using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
            using var db = new CarsharingDb(CreateFleet(connection));
            var first = SeedTrip(db);
            var bookingId = missing ? Guid.NewGuid() : first.Booking.Id;
            var error = Assert.Throws<SqliteException>(() => db.Database.ExecuteSql($"""
                INSERT INTO Trips (Id, BookingId, TariffId, StartedAt, RateAtStart)
                VALUES ({Guid.NewGuid()}, {bookingId}, {first.Tariff.Id}, {first.StartedAt.UtcTicks}, 10)
                """));
            Assert.That(error!.SqliteExtendedErrorCode, Is.EqualTo(code));
            Assert.That(db.Set<Trip>().Single().Id, Is.EqualTo(first.Id));
        }

        /// <summary>Время окончания и сумма должны быть записаны вместе.</summary>
        [Test]
        public void UpdateTrip_CompletionWithoutAmount_RejectsChange()
        {
            using var connection = new SqliteConnection("Data Source=:memory:");
            using var db = new CarsharingDb(CreateFleet(connection));
            var trip = SeedTrip(db);
            var end = trip.StartedAt.AddMinutes(1).UtcTicks;
            var error = Assert.Throws<SqliteException>(() => db.Database.ExecuteSql($"UPDATE Trips SET EndedAt = {end}"));
            Assert.That(error!.SqliteExtendedErrorCode, Is.EqualTo(275));
            Assert.That(db.Set<Trip>().AsNoTracking().Single().EndedAt, Is.Null);
        }

        /// <summary>Закрытие базы и смена тарифа сохраняют исходную ставку и начисление.</summary>
        [Test]
        public void ReopenDatabase_CompletedTrip_PreservesSnapshots()
        {
            var path = Path.GetTempFileName();
            try
            {
                var settings = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
                using (var connection = new SqliteConnection(settings.ConnectionString))
                using (var db = new CarsharingDb(CreateFleet(connection)))
                {
                    SeedTrip(db, finish: true);
                }

                var options = new DbContextOptionsBuilder<CarsharingDb>().UseSqlite(settings.ConnectionString).Options;
                using var reader = new CarsharingDb(options);
                var trip = reader.Set<Trip>().Include(t => t.Tariff).Single();
                Assert.That(trip.EndedAt, Is.EqualTo(trip.StartedAt.AddSeconds(61)));
                Assert.That(trip.Tariff.RatePerMinute, Is.EqualTo(15m));
                Assert.That(trip.RateAtStart, Is.EqualTo(10m));
                Assert.That(trip.Amount, Is.EqualTo(20m));
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static (Fleet Fleet, Booking Booking) SeedBooking(CarsharingDb db)
        {
            var fleet = new Fleet();
            fleet.Add(db.Set<Car>().Single());
            var customer = new Customer(Guid.NewGuid(), "Ирина");
            db.Add(customer).Property("KeyHash").CurrentValue = "first";
            var booking = fleet.Rentals.Reserve(customer, CarId, DateTimeOffset.UnixEpoch);
            db.Add(booking);
            db.SaveChanges();
            return (fleet, booking);
        }

        private static Trip SeedTrip(CarsharingDb db, bool finish = false)
        {
            var (fleet, booking) = SeedBooking(db);
            var customer = booking.Customer;
            var tariff = new Tariff(Guid.NewGuid(), "Базовый", 10m);
            var trip = fleet.Rentals.StartTrip(customer, booking.Id, tariff, booking.CreatedAt);
            if (finish)
            {
                fleet.Rentals.FinishTrip(customer, trip.Id, trip.StartedAt.AddSeconds(61));
                tariff.ChangeRate(15m);
            }

            db.Add(trip);
            db.SaveChanges();
            return trip;
        }

        private static DbContextOptions<CarsharingDb> CreateFleet(SqliteConnection connection)
        {
            connection.Open();
            var options = new DbContextOptionsBuilder<CarsharingDb>().UseSqlite(connection).Options;
            using var db = new CarsharingDb(options);
            db.Database.EnsureCreated();
            db.Add(new Car(CarId, Plate));
            db.SaveChanges();
            return options;
        }
    }
}
