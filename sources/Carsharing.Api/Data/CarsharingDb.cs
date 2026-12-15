// <copyright file="CarsharingDb.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Data
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Carsharing.Domain;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

    /// <summary>Хранилище одного автопарка и истории его аренды.</summary>
    public sealed class CarsharingDb : DbContext
    {
        /// <summary>Инициализирует новый экземпляр класса <see cref="CarsharingDb"/>.</summary>
        /// <param name="options">Настройки подключения.</param>
        public CarsharingDb(DbContextOptions<CarsharingDb> options)
            : base(options)
        {
        }

        /// <summary>Загружает машину для команды и учитывает истечение брони.</summary>
        /// <param name="id">Идентификатор автомобиля.</param>
        /// <param name="now">Момент команды.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Автомобиль с актуальным состоянием.</returns>
        internal async Task<Car> FindCarAsync(Guid id, DateTimeOffset now, CancellationToken token)
        {
            var car = await this.Set<Car>().SingleOrDefaultAsync(c => c.Id == id, token).ConfigureAwait(false)
                ?? throw new KeyNotFoundException("Машина не найдена.");
            if (car.Status == CarStatus.Reserved)
            {
                var booking = await this.Set<Booking>().Include(b => b.Car)
                    .SingleAsync(b => b.Car.Id == id && b.Status == BookingStatus.Active, token).ConfigureAwait(false);
                booking.ExpireIfDue(now);
            }

            return car;
        }

        /// <inheritdoc/>
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            ArgumentNullException.ThrowIfNull(modelBuilder);
            var cars = modelBuilder.Entity<Car>();
            cars.HasKey(e => e.Id);
            cars.Property(e => e.Id).ValueGeneratedNever();
            cars.ToTable("Cars");
            cars.Property(c => c.Plate).HasMaxLength(32);
            cars.HasIndex(c => c.Plate).IsUnique();
            cars.Property(c => c.Status).HasField("status").HasConversion<string>();

            var customers = modelBuilder.Entity<Customer>();
            customers.HasKey(e => e.Id);
            customers.Property(e => e.Id).ValueGeneratedNever();
            customers.ToTable("Customers");
            customers.Property(c => c.Name).HasMaxLength(120);
            customers.Property<string>("KeyHash").HasMaxLength(64).IsRequired();
            customers.HasIndex("KeyHash").IsUnique();

            var tariffs = modelBuilder.Entity<Tariff>();
            tariffs.HasKey(e => e.Id);
            tariffs.Property(e => e.Id).ValueGeneratedNever();
            tariffs.ToTable("Tariffs", t => t.HasCheckConstraint("PositiveRate", "\"RatePerMinute\" > 0"));
            tariffs.Property(t => t.Name).HasMaxLength(120);
            tariffs.Property(t => t.RatePerMinute).HasField("rate").HasPrecision(12, 2);

            ConfigureRentals(modelBuilder);
        }

        private static void ConfigureRentals(ModelBuilder modelBuilder)
        {
            // Тики UTC сохраняют точность округления на границе минуты в обеих СУБД.
            var ticks = new ValueConverter<DateTimeOffset, long>(v => v.UtcTicks, v => new DateTimeOffset(v, TimeSpan.Zero));
            var bookings = modelBuilder.Entity<Booking>();
            bookings.HasKey(e => e.Id);
            bookings.Property(e => e.Id).ValueGeneratedNever();
            bookings.ToTable("Bookings", t => t.HasCheckConstraint("BookingDuration", "\"ExpiresAt\" - \"CreatedAt\" = 9000000000"));
            bookings.Property(b => b.CreatedAt).HasConversion(ticks);
            bookings.Property(b => b.ExpiresAt).HasConversion(ticks);
            bookings.Property(b => b.Status).HasConversion<string>();
            bookings.HasOne(b => b.Car).WithMany().HasForeignKey("CarId").IsRequired().OnDelete(DeleteBehavior.Restrict);
            bookings.HasOne(b => b.Customer).WithMany().HasForeignKey("CustomerId").IsRequired().OnDelete(DeleteBehavior.Restrict);
            foreach (var column in new[] { "CarId", "CustomerId" })
            {
                bookings.HasIndex(new[] { column }, "Active" + column).IsUnique().HasFilter("\"Status\" = 'Active'");
            }

            var trips = modelBuilder.Entity<Trip>();
            trips.HasKey(e => e.Id);
            trips.Property(e => e.Id).ValueGeneratedNever();
            const string completion = "(\"EndedAt\" IS NULL AND \"Amount\" IS NULL) OR " +
                "(\"EndedAt\" IS NOT NULL AND \"Amount\" IS NOT NULL AND \"EndedAt\" > \"StartedAt\" AND \"Amount\" > 0)";
            trips.ToTable("Trips", t => t.HasCheckConstraint("ValidCompletion", completion));
            trips.Property(t => t.StartedAt).HasConversion(ticks);
            trips.Property(t => t.EndedAt).HasConversion(ticks);
            trips.Property(t => t.Amount).HasPrecision(24, 2);
            trips.Property(t => t.RateAtStart).HasPrecision(12, 2);
            trips.HasIndex(t => t.EndedAt);
            trips.HasOne(t => t.Booking).WithOne().HasForeignKey<Trip>("BookingId").IsRequired().OnDelete(DeleteBehavior.Restrict);
            trips.HasOne(t => t.Tariff).WithMany().HasForeignKey("TariffId").IsRequired().OnDelete(DeleteBehavior.Restrict);
        }
    }
}
