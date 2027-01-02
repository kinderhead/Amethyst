using Amethyst.IR;
using Amethyst.IR.Types;
using Amethyst.LSP;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Hover;
using Geode;
using Geode.IR;
using Geode.Values;

namespace Amethyst.AST.Expressions
{
    public partial class VariableExpression(LocationRange loc, string name) : Expression(loc), IMethodHolder
    {
        public readonly string Name = name;
        private ValueRef? implicitThis;
        private IGenericSymbol? lspCache;

        public bool IsExplicitThis => false;

        public Expression? GetThis(FunctionContext ctx) => implicitThis is { } self
            ? new ValueRefExpression(Location, self)
            : null;

        public void SetLSPCache(IGenericSymbol symbol) => lspCache = symbol;

        protected override ValueRef ExecuteImpl(FunctionContext ctx, TypeSpecifier? expected)
        {
            implicitThis = null;
            IGenericSymbol? val = ctx.GetLocalSymbolOrNull(Name);

            if (val is null && ctx.GetLocalVariableOrNull("this") is { } self)
            {
                var selfRef = new ValueRef(self);

                if (self.Type.HasProperty(Name) is not null) return GetImplicitProperty(ctx, selfRef, expected);

                if (ctx.GetMethodOrNull(selfRef.Type, Name) is { } method)
                {
                    implicitThis = selfRef;
                    return method;
                }

                if (self.Type.DefaultPropertyType is not null) return GetImplicitProperty(ctx, selfRef, expected);
            }

            val ??= ctx.GetSymbol(Name);

            if (ctx.InForkingExecute && val.Value is Variable v) v.ForceStack = true;

            lspCache = val;
            return new(val.Value);
        }

        private ValueRef GetImplicitProperty(FunctionContext ctx, ValueRef self, TypeSpecifier? expected) =>
            // var property = ctx.GetProperty(self, Name);
            //
            // if (expected is null && property.Type is ReferenceType ptr) property = ctx.ImplicitCast(property, ptr.Inner);
            new PropertyExpression(Location, new ValueRefExpression(Location, self), new(Location, Name)).Execute(ctx, expected);

        public override ValueRef ReferenceHandler(ValueRef val, ReferenceType type, FunctionContext ctx) =>
            ctx.GetVariableOrNull(Name) is not null ? base.ReferenceHandler(val, type, ctx) : val;

        public override HoverResponse? OnHover() => lspCache?.GetHover();
        public override LocationRange? OnGoto() => lspCache?.Location;
    }
}