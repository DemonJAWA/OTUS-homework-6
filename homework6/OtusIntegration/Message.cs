using Telegram.Bot.Types;

namespace Otus.ToDoList.ConsoleBot.Types
{
    public class Message
    {
        public User From { get; set; }
        public string Text { get; set; }
    }
}