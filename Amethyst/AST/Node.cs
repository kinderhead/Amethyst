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

        public Node? GetNodeAtLocation(Location loc) => GetNodeAtLocation<Node>(loc);

        public T? GetNodeAtLocation<T>(Location loc) where T : Node
        {
            if (!Visible || !Location.Contains(loc)) return null;

            foreach (var i in Children)
            {
                if (i.GetNodeAtLocation(loc) is T node) return node;
            }

            return this as T;
        }
    }
}