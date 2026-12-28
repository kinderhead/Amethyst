using Spectre.Console;

namespace Geode.Errors
{
    public class GeodeError(string msg) : Exception
    {
        public readonly string RawMessage = msg;
        public LocationRange Location;

        public override string Message => RawMessage.Length > 0 ? $"{GetType().Name}: {char.ToLowerInvariant(RawMessage[0])}{RawMessage[1..]}" : GetType().Name;

        public GeodeError Bind(LocationRange loc)
        {
            Location = loc;
            return this;
        }

        public virtual CompilerMessenger Display(IFileHandler handler, bool last = true)
        {
            // Console.WriteLine(StackTrace);

            var msg = new CompilerMessenger(Color.Red);
            msg.Header($"Error at [underline]{Location.Start}[/]");
            msg.AddCode(handler, Location);

            if (last) msg.Final();

            msg.AddContent($"{GetType().Name}: [yellow]{RawMessage.EscapeMarkup()}[/]");

            return msg;
        }

        public override string ToString() => Message;
    }

    public class DoubleGeodeError(string msg1, LocationRange loc2, string msg2) : GeodeError(msg1)
    {
        public readonly LocationRange Location2 = loc2;
        public readonly string RawMessage2 = msg2;

        public override CompilerMessenger Display(IFileHandler handler, bool last = true)
        {
            var msg = base.Display(handler, false);

            msg.AddContent("");
            msg.AddContent($"[green]{RawMessage2} [underline]{Location2.Start}[/][/]");
            msg.AddCode(handler, Location2, last);

            return msg;
        }
    }

    public class EmptyGeodeError() : GeodeError("")
    {
        public override CompilerMessenger Display(IFileHandler handler, bool lastNewlines = true) => new(Color.Red);
    }
}