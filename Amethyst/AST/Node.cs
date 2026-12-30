using EmmyLua.LanguageServer.Framework.Protocol.Message.Hover;
using Geode;

namespace Amethyst.AST
{
    public abstract class Node(LocationRange loc) : ILocatable
    {
        public bool Visible = true;
        public abstract IEnumerable<Node> Children { get; }
        public LocationRange Location { get; } = loc;

        public virtual HoverResponse? OnHover() => null;
        public virtual LocationRange? OnGoto() => null;

        public Node? GetNodeAtLocation(Location loc, IEnumerable<Type>? exclusion = null) => GetNodeAtLocation<Node>(loc, exclusion);

        public T? GetNodeAtLocation<T>(Location loc, IEnumerable<Type>? exclusion = null) where T : Node
        {
            if (!Visible || !Location.Contains(loc)) return null;

            foreach (var i in Children)
            {
                if (i.GetNodeAtLocation<T>(loc, exclusion) is { } node) return node;
            }

            return this as T;
        }
    }
}