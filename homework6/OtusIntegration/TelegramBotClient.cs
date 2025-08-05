using Otus.ToDoList.ConsoleBot.Types; // Используем наши типы

namespace Otus.ToDoList.ConsoleBot
{
    public class TelegramBotClient : ITelegramBotClient
    {
        public Task SendMessage(string message)
        {
            Console.WriteLine(message);
            return Task.CompletedTask;
        }

        public void Run(IUpdateHandler updateHandler)
        {
            Console.WriteLine("Бот запущен! Вводите команды:");
            while (true)
            {
                var text = Console.ReadLine();
                if (text == "/exit") break;

                var update = new Update
                {
                    Message = new Message
                    {
                        Text = text,
                        From = new User { Id = 1, Username = "User" }
                    }
                };

                updateHandler.HandleUpdateAsync(this, update).Wait();
            }
        }
    }
}