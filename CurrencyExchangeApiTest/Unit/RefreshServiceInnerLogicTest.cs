using CurrencyExchangeAPI.Infrastructure;
using CurrencyExchangeAPI.Models;

namespace CurrencyExchangeApiTest.Unit
{
    public class RefreshServiceInnerLogicTest
    {
        [Theory]
        [InlineData(45000.12341329939023953501, 45000.1234)]
        [InlineData(66.57281244086728385, 66.5728)]
        [InlineData(3.75690739197358027, 3.7569)]
        [InlineData(0.41243659209323959, 0.4124)]
        [InlineData(0.018391892848942723, 0.01839)]
        [InlineData(0.0082992872398529348, 0.008299)]
        [InlineData(0.0005666339203952395286, 0.0005666)]
        public void AdaptiveRoundingTest(double input, double rounded)
        {
            double result = RatesRefreshService.AdaptiveRound(input);
            Assert.Equal(rounded, result);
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

            List<Exchange> exchangesEachOther = await RatesRefreshService.GetRatesBetweenEachOther(firstRates);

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
    }
}
