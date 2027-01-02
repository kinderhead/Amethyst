using Amethyst.LSP;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Hover;
using Geode;

namespace Amethyst.AST
{
    public partial class SymbolNameNode(LocationRange loc, string name) : Node(loc)
    {
        public readonly string Name = name;
        public IGenericSymbol? LSPCache;
        public override HoverResponse? OnHover() => LSPCache?.GetHover();
        public override LocationRange? OnGoto() => LSPCache?.Location;

        public static implicit operator string(SymbolNameNode node) => node.Name;
    }
}