using Amethyst.IR;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Completion;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Hover;
using EmmyLua.LanguageServer.Framework.Protocol.Model.Kind;
using Geode;
using Geode.Types;

namespace Amethyst.LSP
{
    public static class ValueRepresentationExtensions
    {
        extension(IGenericSymbol sym)
        {
            public HoverResponse GetHover()
            {
                if (sym.Value.Type is FunctionType func) return LSPUtils.GenericHover(func.ToString(sym.Name, true));
                return LSPUtils.GenericHover($"{sym.Value.Type} {sym.Name}");
            }

            public CompletionItem GetCompletion()
            {
                var kind = sym.Value.Type switch
                {
                    FunctionType => CompletionItemKind.Function,
                    _ => CompletionItemKind.Variable
                };

                return new()
                {
                    Label = sym.Name,
                    Detail = $"{sym.Value.Type} {sym.Name}",
                    Kind = kind,
                    InsertTextFormat = kind == CompletionItemKind.Function ? InsertTextFormat.Snippet : null,
                    InsertText = kind == CompletionItemKind.Function ? $"{sym.Name}($0)" : null
                };
            }
        }

        extension(TypeSpecifier type)
        {
            public HoverResponse GetHover() => LSPUtils.GenericHover(type.ToString());
        }

        extension(GlobalTypeSymbol sym)
        {
            public CompletionItem GetCompletion()
            {
                return sym.Type switch
                {
                    _ => new()
                    {
                        Label = sym.ID.ToString(),
                        Detail = sym.Type.ToString(),
                        Kind = CompletionItemKind.Class
                    }
                };
            }

            public HoverResponse GetHover() => LSPUtils.GenericHover(sym.ID.ToString());
        }
    }
}