using EmmyLua.LanguageServer.Framework.Protocol.Message.Completion;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Hover;
using Geode;
using Geode.IR;

namespace Amethyst.LSP
{
    public static class ValueRepresentationExtensions
    {
        extension(IGenericSymbol sym)
        {
            public HoverResponse GetHover() => LSPUtils.GenericHover($"{sym.Value.Type} {sym.Name}");

            public CompletionItem GetCompletion() =>
                sym switch
                {
                    LocalSymbol local => new()
                    {
                        Label = local.Name,
                        Detail = $"{local.Value.Type} {local.Name}",
                        Kind = CompletionItemKind.Variable
                    },
                    _ => throw new NotImplementedException()
                };
        }

        extension(TypeSpecifier type)
        {
            public HoverResponse GetHover() => LSPUtils.GenericHover(type.ToString());
        }
    }
}