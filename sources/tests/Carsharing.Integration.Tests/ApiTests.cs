// <copyright file="ApiTests.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Integration.Tests
{
    using System;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Net.Http.Json;
    using System.Text.Json;
    using System.Threading.Tasks;
    using Carsharing.Api;
    using Carsharing.Api.Contracts;
    using Carsharing.Api.Data;
    using Carsharing.Domain;
    using Microsoft.AspNetCore.Mvc.Testing;
    using Microsoft.Data.Sqlite;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Infrastructure;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;
    using NUnit.Framework;

    /// <summary>Проверяет HTTP, права, сериализацию и хранение между запросами.</summary>
    [TestFixture]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class ApiTests : IAsyncDisposable
    {
        private readonly TestClock clock = new TestClock();
        private readonly string adminKey = Guid.NewGuid().ToString();
        private readonly string? postgres = Environment.GetEnvironmentVariable("CARSHARING_TEST_POSTGRES");
        private readonly SqliteConnection connection = new SqliteConnection($"Data Source={Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False");
        private WebApplicationFactory<Program> factory = null!;
        private HttpClient admin = null!;

        /// <summary>Создаёт изолированное приложение и схему.</summary>
        /// <returns>Задача проверки.</returns>
        [SetUp]
        public async Task SetUpAsync()
        {
            if (this.postgres == null)
            {
                // Сохраняем базу в памяти, пока каждый HTTP-запрос открывает своё соединение.
                await this.connection.OpenAsync();
            }

            this.factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseSetting("AdminKey", this.adminKey);
                builder.ConfigureServices(services =>
                {
                    services.AddSingleton<TimeProvider>(this.clock);
                    services.RemoveAll<IDbContextOptionsConfiguration<CarsharingDb>>();
                    services.AddDbContext<CarsharingDb>(options =>
                    {
                        if (this.postgres == null)
                        {
                            options.UseSqlite(this.connection.ConnectionString);
                        }
                        else
                        {
                            options.UseNpgsql(this.postgres);
                        }
                    });
                });
            });
            this.admin = this.Client(this.adminKey);
            using var scope = this.factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CarsharingDb>();
            if (this.postgres == null)
            {
                await db.Database.EnsureCreatedAsync();
            }
            else
            {
                await db.Database.MigrateAsync();
            }
        }

        /// <summary>Освобождает ресурсы теста.</summary>
        /// <returns>Задача проверки.</returns>
        public async ValueTask DisposeAsync()
        {
            this.admin?.Dispose();
            if (this.factory != null)
            {
                await this.factory.DisposeAsync().ConfigureAwait(false);
            }

            await this.connection.DisposeAsync().ConfigureAwait(false);
        }

        /// <summary>Поездка переживает смену тарифа и чтение из нового контекста.</summary>
        /// <returns>Задача проверки.</returns>
        [Test]
        public async Task Rental_ChangedRate_PreservesChargeAsync()
        {
            using var client = await this.CustomerAsync();
            var car = await this.CarAsync();
            var tariff = await PostAsync<TariffResponse>(this.admin, "/api/tariffs", new TariffRequest("Базовый", 10m));
            var booking = await PostAsync<BookingResponse>(client, "/api/bookings", new BookingRequest(car.Id));
            var trip = await PostAsync<TripResponse>(client, $"/api/bookings/{booking.Id}/trips", new StartRequest(tariff.Id));
            await ExpectAsync(this.admin.PutAsJsonAsync($"/api/tariffs/{tariff.Id}", new TariffRequest("Новый", 15m)), HttpStatusCode.OK);
            var second = await this.CarAsync();
            await ExpectAsync(client.PostAsJsonAsync("/api/bookings", new BookingRequest(second.Id)), HttpStatusCode.Conflict);
            this.clock.Now = this.clock.Now.AddMinutes(1).AddTicks(1);
            var finished = await PostAsync<TripResponse>(client, $"/api/trips/{trip.Id}/finish", null);
            Assert.That(finished.Amount, Is.EqualTo(20m));
            Assert.That(await client.GetFromJsonAsync<TripResponse>($"/api/trips/{trip.Id}"), Is.EqualTo(finished));
            await ExpectAsync(client.PostAsync($"/api/trips/{trip.Id}/finish", null), HttpStatusCode.Conflict);
            var at = this.clock.Now.UtcDateTime;
            var report = await this.admin.GetFromJsonAsync<RevenueResponse>($"/api/revenue?from={at:O}&to={at.AddTicks(1):O}");
            Assert.That(report, Is.EqualTo(new RevenueResponse(1, 20m)));
            var prior = await this.admin.GetFromJsonAsync<RevenueResponse>($"/api/revenue?from={at.AddTicks(-1):O}&to={at:O}");
            Assert.That(prior, Is.EqualTo(new RevenueResponse(0, 0m)));
            await ExpectAsync(this.admin.DeleteAsync($"/api/cars/{car.Id}"), HttpStatusCode.Conflict);
            await ExpectAsync(this.admin.DeleteAsync($"/api/tariffs/{tariff.Id}"), HttpStatusCode.Conflict);
        }

        /// <summary>При истечении брони доступны поиск, обслуживание и следующая бронь.</summary>
        /// <returns>Задача проверки.</returns>
        [Test]
        public async Task Booking_AtExpiry_AllowsMaintenanceAsync()
        {
            var car = await this.CarAsync();
            using var client = await this.CustomerAsync();
            var booking = await PostAsync<BookingResponse>(client, "/api/bookings", new BookingRequest(car.Id));
            await ExpectAsync(this.admin.PostAsync($"/api/cars/{car.Id}/maintenance", null), HttpStatusCode.Conflict);
            this.clock.Now = booking.ExpiresAt;
            var cars = await client.GetFromJsonAsync<CarResponse[]>("/api/cars?available=true");
            Assert.That(cars, Does.Contain(car));
            await ExpectAsync(this.admin.PostAsync($"/api/cars/{car.Id}/maintenance", null), HttpStatusCode.OK);
            var expired = await client.GetFromJsonAsync<BookingResponse>($"/api/bookings/{booking.Id}");
            Assert.That(expired!.Status, Is.EqualTo("Expired"));
            await ExpectAsync(this.admin.DeleteAsync($"/api/cars/{car.Id}/maintenance"), HttpStatusCode.OK);
            await PostAsync<BookingResponse>(client, "/api/bookings", new BookingRequest(car.Id));
        }

        /// <summary>Отказ в удалении машины не должен сохранять промежуточные изменения.</summary>
        /// <returns>Задача проверки.</returns>
        [Test]
        public async Task DeleteCar_ExpiredBooking_RollsBackOnConflictAsync()
        {
            using var client = await this.CustomerAsync();
            var car = await this.CarAsync();
            var booking = await PostAsync<BookingResponse>(client, "/api/bookings", new BookingRequest(car.Id));
            this.clock.Now = booking.ExpiresAt;

            await ExpectAsync(this.admin.DeleteAsync($"/api/cars/{car.Id}"), HttpStatusCode.Conflict);

            // GET вычисляет доступность по времени, поэтому проверяем сохранённые значения напрямую.
            using var scope = this.factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CarsharingDb>();
            var saved = await db.Set<Booking>().Include(b => b.Car).SingleAsync(b => b.Id == booking.Id);
            Assert.That(saved.Status, Is.EqualTo(BookingStatus.Active));
            Assert.That(saved.Car.Status, Is.EqualTo(CarStatus.Reserved));
        }

        /// <summary>Чужой ключ не позволяет получить бронь, начать или завершить поездку.</summary>
        /// <returns>Задача проверки.</returns>
        [Test]
        public async Task Rental_OtherCustomer_CannotReadOrChangeAsync()
        {
            using var owner = await this.CustomerAsync();
            using var other = await this.CustomerAsync();
            var car = await this.CarAsync();
            var tariff = await PostAsync<TariffResponse>(this.admin, "/api/tariffs", new TariffRequest("Базовый", 10m));
            var booking = await PostAsync<BookingResponse>(owner, "/api/bookings", new BookingRequest(car.Id));
            var path = $"/api/bookings/{booking.Id}";
            var request = new StartRequest(tariff.Id);

            await ExpectAsync(other.GetAsync(path), HttpStatusCode.NotFound);
            await ExpectAsync(other.PostAsJsonAsync($"{path}/trips", request), HttpStatusCode.NotFound);
            var trip = await PostAsync<TripResponse>(owner, $"{path}/trips", request);
            this.clock.Now = trip.StartedAt.AddSeconds(1);
            await ExpectAsync(other.GetAsync($"/api/trips/{trip.Id}"), HttpStatusCode.NotFound);
            await ExpectAsync(other.PostAsync($"/api/trips/{trip.Id}/finish", null), HttpStatusCode.NotFound);
            Assert.That(await owner.GetFromJsonAsync<TripResponse>($"/api/trips/{trip.Id}"), Is.EqualTo(trip));
        }

        /// <summary>Повторная выдача не даёт старому клиенту отменить новую бронь.</summary>
        /// <returns>Задача проверки.</returns>
        [Test]
        public async Task Booking_Reassigned_ProtectsOwnerAsync()
        {
            var car = await this.CarAsync();
            using var first = await this.CustomerAsync();
            using var second = await this.CustomerAsync();
            var request = new BookingRequest(car.Id);
            var old = await PostAsync<BookingResponse>(first, "/api/bookings", request);
            await ExpectAsync(second.PostAsJsonAsync("/api/bookings", request), HttpStatusCode.Conflict);
            this.clock.Now = old.ExpiresAt;
            var current = await PostAsync<BookingResponse>(second, "/api/bookings", request);
            await ExpectAsync(first.PostAsync($"/api/bookings/{old.Id}/cancel", null), HttpStatusCode.Conflict);
            await ExpectAsync(first.PostAsync($"/api/bookings/{current.Id}/cancel", null), HttpStatusCode.NotFound);
            await ExpectAsync(second.PostAsync($"/api/bookings/{current.Id}/cancel", null), HttpStatusCode.OK);
            await ExpectAsync(second.PostAsync($"/api/bookings/{current.Id}/cancel", null), HttpStatusCode.Conflict);
        }

        /// <summary>Контракт ошибок и операции со справочниками.</summary>
        /// <returns>Задача проверки.</returns>
        [Test]
        public async Task Catalog_InvalidRequests_ReturnProblemDetailsAsync()
        {
            using var anonymous = this.factory.CreateClient();
            await ExpectAsync(anonymous.GetAsync("/api/cars"), HttpStatusCode.Unauthorized);
            using var client = await this.CustomerAsync();
            var car = await this.CarAsync();
            await ExpectAsync(client.DeleteAsync($"/api/cars/{car.Id}"), HttpStatusCode.Forbidden);
            await ExpectAsync(this.admin.PostAsJsonAsync("/api/cars", new CarRequest(" " + car.Plate.ToLowerInvariant())), HttpStatusCode.Conflict);
            await ExpectAsync(this.admin.PostAsJsonAsync("/api/tariffs", new TariffRequest("Тест", 0m)), HttpStatusCode.BadRequest);
            await ExpectAsync(this.admin.PostAsJsonAsync("/api/tariffs", new TariffRequest("Тест", 1.001m)), HttpStatusCode.BadRequest);
            await ExpectAsync(this.admin.GetAsync("/api/revenue?from=2026-01-02&to=2026-01-01"), HttpStatusCode.BadRequest);
            await ExpectAsync(this.admin.GetAsync("/api/revenue"), HttpStatusCode.BadRequest);
            var schema = await anonymous.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
            var paths = schema.GetProperty("paths");
            var key = schema.GetProperty("components").GetProperty("securitySchemes").GetProperty("ApiKey");
            Assert.That(key.GetProperty("name").GetString(), Is.EqualTo("X-Api-Key"));
            Assert.That(paths.GetProperty("/api/bookings").GetProperty("post").GetProperty("responses").TryGetProperty("409", out _), Is.True);
            Assert.That(paths.GetProperty("/api/tariffs").GetProperty("post").GetProperty("responses").TryGetProperty("400", out _), Is.True);
        }

        /// <summary>Изменения номера и удаление видны в следующем запросе.</summary>
        /// <returns>Задача проверки.</returns>
        [Test]
        public async Task Car_Free_UpdatesAndDeletesAsync()
        {
            var car = await this.CarAsync();
            var plate = NewPlate();
            await ExpectAsync(this.admin.PutAsJsonAsync($"/api/cars/{car.Id}", new CarRequest(plate)), HttpStatusCode.OK);
            var updated = await this.admin.GetFromJsonAsync<CarResponse>($"/api/cars/{car.Id}");
            Assert.That(updated!.Plate, Is.EqualTo(plate));
            await ExpectAsync(this.admin.DeleteAsync($"/api/cars/{car.Id}"), HttpStatusCode.NoContent);
            await ExpectAsync(this.admin.GetAsync($"/api/cars/{car.Id}"), HttpStatusCode.NotFound);
        }

        /// <summary>Новая бронь клиента на границе срока освобождает первую машину.</summary>
        /// <returns>Задача проверки.</returns>
        [Test]
        public async Task Reserve_AtExpiry_ReleasesPreviousCarAsync()
        {
            using var client = await this.CustomerAsync();
            var first = await this.CarAsync();
            var second = await this.CarAsync();
            var old = await PostAsync<BookingResponse>(client, "/api/bookings", new BookingRequest(first.Id));
            this.clock.Now = old.ExpiresAt;
            await PostAsync<BookingResponse>(client, "/api/bookings", new BookingRequest(second.Id));
            Assert.That(await client.GetFromJsonAsync<CarResponse>($"/api/cars/{first.Id}"), Is.EqualTo(first));
            using var other = await this.CustomerAsync();
            await PostAsync<BookingResponse>(other, "/api/bookings", new BookingRequest(first.Id));
        }

        /// <summary>При конкуренции за машину или за право клиента на бронь проходит одна заявка.</summary>
        /// <param name="sameCustomer">Один клиент выбирает разные машины.</param>
        /// <returns>Задача проверки.</returns>
        [TestCase(false)]
        [TestCase(true)]
        public async Task Reserve_ConcurrentRequests_OnlyOneWinsAsync(bool sameCustomer)
        {
            var car = await this.CarAsync();
            var otherCar = sameCustomer ? await this.CarAsync() : car;
            using var first = await this.CustomerAsync();
            using var second = sameCustomer ? null : await this.CustomerAsync();

            var results = await Task.WhenAll(
                first.PostAsJsonAsync("/api/bookings", new BookingRequest(car.Id)),
                (second ?? first).PostAsJsonAsync("/api/bookings", new BookingRequest(otherCar.Id)));
            using var one = results[0];
            using var two = results[1];
            Assert.That(results.Select(r => r.StatusCode), Is.EquivalentTo(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }));
            var winner = await results.Single(r => r.IsSuccessStatusCode).Content.ReadFromJsonAsync<BookingResponse>();
            var cars = await this.admin.GetFromJsonAsync<CarResponse[]>("/api/cars");
            var reserved = cars!.Where(c => (c.Id == car.Id || c.Id == otherCar.Id) && string.Equals(c.Status, "Reserved", StringComparison.Ordinal));
            Assert.That(reserved.Select(c => c.Id), Is.EqualTo(new[] { winner!.CarId }));
        }

        /// <summary>Отмена и начало поездки по одной брони взаимно исключают друг друга.</summary>
        /// <returns>Задача проверки.</returns>
        [Test]
        public async Task Booking_ConcurrentStartAndCancel_PreservesWinnerAsync()
        {
            using var client = await this.CustomerAsync();
            var car = await this.CarAsync();
            var tariff = await PostAsync<TariffResponse>(this.admin, "/api/tariffs", new TariffRequest("Базовый", 10m));
            var booking = await PostAsync<BookingResponse>(client, "/api/bookings", new BookingRequest(car.Id));
            var path = $"/api/bookings/{booking.Id}";

            var results = await Task.WhenAll(
                client.PostAsJsonAsync($"{path}/trips", new StartRequest(tariff.Id)),
                client.PostAsync($"{path}/cancel", null));
            using var start = results[0];
            using var cancel = results[1];
            Assert.That((start.StatusCode, cancel.StatusCode), Is.AnyOf(
                (HttpStatusCode.Created, HttpStatusCode.Conflict),
                (HttpStatusCode.Conflict, HttpStatusCode.OK)));
            var started = start.IsSuccessStatusCode;
            var saved = await client.GetFromJsonAsync<BookingResponse>(path);
            var current = await client.GetFromJsonAsync<CarResponse>($"/api/cars/{car.Id}");
            Assert.That(saved!.Status, Is.EqualTo(started ? "Converted" : "Cancelled"));
            Assert.That(current!.Status, Is.EqualTo(started ? "InUse" : "Available"));
        }

        private static string NewPlate() => Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();

        private static async Task ExpectAsync(Task<HttpResponseMessage> pending, HttpStatusCode expected)
        {
            using var response = await pending.ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            Assert.That(response.StatusCode, Is.EqualTo(expected), body);
            if (!response.IsSuccessStatusCode)
            {
                Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
            }
        }

        private static async Task<T> PostAsync<T>(HttpClient client, string path, object? body)
        {
            using var response = await client.PostAsJsonAsync(path, body).ConfigureAwait(false);
            var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            Assert.That(response.IsSuccessStatusCode, Is.True, text);
            return (await response.Content.ReadFromJsonAsync<T>().ConfigureAwait(false))!;
        }

        private HttpClient Client(string key)
        {
            var client = this.factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", key);
            return client;
        }

        private Task<CarResponse> CarAsync() => PostAsync<CarResponse>(this.admin, "/api/cars", new CarRequest(NewPlate()));

        private async Task<HttpClient> CustomerAsync()
        {
            var customer = await PostAsync<CustomerResponse>(this.admin, "/api/customers", new CustomerRequest("Анна")).ConfigureAwait(false);
            return this.Client(customer.ApiKey);
        }

        private sealed class TestClock : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

            public override DateTimeOffset GetUtcNow() => this.Now;
        }
    }
}
