using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Otus.ToDoList.ConsoleBot;
using Otus.ToDoList.ConsoleBot.Types;

namespace DZ6
{
    public enum ToDoItemState { Active, Completed }

    public class ToDoUser
    {
        public Guid UserId { get; } = Guid.NewGuid();
        public long TelegramUserId { get; init; }
        public string TelegramUserName { get; init; }
        public DateTime RegisteredAt { get; } = DateTime.UtcNow;
    }

    public class ToDoItem
    {
        public Guid Id { get; } = Guid.NewGuid();
        public required ToDoUser User { get; init; }
        public required string Name { get; init; }
        public DateTime CreatedAt { get; } = DateTime.UtcNow;
        public ToDoItemState State { get; set; } = ToDoItemState.Active;
        public DateTime? StateChangedAt { get; set; }
    }

    public interface IUserService
    {
        ToDoUser RegisterUser(long telegramUserId, string telegramUserName);
        ToDoUser? GetUser(long telegramUserId);
    }

    public class UserService : IUserService
    {
        private readonly List<ToDoUser> _users = new();

        public ToDoUser RegisterUser(long telegramUserId, string telegramUserName)
        {
            var user = new ToDoUser
            {
                TelegramUserId = telegramUserId,
                TelegramUserName = telegramUserName
            };
            _users.Add(user);
            return user;
        }

        public ToDoUser? GetUser(long telegramUserId) =>
            _users.FirstOrDefault(u => u.TelegramUserId == telegramUserId);
    }

    public interface IToDoService
    {
        IReadOnlyList<ToDoItem> GetActiveByUserId(Guid userId);
        ToDoItem Add(ToDoUser user, string name);
        void MarkCompleted(Guid id);
        void Delete(Guid id);
    }

    public class ToDoService : IToDoService
    {
        private readonly List<ToDoItem> _items = new();
        private readonly int _maxTasks;
        private readonly int _maxTaskLength;

        public ToDoService(int maxTasks, int maxTaskLength)
        {
            _maxTasks = maxTasks;
            _maxTaskLength = maxTaskLength;
        }

        public ToDoItem Add(ToDoUser user, string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Название задачи не может быть пустым");

            if (name.Length > _maxTaskLength)
                throw new ArgumentException($"Максимальная длина задачи: {_maxTaskLength}");

            if (_items.Count(i => i.User.UserId == user.UserId) >= _maxTasks)
                throw new InvalidOperationException($"Максимум задач: {_maxTasks}");

            if (_items.Any(i => i.User.UserId == user.UserId &&
                              i.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                              i.State == ToDoItemState.Active))
                throw new InvalidOperationException($"Задача '{name}' уже существует");

            var item = new ToDoItem
            {
                User = user,
                Name = name
            };
            _items.Add(item);
            return item;
        }

        public IReadOnlyList<ToDoItem> GetActiveByUserId(Guid userId) =>
            _items.Where(i => i.User.UserId == userId && i.State == ToDoItemState.Active).ToList();

        public void MarkCompleted(Guid id)
        {
            var item = _items.FirstOrDefault(i => i.Id == id);
            if (item != null)
            {
                item.State = ToDoItemState.Completed;
                item.StateChangedAt = DateTime.UtcNow;
            }
        }

        public void Delete(Guid id)
        {
            var item = _items.FirstOrDefault(i => i.Id == id);
            if (item != null)
            {
                _items.Remove(item);
            }
        }
    }

    public class UpdateHandler : IUpdateHandler
    {
        private readonly IUserService _userService;
        private readonly IToDoService _toDoService;
        private readonly int _maxTasks;
        private readonly int _maxTaskLength;

        public UpdateHandler(IUserService userService, IToDoService toDoService, int maxTasks, int maxTaskLength)
        {
            _userService = userService;
            _toDoService = toDoService;
            _maxTasks = maxTasks;
            _maxTaskLength = maxTaskLength;
        }

        public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update)
        {
            try
            {
                if (update.Message is not { } message || message.Text is null)
                    return;

                var user = _userService.GetUser(message.From.Id);
                var (command, args) = ParseCommand(message.Text);

                switch (command.ToLower())
                {
                    case "/start":
                        user = _userService.RegisterUser(message.From.Id, message.From.Username);
                        await botClient.SendMessage($"Добро пожаловать, {user.TelegramUserName ?? "User"}! " +
                                                   $"Ограничения: макс. задач - {_maxTasks}, макс. длина - {_maxTaskLength} символов.");
                        break;

                    case "/help":
                        await botClient.SendMessage(user != null
                            ? "Доступные команды:\n/addtask [название]\n/showtasks\n/removetask [ID]\n/completetask [ID]"
                            : "Доступные команды:\n/start\n/help\n/info");
                        break;

                    case "/info":
                        await botClient.SendMessage("ToDoList Bot v1.0\nДата создания: 2024");
                        break;

                    case "/addtask" when user != null:
                        await HandleAddTask(user, args, botClient);
                        break;

                    case "/showtasks" when user != null:
                        await HandleShowTasks(user, botClient);
                        break;

                    case "/removetask" when user != null:
                        await HandleRemoveTask(args, botClient);
                        break;

                    case "/completetask" when user != null:
                        await HandleCompleteTask(args, botClient);
                        break;

                    default:
                        await botClient.SendMessage("Неизвестная команда. Введите /help");
                        break;
                }
            }
            catch (Exception ex)
            {
                await botClient.SendMessage($"Ошибка: {ex.Message}");
            }
        }

        private async Task HandleAddTask(ToDoUser user, string taskName, ITelegramBotClient botClient)
        {
            if (string.IsNullOrWhiteSpace(taskName))
            {
                await botClient.SendMessage("Формат: /addtask [название]");
                return;
            }

            try
            {
                var task = _toDoService.Add(user, taskName);
                await botClient.SendMessage($"Добавлена задача: {task.Name} (ID: {task.Id})");
            }
            catch (Exception ex)
            {
                await botClient.SendMessage(ex.Message);
            }
        }

        private async Task HandleShowTasks(ToDoUser user, ITelegramBotClient botClient)
        {
            var tasks = _toDoService.GetActiveByUserId(user.UserId);

            if (tasks.Count == 0)
            {
                await botClient.SendMessage("Список задач пуст");
                return;
            }

            var message = "Ваши активные задачи:\n" + string.Join("\n",
                tasks.Select(t => $"{t.Name} - {t.CreatedAt:dd.MM.yyyy HH:mm} - ID: {t.Id}"));

            await botClient.SendMessage(message);
        }

        private async Task HandleRemoveTask(string taskId, ITelegramBotClient botClient)
        {
            if (!Guid.TryParse(taskId, out var id))
            {
                await botClient.SendMessage("Формат: /removetask [ID]");
                return;
            }

            _toDoService.Delete(id);
            await botClient.SendMessage($"Задача с ID {id} удалена");
        }

        private async Task HandleCompleteTask(string taskId, ITelegramBotClient botClient)
        {
            if (!Guid.TryParse(taskId, out var id))
            {
                await botClient.SendMessage("Формат: /completetask [ID]");
                return;
            }

            _toDoService.MarkCompleted(id);
            await botClient.SendMessage($"Задача с ID {id} отмечена как выполненная");
        }

        private static (string Command, string Args) ParseCommand(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return ("", "");
            var parts = text.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            return (parts[0], parts.Length > 1 ? parts[1] : "");
        }
    }

    public class Program
    {
        public static void Main()
        {
            try
            {
                // Инициализация настроек
                Console.WriteLine("Введите максимально допустимое количество задач (1-100):");
                int maxTasks = ParseAndValidateInt(Console.ReadLine(), 1, 100);

                Console.WriteLine("Введите максимально допустимую длину задачи (1-100):");
                int maxTaskLength = ParseAndValidateInt(Console.ReadLine(), 1, 100);

                // Создаем сервисы
                var userService = new UserService();
                var toDoService = new ToDoService(maxTasks, maxTaskLength);

                // Создаем обработчик
                var updateHandler = new UpdateHandler(userService, toDoService, maxTasks, maxTaskLength);

                // Создаем и запускаем бота
                var bot = new TelegramBotClient();
                bot.Run(updateHandler);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Критическая ошибка: {ex.Message}");
                Console.WriteLine(ex.StackTrace);
            }
        }

        private static int ParseAndValidateInt(string input, int min, int max)
        {
            if (!int.TryParse(input, out int result))
            {
                throw new ArgumentException("Введено не числовое значение");
            }

            if (result < min || result > max)
            {
                throw new ArgumentException($"Значение должно быть от {min} до {max}");
            }

            return result;
        }
    }
}