namespace Otus.ToDoList.ConsoleBot
{
    public interface ITelegramBotClient
    {
        Task SendMessage(string message);
        void Run(IUpdateHandler updateHandler);
    }
}