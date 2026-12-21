using CurrencyExchangeAPI;
using CurrencyExchangeAPI.Infrastructure;
using CurrencyExchangeAPI.Models;
using Dapper;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Npgsql;
using System.Data;
using static Dapper.SqlMapper;

namespace CurrencyExchangeApiTest.Integration
{
    public sealed class RefreshBackgroundServiceTest : IClassFixture<TestWebAppFactory>, IDisposable
    {
        private const string cleanDoubleQuery = "DELETE FROM currencies; DELETE FROM exchanges;";

        private readonly WebApplicationFactory<Program> factory;

        private readonly Mock<IConfiguration> mockConfig = new Mock<IConfiguration>();
        private readonly Mock<ILogger<RatesRefreshService>> mockLogger = new Mock<ILogger<RatesRefreshService>>();
        private readonly IDbConnection dbConnection;

        public RefreshBackgroundServiceTest(TestWebAppFactory factory)
        {
            this.factory = factory;

            dbConnection = new NpgsqlConnection(TestCredentialsUtils.DbConnectionString);
            dbConnection.Open();
        }

        [Fact]
        public async Task CalculateRatesBetweenEachOtherTest()
        {
            var firstRates = new List<Exchange>
            {
                new Exchange() { PriceCode = "BYN", Rate = 1.952, },
                new Exchange() { PriceCode = "FJD", Rate = 1.5047, },
                new Exchange() { PriceCode = "HKD", Rate = 5.0635, },
                new Exchange() { PriceCode = "JPY", Rate = 104.3772, },
                new Exchange() { PriceCode = "UAH", Rate = 29.2172, },
            };
            DateTime savedGetTime = DateTime.UtcNow;
            foreach (var exch in firstRates)
            {
                exch.BaseCode = "AUD";
                exch.MeasuredAt = savedGetTime;
            }

            var resultsToCompare = new List<Exchange>
            {
                new Exchange() { PriceCode = "BYN", Rate = 1.952, BaseCode = "AUD" },
                new Exchange() { PriceCode = "FJD", Rate = 1.5047, BaseCode = "AUD" },
                new Exchange() { PriceCode = "HKD", Rate = 5.0635, BaseCode = "AUD" },
                new Exchange() { PriceCode = "JPY", Rate = 104.3772, BaseCode = "AUD" },
                new Exchange() { PriceCode = "UAH", Rate = 29.2172, BaseCode = "AUD" },

                new Exchange() { PriceCode = "AUD", Rate = 0.5070, BaseCode = "BYN" },
                new Exchange() { PriceCode = "FJD", Rate = 0.7720, BaseCode = "BYN" },
                new Exchange() { PriceCode = "HKD", Rate = 2.5696, BaseCode = "BYN" },
                new Exchange() { PriceCode = "JPY", Rate = 52.9522, BaseCode = "BYN" },
                new Exchange() { PriceCode = "UAH", Rate = 14.8726, BaseCode = "BYN" },

                new Exchange() { PriceCode = "AUD", Rate = 0.6630, BaseCode = "FJD" },
                new Exchange() { PriceCode = "BYN", Rate = 1.2953, BaseCode = "FJD" },
                new Exchange() { PriceCode = "HKD", Rate = 3.3549, BaseCode = "FJD" },
                new Exchange() { PriceCode = "JPY", Rate = 69.1673, BaseCode = "FJD" },
                new Exchange() { PriceCode = "UAH", Rate = 19.2700, BaseCode = "FJD" },

                new Exchange() { PriceCode = "AUD", Rate = 0.1974, BaseCode = "HKD" },
                new Exchange() { PriceCode = "BYN", Rate = 0.3892, BaseCode = "HKD" },
                new Exchange() { PriceCode = "FJD", Rate = 0.2981, BaseCode = "HKD" },
                new Exchange() { PriceCode = "JPY", Rate = 20.6327, BaseCode = "HKD" },
                new Exchange() { PriceCode = "UAH", Rate = 5.7818, BaseCode = "HKD" },

                new Exchange() { PriceCode = "AUD", Rate = 0.009570, BaseCode = "JPY" },
                new Exchange() { PriceCode = "BYN", Rate = 0.01889, BaseCode = "JPY" },
                new Exchange() { PriceCode = "FJD", Rate = 0.01446, BaseCode = "JPY" },
                new Exchange() { PriceCode = "HKD", Rate = 0.04847, BaseCode = "JPY" },
                new Exchange() { PriceCode = "UAH", Rate = 0.2804, BaseCode = "JPY" },

                new Exchange() { PriceCode = "AUD", Rate = 0.03414, BaseCode = "UAH" },
                new Exchange() { PriceCode = "BYN", Rate = 0.06724, BaseCode = "UAH" },
                new Exchange() { PriceCode = "FJD", Rate = 0.05189, BaseCode = "UAH" },
                new Exchange() { PriceCode = "HKD", Rate = 0.1730, BaseCode = "UAH" },
                new Exchange() { PriceCode = "JPY", Rate = 3.5664, BaseCode = "UAH" },
            };

            RatesRefreshService refreshService = new RatesRefreshService(mockConfig.Object,
                new Mock<IServiceScopeFactory>().Object,
                new Mock<IMemoryCache>().Object,
                mockLogger.Object);

            List<Exchange> exchangesEachOther = await refreshService.GetRatesBetweenEachOther(firstRates);

            Assert.Equal(30, exchangesEachOther.Count);

            Assert.All(exchangesEachOther, exchange =>
            {
                Assert.Contains(resultsToCompare, res =>
                {
                    return res.BaseCode == exchange.BaseCode
                           && res.PriceCode == exchange.PriceCode
                           && Math.Abs(res.Rate - exchange.Rate) <= Math.Max(res.Rate, exchange.Rate) / 90; // +- 1.1%
                });
            });
        }

        [Fact]

        public async Task NotEnoughCurrenciesNoRefreshesTest()
        {
            mockConfig.Setup(a => a["RefreshMinutes"]).Returns("1");

            IServiceScopeFactory scopeFactory = factory.Services.GetRequiredService<IServiceScopeFactory>();
            IMemoryCache cache = factory.Services.GetRequiredService<IMemoryCache>();

            RatesRefreshService refreshService = new RatesRefreshService(mockConfig.Object, scopeFactory, cache, mockLogger.Object);

            CancellationTokenSource cancelTokenSource = new CancellationTokenSource();
            CancellationToken token = cancelTokenSource.Token;

            Currency entity = new Currency() { Code = "UAH", Name = "" };
            await dbConnection.ExecuteAsync("INSERT INTO currencies (code, name) VALUES (@Code, @Name)", entity);

            await refreshService.StartAsync(token);

            using (PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromMinutes(2.5)))
            {
                await timer.WaitForNextTickAsync(token);
                await cancelTokenSource.CancelAsync();
            }

            IEnumerable<Exchange> exchanges = await dbConnection.QueryAsync<Exchange>("SELECT * FROM EXCHANGES");

            cancelTokenSource.Dispose();

            Assert.Empty(exchanges);
        }

        [Theory]
        [InlineData("1")]
        [InlineData("2")]
        [InlineData("3")]
        public async Task EnoughCurrenciesRefreshesTest(string minutesInterval)
        {
            mockConfig.Setup(a => a["RefreshMinutes"]).Returns(minutesInterval);

            IServiceScopeFactory scopeFactory = factory.Services.GetRequiredService<IServiceScopeFactory>();
            IMemoryCache cache = factory.Services.GetRequiredService<IMemoryCache>();

            RatesRefreshService refreshService = new RatesRefreshService(mockConfig.Object, scopeFactory, cache, mockLogger.Object);

            CancellationTokenSource cancelTokenSource = new CancellationTokenSource();
            CancellationToken token = cancelTokenSource.Token;

            Currency[] testCurrencies = new Currency[3]
            {
                new Currency() { Code = "UAH", Name="Ukrainian Hryvnia" },
                new Currency() { Code = "CAD", Name="Canadian Dollar" },
                new Currency() { Code = "HKD", Name="Hong Kong Dollar" }
            };
            await dbConnection.ExecuteAsync("INSERT INTO currencies (code, name) VALUES (@Code, @Name)", testCurrencies);

            await refreshService.StartAsync(token);

            using (PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromMinutes(Convert.ToInt32(minutesInterval) * 2.5)))
            {
                await timer.WaitForNextTickAsync(token);
                await cancelTokenSource.CancelAsync();
            }

            IEnumerable<Exchange> exchanges = await dbConnection.QueryAsync<Exchange>("SELECT * FROM EXCHANGES");

            int tableSize = testCurrencies.Length * (testCurrencies.Length - 1);

            Assert.NotEmpty(exchanges);
            Assert.Equal(tableSize, exchanges.Count());

            cancelTokenSource.Dispose();
        }

        public void Dispose()
        {
            using (IDbCommand cleanCommand = dbConnection.CreateCommand())
            {
                cleanCommand.CommandText = cleanDoubleQuery;
                cleanCommand.ExecuteNonQuery();
            }

            dbConnection.Close();
            dbConnection.Dispose();
        }
    }
}
