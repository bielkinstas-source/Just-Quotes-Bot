using System;
using System.Threading.Tasks;
namespace KP
{
    class Program
    {
        static async Task Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine("БОТ");
            QuoteApiService quoteApi = new QuoteApiService();
            string botToken = "8536481430:AAFcwAkKXMK1Z50Kwr38P18ZFgJDfoVmXeA";
            TelegramBotService botService = new TelegramBotService(botToken, quoteApi);
            botService.Start();
            Console.ReadLine();
        }
    }
}