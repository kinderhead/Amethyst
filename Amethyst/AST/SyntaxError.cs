using Geode;
using Geode.Errors;
using Spectre.Console;

namespace Amethyst.AST
{
    public class SyntaxError(string msg) : GeodeError(msg)
    {
        public override CompilerMessenger Display(IFileHandler handler, bool last = true)
        {
            var msg = new CompilerMessenger(Color.Red);
            msg.Header($"Error at [underline]{Location.Start}[/]");
            msg.AddCode(handler, Location);

            if (last) msg.Final();

            msg.AddContent($"Syntax error: [turquoise2]{Message.EscapeMarkup()}[/]");
            return msg;
        }
    }
}