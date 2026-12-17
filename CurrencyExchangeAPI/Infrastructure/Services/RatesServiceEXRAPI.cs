using CurrencyExchangeAPI.Models;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CurrencyExchangeAPI.Infrastructure
{
    public partial class RatesServiceEXRAPI : ExternalAPIServiceBase
    {
        public RatesServiceEXRAPI(HttpClient client, IConfiguration conf, ILogger<RatesServiceEXRAPI> logger) : base(client, conf, logger)
        {
            apiKeyConfPath = "API:ExchangeRateAPI:Key";
            baseUrlConfPath = "API:ExchangeRateAPI:BasePath";

            ProcessConfigurationFile(conf);

            client.BaseAddress = new Uri($"{_baseUrl}{_apiKey}/");
            serializerOptions.Converters.Insert(0, new ExchangeRatesJsonConverter());
        }

        public async Task<List<Exchange>> GetRatesFor(string code, IEnumerable<Currency> exclusive)
        {
            string url = $"latest/{code}";

            HttpResponseMessage responseMessage = await _httpClient.GetAsync(url);

            if (responseMessage.StatusCode == HttpStatusCode.NotFound)
            {
                throw new KeyNotFoundException($"Currency code {code} is unknown!");
            }

            LogRatesAPI(code);

            DateTime savedGetTime = DateTime.UtcNow;

            JsonNode resultNode;
            using (Stream contentStream = await responseMessage.Content.ReadAsStreamAsync())
            {
                resultNode = await JsonObject.ParseAsync(contentStream);
            }

            JsonNode objWithRates = resultNode["conversion_rates"];
            List<Exchange> allExchanges = objWithRates.AsObject().Deserialize<List<Exchange>>(serializerOptions)!;

            List<Exchange> resultExchanges = new List<Exchange>(exclusive.Count());
            Currency[] currenciesOrdered = exclusive.OrderBy(c => c.Code).ToArray();
            int resultCtr = 0;

            foreach (var anyExchange in allExchanges)
            {
                if (resultCtr >= currenciesOrdered.Length) { break; }

                if (anyExchange.PriceCode == code) { continue; }

                if (currenciesOrdered[resultCtr].Code == code)
                {
                    resultCtr++;
                    continue;
                }

                if (anyExchange.PriceCode == currenciesOrdered[resultCtr].Code)
                {
                    anyExchange.BaseCode = code;
                    anyExchange.MeasuredAt = savedGetTime;

                    resultExchanges.Add(anyExchange);
                    resultCtr++;
                }
            }

            return resultExchanges;
        }


        [LoggerMessage(60, LogLevel.Information, "Obtained a list of all exchange rates of currency {Code} from external API call")]
        partial void LogRatesAPI(string Code);
    }
}
