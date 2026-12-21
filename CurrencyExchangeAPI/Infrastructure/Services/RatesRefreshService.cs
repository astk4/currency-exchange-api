using CurrencyExchangeAPI.Models;
using Microsoft.Extensions.Caching.Memory;
using System.Diagnostics;

namespace CurrencyExchangeAPI.Infrastructure
{
    public partial class RatesRefreshService : BackgroundService
    {
        private readonly TimeSpan refreshInterval;

        private readonly IServiceScopeFactory serviceFactory;
        private readonly IMemoryCache memoryCache;
        private readonly ILogger<RatesRefreshService> logger;

        private readonly string cacheKeyForRates;

        public RatesRefreshService(IConfiguration conf, IServiceScopeFactory serviceFactory, IMemoryCache memoryCache, ILogger<RatesRefreshService> logger)
        {
            this.serviceFactory = serviceFactory;
            this.memoryCache = memoryCache;
            this.logger = logger;

            string minutes = conf["RefreshMinutes"];
            refreshInterval = TimeSpan.FromMinutes(Convert.ToInt32(minutes));

            cacheKeyForRates = conf["CacheKeys:ExchangeRates"];
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using (PeriodicTimer timer = new PeriodicTimer(refreshInterval))
            {
                while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
                {
                    using (IServiceScope scope = serviceFactory.CreateScope())
                    {
                        LogIteration();

                        IDbService dbService = scope.ServiceProvider.GetRequiredService<IDbService>();
                        List<Currency> availableCurrencies = await dbService.GetAllCurrencies();

                        if (availableCurrencies.Count < 2)
                        {
                            LogNoNeedToCache();
                            continue;
                        }

                        Currency[] currenciesOrdered = availableCurrencies.OrderBy(c => c.Code).ToArray();
                        string firstCode = currenciesOrdered[0].Code;

                        RatesServiceEXRAPI ratesApiService = scope.ServiceProvider.GetRequiredService<RatesServiceEXRAPI>();
                        List<Exchange> exchangesOfFirstCurrency = await ratesApiService.GetRatesFor(firstCode, currenciesOrdered);

                        List<Exchange> exchangesGoingToDb = await GetRatesBetweenEachOther(exchangesOfFirstCurrency);

                        var entryOptions = new MemoryCacheEntryOptions()
                                                .SetSlidingExpiration(refreshInterval)
                                                .SetAbsoluteExpiration(refreshInterval * 1.1)
                                                .SetPriority(CacheItemPriority.High);

                        await dbService.RefreshExchangeRates(exchangesGoingToDb);
                        memoryCache.Set(cacheKeyForRates, exchangesGoingToDb, entryOptions);

                        LogRatesCaching(exchangesGoingToDb.Count);
                    }
                }
            }
        }

        public static async Task<List<Exchange>> GetRatesBetweenEachOther(List<Exchange> firstCurrencyExchanges)
        {
            int currenciesCount = firstCurrencyExchanges.Count() + 1;
            DateTime savedGetTime = firstCurrencyExchanges.First().MeasuredAt;

            List<Exchange> resultExchanges = new List<Exchange>(currenciesCount * (currenciesCount - 1));
            resultExchanges.AddRange(firstCurrencyExchanges);

            for (int j = 1; j < currenciesCount; j++)
            {
                for (int i = 0; i < currenciesCount; i++)
                {
                    if (j == i) { continue; }

                    if (j > i)
                    {
                        int oppositeIndex = i * (currenciesCount - 1) + j - 1;
                        var oppositeExchange = resultExchanges[oppositeIndex];

                        resultExchanges.Add(new Exchange()
                        {
                            BaseCode = oppositeExchange.PriceCode,
                            PriceCode = oppositeExchange.BaseCode,
                            Rate = AdaptiveRound(1d / oppositeExchange.Rate),
                            MeasuredAt = savedGetTime,
                        });
                        continue;
                    }
                    // else if j < i

                    var baseExchange = firstCurrencyExchanges[j - 1];
                    var priceExchange = firstCurrencyExchanges[i - 1];

                    resultExchanges.Add(new Exchange()
                    {
                        Rate = AdaptiveRound(priceExchange.Rate / baseExchange.Rate),
                        BaseCode = baseExchange.PriceCode,
                        PriceCode = priceExchange.PriceCode,
                        MeasuredAt = savedGetTime,
                    });
                }
            }

            return resultExchanges;
        }

        public static double AdaptiveRound(double val)
        {
            int extraDecimals = -1 * (int)Math.Floor(Math.Log10(val));
            int roundTo = 4 + Math.Max(extraDecimals - 1, 0);
            return Math.Round(val, roundTo);
        }

        [LoggerMessage(70, LogLevel.Debug, "Exchange rates caching service iteration")]
        partial void LogIteration();

        [LoggerMessage(80, LogLevel.Information, "Cached {Count} entries of exchange rates")]
        partial void LogRatesCaching(int Count);

        [LoggerMessage(81, LogLevel.Warning, "Less than 2 currency entries are saved, no rates between them to cache")]
        partial void LogNoNeedToCache();
    }
}
