using Geode;
using Geode.IR;

namespace Amethyst.AST.Statements
{
    public abstract class Statement(LocationRange loc) : Node(loc)
    {
        public abstract void Compile(FunctionContext ctx);
    }

    public partial class ExpressionStatement(LocationRange loc, Expression expr) : Statement(loc)
    {
        public readonly Expression Expression = expr;

        public override void Compile(FunctionContext ctx) => Expression.Execute(ctx, null);
    }
}