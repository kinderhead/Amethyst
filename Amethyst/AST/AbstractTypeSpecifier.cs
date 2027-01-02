using System.Diagnostics;
using System.Numerics;
using Amethyst.Errors;
using Amethyst.IR;
using Amethyst.IR.Types;
using Amethyst.LSP;
using Datapack.Net.Utils;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Hover;
using Geode;
using Geode.Errors;
using Geode.IR;
using Geode.Types;

namespace Amethyst.AST
{
    public abstract class AbstractTypeSpecifier(LocationRange loc)
        : Node(loc), IEquatable<AbstractTypeSpecifier>, IEqualityOperators<AbstractTypeSpecifier, AbstractTypeSpecifier, bool>
    {
        public TypeSpecifier? LSPCache { get; private set; }

        public static bool operator ==(AbstractTypeSpecifier? left, AbstractTypeSpecifier? right) => left?.Equals(right) ?? false;
        public static bool operator !=(AbstractTypeSpecifier? left, AbstractTypeSpecifier? right) => !left?.Equals(right) ?? true;
        public abstract bool Equals(AbstractTypeSpecifier? other);

        public TypeSpecifier Resolve(FunctionContext ctx, bool allowAuto = false) => Resolve((Compiler)ctx.Compiler, ctx.Decl.ID.ContainingFolder, allowAuto);

        public TypeSpecifier Resolve(Compiler ctx, string baseNamespace, bool allowAuto = false)
        {
            TypeSpecifier? ret = null;
            LSPCache = !ctx.WrapError(Location, [DebuggerNonUserCode]() => ret = ResolveImpl(ctx, baseNamespace, allowAuto)) ? throw new EmptyGeodeError() : ret!;
            return LSPCache;
        }

        protected abstract TypeSpecifier ResolveImpl(Compiler ctx, string baseNamespace, bool allowAuto = false);
        public abstract IEnumerable<NamespacedID> SoftResolve(Compiler ctx, string baseNamespace, bool allowAuto = false);

        public override HoverResponse? OnHover() => LSPCache?.GetHover();

        public override bool Equals(object? obj)
        {
            if (obj is null) return false;
            if (ReferenceEquals(this, obj)) return true;
            return obj is AbstractTypeSpecifier t && Equals(t);
        }

        public abstract override int GetHashCode();
        public abstract override string ToString();
    }

    public partial class SimpleAbstractTypeSpecifier(LocationRange loc, string type) : AbstractTypeSpecifier(loc)
    {
        public readonly string Type = type;
        private GlobalTypeSymbol? lspCache;

        public override bool Equals(AbstractTypeSpecifier? other) => other is SimpleAbstractTypeSpecifier t && t.Type == Type;

        protected override TypeSpecifier ResolveImpl(Compiler ctx, string baseNamespace, bool allowAuto = false)
        {
            switch (Type)
            {
                case "var":
                    return allowAuto ? new VarType() : throw new InvalidTypeError(Type);
                default:
                {
                    lspCache = ctx.TypeHandler.FindSymbol(baseNamespace, Type);
                    return lspCache.Type;
                }
            }
        }

        public override IEnumerable<NamespacedID> SoftResolve(Compiler ctx, string baseNamespace, bool allowAuto = false)
        {
            return Type switch
            {
                "var" => allowAuto ? ["amethyst:var"] : throw new InvalidTypeError(Type),
                _ => [ctx.TypeHandler.FindSoft(baseNamespace, Type)]
            };
        }

        public override LocationRange? OnGoto() => lspCache?.Location;
        public override HoverResponse? OnHover() => lspCache?.GetHover();

        public override int GetHashCode() => HashCode.Combine(Type, GetType());
        public override string ToString() => Type;
    }

    public partial class AbstractListTypeSpecifier(LocationRange loc, AbstractTypeSpecifier inner) : AbstractTypeSpecifier(loc)
    {
        public readonly AbstractTypeSpecifier Inner = inner;

        public override bool Equals(AbstractTypeSpecifier? other) => other is AbstractListTypeSpecifier t && t.Inner == Inner;
        public override int GetHashCode() => HashCode.Combine(Inner, GetType());
        public override string ToString() => $"{Inner}[]";

        protected override TypeSpecifier ResolveImpl(Compiler ctx, string baseNamespace, bool allowAuto = false) => new ListType(Inner.Resolve(ctx, baseNamespace));
        public override IEnumerable<NamespacedID> SoftResolve(Compiler ctx, string baseNamespace, bool allowAuto = false) => Inner.SoftResolve(ctx, baseNamespace, allowAuto);
    }

    public partial class AbstractMapTypeSpecifier(LocationRange loc, AbstractTypeSpecifier inner) : AbstractTypeSpecifier(loc)
    {
        public readonly AbstractTypeSpecifier Inner = inner;

        public override bool Equals(AbstractTypeSpecifier? other) => other is AbstractMapTypeSpecifier t && t.Inner == Inner;
        public override int GetHashCode() => HashCode.Combine(Inner, GetType());
        public override string ToString() => $"{Inner}{{}}";

        protected override TypeSpecifier ResolveImpl(Compiler ctx, string baseNamespace, bool allowAuto = false)
        {
            var inner = Inner.Resolve(ctx, baseNamespace);
            return inner is ReferenceType and not WeakReferenceType ? throw new ReferenceMapError() : new SimpleMapType(inner);
        }

        public override IEnumerable<NamespacedID> SoftResolve(Compiler ctx, string baseNamespace, bool allowAuto = false) => Inner.SoftResolve(ctx, baseNamespace, allowAuto);
    }

    public partial class AbstractReferenceTypeSpecifier(LocationRange loc, AbstractTypeSpecifier inner) : AbstractTypeSpecifier(loc)
    {
        public readonly AbstractTypeSpecifier Inner = inner;

        public override bool Equals(AbstractTypeSpecifier? other) => other is AbstractReferenceTypeSpecifier t && t.Inner == Inner;
        public override int GetHashCode() => HashCode.Combine(Inner, GetType());
        public override string ToString() => $"{Inner}&";

        protected override TypeSpecifier ResolveImpl(Compiler ctx, string baseNamespace, bool allowAuto = false) => new ReferenceType(Inner.Resolve(ctx, baseNamespace));
        public override IEnumerable<NamespacedID> SoftResolve(Compiler ctx, string baseNamespace, bool allowAuto = false) => Inner.SoftResolve(ctx, baseNamespace, allowAuto);
    }

    public partial class AbstractWeakReferenceTypeSpecifier(LocationRange loc, AbstractTypeSpecifier inner) : AbstractTypeSpecifier(loc)
    {
        public readonly AbstractTypeSpecifier Inner = inner;
        public override string ToString() => $"{Inner}^";

        public override bool Equals(AbstractTypeSpecifier? other) => other is AbstractWeakReferenceTypeSpecifier t && t.Inner == Inner;
        public override int GetHashCode() => HashCode.Combine(Inner, GetType());

        protected override TypeSpecifier ResolveImpl(Compiler ctx, string baseNamespace, bool allowAuto = false) => new WeakReferenceType(Inner.Resolve(ctx, baseNamespace));
        public override IEnumerable<NamespacedID> SoftResolve(Compiler ctx, string baseNamespace, bool allowAuto = false) => Inner.SoftResolve(ctx, baseNamespace, allowAuto);
    }

    public partial class AbstractFunctionTypeSpecifier(LocationRange loc, AbstractTypeSpecifier returnType, IEnumerable<(ParameterModifiers, AbstractTypeSpecifier)> parameters)
        : AbstractTypeSpecifier(loc)
    {
        public readonly (ParameterModifiers, AbstractTypeSpecifier)[] Parameters = [.. parameters];
        public readonly AbstractTypeSpecifier ReturnType = returnType;

        public override bool Equals(AbstractTypeSpecifier? other) =>
            other is AbstractFunctionTypeSpecifier t && t.ReturnType == ReturnType && t.Parameters.SequenceEqual(Parameters);

        public override int GetHashCode() => HashCode.Combine(ReturnType, Parameters);
        public override string ToString() => $"{ReturnType}({string.Join(", ", Parameters.Select(i => $"{(i.Item1 == ParameterModifiers.Macro ? "macro " : "")} {i.Item2}"))})";

        protected override TypeSpecifier ResolveImpl(Compiler ctx, string baseNamespace, bool allowAuto = false) =>
            new FunctionType(FunctionModifiers.None, ReturnType.Resolve(ctx, baseNamespace),
                Parameters.Select((i, index) => new Parameter(i.Item1, i.Item2.Resolve(ctx, baseNamespace, allowAuto), $"arg{index}")));

        public override IEnumerable<NamespacedID> SoftResolve(Compiler ctx, string baseNamespace, bool allowAuto = false) =>
        [
            .. ReturnType.SoftResolve(ctx, baseNamespace, allowAuto),
            .. Parameters.SelectMany(i => i.Item2.SoftResolve(ctx, baseNamespace, allowAuto))
        ];
    }
}