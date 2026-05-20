using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
namespace KP
{
    public class QuoteApiService
    {
        private static readonly HttpClient _httpClient = new HttpClient();

        public async Task<List<QuoteModel>> LoadAllQuotesAsync()
        {
            try
            {
                Console.WriteLine("[System]: Завантажуємо повну базу цитат з DummyJSON...");

                string responseJson = await _httpClient.GetStringAsync("https://dummyjson.com/quotes?limit=0");
                var data = JsonSerializer.Deserialize<QuoteResponse>(responseJson);

                if (data != null && data.Quotes != null)
                {
                    Console.WriteLine($"[System]: Успішно завантажено {data.Quotes.Count} цитат в оперативну пам'ять!");
                    return data.Quotes;
                }
                return new List<QuoteModel>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[System error]: {ex.Message}");
                return new List<QuoteModel>();
            }
        }
    }
}