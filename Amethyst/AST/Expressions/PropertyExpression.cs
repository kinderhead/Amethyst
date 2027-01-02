using Amethyst.IR;
using Amethyst.IR.Types;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Completion;
using EmmyLua.LanguageServer.Framework.Protocol.Model.Kind;
using Geode;
using Geode.IR;
using Geode.Types;
using Geode.Values;

namespace Amethyst.AST.Expressions
{
    public partial class PropertyExpression(LocationRange loc, Expression expression, SymbolNameNode prop) : Expression(loc), IMethodHolder
    {
        public readonly Expression Expression = expression;
        public readonly SymbolNameNode Property = prop;

        private ValueRef? expr;
        private FunctionContext? lspCache;
        public override bool BoundsExtendsPastLocation => true;

        public bool IsExplicitThis => true;
        public Expression GetThis(FunctionContext ctx) => new ValueRefExpression(Expression.Location, GetExpr(ctx));
        public void SetLSPCache(IGenericSymbol symbol) => Property.LSPCache = symbol;

        private ValueRef GetExpr(FunctionContext ctx) => expr ??= Expression.Execute(ctx, new VarType());

        protected override ValueRef ExecuteImpl(FunctionContext ctx, TypeSpecifier? expected)
        {
            lspCache = ctx;
            var val = GetExpr(ctx);

            if (val.Type is ReferenceType { Inner: EntityType e }) val = ctx.ImplicitCast(val, e);

            var ret = ctx.GetProperty(val, Property);

            if (expected is null && ret.Type is ReferenceType ptr) ret = ctx.ImplicitCast(ret, ptr.Inner);

            if (ReferenceType.TryDeref(val.Type, TryDerefRecursive.Full) is StructType t)
                Property.LSPCache = t.GetPropertySymbol(Property.Name, new LiteralValue(Property.Name, ret.Type));

            // Might as well keep this
            if (Property.LSPCache is null && ret.Value is ILocatableValue func) Property.LSPCache = new GlobalSymbol(func.ID, func.Location, func, false);

            return ret;
        }

        public override ValueRef ReferenceHandler(ValueRef val, ReferenceType type, FunctionContext ctx) => val;

        public List<CompletionItem> GetCompletions()
        {
            if (expr is null || lspCache is null) return [];

            return
            [
                ..expr.Type.Properties.Select(i => new CompletionItem
                {
                    Label = i.Key,
                    Kind = CompletionItemKind.Field,
                    Detail = $"{i.Value} {i.Key}"
                }),
                ..lspCache.GetAllMethods(expr.Type).Select(i => new CompletionItem
                {
                    Label = i.Name,
                    Kind = CompletionItemKind.Method,
                    Detail = i.Value.Type is FunctionType t ? t.ToString(i.Name, true, true) : $"{i.Name} {i.Value.Type}",
                    InsertTextFormat = InsertTextFormat.Snippet,
                    InsertText = $"{i.Name}($0)"
                })
            ];
        }
    }
}