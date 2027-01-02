using System.Text;
using Datapack.Net.Utils;
using Geode;
using Geode.IR.Instructions;

namespace Amethyst.AST.Statements
{
    public partial class GlobalVariableNode(LocationRange loc, AbstractTypeSpecifier type, NamespacedID name, Expression? expr) : RootChild(loc)
    {
        public readonly Expression? Expression = expr;
        public readonly NamespacedID Name = name;
        public readonly AbstractTypeSpecifier Type = type;

        private IGenericSymbol? symbol;
        public override IGenericSymbol? Symbol => symbol;
        public override NamespacedID? Provides => null;

        public override IEnumerable<NamespacedID> GetTypeDependencies(Compiler ctx) => Type.SoftResolve(ctx, Name.ContainingFolder);

        public override void Process(Compiler ctx, RootNode root)
        {
            var val = ctx.IR.AddGlobal(Name, ComputeType(ctx), Location);
            symbol = ctx.IR.GetGlobalSymbol(Name);
            if (Expression is not null) ctx.GlobalInitFunc.Add(new StoreInsn(val, Expression.Execute(ctx.GlobalInitFunc, val.Type)));
        }

        public override void GenDeclaration(StringBuilder builder, Compiler ctx)
        {
            builder.AppendLine($"{ComputeType(ctx)} {Name};");
        }

        public TypeSpecifier ComputeType(Compiler ctx) => Type.Resolve(ctx, Name.ContainingFolder);
    }
}