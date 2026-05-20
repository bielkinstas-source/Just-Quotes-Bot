using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
namespace KP
{
    public class TelegramBotService
    {
        private readonly TelegramBotClient _botClient;
        private readonly QuoteApiService _quoteService;
        //list на понад 1400 цитат
        private List<QuoteModel> _globalDatabase = new List<QuoteModel>();
        private readonly HashSet<long> _activeChats = new HashSet<long>();
        private readonly Dictionary<long, QuoteModel> _lastSentQuote = new Dictionary<long, QuoteModel>();
        private readonly Dictionary<long, List<QuoteModel>> _userFavorites = new Dictionary<long, List<QuoteModel>>();
        private readonly Dictionary<long, string> _userStates = new Dictionary<long, string>();
        public TelegramBotService(string token, QuoteApiService quoteService)
        {
            _botClient = new TelegramBotClient(token);
            _quoteService = quoteService;
        }
        public void Start()
        {
            var cts = new CancellationTokenSource();
            var receiverOptions = new ReceiverOptions { AllowedUpdates = Array.Empty<UpdateType>() };

            //завантажуємо всю базу перед стартом бота
            Task.Run(async () =>
            {
                _globalDatabase = await _quoteService.LoadAllQuotesAsync();

                _botClient.ReceiveAsync(updateHandler: HandleUpdateAsync, pollingErrorHandler: HandleErrorAsync, receiverOptions: receiverOptions, cancellationToken: cts.Token);
                Task.Run(() => StartDailyTimerAsync());

                Console.WriteLine("[System]: Бот успішно запущений і чекає на повідомлення в Telegram...");
            });
        }
        //беремо випадкову цитату з нашої локальної пам'яті
        private QuoteModel GetRandomQuote()
        {
            if (_globalDatabase == null || _globalDatabase.Count == 0) return null;
            Random rnd = new Random();
            int index = rnd.Next(_globalDatabase.Count);
            return _globalDatabase[index];
        }
        private async Task StartDailyTimerAsync()
        {
            while (true)
            {
                var now = DateTime.Now;
                if (now.Hour == 9 && now.Minute == 0)
                {
                    var dailyQuote = GetRandomQuote();
                    if (dailyQuote != null)
                    {
                        string text = $"☀️ ЦИТАТА ДНЯ\n\n\"{dailyQuote.Text}\"\n\n— {dailyQuote.Author}";
                        foreach (var chatId in _activeChats)
                        {
                            try { await _botClient.SendTextMessageAsync(chatId, text); } catch { }
                        }
                    }
                    await Task.Delay(TimeSpan.FromHours(1));
                }
                await Task.Delay(TimeSpan.FromMinutes(1));
            }
        }
        private async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
        {
            if (update.Message is not { } message) return;
            if (message.Text is not { } messageText) return;

            long chatId = message.Chat.Id;
            Console.WriteLine($"Користувач написав '{messageText}'");
            _activeChats.Add(chatId);

            // Якщо користувач був у режимі пошуку, але натиснув іншу кнопку меню
            var menuButtons = new[] { "/start", "🎲 Рандомна цитата", "🔎 Пошук за словом", "👤 Пошук за автором", "📌 Зберегти останню", "⭐ Моє обране", "/testdaily" };
            if (menuButtons.Contains(messageText) && _userStates.ContainsKey(chatId))
            {
                _userStates.Remove(chatId);
            }
            //ОБРОБКА БЕЗПЕРЕРВНОГО ПОШУКУ
            if (_userStates.ContainsKey(chatId))
            {
                string state = _userStates[chatId];
                if (state == "waiting_for_search" || state == "waiting_for_author")
                {
                    await botClient.SendChatActionAsync(chatId, ChatAction.Typing, cancellationToken: cancellationToken);
                    List<QuoteModel> matches = new List<QuoteModel>();
                    if (state == "waiting_for_search")
                    {
                        string pattern = @"\b" + Regex.Escape(messageText) + @"\b";
                        matches = _globalDatabase.Where(q => Regex.IsMatch(q.Text, pattern, RegexOptions.IgnoreCase)).ToList();
                    }
                    else
                    {
                        matches = _globalDatabase.Where(q => q.Author.Contains(messageText, StringComparison.OrdinalIgnoreCase)).ToList();
                    }

                    if (matches.Count > 0)
                    {
                        // Якщо знайшли багато: беремо випадкову з них, щоб не повторюватись
                        var foundQuote = matches.OrderBy(x => Guid.NewGuid()).FirstOrDefault();
                        _lastSentQuote[chatId] = foundQuote;

                        string responseText = $"🔎 Знайдено:\n\n\"{foundQuote.Text}\"\n\n— {foundQuote.Author}\n\n💬 Напишіть наступне слово, або натисніть кнопку меню.";
                        await botClient.SendTextMessageAsync(chatId, responseText, cancellationToken: cancellationToken);
                    }
                    else
                    {
                        await botClient.SendTextMessageAsync(chatId, $"Цитат за запитом \"{messageText}\" не знайдено ❌\n\nСпробуйте написати інше слово!", cancellationToken: cancellationToken);
                    }
                    return;
                }
            }
            if (messageText == "/start")
            {
                var replyKeyboard = new ReplyKeyboardMarkup(new[]
                {
                    new KeyboardButton[] { "🎲 Рандомна цитата" },
                    new KeyboardButton[] { "🔎 Пошук за словом", "👤 Пошук за автором" },
                    new KeyboardButton[] { "📌 Зберегти останню", "⭐ Моє обране" }
                })
                {
                    ResizeKeyboard = true
                };

                await botClient.SendTextMessageAsync(chatId, "Привіт. Це бот для генерації випадкових цитат. Натисніть кнопку нижче, щоб розпочати.", replyMarkup: replyKeyboard, cancellationToken: cancellationToken);
                return;
            }
            if (messageText == "/testdaily")
            {
                var dailyQuote = GetRandomQuote();
                if (dailyQuote != null)
                {
                    string text = $"☀️ ЦИТАТА ДНЯ\n\n\"{dailyQuote.Text}\"\n\n— {dailyQuote.Author}";
                    await botClient.SendTextMessageAsync(chatId, text, cancellationToken: cancellationToken);
                }
                return;
            }

            if (messageText == "🎲 Рандомна цитата")
            {
                await botClient.SendChatActionAsync(chatId, ChatAction.Typing, cancellationToken: cancellationToken);
                var quote = GetRandomQuote();

                if (quote != null)
                {
                    _lastSentQuote[chatId] = quote;
                    await botClient.SendTextMessageAsync(chatId, $"\"{quote.Text}\"\n\n— {quote.Author}", cancellationToken: cancellationToken);
                }
                else
                {
                    await botClient.SendTextMessageAsync(chatId, "Помилка бази даних. Спробуйте пізніше.", cancellationToken: cancellationToken);
                }
                return;
            }

            if (messageText == "🔎 Пошук за словом")
            {
                _userStates[chatId] = "waiting_for_search";
                await botClient.SendTextMessageAsync(chatId, "Введіть слово англійською для пошуку (наприклад: the, sun, love, world).\n", cancellationToken: cancellationToken);
                return;
            }

            if (messageText == "👤 Пошук за автором")
            {
                _userStates[chatId] = "waiting_for_author";
                await botClient.SendTextMessageAsync(chatId, "Введіть ім'я автора (наприклад: Jobs, Einstein, Ford).\n", cancellationToken: cancellationToken);
                return;
            }

            if (messageText == "📌 Зберегти останню")
            {
                if (_lastSentQuote.ContainsKey(chatId))
                {
                    var quoteToSave = _lastSentQuote[chatId];
                    if (!_userFavorites.ContainsKey(chatId)) _userFavorites[chatId] = new List<QuoteModel>();

                    if (!_userFavorites[chatId].Exists(q => q.Text == quoteToSave.Text))
                    {
                        _userFavorites[chatId].Add(quoteToSave);
                        await botClient.SendTextMessageAsync(chatId, "Цитату додано до вашого обраного.", cancellationToken: cancellationToken);
                    }
                    else
                    {
                        await botClient.SendTextMessageAsync(chatId, "Ця цитата вже є у вашому списку.", cancellationToken: cancellationToken);
                    }
                }
                else
                {
                    await botClient.SendTextMessageAsync(chatId, "Спочатку отримайте нову цитату, щоб її зберегти.", cancellationToken: cancellationToken);
                }
                return;
            }

            if (messageText == "⭐ Моє обране")
            {
                if (_userFavorites.ContainsKey(chatId) && _userFavorites[chatId].Count > 0)
                {
                    string favText = "⭐ Ваші збережені цитати:\n\n";
                    int index = 1;
                    foreach (var q in _userFavorites[chatId])
                    {
                        favText += $"{index}. \"{q.Text}\"\n— {q.Author}\n\n";
                        index++;
                    }
                    await botClient.SendTextMessageAsync(chatId, favText, cancellationToken: cancellationToken);
                }
                else
                {
                    await botClient.SendTextMessageAsync(chatId, "Ваш список обраного поки порожній.", cancellationToken: cancellationToken);
                }
                return;
            }
        }

        private Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
        {
            var errorMessage = exception switch
            {
                ApiRequestException apiRequestException => $"Помилка Telegram API:\n[{apiRequestException.ErrorCode}]\n{apiRequestException.Message}",
                _ => exception.ToString()
            };

            Console.WriteLine($"[Помилка]: {errorMessage}");
            return Task.CompletedTask;
        }
    }
}