using Amethyst.Errors;
using Amethyst.LSP;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Hover;
using Geode;
using Geode.IR;
using Geode.IR.Instructions;
using Geode.Types;
using Geode.Values;

namespace Amethyst.AST.Statements
{
    [Flags]
    public enum StorageModifiers
    {
        None = 0,
        Const = 1,
        Static = 2
    }

    public partial class InitAssignmentNameNode(LocationRange loc, string name) : Node(loc)
    {
        public readonly string Name = name;
        public LocalSymbol? LSPCache;
        public override HoverResponse? OnHover() => LSPCache?.GetHover();

        public static implicit operator string(InitAssignmentNameNode node) => node.Name;
    }

    public partial class InitAssignmentNode(
        LocationRange loc,
        StorageModifiers mod,
        AbstractTypeSpecifier type,
        InitAssignmentNameNode name,
        Expression? expr) : Statement(loc)
    {
        public readonly Expression? Expression = expr;
        public readonly StorageModifiers Modifiers = mod;
        public readonly InitAssignmentNameNode Name = name;
        public readonly AbstractTypeSpecifier Type = type;

        public override void Compile(FunctionContext ctx)
        {
            var type = Type.Resolve(ctx, Expression is not null);
            var val = Expression is null
                ? type.DefaultValue
                : Expression.Execute(
                    Modifiers.HasFlag(StorageModifiers.Static) ? ((Compiler)ctx.Compiler).GlobalInitFunc : ctx,
                    type is VarType ? null : type);

            if (type is VarType && Expression is not null) type = val.Type;
            else if (Expression is null && ctx.GetConstructorOrNull(type) is not null) throw new MissingConstructorError(type.ToString());

            if (Modifiers.HasFlag(StorageModifiers.Const))
            {
                if (Expression is null || val.Value is not IConstantValue c) throw new ConstantValueError();
                Name.LSPCache = ctx.RegisterLocal(Name, c, Location);
            }
            else if (Modifiers.HasFlag(StorageModifiers.Static))
            {
                var dest = ctx.Compiler.IR.AddGlobal($"{ctx.Decl.ID}/{GeodeBuilder.INTERNAL_PATH}/{Name}", type, Location, "static");
                Name.LSPCache = ctx.RegisterLocal(Name, dest, Location);
                if (Expression is not null) ((Compiler)ctx.Compiler).GlobalInitFunc.Add(new StoreInsn(dest, val));
            }
            else
            {
                var dest = ctx.RegisterLocal(Name, type, Location);
                Name.LSPCache = dest.Symbol;
                ctx.Add(new StoreInsn(dest.Variable, val));
            }
        }
    }
}