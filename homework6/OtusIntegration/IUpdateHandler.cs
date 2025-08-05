using Otus.ToDoList.ConsoleBot.Types; // Используем наши собственные типы

namespace Otus.ToDoList.ConsoleBot
{
    public interface IUpdateHandler
    {
        Task HandleUpdateAsync(ITelegramBotClient botClient, Update update);
    }
}