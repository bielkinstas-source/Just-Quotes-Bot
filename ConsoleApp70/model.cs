using System.Collections.Generic;
using System.Text.Json.Serialization;
namespace KP
{
    public class QuoteResponse
    {
        [JsonPropertyName("quotes")]
        public List<QuoteModel> Quotes { get; set; }
    }
    public class QuoteModel
    {
        [JsonPropertyName("quote")]
        public string Text { get; set; }

        [JsonPropertyName("author")]
        public string Author { get; set; }
    }
}