using EmmyLua.LanguageServer.Framework.Protocol.Message.Hover;
using Geode;

namespace Amethyst.LSP
{
    public static class ValueRepresentationExtensions
    {
        extension(IGenericSymbol val)
        {
            public HoverResponse GetHover() => LSPUtils.GenericHover($"{val.Value.Type} {val.Name}");
        }

        extension(TypeSpecifier type)
        {
            public HoverResponse GetHover() => LSPUtils.GenericHover(type.ToString());
        }
    }
}