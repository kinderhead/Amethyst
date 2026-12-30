using System.Text;
using Datapack.Net.Utils;
using Geode;
using Geode.IR.Instructions;

namespace Amethyst.AST.Statements
{
    public partial class GlobalVariableNode(LocationRange loc, AbstractTypeSpecifier type, NamespacedID name, Expression? expr) : Node(loc), IRootChild
    {
        public readonly Expression? Expression = expr;
        public readonly NamespacedID Name = name;
        public readonly AbstractTypeSpecifier Type = type;

        public IGenericSymbol? Symbol { get; private set; }

        public NamespacedID? Provides => null;
        public bool Export { get; set; } = true;

        public IEnumerable<NamespacedID> GetTypeDependencies(Compiler ctx) => Type.SoftResolve(ctx, Name.ContainingFolder);

        public void Process(Compiler ctx, RootNode root)
        {
            var val = ctx.IR.AddGlobal(Name, ComputeType(ctx), Location);
            Symbol = ctx.IR.GetGlobalSymbol(Name);
            if (Expression is not null) ctx.GlobalInitFunc.Add(new StoreInsn(val, Expression.Execute(ctx.GlobalInitFunc, val.Type)));
        }

        public void SecondPass(Compiler ctx, RootNode root)
        {
        }

        public void GenDeclaration(StringBuilder builder, Compiler ctx)
        {
            builder.AppendLine($"{ComputeType(ctx)} {Name};");
        }

        public TypeSpecifier ComputeType(Compiler ctx) => Type.Resolve(ctx, Name.ContainingFolder);
    }
}