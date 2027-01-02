using EmmyLua.LanguageServer.Framework.Protocol.Message.Hover;
using EmmyLua.LanguageServer.Framework.Protocol.Model.Markup;

namespace Amethyst.LSP
{
    public static class LSPUtils
    {
        public static string AmethystMarkdown(string contents) => $"```amethyst\n{contents}\n```";

        public static HoverResponse GenericHover(string contents) => new()
        {
            Contents = new()
            {
                Kind = MarkupKind.Markdown,
                Value = AmethystMarkdown(contents)
            }
        };
    }
}